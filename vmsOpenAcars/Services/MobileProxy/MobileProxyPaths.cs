using System;
using System.IO;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Dónde vive el estado del proxy móvil. Va bajo `%APPDATA%\vmsOpenAcars` (el nombre técnico
    /// del cliente) y **nunca** dentro del repo ni junto al `.exe`: son el certificado y los
    /// dispositivos emparejados, que no se distribuyen.
    /// </summary>
    internal static class MobileProxyPaths
    {
        internal static string StorageFolder
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "vmsOpenAcars",
                    "mobile-proxy");
            }
        }

        internal static string CertificateFile
            => Path.Combine(StorageFolder, "certificate.pfx");

        internal static string DevicesFile
            => Path.Combine(StorageFolder, "devices.json");
    }
}
