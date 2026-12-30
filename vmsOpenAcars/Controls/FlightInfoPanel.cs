using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.UI;

namespace vmsOpenAcars.Controls
{
    /// <summary>
    /// Lo que pinta el panel Flight Information en un instante. Es **un objeto plano**: quien lo
    /// rellena es `MainForm.UpdateFlightInfoPanel`, que es el único que sabe de `FlightManager`.
    /// </summary>
    internal sealed class FlightInfoSnapshot
    {
        // ── vuelo ────────────────────────────────────────────────────────────
        internal int Ias;
        internal int Gs;
        internal int Vs;
        internal double AltFt;
        internal double AglFt;
        internal double? Qnh;
        internal string Mach = "----";
        internal string Crz = "----";
        internal bool ApOn;
        internal string ApText = "OFF";

        // ── combustible ──────────────────────────────────────────────────────
        internal double FuelInit, FuelNow, FuelUsed;
        internal string FuelUnit = "kg";
        internal double FuelAmber = 1000, FuelRed = 500;

        // ── progreso ─────────────────────────────────────────────────────────
        internal bool HasProgress;
        internal double DistFlownNm, DistTotalNm, DistRemainingNm;
        internal string Eta = "--:--";
        internal string TimerDisplay = "00:00:00";
        internal string Origin = "----", Destination = "----";

        // ── estado ───────────────────────────────────────────────────────────
        internal bool GearDown;
        internal bool Spoilers;
        internal string Autobrake = "---";
        internal double FlapsPercent;
        internal string FlapsLabel = "UP";
        internal string FlapsFamily = string.Empty;

        internal bool Nav, Beacon, Landing, Taxi, Strobe;
        internal bool OnGround;
        /// <summary>Nivel del aviso de AGL sin landing lights; lo decide `LandingLightsAglAlert` en MainForm.</summary>
        internal LandingLightsAglAlertLevel AglAlert;

        // ── motores ──────────────────────────────────────────────────────────
        internal string EngineKind = "jet";
        internal bool HasEngines;
        internal float N1L, N1R, N2L, N2R, RevL, RevR, TrqL, TrqR, RpmL, RpmR;
        internal bool Eng1Running, Eng2Running, Eng1Stable, Eng2Stable;
    }

    /// <summary>
    /// **El panel Flight Information, dibujado entero a mano** (v1.1.5). Cinco bloques, dos bandas:
    /// arriba ENGINES (arcos N1/N2), FLIGHT (cintas IAS/ALT + VS) y FUEL (barra de nivel); abajo
    /// PROGRESS (barra de ruta) y STATUS (tren, flaps, spoilers, luces).
    ///
    /// Por qué un control propio y no 30 etiquetas: los indicadores analógicos no se pueden hacer con
    /// `Label`, y la piel del proyecto pinta a mano (`McduKeyRenderer`, `OsdCardRenderer`). Nada de
    /// `BackColor = Transparent` sobre superficie pintada: este control es **opaco** y se pinta en
    /// `OnPaint` con doble búfer.
    ///
    /// La geometría (fracción, ángulo, desplazamiento de cinta) vive en <see cref="InstrumentGeometry"/>
    /// y los detentes de flaps en <see cref="FlapSetting"/>, para que la regla sea pura y con test.
    /// </summary>
    internal sealed class FlightInfoPanel : Control
    {
        private static readonly Color PanelBg = Color.FromArgb(24, 26, 29);
        private static readonly Color PanelEdge = Color.FromArgb(48, 55, 63);
        private static readonly Color FieldBg = Color.FromArgb(16, 18, 21);
        private static readonly Color FieldEdge = Color.FromArgb(45, 52, 60);
        private static readonly Color TrackBg = Color.FromArgb(40, 46, 54);
        private static readonly Color OffDot = Color.FromArgb(70, 78, 90);
        private static readonly Color ScaleDim = Color.FromArgb(115, 126, 140);

        private readonly Font _fTitle = new Font("Consolas", 7.5f, FontStyle.Bold);
        private readonly Font _fLabel = new Font("Consolas", 7f, FontStyle.Bold);
        private readonly Font _fText = new Font("Consolas", 7.5f, FontStyle.Bold);
        private readonly Font _fValue = new Font("Consolas", 8.5f, FontStyle.Bold);
        private readonly Font _fBig = new Font("Consolas", 10f, FontStyle.Bold);
        private readonly Font _fSmall = new Font("Consolas", 6.5f, FontStyle.Bold);

