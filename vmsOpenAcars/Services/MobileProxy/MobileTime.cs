using System;
using System.Globalization;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>El formato de fecha del contrato: ISO-8601 UTC con `Z`, sin milisegundos.</summary>
    internal static class MobileTime
    {
        internal const string Format = "yyyy-MM-dd'T'HH:mm:ss'Z'";

        internal static string Utc(DateTime value)
            => value.ToUniversalTime().ToString(Format, CultureInfo.InvariantCulture);

        internal static string Utc(DateTime? value)
            => value.HasValue ? Utc(value.Value) : null;

        internal static string NowUtc() => Utc(DateTime.UtcNow);
    }
}
