using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using Newtonsoft.Json;
using vmsOpenAcars.Core.Helpers;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models.Mobile;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// El proxy local de solo lectura (fase 1 de `Docs/PROXY-MOVIL.md`). Mantiene la última
    /// instantánea y la secuencia de la sesión, empareja dispositivos y atiende el contrato v1
    /// sobre <see cref="MobileProxyServer"/> (TLS + HTTP + WebSocket).
    ///
    /// El ciclo de eventos es de **1 Hz** (el máximo del contrato es 2 Hz): en cada tick se lee la
    /// fuente una vez, se actualiza la última instantánea y se emiten sólo los cambios de estado.
    /// Si el simulador está desconectado no se emite telemetría nueva; la última conocida se
    /// conserva con su `utc` y el `status` dice `connected=false` para que el móvil la marque
    /// como desactualizada. No hay historial de eventos: al reconectar se recibe `hello` y se
    /// resincroniza por REST, como pide §4.5.
    /// </summary>
    internal sealed class MobileProxyService : IMobileProxyEndpoint, IDisposable
    {
        private readonly IMobileProxySnapshotSource _source;
        private readonly MobileProxyDeviceStore _devices;
        private readonly MobileProxyCertificate _certificate;
        private IPAddress _bindAddress;
        private int _port;
        private readonly Func<DateTime> _utcNow;

        private readonly object _stateLock = new object();
        private readonly object _pairingLock = new object();
        private readonly object _subscribersLock = new object();
        private readonly List<Action<MobileStreamEvent>> _subscribers =
            new List<Action<MobileStreamEvent>>();

        private MobileProxyServer _server;
        private Timer _pollTimer;
        private volatile bool _running;
        private int _polling;

        private string _sessionId;
        private long _seq;

        private MobileTelemetrySnapshot _latestTelemetry;
        private long _latestTelemetrySeq;
        private DateTime? _latestTelemetryUtc;

        private string _lastStatusSignature;
        private string _lastFlightSignature;
        private string _lastPhase;
        private bool _hasPhase;

        private string _pairingTokenHash;
        private DateTime _pairingExpiresUtc;
        private bool _pairingUsed = true;

        private const int MaxDeviceNameLength = 64;

        /// <summary>Construcción de producción: lee puerto/interfaz del `.config` y usa `%APPDATA%`.</summary>
        internal MobileProxyService(IMobileProxySnapshotSource source)
            : this(
                source,
                new MobileProxyDeviceStore(MobileProxyPaths.DevicesFile),
                MobileProxyCertificate.LoadOrCreate(MobileProxyPaths.StorageFolder),
                MobileProxyNetwork.ResolveBindAddress(AppConfig.MobileProxyBindAddress),
                AppConfig.MobileProxyPort,
                null)
        {
        }

        internal MobileProxyService(
            IMobileProxySnapshotSource source,
            MobileProxyDeviceStore deviceStore,
            MobileProxyCertificate certificate,
            IPAddress bindAddress,
            int port,
            Func<DateTime> utcNow)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _devices = deviceStore ?? throw new ArgumentNullException(nameof(deviceStore));
            _certificate = certificate ?? throw new ArgumentNullException(nameof(certificate));
            _bindAddress = bindAddress ?? IPAddress.Loopback;
            _port = port;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        internal bool IsRunning => _running && _server != null && _server.IsRunning;
        internal int Port => _server != null ? _server.Port : _port;
        internal IPAddress BindAddress => _bindAddress;
        internal string SessionId => _sessionId;
        internal string FingerprintSha256 => _certificate.FingerprintSha256;
        internal string Url
        {
            get
            {
                IPAddress host = _bindAddress;
                if (host.Equals(IPAddress.Any) || host.Equals(IPAddress.IPv6Any))
                    host = MobileProxyNetwork.PreferredLocalAddress() ?? IPAddress.Loopback;
                return MobileProxyNetwork.UrlFor(host, Port);
            }
        }

        internal IList<MobilePairedDevice> Devices => _devices.Devices;

        internal void Start()
        {
            if (IsRunning) return;

            _sessionId = MobileProxySecurity.NewSessionId();
            Interlocked.Exchange(ref _seq, 0);
            lock (_stateLock)
            {
                _latestTelemetry = null;
                _latestTelemetrySeq = 0;
                _latestTelemetryUtc = null;
                _lastStatusSignature = null;
                _lastFlightSignature = null;
                _lastPhase = null;
                _hasPhase = false;
            }
            lock (_pairingLock)
            {
                _pairingTokenHash = null;
                _pairingExpiresUtc = DateTime.MinValue;
                _pairingUsed = true;
            }

            var server = new MobileProxyServer(_bindAddress, _port, _certificate.Certificate, this);
            server.Start();
            _server = server;
            _running = true;
            _pollTimer = new Timer(Poll, null, 0, 1000);
        }

        internal void Stop()
        {
            _running = false;
            try { _pollTimer?.Dispose(); } catch { }
            _pollTimer = null;
            MobileProxyServer server = _server;
            _server = null;
            if (server != null)
            {
                try { server.Stop(); } catch { }
            }
            lock (_pairingLock)
            {
                _pairingTokenHash = null;
                _pairingUsed = true;
            }
        }

        public void Dispose() => Stop();

        /// <summary>
        /// Relee `mobile_proxy_port` y `mobile_proxy_bind_address` del `.config` y reinicia el
        /// socket. Lo usa la ventana del QR al aplicar un puerto o interfaz nuevos; si el proxy
        /// está apagado no hace nada (el siguiente encendido ya leerá los valores).
        /// </summary>
        internal void RestartWithCurrentConfig()
        {
            if (!IsRunning) return;
            Stop();
            _bindAddress = MobileProxyNetwork.ResolveBindAddress(AppConfig.MobileProxyBindAddress);
            _port = AppConfig.MobileProxyPort;
            Start();
        }

        // ── Emparejamiento y dispositivos ───────────────────────────────────────

        /// <summary>
        /// Genera el contenido del QR: un `pairing_token` nuevo de un solo uso y 5 minutos. Cada
        /// llamada invalida el anterior. Devuelve `null` si el proxy no está encendido.
        /// </summary>
        internal MobilePairingOffer CreatePairingOffer()
        {
            if (!IsRunning) return null;

            DateTime now = _utcNow();
            string token = MobileProxySecurity.NewToken("q3", 24);
            DateTime expires = now.Add(MobileProxySecurity.PairingLifetime);

            lock (_pairingLock)
            {
                _pairingTokenHash = MobileProxySecurity.Sha256Hex(token);
                _pairingExpiresUtc = expires;
                _pairingUsed = false;
            }

            return new MobilePairingOffer
            {
                Url = Url,
                Port = Port,
                PairingToken = token,
                FingerprintSha256 = _certificate.FingerprintSha256,
                ExpiresUtc = MobileTime.Utc(expires)
            };
        }

        internal bool RevokeDevice(string deviceId) => _devices.Revoke(deviceId);

        // ── IMobileProxyEndpoint ────────────────────────────────────────────────

        public MobileHttpResponse HandleHttp(MobileHttpRequest request)
        {
            try
            {
                return HandleHttpCore(request);
            }
            catch
            {
                // Una fuente de datos que falle no debe tumbar la conexión sin respuesta ni
                // exponer el detalle interno al móvil.
                return MobileHttpResponse.Error(500, "INTERNAL_ERROR", "Proxy internal error");
            }
        }

        private MobileHttpResponse HandleHttpCore(MobileHttpRequest request)
        {
            if (request == null) return MobileHttpResponse.Error(400, "INVALID_REQUEST", "Empty request");
            if (!MobileProxyNetwork.IsLanClient(request.RemoteAddress))
                return MobileHttpResponse.Error(403, "FORBIDDEN", "Request does not come from the local network");

            string path = request.Path ?? "/";
            string method = request.Method ?? "";

            if (path == "/api/v1/health")
            {
                if (method != "GET") return MethodNotAllowed();
                return MobileHttpResponse.Json(200, new MobileHealthEnvelope
                {
                    Utc = MobileTime.Utc(_utcNow())
                });
            }

            if (path == "/api/v1/pair")
            {
                if (method != "POST") return MethodNotAllowed();
                return HandlePair(request);
            }

            if (path == "/api/v1/stream")
            {
                // El upgrade lo resuelve el transporte; aquí solo se llega si piden el stream por
                // HTTP normal.
                return MobileHttpResponse.Error(426, "UPGRADE_REQUIRED", "Use a WebSocket upgrade");
            }

            if (path == "/api/v1/status")
            {
                if (method != "GET") return MethodNotAllowed();
                MobileHttpResponse denied = AuthorizeRequest(request);
                if (denied != null) return denied;
                return MobileHttpResponse.Json(200, GetStatusEnvelope());
            }

            if (path == "/api/v1/telemetry")
            {
                if (method != "GET") return MethodNotAllowed();
                MobileHttpResponse denied = AuthorizeRequest(request);
                if (denied != null) return denied;
                return MobileHttpResponse.Json(200, GetTelemetryEnvelope());
            }

            if (path == "/api/v1/flight")
            {
                if (method != "GET") return MethodNotAllowed();
                MobileHttpResponse denied = AuthorizeRequest(request);
                if (denied != null) return denied;
                return MobileHttpResponse.Json(200, GetFlightEnvelope());
            }

            return MobileHttpResponse.Error(404, "NOT_FOUND", "Endpoint not found");
        }

        public MobileHttpResponse AuthorizeWebSocket(MobileHttpRequest request)
        {
            if (request == null) return MobileHttpResponse.Error(400, "INVALID_REQUEST", "Empty request");
            if (!MobileProxyNetwork.IsLanClient(request.RemoteAddress))
                return MobileHttpResponse.Error(403, "FORBIDDEN", "Request does not come from the local network");
            if (request.Method != "GET")
                return MethodNotAllowed();
            return AuthorizeRequest(request);
        }

        public MobileHelloEvent CreateHello()
        {
            long latest = CurrentSeq();
            string session = _sessionId;
            return new MobileHelloEvent
            {
                Seq = latest,
                LatestSeq = latest,
                Utc = MobileTime.Utc(_utcNow()),
                SessionId = session,
                Data = new MobileHelloData { SessionId = session, LatestSeq = latest }
            };
        }

        public MobileStreamEvent CreatePing() => ControlEvent("ping");

        public MobileStreamEvent CreatePong() => ControlEvent("pong");

        public IDisposable Subscribe(Action<MobileStreamEvent> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            lock (_subscribersLock) _subscribers.Add(handler);
            return new Subscription(this, handler);
        }

        // ── Peticiones REST ─────────────────────────────────────────────────────

        private MobileHttpResponse HandlePair(MobileHttpRequest request)
        {
            MobilePairRequest pair;
            try
            {
                pair = JsonConvert.DeserializeObject<MobilePairRequest>(request.BodyText ?? "");
            }
            catch
            {
                return MobileHttpResponse.Error(400, "INVALID_REQUEST", "Body is not valid JSON");
            }

            if (pair == null || string.IsNullOrWhiteSpace(pair.PairingToken))
                return MobileHttpResponse.Error(400, "INVALID_REQUEST", "pairing_token is required");

            string deviceName = (pair.DeviceName ?? "").Trim();
            if (deviceName.Length == 0)
                return MobileHttpResponse.Error(400, "INVALID_REQUEST", "device_name is required");
            if (deviceName.Length > MaxDeviceNameLength)
                return MobileHttpResponse.Error(400, "INVALID_REQUEST", "device_name is too long");

            lock (_pairingLock)
            {
                if (_pairingTokenHash == null)
                    return MobileHttpResponse.Error(401, "UNAUTHORIZED", "No pairing token is active");
                if (_pairingUsed)
                    return MobileHttpResponse.Error(401, "PAIRING_USED", "Pairing token was already used");
                if (_utcNow() > _pairingExpiresUtc)
                    return MobileHttpResponse.Error(401, "PAIRING_EXPIRED", "Pairing token has expired");
                if (!MobileProxySecurity.TokenMatchesHash(pair.PairingToken, _pairingTokenHash))
                    return MobileHttpResponse.Error(401, "UNAUTHORIZED", "Pairing token is not valid");

                _pairingUsed = true; // un solo uso, incluso si el registro falla después
            }

            string deviceToken;
            MobilePairedDevice device = _devices.Register(deviceName, _utcNow(), out deviceToken);

            return MobileHttpResponse.Json(200, new MobilePairResponse
            {
                DeviceToken = deviceToken,
                DeviceId = device.DeviceId,
                Server = new MobileServerInfo
                {
                    Name = AppInfo.Name,
                    Version = AppInfo.Version,
                    Schema = 1,
                    SessionId = _sessionId
                }
            });
        }

        private MobileHttpResponse AuthorizeRequest(MobileHttpRequest request)
        {
            string token = ExtractBearer(request.Header("Authorization"));
            if (string.IsNullOrEmpty(token))
                return MobileHttpResponse.Error(401, "UNAUTHORIZED", "Bearer token is required");
            if (_devices.FindByToken(token) == null)
                return MobileHttpResponse.Error(401, "UNAUTHORIZED", "Device token is invalid or revoked");
            return null;
        }

        private static string ExtractBearer(string authorization)
        {
            if (string.IsNullOrWhiteSpace(authorization)) return null;
            string value = authorization.Trim();
            const string prefix = "Bearer ";
            if (value.Length <= prefix.Length ||
                !value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return null;
            string token = value.Substring(prefix.Length).Trim();
            return token.Length == 0 ? null : token;
        }

        private MobileStatusEnvelope GetStatusEnvelope()
        {
            DateTime? lastTelemetry = LatestTelemetryUtc();
            return new MobileStatusEnvelope
            {
                Utc = MobileTime.Utc(_utcNow()),
                SessionId = _sessionId,
                Data = _source.GetStatus(lastTelemetry)
            };
        }

        private MobileTelemetryEnvelope GetTelemetryEnvelope()
        {
            MobileTelemetrySnapshot snapshot;
            long seq;
            DateTime? utc;
            lock (_stateLock)
            {
                snapshot = _latestTelemetry;
                seq = _latestTelemetrySeq;
                utc = _latestTelemetryUtc;
            }
            return new MobileTelemetryEnvelope
            {
                Seq = seq,
                Utc = MobileTime.Utc(utc ?? _utcNow()),
                Data = snapshot
            };
        }

        private MobileFlightEnvelope GetFlightEnvelope()
        {
            return new MobileFlightEnvelope
            {
                Utc = MobileTime.Utc(_utcNow()),
                Data = _source.GetFlight()
            };
        }

        private static MobileHttpResponse MethodNotAllowed()
            => MobileHttpResponse.Error(405, "METHOD_NOT_ALLOWED", "Method not allowed for this endpoint");

        // ── Ciclo de eventos ────────────────────────────────────────────────────

        private DateTime? LatestTelemetryUtc()
        {
            lock (_stateLock) return _latestTelemetryUtc;
        }

        private void Poll(object state)
        {
            if (!_running) return;
            if (Interlocked.Exchange(ref _polling, 1) == 1) return;
            try
            {
                DateTime now = _utcNow();

                MobileTelemetrySnapshot telemetry = null;
                try { telemetry = _source.GetTelemetry(); } catch { }
                if (telemetry != null)
                {
                    long seq = NextSeq();
                    lock (_stateLock)
                    {
                        _latestTelemetry = telemetry;
                        _latestTelemetrySeq = seq;
                        _latestTelemetryUtc = now;
                    }
                    Emit("telemetry", seq, now, telemetry);
                }

                MobileStatusSnapshot status = null;
                try { status = _source.GetStatus(LatestTelemetryUtc()); } catch { }
                if (status != null)
                {
                    string signature = StatusSignature(status);
                    bool statusChanged;
                    lock (_stateLock)
                    {
                        statusChanged = !string.Equals(signature, _lastStatusSignature,
                            StringComparison.Ordinal);
                        if (statusChanged) _lastStatusSignature = signature;
                    }
                    if (statusChanged)
                        Emit("status", NextSeq(), now, status);

                    bool phaseChanged = false;
                    lock (_stateLock)
                    {
                        if (!_hasPhase)
                        {
                            _lastPhase = status.Phase;
                            _hasPhase = true;
                        }
                        else if (!string.Equals(_lastPhase, status.Phase, StringComparison.Ordinal))
                        {
                            _lastPhase = status.Phase;
                            phaseChanged = true;
                        }
                    }
                    if (phaseChanged)
                        Emit("phase", NextSeq(), now, new MobilePhaseData { Phase = status.Phase });
                }

                MobileFlightSnapshot flight = null;
                try { flight = _source.GetFlight(); } catch { }
                if (flight != null)
                {
                    string signature = JsonConvert.SerializeObject(flight);
                    bool flightChanged;
                    lock (_stateLock)
                    {
                        flightChanged = !string.Equals(signature, _lastFlightSignature,
                            StringComparison.Ordinal);
                        if (flightChanged) _lastFlightSignature = signature;
                    }
                    if (flightChanged)
                        Emit("flight", NextSeq(), now, flight);
                }
            }
            finally
            {
                Interlocked.Exchange(ref _polling, 0);
            }
        }

        private static string StatusSignature(MobileStatusSnapshot s)
        {
            // `last_telemetry_utc` queda fuera a propósito: cambia cada segundo y no es un cambio
            // de estado; si entrara, el stream mandaría un `status` por tick.
            return string.Join("|", new[]
            {
                s.App, s.Version, s.Simulator,
                s.Connected ? "1" : "0",
                s.FlightActive ? "1" : "0",
                s.PirepId ?? "", s.Phase ?? "", s.FlightStartedUtc ?? ""
            });
        }

        private MobileStreamEvent ControlEvent(string type)
        {
            return new MobileStreamEvent
            {
                Type = type,
                Seq = CurrentSeq(),
                Utc = MobileTime.Utc(_utcNow()),
                Data = new object()
            };
        }

        private long NextSeq() => Interlocked.Increment(ref _seq);

        private long CurrentSeq() => Interlocked.Read(ref _seq);

        private void Emit(string type, long seq, DateTime utc, object data)
        {
            var ev = new MobileStreamEvent
            {
                Type = type,
                Seq = seq,
                Utc = MobileTime.Utc(utc),
                Data = data
            };

            Action<MobileStreamEvent>[] handlers;
            lock (_subscribersLock)
                handlers = _subscribers.ToArray();

            foreach (Action<MobileStreamEvent> handler in handlers)
            {
                try { handler(ev); }
                catch { /* un cliente lento/roto no puede tumbar el proxy ni a los demás */ }
            }
        }

        private sealed class Subscription : IDisposable
        {
            private readonly MobileProxyService _service;
            private readonly Action<MobileStreamEvent> _handler;
            private bool _disposed;

            internal Subscription(MobileProxyService service, Action<MobileStreamEvent> handler)
            {
                _service = service;
                _handler = handler;
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                lock (_service._subscribersLock)
                    _service._subscribers.Remove(_handler);
            }
        }
    }
}