        private FlightInfoSnapshot _data;

        internal FlightInfoPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Opaque, true);
            BackColor = McduPalette.LcdBackground;
            TabStop = false;
        }

        /// <summary>Recibe una foto de los datos y repinta. Barato: solo invalida.</summary>
        internal void Update(FlightInfoSnapshot data)
        {
            _data = data;
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fTitle.Dispose(); _fLabel.Dispose(); _fText.Dispose();
                _fValue.Dispose(); _fBig.Dispose(); _fSmall.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(McduPalette.LcdBackground);

            int W = ClientSize.Width, H = ClientSize.Height;
            if (W < 240 || H < 80) return;

            FlightInfoSnapshot d = _data ?? new FlightInfoSnapshot();

            const int pad = 2, gap = 4;
            int topH = (int)Math.Round((H - 3 * pad) * 0.58f);
            int botY = pad + topH + pad;
            int botH = H - botY - pad;
            int innerW = W - 2 * pad;

            int wEng = (int)Math.Round(innerW * 0.32f);
            int wFly = (int)Math.Round(innerW * 0.39f);
            int wFuel = innerW - wEng - wFly - 2 * gap;

            var eng = new Rectangle(pad, pad, wEng, topH);
            var fly = new Rectangle(eng.Right + gap, pad, wFly, topH);
            var fuel = new Rectangle(fly.Right + gap, pad, wFuel, topH);

            int wProg = (int)Math.Round(innerW * 0.42f);
            var prog = new Rectangle(pad, botY, wProg, botH);
            var stat = new Rectangle(prog.Right + gap, botY, innerW - wProg - gap, botH);

            DrawEngines(g, eng, d);
            DrawFlight(g, fly, d);
            DrawFuel(g, fuel, d);
            DrawProgress(g, prog, d);
            DrawStatus(g, stat, d);
        }

        // ── utilidades de dibujo ─────────────────────────────────────────────

        private static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d2 = radius * 2;
            if (r.Width <= d2 || r.Height <= d2) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d2, d2, 180, 90);
            path.AddArc(r.Right - d2, r.Y, d2, d2, 270, 90);
            path.AddArc(r.Right - d2, r.Bottom - d2, d2, d2, 0, 90);
            path.AddArc(r.X, r.Bottom - d2, d2, d2, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void Box(Graphics g, Rectangle r)
        {
            using (GraphicsPath p = RoundRect(r, 3))
            using (var b = new SolidBrush(PanelBg))
            using (var pen = new Pen(PanelEdge))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
        }

        private static void Txt(Graphics g, string s, Font f, Color c, float x, float y)
        {
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, y);
        }

        private static void TxtC(Graphics g, string s, Font f, Color c, float cx, float cy)
        {
            using (var b = new SolidBrush(c))
            {
                SizeF sz = g.MeasureString(s, f);
                g.DrawString(s, f, b, cx - sz.Width / 2f, cy - sz.Height / 2f);
            }
        }

        private static void TxtR(Graphics g, string s, Font f, Color c, float right, float y)
        {
            using (var b = new SolidBrush(c))
            {
                SizeF sz = g.MeasureString(s, f);
                g.DrawString(s, f, b, right - sz.Width, y);
            }
        }

        // ── ENGINES ──────────────────────────────────────────────────────────

        private void DrawEngines(Graphics g, Rectangle r, FlightInfoSnapshot d)
        {
            Box(g, r);
            Txt(g, "ENGINES", _fTitle, McduPalette.LcdCyan, r.X + 6, r.Y + 4);

            bool piston = d.EngineKind == "piston";
            bool turboprop = d.EngineKind == "turboprop";
            float vmax = piston ? 3000f : 110f;
            float vstep = piston ? 300f : 10f;

            float cy = r.Y + r.Height * 0.44f;
            float radius = Math.Min(r.Width * 0.15f, r.Height * 0.27f);
            if (radius < 12f) radius = 12f;

            float cx1 = r.X + r.Width * 0.25f;
            float cx2 = r.X + r.Width * 0.62f;
            float[] cx = { cx1, cx2 };
            float[] val = { piston ? d.RpmL : turboprop ? d.TrqL : d.N1L,
                            piston ? d.RpmR : turboprop ? d.TrqR : d.N1R };
            bool[] running = { d.Eng1Running, d.Eng2Running };
            bool[] stable = { d.Eng1Stable, d.Eng2Stable };
            float[] n2 = { d.N2L, d.N2R };
            float[] rev = { d.RevL, d.RevR };

            for (int i = 0; i < 2; i++)
            {
                Color col = !d.HasEngines || !running[i] ? McduPalette.LcdDim
                          : !stable[i] ? McduPalette.LcdAmber
                          : McduPalette.LcdGreenSoft;

                TxtC(g, (i + 1).ToString(), _fLabel, McduPalette.LcdDim, cx[i], r.Y + r.Height * 0.13f);

                using (var p = new Pen(TrackBg, 5f))
                    g.DrawArc(p, cx[i] - radius, cy - radius, radius * 2f, radius * 2f, 225f, 270f);

                using (var p = new Pen(ScaleDim, 1f))
                {
                    for (float t = 0f; t <= vmax + 0.01f; t += vstep)
                    {
                        double a = InstrumentGeometry.ArcAngleDeg(t, 0, vmax) * Math.PI / 180.0;
                        float c = (float)Math.Cos(a), sn = (float)Math.Sin(a);
                        g.DrawLine(p, cx[i] + c * (radius - 5f), cy + sn * (radius - 5f),
                                      cx[i] + c * (radius - 0.5f), cy + sn * (radius - 0.5f));
                    }
                }

                if (d.HasEngines)
                {
                    float sweep = (float)InstrumentGeometry.ArcSweepFor(val[i], 0, vmax);
                    using (var p = new Pen(col, 5f))
                        g.DrawArc(p, cx[i] - radius, cy - radius, radius * 2f, radius * 2f, 225f, sweep);

                    double a = InstrumentGeometry.ArcAngleDeg(val[i], 0, vmax) * Math.PI / 180.0;
                    float nx = cx[i] + (float)Math.Cos(a) * (radius - 6f);
                    float ny = cy + (float)Math.Sin(a) * (radius - 6f);
                    using (var p = new Pen(McduPalette.LcdWhite, 1.5f)) g.DrawLine(p, cx[i], cy, nx, ny);
                    using (var b = new SolidBrush(McduPalette.LcdWhite)) g.FillEllipse(b, cx[i] - 2f, cy - 2f, 4f, 4f);
                }

                string valueText;
                if (!d.HasEngines) valueText = "---";
                else if (piston) valueText = ((int)Math.Round(val[i])).ToString();
                else valueText = val[i].ToString("0.0") + "%";

                TxtC(g, valueText, _fBig, col, cx[i], cy + radius + 7f);

                string sub;
                if (!d.HasEngines || piston) sub = "";
                else if (Math.Abs(rev[i]) > 0.5f)
                    sub = "N2 " + n2[i].ToString("0.0") + "%  REV " + rev[i].ToString("0") + "%";
                else
                    sub = "N2 " + n2[i].ToString("0.0") + "%";

                if (sub.Length > 0)
                    TxtC(g, sub, _fSmall, col, cx[i], cy + radius + 18f);
            }
        }

        // ── FLIGHT ───────────────────────────────────────────────────────────

        private void DrawFlight(Graphics g, Rectangle r, FlightInfoSnapshot d)
        {
            Box(g, r);
            Txt(g, "FLIGHT", _fTitle, McduPalette.LcdCyan, r.X + 6, r.Y + 4);

            int top = r.Y + (int)Math.Round(r.Height * 0.16f);
            int hgt = (int)Math.Round(r.Height * 0.70f);

            int wIas = Math.Max(34, (int)Math.Round(r.Width * 0.145f));
            int wAlt = Math.Max(44, (int)Math.Round(r.Width * 0.19f));
            int wVs = Math.Max(28, (int)Math.Round(r.Width * 0.125f));

            int x = r.X + 8;
            var iasBox = new Rectangle(x, top, wIas, hgt);
            x = iasBox.Right + 6;
            var altBox = new Rectangle(x, top, wAlt, hgt);
            x = altBox.Right + 6;
            var vsBox = new Rectangle(x, top, wVs, hgt);

            Tape(g, iasBox, d.Ias, 40, 5, 20, "IAS kt", "{0:0}");
            Tape(g, altBox, d.AltFt, 500, 50, 200, "ALT ft", "{0:0}");
            DrawVs(g, vsBox, d.Vs);

            int tx = vsBox.Right + 8;
            if (tx > r.Right - 60) tx = r.Right - 60;

            string[] keys = { "GS", "MACH", "AGL", "QNH", "CRZ", "A/P" };
            string[] vals =
            {
                d.Gs + " kt",
                d.Mach,
                ((int)Math.Max(0, d.AglFt)) + " ft",
                d.Qnh.HasValue ? ((int)d.Qnh.Value) + " hPa" : "---",
                d.Crz,
                d.ApText
            };

            float rowH = r.Height * 0.125f;
            float ry = r.Y + r.Height * 0.17f;

            for (int i = 0; i < keys.Length; i++)
            {
                float yy = ry + i * rowH;
                Color kc = McduPalette.LcdCyan;
                Color vc = vals[i] == "---" || vals[i] == "----" ? McduPalette.LcdDim : McduPalette.LcdGreenSoft;
                if (i == 5) vc = d.ApOn ? McduPalette.LcdCyan : McduPalette.LcdDim;

                // AGL por debajo o cerca de los 1.000 ft con las landing lights apagadas: la fila se
                // enciende entera (ámbar al acercarse, rojo abajo) y el texto pasa a oscuro para
                // leerse sobre el fondo. La regla vive en `LandingLightsAglAlert`, con test.
                if (i == 2 && d.AglAlert != LandingLightsAglAlertLevel.None)
                {
                    Color bg = d.AglAlert == LandingLightsAglAlertLevel.Warning
                        ? McduPalette.LcdRed : McduPalette.LcdAmber;
                    var hl = new Rectangle((int)tx - 3, (int)yy - 1,
                        Math.Max(0, r.Right - (int)tx - 2), (int)Math.Ceiling(rowH) - 1);
                    using (GraphicsPath p = RoundRect(hl, 2))
                    using (var b = new SolidBrush(bg))
                        g.FillPath(b, p);
                    kc = McduPalette.LcdBackground;
                    vc = McduPalette.LcdBackground;
                }

                Txt(g, keys[i], _fLabel, kc, tx, yy);
                Txt(g, vals[i], _fText, vc, tx + 26, yy - 1f);
            }
        }

        private void Tape(Graphics g, Rectangle box, double value, double span, double step, double labelStep,
                          string unit, string fmt)
        {
            using (var b = new SolidBrush(FieldBg)) g.FillRectangle(b, box);
            using (var p = new Pen(FieldEdge)) g.DrawRectangle(p, box.X, box.Y, box.Width - 1, box.Height - 1);

            float mid = box.Y + box.Height / 2f;
            float halfPx = box.Height / 2f;

            double lo = Math.Floor((value - span) / step) * step;
            using (var p = new Pen(ScaleDim, 1f))
            using (var pDim = new Pen(Color.FromArgb(85, 94, 106), 1f))
            {
                for (double tv = lo; tv <= value + span + 1e-6; tv += step)
                {
                    float yy = mid - (float)InstrumentGeometry.TapeOffsetPx(tv, value, span, halfPx);
                    if (yy < box.Y + 3f || yy > box.Bottom - 3f) continue;

                    bool major = Math.Abs(tv / labelStep - Math.Round(tv / labelStep)) < 1e-6;
                    if (major)
                    {
                        g.DrawLine(p, box.Right - 10, yy, box.Right - 2, yy);
                        Txt(g, ((int)Math.Round(tv)).ToString(), _fSmall, McduPalette.LcdDim, box.X + 2, yy - 5f);
                    }
                    else
                    {
                        g.DrawLine(pDim, box.Right - 6, yy, box.Right - 2, yy);
                    }
                }
            }

            var cbox = new Rectangle(box.X, (int)Math.Round(mid - 9), box.Width, 18);
            using (var b = new SolidBrush(Color.FromArgb(10, 12, 14))) g.FillRectangle(b, cbox);
            using (var p = new Pen(McduPalette.LcdCyan)) g.DrawRectangle(p, cbox.X, cbox.Y, cbox.Width - 1, cbox.Height - 1);
            TxtC(g, string.Format(fmt, Math.Abs(value) < 0.5 ? 0.0 : value), _fValue, McduPalette.LcdGreenSoft,
                 cbox.X + cbox.Width / 2f, cbox.Y + cbox.Height / 2f);

            using (var b = new SolidBrush(McduPalette.LcdCyan))
                g.FillPolygon(b, new[]
                {
                    new Point(box.Right, cbox.Y + 4), new Point(box.Right + 5, cbox.Y + 9), new Point(box.Right, cbox.Y + 14)
                });

            TxtC(g, unit, _fSmall, McduPalette.LcdCyan, box.X + box.Width / 2f, box.Bottom + 6f);
        }

        private void DrawVs(Graphics g, Rectangle box, int vs)
        {
            using (var b = new SolidBrush(FieldBg)) g.FillRectangle(b, box);
            using (var p = new Pen(FieldEdge)) g.DrawRectangle(p, box.X, box.Y, box.Width - 1, box.Height - 1);

            float mid = box.Y + box.Height / 2f;
            float halfPx = box.Height / 2f;

            using (var p = new Pen(Color.FromArgb(72, 80, 92), 1f))
            {
                for (int t = -1500; t <= 1500; t += 500)
                {
                    float yy = mid - (float)InstrumentGeometry.TapeOffsetPx(t, 0, 2000, halfPx);
                    g.DrawLine(p, box.X + 2, yy, box.Right - 2, yy);
                }
            }
            using (var p = new Pen(ScaleDim, 1.4f)) g.DrawLine(p, box.X + 2, mid, box.Right - 2, mid);

            float oy = mid - (float)InstrumentGeometry.TapeOffsetPx(vs, 0, 2000, halfPx);
            using (var b = new SolidBrush(McduPalette.LcdAmber))
                g.FillPolygon(b, new[]
                {
                    new Point(box.Right - 8, (int)oy), new Point(box.Right - 2, (int)oy - 4), new Point(box.Right - 2, (int)oy + 4)
                });

            TxtC(g, "VS " + (vs >= 0 ? "+" : "") + vs, _fSmall, McduPalette.LcdAmber, box.X + box.Width / 2f, box.Bottom + 6f);
        }

        // ── FUEL ─────────────────────────────────────────────────────────────

        private void DrawFuel(Graphics g, Rectangle r, FlightInfoSnapshot d)
        {
            Box(g, r);
            Txt(g, "FUEL", _fTitle, McduPalette.LcdCyan, r.X + 6, r.Y + 4);

            int bx = r.X + 12;
            int by = r.Y + (int)Math.Round(r.Height * 0.18f);
            int bw = Math.Max(16, (int)Math.Round(r.Width * 0.09f));
            int bh = Math.Max(20, (int)Math.Round(r.Height * 0.68f));

            using (var b = new SolidBrush(TrackBg)) g.FillRectangle(b, bx, by, bw, bh);
            using (var p = new Pen(Color.FromArgb(84, 94, 108))) g.DrawRectangle(p, bx, by, bw, bh);

            double frac = d.FuelInit > 0 ? d.FuelNow / d.FuelInit : 0;
            if (frac < 0) frac = 0; else if (frac > 1) frac = 1;

            Color fc = d.FuelNow < d.FuelRed ? McduPalette.LcdRed
                     : d.FuelNow < d.FuelAmber ? McduPalette.LcdAmber
                     : McduPalette.LcdGreenSoft;

            int fh = (int)Math.Round(bh * frac);
            if (fh > 0)
                using (var b = new SolidBrush(fc)) g.FillRectangle(b, bx + 1, by + bh - fh, bw - 1, fh - 1);

            if (d.FuelInit > 0)
            {
                double[] thrs = { d.FuelAmber, d.FuelRed };
                Color[] cols = { McduPalette.LcdAmber, McduPalette.LcdRed };
                for (int i = 0; i < thrs.Length; i++)
                {
                    double f = thrs[i] / d.FuelInit;
                    if (f <= 0 || f > 1) continue;
                    int yy = by + bh - (int)Math.Round(bh * f);
                    using (var p = new Pen(cols[i], 1.5f)) g.DrawLine(p, bx, yy, bx + bw, yy);
                }
            }

            float tx = bx + bw + 14;
            float h = r.Height;

            Txt(g, "FOB", _fLabel, McduPalette.LcdCyan, tx, r.Y + h * 0.15f);
            Txt(g, ((int)Math.Round(d.FuelNow)) + " " + d.FuelUnit, _fBig, fc, tx, r.Y + h * 0.25f);

            Txt(g, "USO", _fLabel, McduPalette.LcdCyan, tx, r.Y + h * 0.46f);
            Txt(g, ((int)Math.Round(d.FuelUsed)) + " " + d.FuelUnit, _fValue, McduPalette.LcdGreenSoft, tx, r.Y + h * 0.55f);

            Txt(g, "INI", _fLabel, McduPalette.LcdCyan, tx, r.Y + h * 0.72f);
            Txt(g, ((int)Math.Round(d.FuelInit)) + " " + d.FuelUnit, _fValue, McduPalette.LcdGreenSoft, tx, r.Y + h * 0.81f);
        }

        // ── PROGRESS ─────────────────────────────────────────────────────────

        private void DrawProgress(Graphics g, Rectangle r, FlightInfoSnapshot d)
        {
            Box(g, r);
            Txt(g, "PROGRESS", _fTitle, McduPalette.LcdCyan, r.X + 6, r.Y + 4);

            string line = string.Format("DIST {0:0}/{1:0} NM    REST {2:0} NM    ETA {3}    T/A {4}",
                d.DistFlownNm, d.DistTotalNm, d.DistRemainingNm, d.Eta, d.TimerDisplay);
            Txt(g, line, _fText, McduPalette.LcdGreenSoft, r.X + 6, r.Y + r.Height * 0.22f);

            int bx = r.X + 6;
            int bw = r.Width - 12;
            int by = r.Y + (int)Math.Round(r.Height * 0.54f);
            int bh = Math.Max(6, (int)Math.Round(r.Height * 0.12f));

            using (var b = new SolidBrush(TrackBg)) g.FillRectangle(b, bx, by, bw, bh);
            using (var p = new Pen(Color.FromArgb(84, 94, 108))) g.DrawRectangle(p, bx, by, bw, bh);

            double frac = d.DistTotalNm > 0 ? d.DistFlownNm / d.DistTotalNm : 0;
            if (frac < 0) frac = 0; else if (frac > 1) frac = 1;

            int fw = (int)Math.Round((bw - 2) * frac);
            if (fw > 0)
                using (var b = new SolidBrush(McduPalette.LcdGreenSoft)) g.FillRectangle(b, bx + 1, by + 1, fw, bh - 2);

            if (d.HasProgress)
            {
                int mx = bx + 1 + fw;
                using (var b = new SolidBrush(McduPalette.LcdWhite))
                    g.FillPolygon(b, new[]
                    {
                        new Point(mx, by - 5), new Point(mx + 6, by + bh / 2), new Point(mx, by + bh + 5)
                    });
            }

            Txt(g, d.Origin, _fLabel, McduPalette.LcdCyan, bx, by + bh + 3f);
            TxtR(g, d.Destination, _fLabel, McduPalette.LcdCyan, bx + bw, by + bh + 3f);
        }

        // ── STATUS ───────────────────────────────────────────────────────────

        private void DrawStatus(Graphics g, Rectangle r, FlightInfoSnapshot d)
        {
            Box(g, r);
            Txt(g, "STATUS", _fTitle, McduPalette.LcdCyan, r.X + 6, r.Y + 4);

            float h = r.Height;

            // tren: tres cuadrados que comparten el único bool que da el simulador
            int gx = r.X + 10;
            int gy = r.Y + (int)Math.Round(h * 0.24f);
            Color gc = d.GearDown ? McduPalette.LcdGreenSoft : McduPalette.LcdAmber;
            for (int i = 0; i < 3; i++)
            {
                var rr = new Rectangle(gx + i * 16, gy, 12, 12);
                using (GraphicsPath p = RoundRect(rr, 2))
                using (var b = new SolidBrush(gc)) g.FillPath(b, p);
                using (var p = new Pen(McduPalette.LcdWhite)) g.DrawRectangle(p, rr.X, rr.Y, rr.Width - 1, rr.Height - 1);
            }
            Txt(g, d.GearDown ? "GEAR DOWN" : "GEAR UP", _fText, gc, gx + 52, gy - 1);

            // flaps: la escala depende de la familia del avión
            float fx = r.X + r.Width * 0.26f;
            float fw = r.Width * 0.34f;
            float fy = r.Y + h * 0.58f;
            string[] labels = FlapSetting.DetentLabels(d.FlapsFamily);
            bool hasDetents = labels != null && labels.Length > 0;
            string flapsValue = hasDetents
                ? FlapSetting.ShortLabel(d.FlapsLabel)
                : ((int)Math.Round(d.FlapsPercent)) + "%";

            // Título y valor en la MISMA línea: antes el valor iba encima del puntero y, con flaps a 0,
            // caía justo sobre «FLAPS» (el borde izquierdo de la escala).
            Txt(g, "FLAPS", _fLabel, McduPalette.LcdCyan, fx, r.Y + h * 0.20f);
            float titleW = g.MeasureString("FLAPS", _fLabel).Width;
            Txt(g, flapsValue, _fLabel, McduPalette.LcdAmber, fx + titleW + 6f, r.Y + h * 0.20f);

            using (var p = new Pen(ScaleDim, 1.5f)) g.DrawLine(p, fx, fy, fx + fw, fy);

            if (hasDetents)
            {
                double[] ends = FlapSetting.DetentEnds(d.FlapsFamily) ?? new double[0];
                double prev = 0.0;
                for (int i2 = 0; i2 < labels.Length && i2 < ends.Length; i2++)
                {
                    float xEnd = fx + (float)(fw * ends[i2]);
                    using (var p = new Pen(ScaleDim, 1f)) g.DrawLine(p, xEnd, fy - 4, xEnd, fy + 4);
                    float mid = fx + (float)(fw * (prev + ends[i2]) / 2.0);
                    TxtC(g, labels[i2], _fSmall, McduPalette.LcdDim, mid, fy + 12f);
                    prev = ends[i2];
                }
            }

            double flapFrac = InstrumentGeometry.Fraction(d.FlapsPercent, 0.0, 100.0);
            float cfx = fx + (float)(fw * flapFrac);
            using (var b = new SolidBrush(McduPalette.LcdAmber))
                g.FillPolygon(b, new[]
                {
                    new Point((int)cfx, (int)(fy - 8)),
                    new Point((int)cfx - 4, (int)(fy - 15)),
                    new Point((int)cfx + 4, (int)(fy - 15))
                });
            // estados (el A/P vive en FLIGHT, no se repite aquí)
            string states = "SPOIL " + (d.Spoilers ? "DEP" : "RET") + "     A/BRK " + d.Autobrake;
            Txt(g, states, _fText, d.Spoilers ? McduPalette.LcdAmber : McduPalette.LcdGreenSoft,
                r.X + 10, r.Y + h * 0.80f);

            // luces
            string[] names = { "NAV", "BCN", "LAND", "TAXI", "STROBE" };
            bool[] ons = { d.Nav, d.Beacon, d.Landing, d.Taxi, d.Strobe };
            float lx = r.X + r.Width * 0.66f;
            float lstep = Math.Max(18f, (r.Right - 26f - lx) / 4f);
            float ly = r.Y + h * 0.28f;

            for (int i = 0; i < names.Length; i++)
            {
                float cxl = lx + i * lstep;
                using (var b = new SolidBrush(ons[i] ? McduPalette.LcdGreenSoft : OffDot))
                using (var p = new Pen(Color.FromArgb(150, 160, 172), 1f))
                {
                    g.FillEllipse(b, cxl - 5f, ly - 5f, 10f, 10f);
                    g.DrawEllipse(p, cxl - 5f, ly - 5f, 10f, 10f);
                }
                TxtC(g, names[i], _fSmall, McduPalette.LcdDim, cxl, ly + 16f);
            }
        }
    }
}
