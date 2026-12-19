using System.Drawing;
using Newtonsoft.Json;
using QRCoder;
using vmsOpenAcars.Models.Mobile;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Dibuja el QR del emparejamiento con QRCoder. El contenido es el JSON de
    /// <see cref="Models.Mobile.MobilePairingOffer"/> (URL, puerto, `pairing_token` y huella
    /// SHA-256); el móvil lo escanea y fija la huella antes de hablar TLS.
    /// </summary>
    internal static class MobileProxyQr
    {
        /// <summary>
        /// El mismo JSON que se dibuja en el QR. La ventana ofrece copiarlo para poder pegar el
        /// emparejamiento en un emulador o en un móvil sin cámara; no se guarda en disco.
        /// </summary>
        internal static string Serialize(MobilePairingOffer offer) =>
            offer == null ? null : JsonConvert.SerializeObject(offer);

        internal static Bitmap Render(MobilePairingOffer offer, int pixelsPerModule = 6)
        {
            if (offer == null) return null;
            string payload = Serialize(offer);

            using (var generator = new QRCodeGenerator())
            using (QRCodeData data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M))
            using (var qr = new QRCode(data))
            {
                return qr.GetGraphic(pixelsPerModule, Color.Black, Color.White, true);
            }
        }
    }
}
