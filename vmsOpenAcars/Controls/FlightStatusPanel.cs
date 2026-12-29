using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using vmsOpenAcars.UI;

namespace vmsOpenAcars.Controls
{
    /// <summary>
    /// Lo que pinta la tarjeta superior en un instante. Lo rellena `MainForm.UpdateFlightInfoPanel`;
    /// el control no sabe de `FlightManager` ni de WinForms más allá de dibujar.
    /// </summary>
    internal sealed class FlightStatusSnapshot
    {
        // ── identidad y plan (izquierda) ─────────────────────────────────────
        internal string Flight = "----";
        internal string IdentityTail = string.Empty;
        internal string OriginDest = "---- \u2192 ----";
        internal string Procedures = string.Empty;
        internal string OfpLine = string.Empty;

        // ── estado en vivo (derecha) ─────────────────────────────────────────
        internal string PhaseText = "---";
        internal Color PhaseColor = McduPalette.LcdDim;
        internal string StateText = "---";
        internal Color StateColor = McduPalette.LcdDim;

        /// <summary>La fila 3 es la cuenta atrás de salida cuando toca; si no, viento/OAT/ISA.</summary>
        internal bool ShowCountdown;
        internal string CountdownText = string.Empty;
        internal Color CountdownColor = McduPalette.LcdGreen;
        internal string WindText = "---";
        internal string OatText = "---";
        internal string IsaText = "---";
    }

    /// <summary>
    /// **La tarjeta superior «OFP / FLIGHT STATUS»** (v1.1.5): tres líneas a la izquierda (identidad,
    /// ruta y datos del OFP) y tres filas a la derecha (fase, estado aire/tierra y viento/OAT/ISA o la
    /// cuenta atrás de salida).
    ///
    /// Sustituye a las etiquetas `lblPhase`, `lblAir`, `_lblFmaPlanLine1..3` y `_lblDepartureCdw`.
    /// Se pinta entera en `OnPaint`, opaca y con doble búfer: la piel del proyecto no admite
    /// `BackColor = Transparent` sobre una superficie pintada a mano.
    ///
    /// El texto de cada línea y el formato de la cuenta atrás salen de <see cref="Helpers.FlightStatusCard"/>
    /// (puro y con test); aquí solo hay dibujo.
    /// </summary>
    internal sealed class FlightStatusPanel : Control
    {
        private static readonly Color Dim1 = Color.FromArgb(176, 186, 199);
        private static readonly Color Dim2 = Color.FromArgb(210, 218, 228);
        private static readonly Color Separator = Color.FromArgb(40, 46, 54);

        private readonly Font _fFlight = new Font("Consolas", 13f, FontStyle.Bold);
        private readonly Font _fLine = new Font("Consolas", 10.5f, FontStyle.Bold);
        private readonly Font _fLabel = new Font("Consolas", 7f, FontStyle.Bold);
        private readonly Font _fSmall = new Font("Consolas", 9f, FontStyle.Bold);
        private readonly Font _fCountdown = new Font("Consolas", 20f, FontStyle.Bold);

        private FlightStatusSnapshot _data;

        internal FlightStatusPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Opaque, true);
            BackColor = McduPalette.LcdBackground;
            TabStop = false;
        }

        internal void Update(FlightStatusSnapshot data)
        {
            _data = data;
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fFlight.Dispose(); _fLine.Dispose(); _fLabel.Dispose();
                _fSmall.Dispose(); _fCountdown.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(McduPalette.LcdBackground);

            int W = ClientSize.Width, H = ClientSize.Height;
            if (W < 300 || H < 40) return;

            FlightStatusSnapshot d = _data ?? new FlightStatusSnapshot();

            float sepX = W * 0.71f;
            float rx = sepX + 16f;
            float vx = rx + 42f;
            float left = 10f;

            float y1 = H * 0.07f, y2 = H * 0.33f, y3 = H * 0.59f;

            // ── izquierda: identidad, ruta y OFP ─────────────────────────────
            Txt(g, d.Flight, _fFlight, McduPalette.LcdWhite, left, y1 - 2f);
            if (!string.IsNullOrEmpty(d.IdentityTail))
            {
                float fw = g.MeasureString(d.Flight, _fFlight).Width;
                Txt(g, "  \u00b7   " + d.IdentityTail, _fLine, Dim1, left + fw + 4f, y1 + 2f);
            }

            Txt(g, d.OriginDest, _fLine, McduPalette.LcdCyan, left, y2);
            if (!string.IsNullOrEmpty(d.Procedures))
            {
                float ow = g.MeasureString(d.OriginDest, _fLine).Width;
                Txt(g, d.Procedures, _fLine, Dim2, left + ow + 14f, y2);
            }

            Txt(g, d.OfpLine, _fLine, Dim1, left, y3);

            using (var p = new Pen(Separator, 1f))
                g.DrawLine(p, sepX, H * 0.10f, sepX, H * 0.90f);

            // ── derecha: fase, estado y viento/OAT/ISA o cuenta atrás ────────
            float r1 = H * 0.10f, r2 = H * 0.36f, r3 = H * 0.62f;

            Txt(g, "PHASE", _fLabel, McduPalette.LcdCyan, rx, r1);
            Txt(g, d.PhaseText, _fLine, d.PhaseColor, vx, r1 - 4f);

            Txt(g, "STATE", _fLabel, McduPalette.LcdCyan, rx, r2);
            Txt(g, d.StateText, _fLine, d.StateColor, vx, r2 - 4f);

            if (d.ShowCountdown)
            {
                Txt(g, "ETD", _fLabel, McduPalette.LcdCyan, rx, r3 + 8f);
                Txt(g, d.CountdownText, _fCountdown, d.CountdownColor, vx, r3 - 4f);
            }
            else
            {
                Txt(g, "WIND", _fLabel, McduPalette.LcdCyan, rx, r3);
                Txt(g, d.WindText, _fSmall, McduPalette.LcdGreenSoft, vx, r3 - 2f);
                Txt(g, "OAT", _fLabel, McduPalette.LcdCyan, vx + 58f, r3);
                Txt(g, d.OatText, _fSmall, McduPalette.LcdGreenSoft, vx + 88f, r3 - 2f);
                Txt(g, "ISA", _fLabel, McduPalette.LcdCyan, vx + 132f, r3);
                Txt(g, d.IsaText, _fSmall, McduPalette.LcdGreenSoft, vx + 158f, r3 - 2f);
            }
        }

        private static void Txt(Graphics g, string s, Font f, Color c, float x, float y)
        {
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, y);
        }
    }
}
