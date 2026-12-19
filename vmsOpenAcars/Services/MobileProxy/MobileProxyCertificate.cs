using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Certificado TLS autofirmado **por instalación**: se genera una vez, se guarda cifrado con
    /// DPAPI en `%APPDATA%` y sobrevive a los reinicios. El móvil lo fija por la huella SHA-256 del
    /// QR, así que regenerarlo en cada arranque rompería todos los emparejamientos.
    ///
    /// No se usa `HttpListener` porque en .NET Framework su HTTPS exige reserva de URL y enlace de
    /// certificado en http.sys (normalmente como administrador); el proxy habla TLS con `SslStream`
    /// sobre un `TcpListener` propio y no necesita ninguno de los dos.
    /// </summary>
    internal sealed class MobileProxyCertificate
    {
        internal const string StorageFileName = "certificate.pfx";
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("vmsopenacars/mobile-proxy/certificate/v1");

        internal X509Certificate2 Certificate { get; }
        internal string FingerprintSha256 { get; }

        private MobileProxyCertificate(X509Certificate2 certificate)
        {
            Certificate = certificate;
            FingerprintSha256 = MobileProxySecurity.FingerprintSha256(certificate);
        }

        internal static MobileProxyCertificate LoadOrCreate(string storageFolder)
        {
            string path = Path.Combine(storageFolder, StorageFileName);

            MobileProxyCertificate loaded = TryLoad(path);
            if (loaded != null) return loaded;

            X509Certificate2 created = Create();
            try
            {
                byte[] pfx = created.Export(X509ContentType.Pfx);
                byte[] cipher = ProtectedData.Protect(pfx, Entropy, DataProtectionScope.CurrentUser);
                AtomicFile.WriteAllBytes(path, cipher);
            }
            catch
            {
                // Si no se puede persistir, el certificado sigue sirviendo esta sesión; el móvil
                // tendrá que volver a escanear el QR en el siguiente arranque. No se tumba la app.
            }
            return new MobileProxyCertificate(created);
        }

        private static MobileProxyCertificate TryLoad(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                byte[] cipher = File.ReadAllBytes(path);
                byte[] pfx = ProtectedData.Unprotect(cipher, Entropy, DataProtectionScope.CurrentUser);
                X509Certificate2 cert = ImportPfx(pfx);
                if (cert == null || !cert.HasPrivateKey) return null;
                return new MobileProxyCertificate(cert);
            }
            catch
            {
                // Ilegible, de otra cuenta de Windows o corrupto: se regenera. El móvil re-escanea.
                return null;
            }
        }

        private static X509Certificate2 Create()
        {
            using (RSA rsa = CreateRsa())
            {
                var request = new CertificateRequest(
                    "CN=FDA-ACARS Mobile Proxy",
                    rsa,
                    HashAlgorithmName.SHA256,
                    RSASignaturePadding.Pkcs1);

                request.CertificateExtensions.Add(
                    new X509BasicConstraintsExtension(false, false, 0, false));
                request.CertificateExtensions.Add(
                    new X509KeyUsageExtension(
                        X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
                request.CertificateExtensions.Add(
                    new X509EnhancedKeyUsageExtension(
                        new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, false));

                var san = new SubjectAlternativeNameBuilder();
                san.AddDnsName("localhost");
                san.AddIpAddress(IPAddress.Loopback);
                san.AddIpAddress(IPAddress.IPv6Loopback);
                foreach (IPAddress address in MobileProxyNetwork.LocalIPv4Addresses())
                    san.AddIpAddress(address);
                request.CertificateExtensions.Add(san.Build());

                X509Certificate2 cert = request.CreateSelfSigned(
                    DateTimeOffset.UtcNow.AddDays(-1),
                    DateTimeOffset.UtcNow.AddYears(2));

                // El certificado de `CreateSelfSigned` se importa desde su PFX: en .NET Framework
                // ese objeto no sirve tal cual para el handshake de `SslStream` (el cliente cierra
                // el transporte). La importación intenta primero clave efímera, sin escribir en el
                // almacén del usuario.
                byte[] pfx = cert.Export(X509ContentType.Pfx);
                return ImportPfx(pfx);
            }
        }

        /// <summary>
        /// Importa el PFX intentando primero la clave de usuario (la forma normal y la que
        /// `SslStream` de .NET Framework acepta; con `EphemeralKeySet` el cliente cerraba el
        /// transporte). Si el almacén del usuario deniega el acceso —p. ej. la app se ejecuta con
        /// otra cuenta/contexto— se prueba el almacén de máquina, que requiere privilegios que en
        /// ese caso ya suele tener el proceso.
        /// </summary>
        private static X509Certificate2 ImportPfx(byte[] pfx)
        {
            CryptographicException first = null;
            X509KeyStorageFlags[] attempts =
            {
                X509KeyStorageFlags.Exportable | X509KeyStorageFlags.UserKeySet,
                X509KeyStorageFlags.Exportable | X509KeyStorageFlags.MachineKeySet,
                X509KeyStorageFlags.Exportable | X509KeyStorageFlags.DefaultKeySet
            };
            foreach (X509KeyStorageFlags flags in attempts)
            {
                try { return new X509Certificate2(pfx, (string)null, flags); }
                catch (CryptographicException ex)
                {
                    if (first == null) first = ex;
                }
            }
            throw first ?? new CryptographicException("No se pudo importar el certificado del proxy.");
        }

        private static RSA CreateRsa()
        {
            try { return RSA.Create(2048); }
            catch (CryptographicException)
            {
                var machine = new CspParameters
                {
                    Flags = CspProviderFlags.UseMachineKeyStore
                };
                return new RSACryptoServiceProvider(2048, machine);
            }
        }
    }
}
