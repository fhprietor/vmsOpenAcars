using System;
using System.Drawing;
using System.Windows.Forms;
using vmsOpenAcars.Controls;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.UI;
using static vmsOpenAcars.Helpers.L;

namespace vmsOpenAcars.UI.Forms
{
    /// <summary>
    /// **Los avisos de la aerolínea** (company NOTAMs) que el servidor manda en el login o por
    /// `GET /api/acars/company-notams`.
    ///
    /// Misma piel que el resto de la aplicación: barra de título propia y arrastrable como la del
    /// `EcamDialog` (nada de la barra gris de Windows), el contenido en una pantalla `McduDisplayPanel`
    /// con su marco de carcasa y el cierre en una tecla `McduKeyButton`. Es una lectura, no una
    /// puerta: un botón para cerrar y el documento entero a la vista, en el orden que trajo el
    /// servidor.
    ///
    /// El texto se pinta en un `RichTextBox` de solo lectura y con desplazamiento: un NOTAM real
    /// puede ocupar muchas líneas y la ventana no crece hasta salirse de la pantalla. El color de
    /// la severidad (crítico / precaución / información) se aplica a la cabecera de cada aviso; el
    /// cuerpo va en blanco de la pantalla para que se lea sin fatiga.
    /// </summary>
    internal sealed class CompanyNotamsForm : Form
    {
        private static readonly Color Chrome = Color.FromArgb(30, 40, 50);
        private static readonly Color ChromeEdge = Color.FromArgb(100, 180, 255);
        private static readonly Color MutedText = McduPalette.LcdDim;

        private readonly CompanyNotamsDocument _document;
        private readonly bool _fromCache;
        private Font _boldFont;
        private bool _dragging;
        private Point _dragStart;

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
            FormBorderStyle = FormBorderStyle.None;
            MinimizeBox = false;
            MaximizeBox = false;
            ClientSize = new Size(820, 600);
            BackColor = Color.FromArgb(20, 30, 40);
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 9F);
            Padding = new Padding(2);
            _boldFont = new Font("Consolas", 10F, FontStyle.Bold);

            Paint += (s, e) =>
            {
                using (var pen = new Pen(ChromeEdge, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            };

            Panel pnlTitle = BuildTitleBar();
            Panel pnlBottom = BuildBottomBar();
            Control pnlContent = BuildContent();

            // El último añadido se queda antes con su borde (prioridad de docking): primero el
            // contenido, después el pie y por último la barra de título.
            Controls.Add(pnlContent);
            Controls.Add(pnlBottom);
            Controls.Add(pnlTitle);

            CancelButton = _closeButton;
            AcceptButton = _closeButton;
        }

        private McduKeyButton _closeButton;

        private Panel BuildTitleBar()
        {
            var pnlTitle = new Panel
            {
                Dock = DockStyle.Top,
                Height = 38,
                BackColor = Chrome
            };

            var title = new Label
            {
                Text = _("Notams_Title"),
                Font = new Font("Consolas", 12F, FontStyle.Bold),
                ForeColor = Color.Cyan,
                Location = new Point(12, 9),
                AutoSize = true,
                BackColor = Chrome
            };

            var btnClose = new McduKeyButton
            {
                Text = "✕",
                Font = new Font("Arial", 12F, FontStyle.Bold),
                Size = new Size(30, 25),
                Location = new Point(pnlTitle.ClientSize.Width - 35, 6),
                LegendColor = McduLegend.Danger,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnClose.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            pnlTitle.Controls.Add(title);
            pnlTitle.Controls.Add(btnClose);

            AttachDrag(pnlTitle);
            AttachDrag(title);
            pnlTitle.Resize += (s, e) => btnClose.Location = new Point(pnlTitle.ClientSize.Width - 35, 6);

            return pnlTitle;
        }

        private Panel BuildBottomBar()
        {
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 54,
                BackColor = Chrome
            };

            _closeButton = new McduKeyButton
            {
                Text = _("BtnClose"),
                Font = new Font("Consolas", 9F, FontStyle.Bold),
                Size = new Size(140, 34),
                LegendColor = McduLegend.Confirm,
                DialogResult = DialogResult.Cancel
            };
            _closeButton.Click += (s, e) => Close();

            // La tecla se alinea a la derecha con el mismo `Anchor` que usa el resto de diálogos.
            pnlBottom.Controls.Add(_closeButton);
            _closeButton.Location = new Point(pnlBottom.ClientSize.Width - 158, 10);
            _closeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            pnlBottom.Resize += (s, e) =>
                _closeButton.Location = new Point(pnlBottom.ClientSize.Width - 158, 10);

            return pnlBottom;
        }

        private Control BuildContent()
        {
            var display = new McduDisplayPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(8, 4, 8, 4),
                Title = _("Notams_Heading", _document.Data.Count),
                Annotation = "UTC"
            };

            var browser = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = McduPalette.LcdBackground,
                ForeColor = McduPalette.LcdWhite,
                Font = new Font("Consolas", 9.5F),
                DetectUrls = false,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                WordWrap = true
            };

            // `McduDisplayPanel` deja su `DisplayRectangle` libre para el contenido; el aviso de
            // caché va arriba del texto, dentro de la propia pantalla.
            display.Controls.Add(browser);
            if (_fromCache)
            {
                var cacheNote = new Label
                {
                    Dock = DockStyle.Top,
                    Height = 26,
                    Text = _("Notams_FromCache"),
                    ForeColor = McduPalette.LcdAmber,
                    BackColor = McduPalette.LcdBackground,
                    Font = new Font("Consolas", 9F),
                    TextAlign = ContentAlignment.MiddleLeft
                };
                display.Controls.Add(cacheNote);
            }

            Populate(browser);
            return display;
        }

        private void AttachDrag(Control control)
        {
            control.MouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                _dragging = true;
                _dragStart = new Point(e.X, e.Y);
            };
            control.MouseMove += (s, e) =>
            {
                if (!_dragging) return;
                Point p = PointToScreen(e.Location);
                Location = new Point(p.X - _dragStart.X, p.Y - _dragStart.Y);
            };
            control.MouseUp += (s, e) => _dragging = false;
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
                if (i > 0)
                    Append(box, "────────────────────────────────────────────" + Environment.NewLine,
                           McduPalette.Seam, false);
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
                   McduPalette.LcdWhite, true);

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
                Append(box, Environment.NewLine, McduPalette.LcdWhite, false);
                Append(box, notam.Body.Trim() + Environment.NewLine, McduPalette.LcdWhite, false);
            }
            Append(box, Environment.NewLine, McduPalette.LcdWhite, false);
        }

        private static Color SeverityColor(string severity)
        {
            switch ((severity ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "critical":
                case "crit":
                    return McduPalette.LcdRed;
                case "warning":
                case "warn":
                case "caution":
                    return McduPalette.LcdAmber;
                default:
                    return McduPalette.LcdCyan;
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
            box.SelectionColor = McduPalette.LcdWhite;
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
