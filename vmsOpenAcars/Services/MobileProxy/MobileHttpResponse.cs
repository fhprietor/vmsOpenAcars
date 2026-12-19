using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using vmsOpenAcars.Models.Mobile;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>Respuesta HTTP del proxy: JSON UTF-8 y sin caché (son datos del vuelo actual).</summary>
    internal sealed class MobileHttpResponse
    {
        internal int StatusCode { get; set; }
        internal string ContentType { get; set; } = "application/json; charset=utf-8";
        internal byte[] Body { get; set; }
        internal Dictionary<string, string> Headers { get; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        internal static MobileHttpResponse Json(int statusCode, object payload)
        {
            string json = JsonConvert.SerializeObject(payload);
            return new MobileHttpResponse
            {
                StatusCode = statusCode,
                Body = Encoding.UTF8.GetBytes(json)
            };
        }

        internal static MobileHttpResponse Error(int statusCode, string code, string message)
        {
            return Json(statusCode, new MobileErrorResponse
            {
                Error = new MobileError { Code = code, Message = message }
            });
        }
    }
}
