using System;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Las primitivas de seguridad del proxy móvil: tokens aleatorios, hash SHA-256 de los
    /// `device_token` (el servidor nunca guarda el token en claro) y comparación en tiempo
    /// constante. El `pairing_token` es de un solo uso y caduca a los 5 minutos (§2).
    /// </summary>
    internal static class MobileProxySecurity
    {
        internal static readonly TimeSpan PairingLifetime = TimeSpan.FromMinutes(5);

        internal static string NewToken(string prefix, int randomBytes = 32)
        {
            byte[] bytes = new byte[randomBytes];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(bytes);
            return (prefix ?? string.Empty) + ToHex(bytes);
        }

        internal static string NewDeviceId() => "dev_" + ToHex(RandomBytes(8));

        internal static string NewSessionId() => ToHex(RandomBytes(12));

        internal static string Sha256Hex(string value)
        {
            if (value == null) return null;
            using (var sha = SHA256.Create())
                return ToHex(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }

        /// <summary>
        /// Comprueba un token contra el hash guardado sin filtrar por prefijo: el hash se recalcula
        /// y se compara con <see cref="FixedTimeEquals"/> recorriendo todos los bytes.
        /// </summary>
        internal static bool TokenMatchesHash(string token, string storedHashHex)
        {
            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(storedHashHex)) return false;

            byte[] stored;
            try { stored = FromHex(storedHashHex); }
            catch { return false; }

            byte[] actual;
            using (var sha = SHA256.Create())
                actual = sha.ComputeHash(Encoding.UTF8.GetBytes(token));

            return FixedTimeEquals.Bytes(actual, stored);
        }

        /// <summary>Huella SHA-256 del certificado en mayúsculas y separada por dos puntos.</summary>
        internal static string FingerprintSha256(X509Certificate2 certificate)
        {
            if (certificate == null) return null;
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(certificate.RawData);
                var sb = new StringBuilder(hash.Length * 3);
                for (int i = 0; i < hash.Length; i++)
                {
                    if (i > 0) sb.Append(':');
                    sb.Append(hash[i].ToString("X2"));
                }
                return sb.ToString();
            }
        }

        internal static string ToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        private static byte[] FromHex(string hex)
        {
            if (hex.Length % 2 != 0) throw new FormatException("hex impar");
            byte[] bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return bytes;
        }

        private static byte[] RandomBytes(int count)
        {
            byte[] bytes = new byte[count];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(bytes);
            return bytes;
        }
    }
}
