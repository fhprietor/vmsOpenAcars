using System;
using System.Drawing;
using System.Windows.Forms;
using vmsOpenAcars.Helpers;
using static vmsOpenAcars.Helpers.L;

namespace vmsOpenAcars.UI.Forms
{
    /// <summary>
    /// **Los avisos de la aerolínea** (company NOTAMs) que el servidor manda en el login o por
    /// `GET /api/acars/company-notams`. Es una lectura, no una puerta: un botón para cerrar y el
    /// documento entero a la vista, en el orden que trajo el servidor.
    ///
    /// El texto se pinta en un `RichTextBox` de solo lectura y con desplazamiento: un NOTAM real puede
    /// ocupar muchas líneas y la ventana no puede crecer hasta salirse de la pantalla. El color de la
    /// severidad (crítico / precaución / información) se aplica a la cabecera de cada aviso; el
    /// cuerpo va en gris claro para que se lea sin fatiga.
    /// </summary>
    internal sealed class CompanyNotamsForm : Form
    {
        private static readonly Color Background = Color.FromArgb(20, 30, 40);
        private static readonly Color ListBackground = Color.FromArgb(10, 16, 24);
        private static readonly Color NormalText = Color.FromArgb(210, 220, 230);
        private static readonly Color MutedText = Color.FromArgb(150, 165, 180);

        private readonly CompanyNotamsDocument _document;
        private readonly bool _fromCache;
        private Font _boldFont;

        internal CompanyNotamsForm(CompanyNotamsDocument document, bool fromCache)
        {
            _document = document ?? new CompanyNotamsDocument();
            _fromCache = fromCache;
            InitializeForm();
        }

        private void InitializeForm()
        {
            Text = _("Notams_Title");
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(760, 560);
            MinimumSize = new Size(560, 360);
            BackColor = Background;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 9F);
            _boldFont = new Font("Segoe UI", 10F, FontStyle.Bold);

            var header = new Label
            {
                Dock = DockStyle.Top,
                Height = 46,
                Text = _("Notams_Heading", _document.Data.Count),
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = Color.Cyan,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(18, 0, 18, 0)
            };

            Label cacheNote = null;
            if (_fromCache)
            {
                cacheNote = new Label
                {
                    Dock = DockStyle.Top,
                    Height = 34,
                    Text = _("Notams_FromCache"),
                    ForeColor = Color.FromArgb(240, 180, 90),
                    Padding = new Padding(18, 0, 18, 0),
                    TextAlign = ContentAlignment.MiddleLeft
                };
            }

            var bottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 54,
                BackColor = Background
            };

            var close = new Button
            {
                Text = _("BtnClose"),
                Size = new Size(140, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(bottom.ClientSize.Width - 158, 10),
                BackColor = Color.FromArgb(40, 80, 120),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                DialogResult = DialogResult.Cancel
            };

            var bodyHost = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(12, 4, 12, 12),
                BackColor = Background
            };

            var browser = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = ListBackground,
                ForeColor = NormalText,
                Font = new Font("Consolas", 9.5F),
                DetectUrls = false,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                WordWrap = true
            };
            bodyHost.Controls.Add(browser);

            bottom.Controls.Add(close);
            // El último añadido se queda antes con su borde (prioridad de docking): el cuerpo va
            // primero, luego el pie, luego la nota de caché y por último la cabecera. Así la
            // cabecera ocupa la primera franja, la nota la siguiente y el `RichTextBox` el resto.
            Controls.Add(bodyHost);
            Controls.Add(bottom);
            if (cacheNote != null) Controls.Add(cacheNote);
            Controls.Add(header);

            AcceptButton = close;
            CancelButton = close;

            Populate(browser);
        }

        private void Populate(RichTextBox box)
        {
            if (_document.Data == null || _document.Data.Count == 0)
            {
                Append(box, _("Notams_Empty"), MutedText, false);
                return;
            }

            for (int i = 0; i < _document.Data.Count; i++)
            {
                if (i > 0) Append(box, "────────────────────────────────────────────" + Environment.NewLine,
                                  Color.FromArgb(50, 65, 80), false);
                AppendNotam(box, _document.Data[i]);
            }
        }

        private void AppendNotam(RichTextBox box, CompanyNotam notam)
        {
            if (notam == null) return;

            Color severityColor = SeverityColor(notam.Severity);
            Append(box, "[" + _(CompanyNotamsContract.SeverityKey(notam.Severity)) + "]  ",
                   severityColor, true);
            Append(box, (notam.Title ?? string.Empty) + Environment.NewLine,
                   Color.White, true);

            if (!string.IsNullOrWhiteSpace(notam.Reference))
                Append(box, _("Notams_Reference", notam.Reference) + Environment.NewLine, MutedText, false);

            string validity = CompanyNotamsText.Validity(notam);
            if (validity != null)
                Append(box, validity + Environment.NewLine, MutedText, false);

            if (notam.UpdatedAt.HasValue)
                Append(box, _("Notams_Updated", CompanyNotamsText.FormatUtc(notam.UpdatedAt.Value)) + Environment.NewLine,
                       MutedText, false);

            if (!string.IsNullOrWhiteSpace(notam.Body))
            {
                Append(box, Environment.NewLine, NormalText, false);
                Append(box, notam.Body.Trim() + Environment.NewLine, NormalText, false);
            }
            Append(box, Environment.NewLine, NormalText, false);
        }

        private static Color SeverityColor(string severity)
        {
            switch ((severity ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "critical":
                case "crit":
                    return Color.FromArgb(255, 105, 105);
                case "warning":
                case "warn":
                case "caution":
                    return Color.FromArgb(245, 200, 90);
                default:
                    return Color.FromArgb(120, 200, 255);
            }
        }

        private void Append(RichTextBox box, string text, Color color, bool bold)
        {
            if (string.IsNullOrEmpty(text)) return;

            box.SelectionStart = box.TextLength;
            box.SelectionLength = 0;
            box.SelectionColor = color;
            box.SelectionFont = bold ? _boldFont : box.Font;
            box.AppendText(text);
            box.SelectionColor = NormalText;
            box.SelectionFont = box.Font;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _boldFont != null)
            {
                _boldFont.Dispose();
                _boldFont = null;
            }
            base.Dispose(disposing);
        }
    }
}
