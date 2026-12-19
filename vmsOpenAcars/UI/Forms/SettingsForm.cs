using System;
using System.Collections.Generic;
using System.Configuration;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using vmsOpenAcars.Controls;
using System.Threading.Tasks;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Services;
using static vmsOpenAcars.Helpers.L;

namespace vmsOpenAcars.UI.Forms
{
    public class SettingsForm : Form
    {
        private Panel pnlTitleBar;
        private Label lblTitle;
        private Button btnClose;
        private bool _dragging = false;
        private Point _dragStartPoint;

        // Campos existentes
        private TextBox txtApiUrl;
        private TextBox txtApiKey;
        private TextBox txtSimbriefUser;
        private TextBox txtAirline;
        private ComboBox cmbLanguage;

        // Campos SimBrief dispatch
        private ComboBox cmbSimbriefUnits;
        private TextBox txtSimbriefCi;
        private TextBox txtSimbriefExtraRmk;

        // NavData API: solo el resultado del test. Ni la URL ni la clave tienen campo —la clave
        // llega en el sobre cifrado de phpVMS y la URL es respaldo del `.config` (v0.9.26)—.
        private Label   lblNavDataStatus;

        // Landing log database
        private TextBox txtLandingLogPath;

        // OSD Overlay
        private CheckBox chkOsdEnabled;
        private CheckBox chkOsdSound;
        private CheckBox chkOsdAirspace;
        private Button   btnTestOsd;
        private NumericUpDown nudOsdDuration;
        private NumericUpDown nudOsdOpacity;

        // Cabin Announcements
        private CheckBox  chkCabinAnnouncements;
        private Button    btnTestCabin;
        private TrackBar  trkCabinVolume;
        private Label     lblCabinVolVal;
        private Label     lblCabinStatus;

        // Guía de rodaje (RAAS)
        private CheckBox  chkTaxiGuidance;

        // Log visible: muestra u oculta los volcados de depuración (no toca el espejo al PIREP).
        private CheckBox  chkDebugLog;

        // Proxy móvil: apagado por defecto; al encenderlo se abre el QR del emparejamiento.
        private CheckBox chkMobileProxy;
        private bool _loadingSettings;

        /// <summary>Set by MainForm to route TEST OSD clicks to the live OSD overlay.</summary>
        public Action<string, OsdSeverity> TestOsdCallback { get; set; }

        /// <summary>Set by MainForm to route TEST CABIN clicks to the active announcement service.</summary>
        public Func<string, Task<string>> TestCabinAnnouncementCallback { get; set; }

        /// <summary>Set by MainForm to propagate live volume changes to the active announcement service.</summary>
        public Action<int> CabinVolumeChangedCallback { get; set; }

        /// <summary>
        /// Set by MainForm para propagar el interruptor de la guía de rodaje en caliente: apagarlo
        /// con el avión rodando tiene que devolver la traza a los 30 s de siempre y cortar la voz
        /// sin esperar a un cambio de fase ni a reiniciar la aplicación.
        /// </summary>
        public Action<bool> TaxiGuidanceChangedCallback { get; set; }

        /// <summary>Enciende o apaga el proxy móvil en caliente (lo resuelve `MainViewModel`).</summary>
        public Action<bool> MobileProxyChangedCallback { get; set; }

        /// <summary>Abre la ventana del QR y de los dispositivos emparejados.</summary>
        public Action MobileProxyShowQrCallback { get; set; }

        private Button btnSave;
        private Button btnCancel;

        public SettingsForm()
        {
            InitializeForm();
            LoadSettings();
            LoadLanguages();
        }

