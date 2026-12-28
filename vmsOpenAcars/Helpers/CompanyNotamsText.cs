using System;
using System.Globalization;
using System.Text;
using static vmsOpenAcars.Helpers.L;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// La presentación de un aviso de la aerolínea, separada del contrato y de la UI para que el
    /// modal y la pantalla del log digan exactamente lo mismo. Las fechas se enseñan en **UTC**
    /// (las del contrato vienen en `Z`) y el cuerpo conserva sus saltos de línea.
    /// </summary>
    internal static class CompanyNotamsText
    {
        internal static string FormatUtc(DateTime value)
        {
            return value.ToUniversalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) + " UTC";
        }

        internal static string Validity(CompanyNotam notam)
        {
            if (notam.StartsAt.HasValue && notam.EndsAt.HasValue)
                return _("Notams_Valid", FormatUtc(notam.StartsAt.Value), FormatUtc(notam.EndsAt.Value));
            if (notam.StartsAt.HasValue)
                return _("Notams_ValidFrom", FormatUtc(notam.StartsAt.Value));
            if (notam.EndsAt.HasValue)
                return _("Notams_ValidUntil", FormatUtc(notam.EndsAt.Value));
            return null;
        }

        /// <summary>
        /// El aviso en texto para la pantalla del log: cabecera con severidad y título, referencia,
        /// vigencia, actualización y cuerpo. Un solo bloque, con saltos de línea, para que el
        /// `RichTextBox` lo registre entero aunque el piloto no tenga el modal delante.
        /// </summary>
        internal static string LogBlock(CompanyNotam notam)
        {
            if (notam == null) return string.Empty;

            var text = new StringBuilder();
            text.Append(_("Log_CompanyNotamHeader",
                _(CompanyNotamsContract.SeverityKey(notam.Severity)),
                notam.Title ?? string.Empty));

            if (!string.IsNullOrWhiteSpace(notam.Reference))
                text.Append('\n').Append("   ").Append(_("Notams_Reference", notam.Reference));

            string validity = Validity(notam);
            if (validity != null)
                text.Append('\n').Append("   ").Append(validity);

            if (notam.UpdatedAt.HasValue)
                text.Append('\n').Append("   ")
                    .Append(_("Notams_Updated", FormatUtc(notam.UpdatedAt.Value)));

            if (!string.IsNullOrWhiteSpace(notam.Body))
            {
                string body = notam.Body.Trim()
                    .Replace("\r\n", "\n")
                    .Replace('\r', '\n');
                text.Append('\n').Append(body);
            }

            return text.ToString();
        }
    }
}
