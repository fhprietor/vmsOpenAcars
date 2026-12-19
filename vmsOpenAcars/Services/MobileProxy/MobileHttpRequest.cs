using System;
using System.Collections.Generic;
using System.Net;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>Una petición HTTP ya parseada. La cabecera se guarda sin distinguir mayúsculas.</summary>
    internal sealed class MobileHttpRequest
    {
        private readonly Dictionary<string, string> _headers =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        internal string Method { get; set; }
        internal string Path { get; set; }
        internal string RawTarget { get; set; }
        internal byte[] Body { get; set; }
        internal IPAddress RemoteAddress { get; set; }
        internal string BodyText { get; set; }

        internal IDictionary<string, string> Headers => _headers;

        internal string Header(string name)
        {
            string value;
            return _headers.TryGetValue(name, out value) ? value : null;
        }

        internal bool IsWebSocketUpgrade
        {
            get
            {
                string upgrade = Header("Upgrade");
                string connection = Header("Connection");
                return !string.IsNullOrEmpty(Header("Sec-WebSocket-Key"))
                    && upgrade != null && upgrade.IndexOf("websocket", StringComparison.OrdinalIgnoreCase) >= 0
                    && connection != null && connection.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        internal string WebSocketKey => Header("Sec-WebSocket-Key");
    }
}
