using System;
using System.Collections.Generic;
using System.Configuration;
using System.Drawing;
using System.Globalization;
using System.Net;
using System.Windows.Forms;
using vmsOpenAcars.Controls;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models.Mobile;
using vmsOpenAcars.Services.MobileProxy;
using vmsOpenAcars.UI;
using static vmsOpenAcars.Helpers.L;

namespace vmsOpenAcars.UI.Forms
{
    /// <summary>
    /// La ventana del emparejamiento: QR con URL/puerto/token/huella, y la lista de dispositivos
    /// emparejados con su botón de revocar. Se abre al encender el proxy (y desde Ajustes). El QR
    /// es de un solo uso y caduca a los 5 minutos; «New QR» genera otro.
    /// </summary>
    internal sealed class MobileProxyForm : Form
    {
        private readonly MobileProxyService _service;
        private readonly PictureBox _picQr = new PictureBox();
        private readonly Label _lblUrl = new Label();
        private readonly Label _lblFingerprint = new Label();
        private readonly Label _lblExpiry = new Label();
        private readonly Label _lblDevices = new Label();
        private readonly ListBox _lstDevices = new ListBox();
        private readonly NumericUpDown _nudPort = new NumericUpDown();
        private readonly ComboBox _cmbBind = new ComboBox();
        private readonly Timer _timer = new Timer();

        private MobilePairingOffer _offer;
        private readonly List<string> _deviceIds = new List<string>();
        private string _devicesSignature = "";

        internal MobileProxyForm(MobileProxyService service)
        {
            _service = service;
            InitializeForm();
            RefreshOffer();
            RefreshDevices();
            _timer.Interval = 1000;
            _timer.Tick += (s, e) => { UpdateExpiry(); RefreshDevices(); };
            _timer.Start();
        }

        private void InitializeForm()
        {
            Text = _("Mobile proxy");
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(620, 640);
            BackColor = Color.FromArgb(20, 30, 40);
            ForeColor = Color.White;
            Font = new Font("Consolas", 9);

            var lblTitle = new Label
            {
                Text = _("Mobile proxy QR"),
                Font = new Font("Consolas", 12, FontStyle.Bold),
                ForeColor = Color.Cyan,
                AutoSize = true,
                Location = new Point(16, 12)
            };
            Controls.Add(lblTitle);

            _picQr.Location = new Point(180, 44);
            _picQr.Size = new Size(260, 260);
            _picQr.SizeMode = PictureBoxSizeMode.Zoom;
            _picQr.BackColor = Color.White;
            Controls.Add(_picQr);

            _lblUrl.Location = new Point(16, 314);
            _lblUrl.Size = new Size(588, 32);
            _lblUrl.ForeColor = Color.FromArgb(180, 220, 255);
            Controls.Add(_lblUrl);

            _lblFingerprint.Location = new Point(16, 346);
            _lblFingerprint.Size = new Size(588, 32);
            _lblFingerprint.ForeColor = Color.FromArgb(180, 220, 180);
            Controls.Add(_lblFingerprint);

            _lblExpiry.Location = new Point(16, 378);
            _lblExpiry.Size = new Size(588, 22);
            _lblExpiry.ForeColor = Color.FromArgb(220, 200, 120);
            Controls.Add(_lblExpiry);

            _lblDevices.Location = new Point(16, 404);
            _lblDevices.Size = new Size(588, 18);
            _lblDevices.ForeColor = Color.LightGreen;
            _lblDevices.Text = _("Paired devices");
            Controls.Add(_lblDevices);

            _lstDevices.Location = new Point(16, 424);
            _lstDevices.Size = new Size(588, 44);
            _lstDevices.BackColor = Color.FromArgb(35, 45, 58);
            _lstDevices.ForeColor = Color.White;
            _lstDevices.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_lstDevices);

            // Configuración de la interfaz y el puerto. Se aplica al momento: guarda las dos
            // claves, reinicia el socket en el mismo servicio (mismo certificado y dispositivos)
            // y regenera el QR con la URL nueva.
            var lblPort = new Label
            {
                Text = _("Port"),
                ForeColor = Color.LightGreen,
                AutoSize = true,
                Location = new Point(16, 486)
            };
            Controls.Add(lblPort);
            _nudPort.Minimum = 1024;
            _nudPort.Maximum = 65535;
            _nudPort.Value = AppConfig.MobileProxyPort;
            _nudPort.Location = new Point(62, 482);
            _nudPort.Size = new Size(80, 24);
            _nudPort.BackColor = Color.FromArgb(50, 50, 60);
            _nudPort.ForeColor = Color.White;
            Controls.Add(_nudPort);

            var lblBind = new Label
            {
                Text = _("Bind address"),
                ForeColor = Color.LightGreen,
                AutoSize = true,
                Location = new Point(154, 486)
            };
            Controls.Add(lblBind);
            _cmbBind.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbBind.Location = new Point(256, 482);
            _cmbBind.Size = new Size(218, 24);
            _cmbBind.BackColor = Color.FromArgb(50, 50, 60);
            _cmbBind.ForeColor = Color.White;
            _cmbBind.Items.Add(_("Automatic"));
            string configured = AppConfig.MobileProxyBindAddress;
            foreach (IPAddress address in MobileProxyNetwork.LocalIPv4Addresses())
                _cmbBind.Items.Add(address.ToString());
            if (!string.IsNullOrWhiteSpace(configured) && !_cmbBind.Items.Contains(configured.Trim()))
                _cmbBind.Items.Add(configured.Trim());
            _cmbBind.SelectedItem = string.IsNullOrWhiteSpace(configured)
                ? _("Automatic")
                : configured.Trim();
            if (_cmbBind.SelectedIndex < 0) _cmbBind.SelectedIndex = 0;
            Controls.Add(_cmbBind);

