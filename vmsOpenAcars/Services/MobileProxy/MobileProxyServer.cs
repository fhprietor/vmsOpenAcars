using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Transporte del proxy: `TcpListener` + `SslStream` con un HTTP/1.1 mínimo y WebSocket RFC 6455.
    ///
    /// Por qué no `HttpListener`: en .NET Framework su HTTPS sobre LAN exige reservar la URL y
    /// enlazar el certificado en http.sys, normalmente con permisos de administrador. El contrato
    /// pide TLS obligatorio y una app de escritorio no puede pedir eso al piloto. Un servidor
    /// propio sobre TLS evita la reserva, el certificado lo genera la app y el puerto lo abre
    /// solo en la dirección local elegida.
    ///
    /// No es un servidor de propósito general: atiende una petición por conexión (salvo el
    /// WebSocket), limita cabeceras/cuerpo/mensajes y solo acepta clientes de la LAN.
    /// </summary>
    internal sealed class MobileProxyServer : IDisposable
    {
        private readonly IPAddress _bindAddress;
        private readonly int _requestedPort;
        private readonly X509Certificate2 _certificate;
        private readonly IMobileProxyEndpoint _endpoint;

        private readonly ConcurrentDictionary<TcpClient, byte> _clients =
            new ConcurrentDictionary<TcpClient, byte>();
        private int _activeConnections;

        private TcpListener _listener;
        private CancellationTokenSource _cts;
        private Task _acceptTask;
        private int _port;

        internal int Port => _port;
        internal bool IsRunning => _listener != null && _cts != null && !_cts.IsCancellationRequested;

        internal MobileProxyServer(
            IPAddress bindAddress, int port, X509Certificate2 certificate, IMobileProxyEndpoint endpoint)
        {
            _bindAddress = bindAddress ?? IPAddress.Loopback;
            _requestedPort = port;
            _certificate = certificate ?? throw new ArgumentNullException(nameof(certificate));
            _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        }

        internal void Start()
        {
            if (IsRunning) return;

            _listener = new TcpListener(_bindAddress, _requestedPort);
            _listener.Start();
            _port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _cts = new CancellationTokenSource();
            _acceptTask = Task.Factory.StartNew(AcceptLoop, TaskCreationOptions.LongRunning);
        }

        internal void Stop()
        {
            try { _cts?.Cancel(); } catch { }
            try { _listener?.Stop(); } catch { }

            foreach (TcpClient client in _clients.Keys)
            {
                try { client.Close(); } catch { }
            }
            _clients.Clear();

            try { _acceptTask?.Wait(2000); } catch { }
            _acceptTask = null;
            try { _listener?.Stop(); } catch { }
            _listener = null;
            try { _cts?.Dispose(); } catch { }
            _cts = null;
            _port = 0;
        }

        public void Dispose() => Stop();

        private void AcceptLoop()
        {
            CancellationToken token = _cts.Token;
            while (!token.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = _listener.AcceptTcpClient();
                }
                catch (SocketException)
                {
                    if (token.IsCancellationRequested) break;
                    continue;
                }
                catch (ObjectDisposedException) { break; }
                catch (InvalidOperationException) { break; }

                int active = Interlocked.Increment(ref _activeConnections);
                if (active > MobileProxyLimits.MaxConcurrentConnections)
                {
                    Interlocked.Decrement(ref _activeConnections);
                    try { client.Close(); } catch { }
                    continue;
                }

                _clients[client] = 0;
                Task.Run(() => HandleClient(client));
            }
        }

        private void HandleClient(TcpClient client)
        {
            try
            {
                IPEndPoint remote = null;
                try { remote = client.Client.RemoteEndPoint as IPEndPoint; } catch { }
                if (remote == null || !MobileProxyNetwork.IsLanClient(remote.Address))
                    return;

                client.ReceiveTimeout = 10000;
                client.SendTimeout = 10000;

                using (NetworkStream network = client.GetStream())
                using (var ssl = new SslStream(network, false))
                {
                    ssl.AuthenticateAsServer(
                        _certificate, false, SslProtocols.Tls12, false);

                    MobileHttpRequest request;
                    try
                    {
                        request = ReadRequest(ssl, remote.Address);
                    }
                    catch (RequestRejectedException rejected)
                    {
                        WriteResponse(ssl, rejected.Response);
                        return;
                    }

                    if (request == null) return;

                    // El stream es el único upgrade; si piden otro path con Upgrade se responde
                    // como REST y el handler devolverá 404/426, sin abrir un WebSocket.
                    if (request.Method == "GET"
                        && request.Path == "/api/v1/stream"
                        && request.IsWebSocketUpgrade)
                    {
                        MobileHttpResponse denied = _endpoint.AuthorizeWebSocket(request);
                        if (denied != null)
                        {
                            WriteResponse(ssl, denied);
                            return;
                        }

                        WriteUpgrade(ssl, request.WebSocketKey);
                        // El handshake y la petición tienen timeout (slowloris), pero el stream es
                        // una conexión viva: si el socket conservara los 10 s de lectura, se
                        // cerraría entre pings del servidor (uno cada 15 s).
                        client.ReceiveTimeout = 0;
                        client.SendTimeout = 0;
                        RunWebSocket(ssl);
                        return;
                    }

                    MobileHttpResponse response = _endpoint.HandleHttp(request);
                    WriteResponse(ssl, response);
                }
            }
            catch (IOException) { }
            catch (AuthenticationException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            catch (Exception) { /* una conexión rota no tumba el proxy */ }
            finally
            {
                byte _;
                _clients.TryRemove(client, out _);
                try { client.Close(); } catch { }
                Interlocked.Decrement(ref _activeConnections);
            }
        }

        // ── HTTP ────────────────────────────────────────────────────────────────

        private static MobileHttpRequest ReadRequest(Stream stream, IPAddress remote)
        {
            byte[] headerBytes = ReadHeaderBytes(stream);
            if (headerBytes == null) return null;

            string headerText = Encoding.ASCII.GetString(headerBytes);
            string[] lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0) return null;

            string[] first = lines[0].Split(' ');
            if (first.Length < 3)
                throw Reject(400, "INVALID_REQUEST", "HTTP request line malformed");

            var request = new MobileHttpRequest
            {
                Method = first[0].ToUpperInvariant(),
                RawTarget = first[1],
                Path = ParsePath(first[1]),
                RemoteAddress = remote
            };

            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length == 0) continue;
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string name = line.Substring(0, colon).Trim();
                string value = line.Substring(colon + 1).Trim();
                if (name.Length > 0) request.Headers[name] = value;
            }

            int contentLength = 0;
            string lengthHeader = request.Header("Content-Length");
            if (!string.IsNullOrEmpty(lengthHeader) &&
                !int.TryParse(lengthHeader, out contentLength))
                throw Reject(400, "INVALID_REQUEST", "Content-Length invalid");

            if (contentLength > MobileProxyLimits.MaxRequestBodyBytes)
                throw Reject(413, "PAYLOAD_TOO_LARGE", "Request body exceeds the limit");

            if (contentLength > 0)
            {
                byte[] body = ReadExact(stream, contentLength);
                if (body == null)
                    throw Reject(400, "INVALID_REQUEST", "Request body incomplete");
                request.Body = body;
                request.BodyText = Encoding.UTF8.GetString(body);
            }
            else
            {
                request.Body = new byte[0];
            }

            return request;
        }

        private static string ParsePath(string rawTarget)
        {
            if (string.IsNullOrEmpty(rawTarget)) return "/";
            int query = rawTarget.IndexOf('?');
            string path = query >= 0 ? rawTarget.Substring(0, query) : rawTarget;
            if (path.Length == 0) return "/";
            if (path[0] != '/' && Uri.IsWellFormedUriString(path, UriKind.Absolute))
            {
                try { path = new Uri(path).AbsolutePath; } catch { }
            }
            return path;
        }

        private static byte[] ReadHeaderBytes(Stream stream)
        {
            var buffer = new List<byte>(1024);
            while (true)
            {
                int b = stream.ReadByte();
                if (b < 0)
                {
                    if (buffer.Count == 0) return null;
                    throw Reject(400, "INVALID_REQUEST", "HTTP headers incomplete");
                }
                buffer.Add((byte)b);

                if (buffer.Count > MobileProxyLimits.MaxRequestHeaderBytes)
                    throw Reject(431, "HEADERS_TOO_LARGE", "Request headers exceed the limit");

                int n = buffer.Count;
                if (n >= 4
                    && buffer[n - 4] == 13 && buffer[n - 3] == 10
                    && buffer[n - 2] == 13 && buffer[n - 1] == 10)
                    return buffer.ToArray();
            }
        }

        private static void WriteResponse(Stream stream, MobileHttpResponse response)
        {
            byte[] body = response.Body ?? new byte[0];
            var sb = new StringBuilder();
            sb.Append("HTTP/1.1 ").Append(response.StatusCode).Append(' ')
              .Append(ReasonPhrase(response.StatusCode)).Append("\r\n");
            sb.Append("Content-Type: ")
              .Append(response.ContentType ?? "application/json; charset=utf-8").Append("\r\n");
            sb.Append("Content-Length: ").Append(body.Length).Append("\r\n");
            sb.Append("Cache-Control: no-store\r\n");
            sb.Append("Connection: close\r\n");
            foreach (KeyValuePair<string, string> header in response.Headers)
                sb.Append(header.Key).Append(": ").Append(header.Value).Append("\r\n");
            sb.Append("\r\n");

            byte[] head = Encoding.ASCII.GetBytes(sb.ToString());
            stream.Write(head, 0, head.Length);
            if (body.Length > 0) stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        private static string ReasonPhrase(int status)
        {
            switch (status)
            {
                case 101: return "Switching Protocols";
                case 200: return "OK";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                case 413: return "Payload Too Large";
                case 426: return "Upgrade Required";
                case 431: return "Request Header Fields Too Large";
                case 500: return "Internal Server Error";
                default: return "Error";
            }
        }

        private static RequestRejectedException Reject(int status, string code, string message)
            => new RequestRejectedException(MobileHttpResponse.Error(status, code, message));

        // ── WebSocket ───────────────────────────────────────────────────────────

        private void WriteUpgrade(Stream stream, string key)
        {
            string accept;
            using (SHA1 sha1 = SHA1.Create())
            {
                byte[] hash = sha1.ComputeHash(
                    Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"));
                accept = Convert.ToBase64String(hash);
            }

            string head =
                "HTTP/1.1 101 Switching Protocols\r\n" +
                "Upgrade: websocket\r\n" +
                "Connection: Upgrade\r\n" +
                "Sec-WebSocket-Accept: " + accept + "\r\n\r\n";
            byte[] bytes = Encoding.ASCII.GetBytes(head);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
        }

        private void RunWebSocket(Stream stream)
        {
            var writeLock = new object();
            var queue = new BlockingCollection<string>(new ConcurrentQueue<string>());
            using (var connectionCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token))
            {
                SendText(stream, writeLock,
                    JsonConvert.SerializeObject(_endpoint.CreateHello()));

                IDisposable subscription = null;
                Task writer = null;
                try
                {
                    subscription = _endpoint.Subscribe(ev =>
                    {
                        try { queue.Add(JsonConvert.SerializeObject(ev)); }
                        catch { /* cola cerrada: el cliente está saliendo */ }
                    });

                    CancellationToken token = connectionCts.Token;
                    writer = Task.Factory.StartNew(
                        () => WriteLoop(stream, writeLock, queue, token),
                        TaskCreationOptions.LongRunning);

                    ReadLoop(stream, writeLock, queue, token);
                }
                finally
                {
                    try { connectionCts.Cancel(); } catch { }
                    try { queue.CompleteAdding(); } catch { }
                    try { writer?.Wait(2000); } catch { }
                    try { subscription?.Dispose(); } catch { }
                    try { SendClose(stream, writeLock); } catch { }
                    try { queue.Dispose(); } catch { }
                }
            }
        }

        private void WriteLoop(
            Stream stream, object writeLock, BlockingCollection<string> queue, CancellationToken token)
        {
            DateTime nextPing = DateTime.UtcNow.AddSeconds(MobileProxyLimits.WebSocketPingSeconds);
            while (!token.IsCancellationRequested)
            {
                string message;
                try
                {
                    if (queue.TryTake(out message, 500, token))
                    {
                        SendText(stream, writeLock, message);
                        continue;
                    }
                }
                catch (OperationCanceledException) { break; }
                catch (ObjectDisposedException) { break; }

                if (DateTime.UtcNow >= nextPing)
                {
                    nextPing = DateTime.UtcNow.AddSeconds(MobileProxyLimits.WebSocketPingSeconds);
                    SendText(stream, writeLock,
                        JsonConvert.SerializeObject(_endpoint.CreatePing()));
                }
            }
        }

        private void ReadLoop(
            Stream stream, object writeLock, BlockingCollection<string> queue, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                WebSocketFrame frame = ReadFrame(stream);
                if (frame == null) break;

                if (frame.Opcode == 0x8) break;                    // close
                if (frame.Opcode == 0x9)                            // ping de WebSocket
                {
                    SendFrame(stream, writeLock, 0xA, frame.Payload);
                    continue;
                }
                if (frame.Opcode == 0xA) continue;                  // pong de WebSocket

                if (frame.Opcode != 0x1)                           // solo texto en el contrato
                {
                    SendCloseCode(stream, writeLock, 1003);
                    break;
                }

                string text = Encoding.UTF8.GetString(frame.Payload);
                try
                {
                    JObject message = JObject.Parse(text);
                    string type = message["type"]?.Value<string>();
                    if (string.Equals(type, "ping", StringComparison.OrdinalIgnoreCase))
                    {
                        queue.Add(JsonConvert.SerializeObject(_endpoint.CreatePong()));
                    }
                }
                catch
                {
                    // Un mensaje del móvil que no entendemos no es un error fatal del proxy:
                    // se ignora. El contrato de v1 solo define `ping`.
                }
            }
        }

        private static WebSocketFrame ReadFrame(Stream stream)
        {
            int b0 = stream.ReadByte();
            if (b0 < 0) return null;
            int b1 = stream.ReadByte();
            if (b1 < 0) return null;

            int opcode = b0 & 0x0F;
            bool masked = (b1 & 0x80) != 0;
            long length = b1 & 0x7F;

            if (length == 126)
            {
                byte[] ext = ReadExact(stream, 2);
                if (ext == null) return null;
                length = (ext[0] << 8) | ext[1];
            }
            else if (length == 127)
            {
                byte[] ext = ReadExact(stream, 8);
                if (ext == null) return null;
                length = 0;
                for (int i = 0; i < 8; i++) length = (length << 8) | ext[i];
            }

            if (length < 0 || length > MobileProxyLimits.MaxWebSocketMessageBytes)
            {
                // Demasiado grande: se pide cierre 1009 y no se consume el cuerpo.
                return new WebSocketFrame
                {
                    Opcode = 0x8,
                    Payload = new byte[] { 0x03, 0xF1 }
                };
            }

            byte[] mask = masked ? ReadExact(stream, 4) : null;
            if (masked && mask == null) return null;

            byte[] payload = ReadExact(stream, (int)length);
            if (payload == null) return null;

            if (masked)
            {
                for (int i = 0; i < payload.Length; i++)
                    payload[i] ^= mask[i % 4];
            }

            return new WebSocketFrame { Opcode = opcode, Payload = payload };
        }

        private static void SendText(Stream stream, object writeLock, string text)
        {
            SendFrame(stream, writeLock, 0x1, Encoding.UTF8.GetBytes(text));
        }

        private static void SendFrame(Stream stream, object writeLock, int opcode, byte[] payload)
        {
            payload = payload ?? new byte[0];
            using (var header = new MemoryStream(10))
            {
                header.WriteByte((byte)(0x80 | (opcode & 0x0F)));
                if (payload.Length <= 125)
                {
                    header.WriteByte((byte)payload.Length);
                }
                else if (payload.Length <= 0xFFFF)
                {
                    header.WriteByte(126);
                    header.WriteByte((byte)((payload.Length >> 8) & 0xFF));
                    header.WriteByte((byte)(payload.Length & 0xFF));
                }
                else
                {
                    header.WriteByte(127);
                    for (int i = 7; i >= 0; i--)
                        header.WriteByte((byte)(((long)payload.Length >> (8 * i)) & 0xFF));
                }

                byte[] head = header.ToArray();
                lock (writeLock)
                {
                    stream.Write(head, 0, head.Length);
                    if (payload.Length > 0) stream.Write(payload, 0, payload.Length);
                    stream.Flush();
                }
            }
        }

        private static void SendClose(Stream stream, object writeLock)
        {
            SendCloseCode(stream, writeLock, 1000);
        }

        private static void SendCloseCode(Stream stream, object writeLock, int code)
        {
            SendFrame(stream, writeLock, 0x8, new[]
            {
                (byte)((code >> 8) & 0xFF),
                (byte)(code & 0xFF)
            });
        }

        private static byte[] ReadExact(Stream stream, int count)
        {
            if (count == 0) return new byte[0];
            byte[] buffer = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buffer, offset, count - offset);
                if (read <= 0) return null;
                offset += read;
            }
            return buffer;
        }

        private sealed class WebSocketFrame
        {
            internal int Opcode { get; set; }
            internal byte[] Payload { get; set; }
        }

        private sealed class RequestRejectedException : Exception
        {
            internal MobileHttpResponse Response { get; }
            internal RequestRejectedException(MobileHttpResponse response)
                : base("request rejected")
            {
                Response = response;
            }
        }
    }
}