        private void InitializeForm()
        {
            // Landscape: wider form, roughly half the original height.
            // Alto a 530 desde v0.9.26: al quitar los campos de URL y clave de NavData la columna
            // izquierda pasa de 14 filas a 12 (420 px), así que se devuelven las 2 filas que ya no
            // se pagan. El área de contenido útil son (alto − 99) px —barra de título 35, botones
            // 44, padding 4 y 16—: 530 − 99 = 431 px, los mismos ~11 px de holgura que con 600 y
            // 490 px. El mínimo se fija al mismo alto por el mismo motivo que en v0.9.12: no tiene
            // sentido poder encoger la ventana hasta dejar la rejilla cortada.
            //
            // Alto a 590 al añadir la fila de la guía de rodaje: la columna derecha pasa de
            // 11×35 + 28 = 413 px a 13×35 + 28 = 483 px (separador «── Taxi Guidance ──» +
            // checkbox) y una fila nueva cuesta 35 px. 590 − 99 = 491 px de contenido útil, o sea
            // 8 px de holgura sobre los 483 de la columna más alta. La izquierda sigue en 420 px.
            this.Size        = new Size(920, 590);
            this.MinimumSize = new Size(760, 590);
            this.StartPosition    = FormStartPosition.CenterParent;
            this.FormBorderStyle  = FormBorderStyle.None;
            this.BackColor        = Color.FromArgb(20, 30, 40);
            this.Padding          = new Padding(2);
            this.Font             = new Font("Consolas", 10);

            this.Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(100, 180, 255), 1))
                    e.Graphics.DrawRectangle(pen, 0, 0,
                        this.ClientSize.Width - 1, this.ClientSize.Height - 1);
            };

            // ── Title bar ────────────────────────────────────────────────────
            pnlTitleBar = new Panel
            {
                Dock      = DockStyle.Top,
                Height    = 35,
                BackColor = Color.FromArgb(30, 40, 50)
            };
            lblTitle = new Label
            {
                Text      = _("SettingsTitle"),
                Font      = new Font("Consolas", 12, FontStyle.Bold),
                ForeColor = Color.Cyan,
                Location  = new Point(10, 8),
                AutoSize  = true
            };
            btnClose = new McduKeyButton
            {
                Text        = "✕",
                Font        = new Font("Arial", 12, FontStyle.Bold),
                Size        = new Size(30, 25),
                Location    = new Point(this.ClientSize.Width - 35, 5),
                LegendColor = McduLegend.Danger,
                Anchor      = AnchorStyles.Top | AnchorStyles.Right
            };
            btnClose.Click += (s, e) => DialogResult = DialogResult.Cancel;
            pnlTitleBar.Controls.Add(lblTitle);
            pnlTitleBar.Controls.Add(btnClose);

            pnlTitleBar.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    _dragging      = true;
                    _dragStartPoint = new Point(e.X, e.Y);
                }
            };
            pnlTitleBar.MouseMove += (s, e) =>
            {
                if (_dragging)
                {
                    var p = PointToScreen(e.Location);
                    this.Location = new Point(p.X - _dragStartPoint.X, p.Y - _dragStartPoint.Y);
                }
            };
            pnlTitleBar.MouseUp += (s, e) => _dragging = false;

            // ── Bottom button panel ───────────────────────────────────────────
            var pnlButtons = new Panel
            {
                Dock      = DockStyle.Bottom,
                Height    = 44,
                BackColor = Color.Transparent
            };
            btnSave = new McduKeyButton
            {
                Text        = _("Save"),
                Size        = new Size(110, 30),
                LegendColor = McduLegend.Confirm,
                Font        = new Font("Consolas", 10, FontStyle.Bold)
            };
            btnSave.Click += BtnSave_Click;
            btnCancel = new McduKeyButton
            {
                Text        = _("Cancel"),
                Size        = new Size(110, 30),
                LegendColor = McduLegend.Danger,
                Font        = new Font("Consolas", 10, FontStyle.Bold)
            };
            btnCancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            pnlButtons.Controls.Add(btnSave);
            pnlButtons.Controls.Add(btnCancel);
            pnlButtons.Resize += (s, e) =>
            {
                btnSave.Location   = new Point(pnlButtons.Width - 232, 7);
                btnCancel.Location = new Point(pnlButtons.Width - 118, 7);
            };

            // ── Fill content area ─────────────────────────────────────────────
            var contentPanel = new Panel
            {
                Dock      = DockStyle.Fill,
                BackColor = Color.FromArgb(20, 30, 40),
                Padding   = new Padding(8)
            };

            // ── Outer layout: left | thin separator | right ───────────────────
            var outer = new TableLayoutPanel
            {
                Dock        = DockStyle.Fill,
                ColumnCount = 3,
                RowCount    = 1,
                BackColor   = Color.Transparent
            };
            outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            outer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 6F));
            outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var divider = new Panel
            {
                Dock      = DockStyle.Fill,
                BackColor = Color.FromArgb(40, 80, 120)
            };

            // ── Left table: Connection / SimBrief / NavData / Mobile Proxy (14 rows × 35 px) ─
            // Dos filas nuevas (separador + interruptor/QR) cuestan 70 px: 14×35 = 490 px y el
            // alto útil de la ventana (590 − 99) es 491. Cabe sin tocar el tamaño de la ventana.
            var left = new TableLayoutPanel
            {
                Dock        = DockStyle.Fill,
                ColumnCount = 2,
                RowCount    = 14,
                BackColor   = Color.Transparent
            };
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F));
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65F));
            for (int i = 0; i < 14; i++)
                left.RowStyles.Add(new RowStyle(SizeType.Absolute, 35F));

            // row 0 — API URL
            left.Controls.Add(CreateLabel("ApiUrl"), 0, 0);
            txtApiUrl = CreateTextBox();
            left.Controls.Add(txtApiUrl, 1, 0);

            // row 1 — API Key
            left.Controls.Add(CreateLabel("ApiKey"), 0, 1);
            txtApiKey = CreateTextBox();
            txtApiKey.UseSystemPasswordChar = true;
            left.Controls.Add(txtApiKey, 1, 1);

            // row 2 — SimBrief User
            left.Controls.Add(CreateLabel("SimbriefUser"), 0, 2);
            txtSimbriefUser = CreateTextBox();
            left.Controls.Add(txtSimbriefUser, 1, 2);

            // row 3 — Airline
            left.Controls.Add(CreateLabel("Airline"), 0, 3);
            txtAirline = CreateTextBox();
            left.Controls.Add(txtAirline, 1, 3);

            // row 4 — Language
            left.Controls.Add(CreateLabel("Language"), 0, 4);
            cmbLanguage = new ComboBox
            {
                Dock          = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor     = Color.FromArgb(50, 50, 60),
                ForeColor     = Color.White,
                Font          = new Font("Consolas", 10)
            };
            left.Controls.Add(cmbLanguage, 1, 4);

            // row 5 — SimBrief separator
            var sepSimBrief = CreateSeparator("── SimBrief Dispatch ──");
            left.SetColumnSpan(sepSimBrief, 2);
            left.Controls.Add(sepSimBrief, 0, 5);

            // row 6 — SimBrief Units
            left.Controls.Add(CreateLabel("SimbriefUnits"), 0, 6);
            cmbSimbriefUnits = new ComboBox
            {
                Dock          = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor     = Color.FromArgb(50, 50, 60),
                ForeColor     = Color.White,
                Font          = new Font("Consolas", 10)
            };
            cmbSimbriefUnits.Items.AddRange(new object[] { "lbs", "kgs" });
            left.Controls.Add(cmbSimbriefUnits, 1, 6);

            // row 7 — Cost Index
            left.Controls.Add(CreateLabel("SimbriefCI"), 0, 7);
            txtSimbriefCi = CreateTextBox();
            left.Controls.Add(txtSimbriefCi, 1, 7);

            // row 8 — Extra Remarks
            left.Controls.Add(CreateLabel("SimbriefRmk"), 0, 8);
            txtSimbriefExtraRmk = CreateTextBox();
            left.Controls.Add(txtSimbriefExtraRmk, 1, 8);

            // row 9 — NavData separator
            var sepNavData = CreateSeparator("── NavData API ──");
            left.SetColumnSpan(sepNavData, 2);
            left.Controls.Add(sepNavData, 0, 9);

            // row 10 — NavData status (solo el resultado del test)
            // El rótulo va en la columna 0 de ESTA fila, no en la del separador (que ocupa las dos
            // columnas de la fila 9): dos controles en la misma celda no dan error, el último se
            // pinta encima, y el síntoma es un rótulo tapado.
            left.Controls.Add(CreateLabel("NavData"), 0, 10);
            lblNavDataStatus = new Label
            {
                // La URL configurada la pinta `LoadSettings` —es lo único que la enseña desde que
                // no hay campo—, y el TEST lo sustituye por el ciclo AIRAC. En blanco hasta entonces.
                Text      = string.IsNullOrEmpty(NavDataClient.AiracCycle)
                            ? string.Empty
                            : $"AIRAC {NavDataClient.AiracCycle}  until {NavDataClient.AiracValidUntil}",
                ForeColor = Color.FromArgb(160, 200, 160),
                Font      = new Font("Consolas", 9),
                Dock      = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            left.Controls.Add(lblNavDataStatus, 1, 10);

            // row 11 — botones de NavData, en su propia fila
            // Antes compartían celda con el resultado del test y se repartían el ancho a mano en un
            // Resize handler: el texto de estado quedaba recortado al ancho sobrante y los botones
            // se comían el sitio del mensaje.
            var btnTestApi = new McduKeyButton
            {
                Text        = _("TEST"),
                Width       = 46,
                Height      = 22,
                Margin      = new Padding(0, 6, 0, 0),
                LegendColor = McduLegend.Info,
                Font        = new Font("Consolas", 8)
            };
            btnTestApi.Click += async (s, ev) =>
            {
                btnTestApi.Enabled  = false;
                lblNavDataStatus.Text      = "Connecting...";
                lblNavDataStatus.ForeColor = Color.FromArgb(200, 200, 100);
                // Ya no hay campo donde teclear la URL: el TEST prueba la base que de verdad se usa
                // —la del sobre cifrado y, si el sobre no la trae, el respaldo `navdata_api_url` del
                // `.config`—. La clave tampoco se pasa: la resuelve el cliente, y sin sobre el test
                // autenticado falla, que es justo lo que hay que ver.
                var result = await NavDataClient.TestApiAsync().ConfigureAwait(true);
                if (!result.Reachable)
                {
                    lblNavDataStatus.Text      = _("Stg_ConnFailed");
                    lblNavDataStatus.ForeColor = Color.FromArgb(220, 80, 80);
                }
                else if (!result.KeyValid)
                {
                    lblNavDataStatus.Text      = _("Stg_NavDataKeyInvalid");
                    lblNavDataStatus.ForeColor = Color.FromArgb(220, 140, 0);
                }
                else
                {
                    string cycle      = result.NavStatus?.AiracCycle      ?? "—";
                    string validUntil = result.NavStatus?.AiracValidUntil ?? "—";
                    bool   expired    = !string.IsNullOrEmpty(result.NavStatus?.AiracValidUntil)
                                        && DateTime.TryParse(result.NavStatus.AiracValidUntil,
                                               System.Globalization.CultureInfo.InvariantCulture,
                                               System.Globalization.DateTimeStyles.None, out var d)
                                        && d.Date < DateTime.UtcNow.Date;
                    lblNavDataStatus.Text      = expired
                        ? $"AIRAC {cycle}  until {validUntil}  ⚠ EXPIRED"
                        : $"AIRAC {cycle}  until {validUntil}";
                    lblNavDataStatus.ForeColor = expired
                        ? Color.FromArgb(220, 120, 0)
                        : Color.FromArgb(100, 220, 100);
                }
                btnTestApi.Enabled = true;
            };
            var btnRefreshCache = new McduKeyButton
            {
                Text        = _("REFRESH"),
                Width       = 60,
                Height      = 22,
                Margin      = new Padding(0, 6, 4, 0),
                LegendColor = McduLegend.Confirm,
                Font        = new Font("Consolas", 8)
            };
            btnRefreshCache.Click += (s, ev) =>
            {
                NavDataCache.PurgeAirportData();
                NavDataClient.ClearMemoryCache();
                lblNavDataStatus.Text      = "Cache cleared — reload flight plan to fetch updated data";
                lblNavDataStatus.ForeColor = Color.FromArgb(140, 220, 140);
            };
            var navDataButtons = new FlowLayoutPanel
            {
                Dock          = DockStyle.Fill,
                // RightToLeft: el primero añadido queda más a la derecha, así el orden en pantalla
                // sigue siendo [REFRESH][TEST] como antes.
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents  = false,
                BackColor     = Color.Transparent,
                Padding       = new Padding(0)
            };
            navDataButtons.Controls.Add(btnTestApi);
            navDataButtons.Controls.Add(btnRefreshCache);
            left.Controls.Add(navDataButtons, 1, 11);

            // row 12 — Mobile proxy separator
            var sepMobile = CreateSeparator("── Mobile Proxy ──");
            left.SetColumnSpan(sepMobile, 2);
            left.Controls.Add(sepMobile, 0, 12);

            // row 13 — Mobile proxy on/off + QR / paired devices
            // El interruptor se auto-guarda (como OSD y guía): no obliga a reiniciar. Al encenderlo
            // el callback arranca el servicio y abre el QR; apagarlo lo detiene.
            left.Controls.Add(CreateLabel("Mobile proxy"), 0, 13);
            var mobilePanel = new FlowLayoutPanel
            {
                Dock         = DockStyle.Fill,
                BackColor    = Color.Transparent,
                WrapContents = false,
                Padding      = new Padding(0),
                Margin       = new Padding(0)
            };
            chkMobileProxy = new CheckBox
            {
                Name      = "chkMobileProxy",
                Text      = _("Enabled"),
                ForeColor = Color.White,
                Font      = new Font("Consolas", 10),
                AutoSize  = true,
                Margin    = new Padding(0, 6, 8, 0)
            };
            chkMobileProxy.CheckedChanged += (s, ev) =>
            {
                if (_loadingSettings) return;
                AppConfig.MobileProxyEnabled = chkMobileProxy.Checked;
                SaveConfigKey("mobile_proxy_enabled", chkMobileProxy.Checked.ToString().ToLower());
                MobileProxyChangedCallback?.Invoke(chkMobileProxy.Checked);
                if (chkMobileProxy.Checked) MobileProxyShowQrCallback?.Invoke();
            };
            var btnMobileQr = new McduKeyButton
            {
                Name        = "btnMobileProxyQr",
                Text        = _("Show QR"),
                Font        = new Font("Consolas", 8, FontStyle.Bold),
                LegendColor = McduLegend.Info,
                Size        = new Size(72, 24),
                Margin      = new Padding(0, 4, 0, 0)
            };
            btnMobileQr.Click += (s, ev) => MobileProxyShowQrCallback?.Invoke();
            mobilePanel.Controls.Add(chkMobileProxy);
            mobilePanel.Controls.Add(btnMobileQr);
            left.Controls.Add(mobilePanel, 1, 13);

            // ── Right table: Landing Log / OSD / Cabin / Taxi guidance (13×35 px + 1 status) ──
            var right = new TableLayoutPanel
            {
                Dock        = DockStyle.Fill,
                ColumnCount = 2,
                RowCount    = 14,
                BackColor   = Color.Transparent
            };
            // 27/73 en vez de 35/65: la fila de la guía de rodaje lleva ahora **dos** casillas y la
            // de depuración conserva su rótulo largo («Mostrar líneas de depuración», 235 px a
            // Consolas 10). Con 65 % para los controles no cabía y `FlowLayoutPanel` —con
            // `WrapContents = false`— habría recortado la segunda casilla sin dar ningún error.
            // Los rótulos de 27 % siguen cabiendo: el más largo es «Taxi guidance» (112 px).
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27F));
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 73F));
            for (int i = 0; i < 13; i++)
                right.RowStyles.Add(new RowStyle(SizeType.Absolute, 35F));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F)); // status row

            // row 0 — Landing Log separator
            var sepLog = CreateSeparator("── Landing Log ──");
            right.SetColumnSpan(sepLog, 2);
            right.Controls.Add(sepLog, 0, 0);

            // row 1 — Landing log DB path
            right.Controls.Add(CreateLabel("Landing DB"), 0, 1);
            var logPanel = new Panel { Dock = DockStyle.Fill };
            txtLandingLogPath = new TextBox
            {
                BackColor   = Color.FromArgb(50, 50, 60),
                ForeColor   = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font        = new Font("Consolas", 10),
                Anchor      = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Left        = 0,
                Height      = 22
            };
            var btnBrowseLog = new McduKeyButton
            {
                Text        = "...",
                Width       = 28,
                Height      = 22,
                Anchor      = AnchorStyles.Right | AnchorStyles.Top,
                LegendColor = McduLegend.Info,
                Font        = new Font("Consolas", 9)
            };
            btnBrowseLog.Click += (s, ev) =>
            {
                using (var ofd = new OpenFileDialog
                {
                    Title           = "Select landing log database",
                    Filter          = "SQLite DB (*.sqlite)|*.sqlite|All files (*.*)|*.*",
                    CheckFileExists = false,
                    FileName        = string.IsNullOrEmpty(txtLandingLogPath.Text)
                                          ? "landing_log.sqlite"
                                          : txtLandingLogPath.Text
                })
                {
                    if (ofd.ShowDialog() == DialogResult.OK)
                        txtLandingLogPath.Text = ofd.FileName;
                }
            };
            logPanel.Controls.Add(txtLandingLogPath);
            logPanel.Controls.Add(btnBrowseLog);
            logPanel.Resize += (s, ev) =>
            {
                btnBrowseLog.Left       = logPanel.Width - btnBrowseLog.Width;
                btnBrowseLog.Top        = (logPanel.Height - btnBrowseLog.Height) / 2;
                txtLandingLogPath.Width = logPanel.Width - btnBrowseLog.Width - 2;
                txtLandingLogPath.Top   = (logPanel.Height - txtLandingLogPath.Height) / 2;
            };
            right.Controls.Add(logPanel, 1, 1);

            // row 2 — OSD separator
            var sepOsd = CreateSeparator("── OSD Overlay ──");
            right.SetColumnSpan(sepOsd, 2);
            right.Controls.Add(sepOsd, 0, 2);

            // row 3 — OSD Enabled
            right.Controls.Add(CreateLabel("OSD"), 0, 3);
            chkOsdEnabled = new CheckBox
            {
                Dock      = DockStyle.Fill,
                Text      = _("Enabled"),
                ForeColor = Color.White,
                Font      = new Font("Consolas", 10)
            };
            chkOsdEnabled.CheckedChanged += (s, ev) =>
            {
                AppConfig.OsdEnabled = chkOsdEnabled.Checked;
                SaveConfigKey("osd_enabled", chkOsdEnabled.Checked.ToString().ToLower());
            };
            right.Controls.Add(chkOsdEnabled, 1, 3);

            // row 4 — Duration
            right.Controls.Add(CreateLabel("Duration (s)"), 0, 4);
            nudOsdDuration = new NumericUpDown
            {
                Dock      = DockStyle.Fill,
                Minimum   = 1,
                Maximum   = 30,
                Value     = 4,
                BackColor = Color.FromArgb(50, 50, 60),
                ForeColor = Color.White,
                Font      = new Font("Consolas", 10)
            };
            nudOsdDuration.ValueChanged += (s, ev) =>
            {
                AppConfig.OsdDurationSeconds = (int)nudOsdDuration.Value;
                SaveConfigKey("osd_duration_seconds", ((int)nudOsdDuration.Value).ToString());
            };
            right.Controls.Add(nudOsdDuration, 1, 4);

            // row 5 — Opacity
            right.Controls.Add(CreateLabel("Opacity (%)"), 0, 5);
            nudOsdOpacity = new NumericUpDown
            {
                Dock      = DockStyle.Fill,
                Minimum   = 10,
                Maximum   = 100,
                Increment = 5,
                Value     = 90,
                BackColor = Color.FromArgb(50, 50, 60),
                ForeColor = Color.White,
                Font      = new Font("Consolas", 10)
            };
            nudOsdOpacity.ValueChanged += (s, ev) =>
            {
                AppConfig.OsdOpacity = (int)nudOsdOpacity.Value;
                SaveConfigKey("osd_opacity", ((int)nudOsdOpacity.Value).ToString());
            };
            right.Controls.Add(nudOsdOpacity, 1, 5);

            // row 6 — OSD chimes + TEST OSD button
            right.Controls.Add(CreateLabel("Chimes"), 0, 6);
            var chimesPanel = new FlowLayoutPanel
            {
                Dock         = DockStyle.Fill,
                BackColor    = Color.Transparent,
                WrapContents = false,
                Padding      = new Padding(0)
            };
            chkOsdSound = new CheckBox
            {
                Text      = _("Play cockpit chimes"),
                ForeColor = Color.White,
                Font      = new Font("Consolas", 10),
                AutoSize  = true,
                Checked   = true,
                Margin    = new Padding(0, 6, 8, 0)
            };
            chkOsdSound.CheckedChanged += (s, ev) =>
            {
                AppConfig.OsdSoundEnabled = chkOsdSound.Checked;
                SaveConfigKey("osd_sound_enabled", chkOsdSound.Checked.ToString().ToLower());
            };
            btnTestOsd = new McduKeyButton
            {
                Text        = _("TEST") + " ▾",
                Font        = new Font("Consolas", 9, FontStyle.Bold),
                LegendColor = McduLegend.Info,
                Size        = new Size(72, 24),
                Margin      = new Padding(0, 4, 0, 0)
            };
            btnTestOsd.Click += BtnTestOsd_Click;
            chimesPanel.Controls.Add(chkOsdSound);
            chimesPanel.Controls.Add(btnTestOsd);
            right.Controls.Add(chimesPanel, 1, 6);

            // row 7 — Restricted-zone alerts on the OSD
            right.Controls.Add(CreateLabel("Airspace zones"), 0, 7);
            chkOsdAirspace = new CheckBox
            {
                Dock      = DockStyle.Fill,
                Text      = _("Stg_AirspaceOsdAlerts"),
                ForeColor = Color.White,
                Font      = new Font("Consolas", 10)
            };
            chkOsdAirspace.CheckedChanged += (s, ev) =>
            {
                AppConfig.OsdAirspaceAlerts = chkOsdAirspace.Checked;
                SaveConfigKey("osd_airspace_alerts", chkOsdAirspace.Checked.ToString().ToLower());
            };
            right.Controls.Add(chkOsdAirspace, 1, 7);

            // row 8 — Cabin Announcements separator
            var sepCabin = CreateSeparator("── Cabin Announcements ──");
            right.SetColumnSpan(sepCabin, 2);
            right.Controls.Add(sepCabin, 0, 8);

            // row 9 — Cabin toggle + TEST cabin button
            right.Controls.Add(CreateLabel("Cabin Ann."), 0, 9);
            var cabinPanel = new FlowLayoutPanel
            {
                Dock         = DockStyle.Fill,
                BackColor    = Color.Transparent,
                WrapContents = false,
                Padding      = new Padding(0)
            };
            chkCabinAnnouncements = new CheckBox
            {
                Text      = _("Enabled"),
                ForeColor = Color.White,
                Font      = new Font("Consolas", 10),
                AutoSize  = true,
                Margin    = new Padding(0, 6, 8, 0)
            };
            chkCabinAnnouncements.CheckedChanged += (s, ev) =>
            {
                AppConfig.CabinAnnouncementsEnabled = chkCabinAnnouncements.Checked;
                SaveConfigKey("cabin_announcements_enabled",
                    chkCabinAnnouncements.Checked.ToString().ToLower());
            };
            btnTestCabin = new McduKeyButton
            {
                Text        = _("TEST") + " ▾",
                Font        = new Font("Consolas", 9, FontStyle.Bold),
                LegendColor = McduLegend.Info,
                Size        = new Size(72, 24),
                Margin      = new Padding(0, 4, 0, 0)
            };
            btnTestCabin.Click += BtnTestCabin_Click;
            cabinPanel.Controls.Add(chkCabinAnnouncements);
            cabinPanel.Controls.Add(btnTestCabin);
            right.Controls.Add(cabinPanel, 1, 9);

            // row 10 — volume slider
            right.Controls.Add(CreateLabel("Volume"), 0, 10);
            var volPanel = new FlowLayoutPanel
            {
                Dock         = DockStyle.Fill,
                BackColor    = Color.Transparent,
                WrapContents = false,
                Padding      = new Padding(0)
            };
            trkCabinVolume = new TrackBar
            {
                Minimum       = 0,
                Maximum       = 200,
                TickFrequency = 10,
                SmallChange   = 5,
                LargeChange   = 10,
                Width         = 130,
                Height        = 28,
                BackColor     = Color.FromArgb(28, 36, 48)
            };
            lblCabinVolVal = new Label
            {
                Text      = "80%",
                ForeColor = Color.White,
                Font      = new Font("Consolas", 9),
                AutoSize  = true,
                Margin    = new Padding(4, 8, 0, 0)
            };
            trkCabinVolume.ValueChanged += (s, ev) =>
            {
                lblCabinVolVal.Text = trkCabinVolume.Value + "%";
                CabinVolumeChangedCallback?.Invoke(trkCabinVolume.Value);
                SaveConfigKey("cabin_announcements_volume", trkCabinVolume.Value.ToString());
            };
            volPanel.Controls.Add(trkCabinVolume);
            volPanel.Controls.Add(lblCabinVolVal);
            right.Controls.Add(volPanel, 1, 10);

            // row 11 — Taxi guidance separator
            // La sección va aquí, antes del resultado del test de cabina, para que ese rótulo de
            // estado siga siendo la última fila (es el único control de la columna que ocupa las
            // dos celdas). Ojo con la rejilla: `TableLayoutPanel` no avisa de dos controles en la
            // MISMA celda — el último se pinta encima y el síntoma es un rótulo tapado.
            var sepTaxi = CreateSeparator("── Taxi Guidance ──");
            right.SetColumnSpan(sepTaxi, 2);
            right.Controls.Add(sepTaxi, 0, 11);

            // row 12 — Taxi guidance on/off + líneas de depuración
            // Auto-guardado en caliente, como el OSD y los anuncios de cabina: no entra en
            // `HasChanges()` ni obliga a reiniciar. Apaga los avisos del RAAS, la voz, la
            // evaluación de la ruta, el popup de confirmación y la traza densa de 5 s (que vuelve a
            // los 30 s de `update_interval_taxi`); ver Helpers/UpdateIntervalPolicy.cs.
            //
            // Las dos casillas comparten celda a propósito: una fila nueva cuesta 35 px y la rejilla
            // ya está justa (12 filas = 420 px; la ventana sigue en 920×590 y su `MinimumSize` no
            // se toca). El reparto se comprueba en `SettingsFormLayoutTests`: que las dos quepan de
            // verdad en el ancho del panel, no solo que compilen.
            right.Controls.Add(CreateLabel("Taxi guidance"), 0, 12);
            var taxiSettingsPanel = new FlowLayoutPanel
            {
                Dock          = DockStyle.Fill,
                BackColor     = Color.Transparent,
                WrapContents  = false,
                Padding       = new Padding(0),
                Margin        = new Padding(0)
            };
            chkTaxiGuidance = new CheckBox
            {
                Name      = "chkTaxiGuidance",
                Text      = _("Enabled"),
                ForeColor = Color.White,
                Font      = new Font("Consolas", 10),
                AutoSize  = true,
                Margin    = new Padding(0, 6, 8, 0)
            };
            chkTaxiGuidance.CheckedChanged += (s, ev) =>
            {
                AppConfig.TaxiGuidanceEnabled = chkTaxiGuidance.Checked;
                SaveConfigKey("taxi_guidance_enabled", chkTaxiGuidance.Checked.ToString().ToLower());
                TaxiGuidanceChangedCallback?.Invoke(chkTaxiGuidance.Checked);
            };
            chkDebugLog = new CheckBox
            {
                Name      = "chkDebugLog",
                Text      = _("Show debug lines"),
                ForeColor = Color.White,
                Font      = new Font("Consolas", 10),
                AutoSize  = true,
                Margin    = new Padding(0, 6, 0, 0)
            };
            // Ausente = apagado (lo lee `AppConfig`): la casilla arranca sin marcar en el `.config`
            // de todo piloto ya instalado. Aplica en el acto porque el setter es el que consulta
            // `UIService.AddLog` en cada línea; no hace falta reiniciar ni guardar el diálogo.
            chkDebugLog.CheckedChanged += (s, ev) =>
            {
                AppConfig.DebugLogEnabled = chkDebugLog.Checked;
                SaveConfigKey("debug_log", chkDebugLog.Checked.ToString().ToLower());
            };
            taxiSettingsPanel.Controls.Add(chkTaxiGuidance);
            taxiSettingsPanel.Controls.Add(chkDebugLog);
            right.Controls.Add(taxiSettingsPanel, 1, 12);

            // row 13 — cabin test status (spans both columns)
            lblCabinStatus = new Label
            {
                Dock      = DockStyle.Fill,
                Text      = "",
                ForeColor = Color.FromArgb(140, 200, 140),
                Font      = new Font("Consolas", 8),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding   = new Padding(4, 0, 0, 0)
            };
            right.SetColumnSpan(lblCabinStatus, 2);
            right.Controls.Add(lblCabinStatus, 0, 13);

            // ── Assemble ──────────────────────────────────────────────────────
            outer.Controls.Add(left,    0, 0);
            outer.Controls.Add(divider, 1, 0);
            outer.Controls.Add(right,   2, 0);

            contentPanel.Controls.Add(outer);

            // Add in docking priority order: Fill first, Bottom second, Top last
            this.Controls.Add(contentPanel);
            this.Controls.Add(pnlButtons);
            this.Controls.Add(pnlTitleBar);

            this.Resize += (s, e) =>
                btnClose.Location = new Point(this.ClientSize.Width - 35, 5);
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        private Label CreateLabel(string key)
        {
            return new Label
            {
                Text      = _(key),
                Dock      = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.LightGreen,
                Font      = new Font("Consolas", 10)
            };
        }

        private TextBox CreateTextBox()
        {
            return new TextBox
            {
                Dock        = DockStyle.Fill,
                BackColor   = Color.FromArgb(50, 50, 60),
                ForeColor   = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font        = new Font("Consolas", 10)
            };
        }

        private Label CreateSeparator(string text)
        {
            return new Label
            {
                Dock      = DockStyle.Fill,
                Text      = text,
                ForeColor = Color.FromArgb(80, 160, 220),
                Font      = new Font("Consolas", 8, FontStyle.Italic),
                TextAlign = ContentAlignment.MiddleCenter
            };
        }

        // ── Load / Save ───────────────────────────────────────────────────────

        private void LoadSettings()
        {
            _loadingSettings = true;
            txtApiUrl.Text       = AppConfig.VmsApiUrl;
            txtApiKey.Text       = AppConfig.VmsApiKey;
            txtSimbriefUser.Text = ConfigPlaceholders.OrEmpty(ConfigurationManager.AppSettings["simbrief_user"]);
            txtAirline.Text      = ConfigurationManager.AppSettings["airline"]       ?? "";

            string units = ConfigurationManager.AppSettings["simbrief_units"] ?? "lbs";
            cmbSimbriefUnits.SelectedItem =
                cmbSimbriefUnits.Items.Contains(units) ? (object)units : "lbs";

            txtSimbriefCi.Text       = ConfigurationManager.AppSettings["simbrief_civalue"]  ?? "30";
            txtSimbriefExtraRmk.Text = ConfigurationManager.AppSettings["simbrief_extrarmk"] ?? "";
            // La URL de NavData ya no tiene campo: se enseña aquí, en la fila del test, porque el
            // único sitio donde vive es el `.config` (respaldo de la `url` del sobre de phpVMS).
            lblNavDataStatus.Text    = AppConfig.NavDataApiUrl;
            txtLandingLogPath.Text   = ConfigurationManager.AppSettings["landing_log_path"]   ?? "";

            bool osdEnabled = true;
            if (bool.TryParse(ConfigurationManager.AppSettings["osd_enabled"], out bool osdParsed))
                osdEnabled = osdParsed;
            chkOsdEnabled.Checked = osdEnabled;

            bool osdSound = true;
            if (bool.TryParse(ConfigurationManager.AppSettings["osd_sound_enabled"], out bool osdSoundParsed))
                osdSound = osdSoundParsed;
            chkOsdSound.Checked = osdSound;

            bool osdAirspace = true;
            if (bool.TryParse(ConfigurationManager.AppSettings["osd_airspace_alerts"], out bool osdAirspaceParsed))
                osdAirspace = osdAirspaceParsed;
            chkOsdAirspace.Checked = osdAirspace;

            int osdDuration = 4;
            if (int.TryParse(ConfigurationManager.AppSettings["osd_duration_seconds"], out int durParsed))
                osdDuration = durParsed;
            nudOsdDuration.Value = Math.Max(nudOsdDuration.Minimum,
                                   Math.Min(nudOsdDuration.Maximum, osdDuration));

            int osdOpacity = 90;
            if (int.TryParse(ConfigurationManager.AppSettings["osd_opacity"], out int opacityParsed))
                osdOpacity = opacityParsed;
            nudOsdOpacity.Value = Math.Max(nudOsdOpacity.Minimum,
                                  Math.Min(nudOsdOpacity.Maximum, osdOpacity));

            bool cabinAnn = true;
            if (bool.TryParse(ConfigurationManager.AppSettings["cabin_announcements_enabled"], out bool cabinParsed))
                cabinAnn = cabinParsed;
            chkCabinAnnouncements.Checked = cabinAnn;

            int cabinVol = 80;
            if (int.TryParse(ConfigurationManager.AppSettings["cabin_announcements_volume"], out int cabinVolParsed))
                cabinVol = Math.Max(0, Math.Min(200, cabinVolParsed));
            trkCabinVolume.Value  = cabinVol;
            lblCabinVolVal.Text   = cabinVol + "%";

            // Guía de rodaje: por defecto ACTIVADA. Una clave ausente —el `.config` de todo piloto
            // ya instalado— no puede dejar la guía apagada sin que nadie lo haya pedido.
            bool taxiGuidance = true;
            if (bool.TryParse(ConfigurationManager.AppSettings["taxi_guidance_enabled"],
                              out bool taxiGuidanceParsed))
                taxiGuidance = taxiGuidanceParsed;
            chkTaxiGuidance.Checked = taxiGuidance;

            // Líneas de depuración: **ausente = apagado**. No se usa `chkDebugLog.Checked = ...`
            // como valor por defecto `true` por el mismo motivo que la guía: el `.config` de un
            // piloto ya instalado no trae la clave y el log tiene que nacer limpio.
            bool debugLog = false;
            if (bool.TryParse(ConfigurationManager.AppSettings["debug_log"], out bool debugParsed))
                debugLog = debugParsed;
            chkDebugLog.Checked = debugLog;

            // Proxy móvil: ausente = apagado. Se enciende a mano y el arranque del servicio lo
            // hace el callback, no esta carga (si ya estaba encendido, lo arrancó el ACARS).
            chkMobileProxy.Checked = AppConfig.MobileProxyEnabled;
            _loadingSettings = false;
        }

        private void LoadLanguages()
        {
            string langPath = Path.Combine(Application.StartupPath, "Languages");
            if (Directory.Exists(langPath))
            {
                var files = Directory.GetFiles(langPath, "*.json")
                                     .Select(Path.GetFileNameWithoutExtension)
                                     .ToArray();
                cmbLanguage.Items.AddRange(files);
                string currentLang = ConfigurationManager.AppSettings["language"] ?? "es";
                if (cmbLanguage.Items.Contains(currentLang))
                    cmbLanguage.SelectedItem = currentLang;
            }
        }

        private bool HasChanges()
        {
            string Cfg(string key, string def = "") =>
                ConfigurationManager.AppSettings[key] ?? def;

            return
                txtApiUrl.Text.Trim()                              != Cfg("vms_api_url")                     ||
                txtApiKey.Text.Trim()                              != Cfg("vms_api_key")                     ||
                txtSimbriefUser.Text.Trim()                        != Cfg("simbrief_user")                   ||
                txtAirline.Text.Trim()                             != Cfg("airline")                         ||
                (cmbLanguage.SelectedItem?.ToString()      ?? "")  != Cfg("language", "es")                  ||
                (cmbSimbriefUnits.SelectedItem?.ToString() ?? "")  != Cfg("simbrief_units", "lbs")           ||
                txtSimbriefCi.Text.Trim()                          != Cfg("simbrief_civalue", "30")          ||
                txtSimbriefExtraRmk.Text.Trim()                    != Cfg("simbrief_extrarmk")               ||
                txtLandingLogPath.Text.Trim()                      != Cfg("landing_log_path");
                // `navdata_api_url` ya no entra: no hay campo que lo edite, así que la única forma de
                // cambiarlo vuelve a ser el `.exe.config` a mano (como antes de v0.9.11).
                // osd_* and cabin_announcements_* are auto-saved on change — excluded from HasChanges
        }

        // ── Test handlers ─────────────────────────────────────────────────────

        private void BtnTestOsd_Click(object sender, EventArgs e)
        {
            var menu = new ContextMenuStrip
            {
                BackColor = Color.FromArgb(20, 30, 40),
                ForeColor = Color.White,
                Font      = new Font("Consolas", 10)
            };
            foreach (OsdSeverity sev in Enum.GetValues(typeof(OsdSeverity)))
            {
                var s     = sev;
                string label = "TEST  —  " + s.ToString().ToUpper();
                var item  = new ToolStripMenuItem(s.ToString())
                {
                    BackColor = Color.FromArgb(20, 30, 40),
                    ForeColor = Color.White
                };
                item.Click += (o, a) =>
                {
                    OsdAudio.Play(s, forcePlay: chkOsdSound.Checked);
                    TestOsdCallback?.Invoke(label, s);
                };
                menu.Items.Add(item);
            }
            menu.Show(btnTestOsd, new Point(0, btnTestOsd.Height));
        }

        private void BtnTestCabin_Click(object sender, EventArgs e)
        {
            var menu = new ContextMenuStrip
            {
                BackColor = Color.FromArgb(20, 30, 40),
                ForeColor = Color.White,
                Font      = new Font("Consolas", 10)
            };
            // Las diez fases con texto: siete tienen grabación en NavData y tres se locutan con
            // SAPI. La lista sale del catálogo del script para que no se puedan desincronizar.
            foreach (string phase in CabinAnnouncementScript.Phases)
            {
                string p    = phase;
                var item = new ToolStripMenuItem(p)
                {
                    BackColor = Color.FromArgb(20, 30, 40),
                    ForeColor = Color.White
                };
                item.Click += async (o, a) =>
                {
                    if (TestCabinAnnouncementCallback == null)
                    {
                        lblCabinStatus.ForeColor = Color.FromArgb(200, 140, 40);
                        lblCabinStatus.Text = "No active session";
                        return;
                    }
                    btnTestCabin.Enabled  = false;
                    lblCabinStatus.ForeColor = Color.FromArgb(200, 200, 100);
                    lblCabinStatus.Text   = "Fetching...";
                    string result = await TestCabinAnnouncementCallback(p).ConfigureAwait(true);
                    lblCabinStatus.Text      = result;
                    lblCabinStatus.ForeColor = result.StartsWith("OK")
                        ? Color.FromArgb(100, 220, 100)
                        : Color.FromArgb(220, 100, 100);
                    if (result.StartsWith("OK"))
                        TestOsdCallback?.Invoke("CABIN TEST  —  " + p.Replace('_', ' ').ToUpper(), OsdSeverity.Info);
                    btnTestCabin.Enabled = true;
                };
                menu.Items.Add(item);
            }
            menu.Show(btnTestCabin, new Point(0, btnTestCabin.Height));
        }

        // ── Save ──────────────────────────────────────────────────────────────

        private void BtnSave_Click(object sender, EventArgs e)
        {
            bool changed = HasChanges();

            try
            {
                var valores = new Dictionary<string, string>
                {
                    ["vms_api_url"]       = txtApiUrl.Text.Trim(),
                    ["vms_api_key"]       = txtApiKey.Text.Trim(),
                    ["simbrief_user"]     = txtSimbriefUser.Text.Trim(),
                    ["airline"]           = txtAirline.Text.Trim(),
                    ["simbrief_civalue"]  = txtSimbriefCi.Text.Trim(),
                    ["simbrief_extrarmk"] = txtSimbriefExtraRmk.Text.Trim(),
                    ["landing_log_path"]  = txtLandingLogPath.Text.Trim()
                };
                if (cmbLanguage.SelectedItem != null) valores["language"] = cmbLanguage.SelectedItem.ToString();
                if (cmbSimbriefUnits.SelectedItem != null) valores["simbrief_units"] = cmbSimbriefUnits.SelectedItem.ToString();

                // Se escribe **solo esto** sobre el XML del `.config` (1.0.1): `ConfigurationManager.Save`
                // fallaba en la app en marcha con «Colección modificada; puede que no se ejecute la
                // operación de enumeración» —lo que el piloto veía como «Error:» al guardar— y además
                // reescribía el fichero entero comiéndose los comentarios de la plantilla.
                string errorConfig;
                if (!ConfigFileWriter.SetKeys(AppDomain.CurrentDomain.SetupInformation.ConfigurationFile, valores, out errorConfig))
                    throw new InvalidOperationException(errorConfig);

                ConfigurationManager.RefreshSection("appSettings");

                if (!changed)
                {
                    DialogResult = DialogResult.OK;
                    return;
                }

                using (var dlg = new EcamDialog(
                    "Configuración guardada.\nLa aplicación se reiniciará para aplicar los cambios.",
                    "REINICIANDO", EcamDialogButtons.OK))
                {
                    dlg.ShowDialog(this);
                }
// `Application.Restart()` lanza «Colección modificada» (1.0.2): enumera
                    // `Application.OpenForms` mientras `OnFormClosing` cierra el OSD y desecha el
                    // icono de la bandeja, así que la colección cambia a mitad del recorrido. Se
                    // arranca la instancia nueva y se sale sin pasar por esa enumeración.
                    try
                    {
                        // `--restart` (1.0.8): el proceso nuevo nace antes de este `Environment.Exit(0)`
                        // y el mutex de instancia única todavía es del viejo. Con el argumento espera
                        // hasta 15 s en vez de rendirse y cerrar sin haber guardado.
                        System.Diagnostics.Process.Start(Application.ExecutablePath, "--restart");
                    }
                    catch (Exception ex)
                    {
                        using (var dlg = new EcamDialog($"Error: {ex.Message}", "ERROR"))
                            dlg.ShowDialog(this);
                        return;
                    }
                    Environment.Exit(0);
            }
            catch (Exception ex)
            {
                using (var dlg = new EcamDialog($"Error: {ex.Message}", "ERROR"))
                    dlg.ShowDialog(this);
            }
        }

        private void SaveConfigKey(string key, string value)
        {
            try
            {
                string error;
                var uno = new Dictionary<string, string> { [key] = value };
                ConfigFileWriter.SetKeys(AppDomain.CurrentDomain.SetupInformation.ConfigurationFile, uno, out error);
                ConfigurationManager.RefreshSection("appSettings");
            }
            catch { }
        }
    }
}