            var btnApply = NewButton(_("Apply"), 488, 478, 116, McduLegend.Confirm);
            btnApply.Click += (s, e) => ApplyNetworkSettings();
            Controls.Add(btnApply);

            var btnNew = NewButton(_("New QR"), 16, 560, 110, McduLegend.Confirm);
            btnNew.Click += (s, e) => RefreshOffer();
            Controls.Add(btnNew);

            var btnRevoke = NewButton(_("Revoke"), 132, 560, 110, McduLegend.Danger);
            btnRevoke.Click += (s, e) => RevokeSelected();
            Controls.Add(btnRevoke);

            var btnRefresh = NewButton(_("Refresh"), 248, 560, 110, McduLegend.Info);
            btnRefresh.Click += (s, e) => { RefreshOffer(); RefreshDevices(); };
            Controls.Add(btnRefresh);

            var btnCopy = NewButton(_("Copy JSON"), 364, 560, 120, McduLegend.Info);
            btnCopy.Click += (s, e) =>
            {
                if (_offer == null) return;
                try
                {
                    Clipboard.SetText(MobileProxyQr.Serialize(_offer));
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, _("Mobile proxy"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            Controls.Add(btnCopy);

            var btnClose = NewButton(_("Close"), 494, 560, 110, McduLegend.Neutral);
            btnClose.Click += (s, e) => Close();
            Controls.Add(btnClose);

            FormClosed += (s, e) =>
            {
                _timer.Stop();
                _timer.Dispose();
                if (_picQr.Image != null)
                {
                    Image old = _picQr.Image;
                    _picQr.Image = null;
                    old.Dispose();
                }
            };
        }

        private void ApplyNetworkSettings()
        {
            try
            {
                string bind = _cmbBind.SelectedIndex <= 0
                    ? ""
                    : Convert.ToString(_cmbBind.SelectedItem);
                var values = new Dictionary<string, string>
                {
                    ["mobile_proxy_port"] = ((int)_nudPort.Value).ToString(),
                    ["mobile_proxy_bind_address"] = bind
                };
                string error;
                if (!ConfigFileWriter.SetKeys(
                        AppDomain.CurrentDomain.SetupInformation.ConfigurationFile, values, out error))
                    throw new InvalidOperationException(error);

                ConfigurationManager.RefreshSection("appSettings");
                if (_service != null && _service.IsRunning)
                    _service.RestartWithCurrentConfig();
                RefreshOffer();
                RefreshDevices();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _("Mobile proxy"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static McduKeyButton NewButton(string text, int x, int y, int width, Color legend)
        {
            return new McduKeyButton
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, 30),
                LegendColor = legend,
                Font = new Font("Consolas", 9, FontStyle.Bold)
            };
        }

        private void RefreshOffer()
        {
            if (_service == null || !_service.IsRunning)
            {
                if (_picQr.Image != null)
                {
                    Image old = _picQr.Image;
                    _picQr.Image = null;
                    old.Dispose();
                }
                _lblUrl.Text = _("Mobile proxy is off");
                _lblFingerprint.Text = "";
                _lblExpiry.Text = "";
                return;
            }

            _offer = _service.CreatePairingOffer();
            if (_offer == null)
            {
                _lblUrl.Text = _("Mobile proxy is off");
                return;
            }

            Bitmap bitmap = MobileProxyQr.Render(_offer);
            Image oldImage = _picQr.Image;
            _picQr.Image = bitmap;
            if (oldImage != null) oldImage.Dispose();

            _lblUrl.Text = _("Mobile proxy URL") + ": " + _offer.Url;
            _lblFingerprint.Text = _("Fingerprint SHA-256") + ": " + _offer.FingerprintSha256;
            UpdateExpiry();
        }

        private void UpdateExpiry()
        {
            if (_offer == null) return;
            DateTime expires;
            if (!DateTime.TryParse(_offer.ExpiresUtc, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out expires))
            {
                _lblExpiry.Text = "";
                return;
            }

            TimeSpan remaining = expires - DateTime.UtcNow;
            _lblExpiry.Text = remaining <= TimeSpan.Zero
                ? _("Expired")
                : _("Pairing expires") + ": " + ((int)remaining.TotalMinutes).ToString("00") + ":" +
                  remaining.Seconds.ToString("00");
        }

        private void RefreshDevices()
        {
            if (_service == null) return;

            IList<MobilePairedDevice> devices = _service.Devices;
            var signature = new System.Text.StringBuilder();
            foreach (MobilePairedDevice d in devices)
                signature.Append(d.DeviceId).Append('|').Append(d.Name).Append(';');

            if (signature.ToString() == _devicesSignature) return;
            _devicesSignature = signature.ToString();

            int selected = _lstDevices.SelectedIndex;
            _lstDevices.BeginUpdate();
            _lstDevices.Items.Clear();
            _deviceIds.Clear();
            foreach (MobilePairedDevice d in devices)
            {
                _deviceIds.Add(d.DeviceId);
                _lstDevices.Items.Add(d.Name + "  (" + d.DeviceId + ")");
            }
            if (_lstDevices.Items.Count == 0)
                _lstDevices.Items.Add(_("No paired devices"));
            if (selected >= 0 && selected < _lstDevices.Items.Count)
                _lstDevices.SelectedIndex = selected;
            _lstDevices.EndUpdate();
        }

        private void RevokeSelected()
        {
            int index = _lstDevices.SelectedIndex;
            if (_service == null || index < 0 || index >= _deviceIds.Count) return;
            _service.RevokeDevice(_deviceIds[index]);
            _devicesSignature = "";
            RefreshDevices();
        }
    }
}
