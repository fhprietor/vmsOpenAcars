using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Services;

namespace vmsOpenAcars.UI.Forms
{
    /// <summary>
    /// **Reportar un defecto** desde el cliente (`POST /api/techlog/aircraft/{id}/report`, §4 de VHOLAR).
    ///
    /// Tres decisiones que no son obvias:
    ///
    /// - **La casilla NO-GO pide confirmación aparte.** Marcarla abre una entrada **inmediata**, bloquea
    ///   el despacho del avión y avisa al staff por Discord: es la única acción del cliente que deja el
    ///   avión en tierra, así que no puede ser un clic distraído.
    /// - **Se valida antes de salir a la red** con `TechLogReportContract.Validate`, que usa los mismos
    ///   límites que el servidor (2–8 del ATA, 10–1.000 de la descripción). El 400 real del 04/12/2026
    ///   fue exactamente por una descripción de 5 caracteres; no tiene sentido gastar una petición en
    ///   algo que el servidor va a rechazar.
    /// - **No se reenvía a ciegas** (§5): si el envío falla por red, el formulario se queda abierto con
    ///   el texto intacto y el mensaje dice que **compruebe antes** con el estado del avión, porque el
    ///   reporte pudo crearse igualmente.
    /// </summary>
    internal sealed class TechLogReportForm : Form
    {
        private readonly int _aircraftId;
        private readonly string _registration;
        private readonly string _baseUrl;
        private readonly string _apiKey;

        private readonly TextBox _system = new TextBox();
        private readonly TextBox _description = new TextBox();
        private readonly CheckBox _noGo = new CheckBox();
        private readonly Label _counter = new Label();
        private readonly Label _status = new Label();
        private readonly Button _send = new Button();
        private readonly Button _cancel = new Button();

        /// <summary>`true` si el reporte se creó; el llamador refresca el badge con esto.</summary>
        internal bool Sent { get; private set; }

        /// <summary>`true` si el piloto pidió NO-GO: el avión queda bloqueado de inmediato.</summary>
        internal bool WasNoGo { get; private set; }

        internal TechLogReportForm(string baseUrl, string apiKey, int aircraftId, string registration)
        {
            _baseUrl = baseUrl;
            _apiKey = apiKey;
            _aircraftId = aircraftId;
            _registration = registration;

            Text = "Reportar defecto · " + (string.IsNullOrEmpty(registration) ? "aeronave " + aircraftId : registration);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(520, 330);
            BackColor = Color.FromArgb(18, 18, 18);
            ForeColor = Color.FromArgb(220, 220, 220);
            Font = new Font("Segoe UI", 9F);

            // Sistema ATA
            AddLabel("Sistema (ATA)", 12, 12);
            _system.Location = new Point(12, 32);
            _system.Size = new Size(120, 24);
            _system.BackColor = Color.FromArgb(30, 30, 30);
            _system.ForeColor = ForeColor;
            _system.BorderStyle = BorderStyle.FixedSingle;
            _system.MaxLength = 8;
            Controls.Add(_system);
            AddLabel("vacío = 00", 140, 34, Color.FromArgb(150, 150, 150));

            // Descripción
            AddLabel("Descripción del defecto", 12, 64);
            _description.Location = new Point(12, 84);
            _description.Size = new Size(496, 150);
            _description.Multiline = true;
            _description.ScrollBars = ScrollBars.Vertical;
            _description.AcceptsReturn = true;
            _description.BackColor = Color.FromArgb(30, 30, 30);
            _description.ForeColor = ForeColor;
            _description.BorderStyle = BorderStyle.FixedSingle;
            _description.MaxLength = TechLogReportContract.DescriptionMax;
            Controls.Add(_description);

            _counter.Location = new Point(12, 238);
            _counter.AutoSize = true;
            _counter.ForeColor = Color.FromArgb(150, 150, 150);
            Controls.Add(_counter);

            // NO-GO
            _noGo.Location = new Point(12, 262);
            _noGo.AutoSize = true;
            _noGo.Text = "NO-GO: el avión no debe volar";
            _noGo.ForeColor = Color.FromArgb(230, 120, 120);
            Controls.Add(_noGo);

            // Estado
            _status.Location = new Point(12, 286);
            _status.Size = new Size(360, 36);
            _status.ForeColor = Color.FromArgb(230, 180, 90);
            Controls.Add(_status);

            // Botones
            _send.Text = L._("BtnOk");
            _send.Location = new Point(288, 290);
            _send.Size = new Size(110, 28);
            _send.Click += async (s, e) => await SendAsync();
            Controls.Add(_send);

            _cancel.Text = L._("BtnCancel");
            _cancel.Location = new Point(404, 290);
            _cancel.Size = new Size(104, 28);
            _cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(_cancel);

            AcceptButton = null;          // Enter no envía: la descripción es multilínea.
            CancelButton = _cancel;
            _description.TextChanged += (s, e) => UpdateCounter();
            UpdateCounter();
        }

        private void AddLabel(string text, int x, int y, Color? color = null)
        {
            var label = new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                ForeColor = color ?? Color.FromArgb(190, 190, 190),
            };
            Controls.Add(label);
        }

        private void UpdateCounter()
        {
            int length = (_description.Text ?? string.Empty).Trim().Length;
            _counter.Text = length + " / " + TechLogReportContract.DescriptionMax + " caracteres"
                          + (length < TechLogReportContract.DescriptionMin
                                ? "  (mínimo " + TechLogReportContract.DescriptionMin + ")" : string.Empty);
            _counter.ForeColor = length < TechLogReportContract.DescriptionMin
                ? Color.FromArgb(200, 120, 120)
                : Color.FromArgb(150, 150, 150);
        }

        private async Task SendAsync()
        {
            string invalid = TechLogReportContract.Validate(_system.Text, _description.Text);
            if (invalid != null) { _status.Text = invalid; return; }

            bool noGo = _noGo.Checked;
            if (noGo)
            {
                DialogResult confirm = MessageBox.Show(this,
                    "Vas a marcar el defecto como NO-GO." + Environment.NewLine + Environment.NewLine +
                    "Eso abre una entrada inmediata, BLOQUEA el despacho de " + _registration + " y avisa al " +
                    "staff. El reporte queda pendiente de revisión." + Environment.NewLine + Environment.NewLine +
                    "¿Seguro que el avión no debe volar?",
                    "Confirmar NO-GO", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (confirm != DialogResult.Yes) return;
            }

            _send.Enabled = false;
            _cancel.Enabled = false;
            _status.Text = "Enviando…";

            try
            {
                TechLogReportResult result = await TechLogService.ReportAsync(
                    _baseUrl, _apiKey, _aircraftId, _system.Text, _description.Text, noGo).ConfigureAwait(true);

                if (result.Ok)
                {
                    Sent = true;
                    WasNoGo = noGo && result.EntryId.HasValue;
                    _status.Text = result.EntryId.HasValue
                        ? "NO-GO registrado (entrada " + result.EntryId.Value + "). El avión queda bloqueado."
                        : "Reporte enviado (nº " + result.ReportId + "). Queda pendiente de mantenimiento.";
                    DialogResult = DialogResult.OK;
                    Close();
                    return;
                }

                // Sin reintento a ciegas (§5): el reporte pudo crearse y perderse la respuesta.
                _status.Text = result.Error + Environment.NewLine +
                    "Comprueba el estado del avión antes de reenviar: puede que el reporte ya esté creado.";
            }
            finally
            {
                _send.Enabled = true;
                _cancel.Enabled = true;
            }
        }
    }
}
