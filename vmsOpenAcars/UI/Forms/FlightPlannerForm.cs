using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using static vmsOpenAcars.Helpers.L;
using vmsOpenAcars.Controls;
using vmsOpenAcars.Core.Flight;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models;
using vmsOpenAcars.Services;
using vmsOpenAcars.Services.Interfaces;
using vmsOpenAcars.UI;
using vmsOpenAcars.UI.Forms;

namespace vmsOpenAcars.UI
{
    internal class ListViewColumnSorter : IComparer
    {
        public int  SortColumn    { get; set; } = 0;
        public SortOrder Order    { get; set; } = SortOrder.Ascending;

        private static readonly string[] NumericSuffixes = { " NM", "h ", "m" };

        public int Compare(object x, object y)
        {
            var lx = (ListViewItem)x;
            var ly = (ListViewItem)y;

            string tx = lx.SubItems.Count > SortColumn ? lx.SubItems[SortColumn].Text : "";
            string ty = ly.SubItems.Count > SortColumn ? ly.SubItems[SortColumn].Text : "";

            // Try numeric comparison (strip units suffix)
            string nx = StripUnits(tx);
            string ny = StripUnits(ty);
            int cmp;
            if (double.TryParse(nx, out double dx) && double.TryParse(ny, out double dy))
                cmp = dx.CompareTo(dy);
            else
                cmp = string.Compare(tx, ty, StringComparison.OrdinalIgnoreCase);

            return Order == SortOrder.Descending ? -cmp : cmp;
        }

        private static string StripUnits(string s)
        {
            foreach (var suffix in NumericSuffixes)
                s = s.Replace(suffix, " ").Trim();
            return s;
        }
    }


    public class FlightPlannerForm : Form
    {
        // Controles
        private TabControl tabControl;
        private TabPage tabAvailable;
        private TabPage tabBids;
        private ListView lvBids;
        private ListView lvAvailableFlights;
        private Button btnDeleteBid;

        private readonly ListViewColumnSorter _availableSorter = new ListViewColumnSorter();

        private Label lblTitle;
        private ListBox lstAircraft;
        private Button btnPlanWithSimbrief;
        private Button btnFetchOFP;
        private RichTextBox txtOFPPreview;
        private Button btnClose;
        // Campo y no variable local: el botón se habilita al cargar el OFP y se busca por referencia,
        // nunca por su rótulo (que ahora se traduce).
        private McduKeyButton btnAccept;
        private ProgressBar progressBar;
        private Label lblStatus;

        // Servicios
        private readonly IApiService _apiService;
        private readonly PhpVmsFlightService _flightService;
        private readonly SimbriefEnhancedService _simbriefService;
        // Despacho de SimBrief servido por phpVMS. Se construye aquí a partir del cliente
        // autenticado ya inyectado: es una capa fina (GET + parseo) y así no hay que tocar el
        // cableado de MainViewModel/MainForm solo para pasarla.
        private readonly SimbriefDispatchService _dispatchService;
        private readonly FlightManager _flightManager;
        private readonly Pilot _currentPilot;
        private readonly string _currentAirport;
        // El log de ACARS, para que el rechazo del OFP deje rastro fuera de esta ventana. Llega
        // desde `MainForm` y hasta la 1.0.8 no se guardaba: el diagnóstico del mismatch se lo
        // quedaba el cuadro de previsualización, que el piloto no adjunta al reportar.
        private readonly UIService _uiService;

        // Datos seleccionados
        private Flight _selectedFlight;
        private Aircraft _selectedAircraft;

        /// <summary>
        /// Estado de aeronavegabilidad por aeronave (`id` → estado), de `GET /api/techlog/aircraft/{id}`.
        /// Se pinta **en la propia fila** de la lista con el evento `Format`, así que no hay control
        /// nuevo ni cambio de disposición. La consulta va al **seleccionar** un avión, que es cuando
        /// el piloto ya sabe cuál va a volar (§3 del contrato: «consultad al cargar el avión»).
        /// </summary>
        private readonly Dictionary<string, TechLogStatus> _techLog = new Dictionary<string, TechLogStatus>();
        private SimbriefPlan _loadedPlan;
        private List<Flight> _bids;

        public FlightPlannerForm(
            IApiService apiService,
            PhpVmsFlightService flightService,
            SimbriefEnhancedService simbriefService,
            FlightManager flightManager,
            Pilot currentPilot,
            string currentAirport,
            UIService uiService = null,
            List<Flight> bids = null)
        {
            _apiService = apiService;
            _flightService = flightService;
            _simbriefService = simbriefService;
            _dispatchService = new SimbriefDispatchService(apiService);
            _flightManager = flightManager;
            _currentPilot = currentPilot;
            _currentAirport = currentAirport;
            _uiService = uiService;
            _bids = bids;

            InitializeComponents();

            this.Load += async (s, e) => await LoadAllDataAsync();
        }

        private void InitializeComponents()
        {
            this.Text = "Flight Planner - vmsOpenAcars";
            this.Size = new Size(900, 700);
            this.BackColor = Theme.CockpitBackground;
            this.ForeColor = Theme.MainText;
            this.Font = Theme.MainFont;
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;

            // Título
            lblTitle = new Label
            {
                Text = $"✈️ FLIGHT PLANNER - Airport: {_currentAirport}",
                Location = new Point(20, 20),
                Size = new Size(600, 30),
                Font = Theme.LargeFont,
                ForeColor = Theme.MainText
            };

            // TabControl para separar vuelos disponibles y reservas
            tabControl = new TabControl
            {
                Location = new Point(20, 60),
                Size = new Size(840, 350),
                BackColor = Theme.PanelBackground
            };

            // Pestaña de vuelos disponibles
            tabAvailable = new TabPage("Available Flights");
            InitializeAvailableFlightsTab();

            // Pestaña de reservas (bids)
            tabBids = new TabPage("My Bids");
            InitializeBidsTab();

            tabControl.Controls.Add(tabBids);
            tabControl.Controls.Add(tabAvailable);

            tabControl.SelectedIndexChanged += async (s, e) =>
            {
                if (tabControl.SelectedTab == tabAvailable && lvAvailableFlights.Items.Count == 0)
                    await LoadAvailableFlightsAsync();
            };

            // Panel de selección de aeronave
            Label lblAircraftTitle = new Label
            {
                Text = "AVAILABLE AIRCRAFT:",
                Location = new Point(20, 420),
                Size = new Size(200, 20),
                ForeColor = Theme.SecondaryText
            };

            lstAircraft = new ListBox
            {
                Location = new Point(20, 445),
                Size = new Size(400, 100),
                BackColor = Theme.PanelBackground,
                ForeColor = Theme.MainText,
                Font = Theme.MainFont
            };
            // `FormattingEnabled` es `false` por defecto y con eso el evento `Format` NO se dispara:
            // el sufijo del estado no aparecia en la fila aunque la consulta llegara (HK6247, 04/12/2026).
            lstAircraft.FormattingEnabled = true;
            lstAircraft.SelectedIndexChanged += LstAircraft_SelectedIndexChanged;
            lstAircraft.Format += LstAircraft_Format;

            // Botón Planificar en SimBrief
            btnPlanWithSimbrief = new McduKeyButton
            {
                Text        = _("Fp_BtnPlanSimbrief"),
                Location    = new Point(20, 555),
                Size        = new Size(200, 40),
                LegendColor = McduLegend.Info,
                Enabled     = false
            };
            btnPlanWithSimbrief.Click += BtnPlanWithSimbrief_Click;

            // Botón Recuperar OFP
            btnFetchOFP = new McduKeyButton
            {
                Text        = _("Fp_BtnFetchOfp"),
                Location    = new Point(230, 555),
                Size        = new Size(140, 40),
                LegendColor = McduLegend.Confirm
            };
            btnFetchOFP.Click += BtnFetchOFP_Click;

            // Progress Bar
            progressBar = new ProgressBar
            {
                Location = new Point(20, 605),
                Size = new Size(400, 20),
                Style = ProgressBarStyle.Marquee,
                Visible = false
            };

            // Label estado
            lblStatus = new Label
            {
                Location = new Point(20, 630),
                Size = new Size(400, 44),
                ForeColor = Theme.Warning
            };

            // Preview OFP
            Label lblPreview = new Label
            {
                Text = "OFP PREVIEW:",
                Location = new Point(440, 420),
                Size = new Size(200, 20),
                ForeColor = Theme.SecondaryText
            };

            txtOFPPreview = new RichTextBox
            {
                Location = new Point(440, 445),
                Size = new Size(420, 180),
                BackColor = Color.Black,
                ForeColor = Theme.MainText,
                Font = new Font("Consolas", 10, FontStyle.Regular),
                WordWrap = false,
                ReadOnly = true,
                BorderStyle = BorderStyle.FixedSingle
            };

            // Botón Cerrar
            btnClose = new McduKeyButton
            {
                Text        = _("BtnClose"),
                //Location = new Point(750, 630),
                Location    = new Point(740, 630),
                Size        = new Size(100, 30),
                LegendColor = McduLegend.Neutral
            };
            btnClose.Click += (s, e) => this.Close();

            // Botón Aceptar (inicialmente deshabilitado)
            btnAccept = new McduKeyButton
            {
                Text        = _("Fp_BtnAccept"),
                Location    = new Point(630, 630), // Ajusta según tu layout
                Size        = new Size(100, 30),
                LegendColor = McduLegend.Confirm,
                Enabled     = false
            };
            btnAccept.Click += BtnAccept_Click;
            this.Controls.Add(btnAccept);

            // Agregar controles
            this.Controls.AddRange(new Control[] {
                lblTitle,
                tabControl,
                lblAircraftTitle,
                lstAircraft,
                btnPlanWithSimbrief,
                btnFetchOFP,
                progressBar,
                lblStatus,
                lblPreview,
                txtOFPPreview,
                btnClose
            });
        }

        private void InitializeAvailableFlightsTab()
        {
            lvAvailableFlights = new ListView
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.PanelBackground,
                ForeColor = Theme.MainText,
                Font = Theme.MainFont,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false
            };

            // Columnas para vuelos disponibles
            lvAvailableFlights.Columns.Add("Flight", 100);
            lvAvailableFlights.Columns.Add("From → To", 130);
            lvAvailableFlights.Columns.Add("Aircraft", 100);
            lvAvailableFlights.Columns.Add("Distance (NM)", 100);
            lvAvailableFlights.Columns.Add("Flight Time", 90);
            lvAvailableFlights.Columns.Add("Route", 200);

            lvAvailableFlights.ListViewItemSorter = _availableSorter;
            lvAvailableFlights.SelectedIndexChanged += LvAvailableFlights_SelectedIndexChanged;
            lvAvailableFlights.DoubleClick += (s, e) => BtnPlanWithSimbrief_Click(s, e);
            lvAvailableFlights.ColumnClick += LvAvailableFlights_ColumnClick;

            tabAvailable.Controls.Add(lvAvailableFlights);
        }

        private void InitializeBidsTab()
        {
            lvBids = new ListView
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.PanelBackground,
                ForeColor = Theme.MainText,
                Font = Theme.MainFont,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false
            };

            // Columnas para bids - incluye columna de Bid ID
            lvBids.Columns.Add("Bid ID", 80);
            lvBids.Columns.Add("Flight", 100);
            lvBids.Columns.Add("From → To", 130);
            lvBids.Columns.Add("Aircraft", 100);
            lvBids.Columns.Add("Distance (NM)", 100);
            lvBids.Columns.Add("Flight Time", 90);
            lvBids.Columns.Add("Route", 200);

            lvBids.SelectedIndexChanged += LvBids_SelectedIndexChanged;
            lvBids.DoubleClick += (s, e) => BtnPlanWithSimbrief_Click(s, e);

            btnDeleteBid = new McduKeyButton
            {
                Text        = _("Fp_BtnDeleteBid"),
                Dock        = DockStyle.Bottom,
                Height      = 32,
                LegendColor = McduLegend.Danger,
                Font        = Theme.MainFont,
                Enabled     = false,
            };
            btnDeleteBid.Click += BtnDeleteBid_Click;

            var bidsPanel = new Panel { Dock = DockStyle.Fill };
            bidsPanel.Controls.Add(lvBids);
            bidsPanel.Controls.Add(btnDeleteBid);

            tabBids.Controls.Add(bidsPanel);
        }

        private async Task LoadAllDataAsync()
        {
            await LoadBidsAsync();

            if (lvBids.Items.Count == 0)
                tabControl.SelectedTab = tabAvailable;  // dispara SelectedIndexChanged → LoadAvailableFlightsAsync
        }

        private async Task LoadAvailableFlightsAsync()
        {
            try
            {
                progressBar.Visible = true;
                lblStatus.Text = "Loading available flights...";

                // Obtener aviones disponibles en el aeropuerto (ya con paginación completa)
                var availableAircraft = await _flightService.GetAvailableAircraftAtAirport(_currentAirport, null);
                var availableTypes = availableAircraft.Select(a => a.Type).Distinct().ToList();

                var flights = await _flightService.GetAvailableFlightsFromAirport(_currentAirport, _currentPilot);

                List<Flight> validFlights;

                if (!availableTypes.Any())
                {
                    // Sin aviones locales — mostrar todos los vuelos sin filtrar por tipo
                    // (puede ser un hub donde los aviones se asignan dinámicamente)
                    validFlights = flights;
                    if (flights.Any())
                        AppendLog($"ℹ️ No aircraft found at {_currentAirport} — showing all {flights.Count} flights without type filter.", Color.Yellow);
                }
                else
                {
                    validFlights = flights.Where(f =>
                        !f.AllowedAircraftTypes.Any() ||              // sin restricción de tipo → siempre mostrar
                        f.AllowedAircraftTypes.Any(type => availableTypes.Contains(type))
                    ).ToList();

                    int filtered = flights.Count - validFlights.Count;
                    if (filtered > 0)
                        AppendLog($"ℹ️ {filtered} flight(s) hidden — no matching aircraft at {_currentAirport}.", Color.Yellow);
                }

                lvAvailableFlights.Items.Clear();
                foreach (var flight in validFlights)
                {
                    lvAvailableFlights.Items.Add(CreateFlightListViewItem(flight, false));
                }
                _availableSorter.SortColumn = 0;
                _availableSorter.Order      = SortOrder.Ascending;
                lvAvailableFlights.Sort();
                lvAvailableFlights.AutoResizeColumns(ColumnHeaderAutoResizeStyle.HeaderSize);

                lblStatus.Text = $"✅ {validFlights.Count} flights available" +
                                 (availableTypes.Any() ? $" · {availableAircraft.Count} aircraft at {_currentAirport}" : "") +
                                 $" (total fetched: {flights.Count})";
            }
            catch (Exception ex)
            {
                lblStatus.Text = $"❌ Error: {ex.Message}";
                AppendLog($"❌ Error loading flights: {ex.Message}", Color.Red);
            }
            finally
            {
                progressBar.Visible = false;
            }
        }

        private async Task LoadBidsAsync()
        {
            try
            {
                var bids = await _apiService.GetPilotBids();

                // Filtrar por aeropuerto actual
                var availableBids = bids.Where(b =>
                        b.Departure?.Equals(_currentAirport, StringComparison.OrdinalIgnoreCase) ?? false)
                    .ToList();

                lvBids.Items.Clear();
                foreach (var bid in availableBids)
                {
                    // showBidId = true para mostrar el Bid ID
                    var item = CreateFlightListViewItem(bid, true);
                    lvBids.Items.Add(item);
                }

                lvBids.AutoResizeColumns(ColumnHeaderAutoResizeStyle.HeaderSize);

                AppendLog($"📋 Loaded {availableBids.Count} bids from {_currentAirport}");
            }
            catch (Exception ex)
            {
                AppendLog($"❌ Error loading bids: {ex.Message}");
            }
        }
        /// <summary>
        /// Crea un item de ListView para mostrar un vuelo
        /// </summary>
        /// <param name="flight">El vuelo a mostrar</param>
        /// <param name="showBidId">Indica si se debe mostrar la columna de Bid ID (para la pestaña de bids)</param>
        /// <returns>ListViewItem configurado</returns>
        private ListViewItem CreateFlightListViewItem(Flight flight, bool showBidId = false)
        {
            string primaryText;
            if (showBidId)
            {
                primaryText = !string.IsNullOrEmpty(flight.BidId) ? flight.BidId : "---";
            }
            else
            {
                primaryText = $"{flight.Airline}{flight.FlightNumber}";
            }

            var item = new ListViewItem(primaryText);

            if (!showBidId && !string.IsNullOrEmpty(flight.BidId))
            {
                item.ForeColor = Color.LightGreen;
                item.ToolTipText = $"Bid ID: {flight.BidId}";
            }

            if (showBidId)
            {
                item.SubItems.Add($"{flight.Airline}{flight.FlightNumber}");
            }

            string routeDisplay = flight.Route;
            if (!string.IsNullOrEmpty(routeDisplay) && routeDisplay.Length > 30)
            {
                routeDisplay = routeDisplay.Substring(0, 27) + "...";
            }

            string flightTimeDisplay = "N/A";
            if (flight.FlightTime > 0)
            {
                int hours = flight.FlightTime / 60;
                int minutes = flight.FlightTime % 60;
                flightTimeDisplay = $"{hours}h {minutes}m";
            }

            string distanceDisplay = flight.Distance > 0 ? $"{flight.Distance} NM" : "N/A";

            if (showBidId)
            {
                item.SubItems.Add($"{flight.Departure} → {flight.Arrival}");
                item.SubItems.Add(flight.AllowedAircraftTypesDisplay ?? "Unknown");
                item.SubItems.Add(distanceDisplay);
                item.SubItems.Add(flightTimeDisplay);
                item.SubItems.Add(routeDisplay ?? "DIRECT");
            }
            else
            {
                item.SubItems.Add($"{flight.Departure} → {flight.Arrival}");
                item.SubItems.Add(flight.AllowedAircraftTypesDisplay ?? "Unknown");
                item.SubItems.Add(distanceDisplay);
                item.SubItems.Add(flightTimeDisplay);
                item.SubItems.Add(routeDisplay ?? "DIRECT");
            }

            item.Tag = flight;
            return item;
        }

        private void LvAvailableFlights_ColumnClick(object sender, ColumnClickEventArgs e)
        {
            if (_availableSorter.SortColumn == e.Column)
            {
                _availableSorter.Order = _availableSorter.Order == SortOrder.Ascending
                    ? SortOrder.Descending
                    : SortOrder.Ascending;
            }
            else
            {
                _availableSorter.SortColumn = e.Column;
                _availableSorter.Order      = SortOrder.Ascending;
            }
            lvAvailableFlights.Sort();
        }

        private async void BtnDeleteBid_Click(object sender, EventArgs e)
        {
            if (lvBids.SelectedItems.Count == 0) return;
            var flight = lvBids.SelectedItems[0].Tag as Flight;
            if (flight == null || string.IsNullOrEmpty(flight.BidId)) return;

            string msg = $"{flight.Airline}{flight.FlightNumber}  " +
                         $"{flight.Departure} → {flight.Arrival}\n\nBid ID: {flight.BidId}";
            var confirm = EcamDialog.Show(this, msg, "CONFIRM DELETE BID", EcamDialogButtons.YesNo);
            if (confirm != System.Windows.Forms.DialogResult.Yes) return;

            btnDeleteBid.Enabled = false;
            try
            {
                bool ok = await _apiService.DeleteBid(flight.BidId);
                if (ok)
                {
                    AppendLog($"✅ Bid {flight.BidId} deleted");
                    _selectedFlight = null;
                    await LoadBidsAsync();
                    if (lvBids.Items.Count == 0)
                        tabControl.SelectedTab = tabAvailable;  // SelectedIndexChanged carga solo si la lista está vacía
                }
                else
                {
                    AppendLog("❌ Could not delete bid — server returned an error", Color.Red);
                    btnDeleteBid.Enabled = true;
                }
            }
            catch (Exception ex)
            {
                AppendLog($"❌ Error deleting bid: {ex.Message}", Color.Red);
                btnDeleteBid.Enabled = true;
            }
        }

        private async void LvAvailableFlights_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (lvAvailableFlights.SelectedItems.Count > 0)
            {
                var item = lvAvailableFlights.SelectedItems[0];
                _selectedFlight = item.Tag as Flight;
                await LoadAircraftForSelectedFlight();
            }
        }

        private async void LvBids_SelectedIndexChanged(object sender, EventArgs e)
        {
            bool hasSel = lvBids.SelectedItems.Count > 0;
            btnDeleteBid.Enabled = hasSel;

            if (hasSel)
            {
                _selectedFlight = lvBids.SelectedItems[0].Tag as Flight;
                await LoadAircraftForSelectedFlight();
            }
        }

        private async Task LoadAircraftForSelectedFlight()
        {
            if (_selectedFlight == null) return;

            btnPlanWithSimbrief.Enabled = false;
            progressBar.Visible = true;
            lblStatus.Text = "Searching for available aircraft...";

            try
            {
                // Si el vuelo tiene un aircraft_id específico (es un bid con avión asignado)
                if (!string.IsNullOrEmpty(_selectedFlight.AircraftId))
                {
                    // Buscar TODAS las aeronaves disponibles primero
                    var allAircraft = await _flightService.GetAvailableAircraftAtAirport(
                        _currentAirport, _selectedFlight.AllowedAircraftTypes);

                    // Filtrar la que tenga el ID específico
                    var specificAircraft = allAircraft.FirstOrDefault(a => a.Id == _selectedFlight.AircraftId);

                    lstAircraft.Items.Clear();
                    if (specificAircraft != null)
                    {
                        lstAircraft.Items.Add(specificAircraft);
                        lstAircraft.SelectedIndex = 0;
                        _selectedAircraft = specificAircraft;
                        btnPlanWithSimbrief.Enabled = true;
                        lblStatus.Text = $"✅ Assigned aircraft: {specificAircraft.Registration} ({specificAircraft.Type})";
                    }
                    else
                    {
                        lblStatus.Text = $"⚠️ Assigned aircraft not found at {_currentAirport}.";
                    }
                }
                else
                {
                    // Comportamiento normal: mostrar todas las aeronaves disponibles del tipo permitido
                    var aircrafts = await _flightService.GetAvailableAircraftAtAirport(
                        _currentAirport, _selectedFlight.AllowedAircraftTypes);

                    lstAircraft.Items.Clear();
                    if (aircrafts != null && aircrafts.Any())
                    {
                        foreach (var aircraft in aircrafts)
                        {
                            lstAircraft.Items.Add(aircraft);
                        }
                        lstAircraft.SelectedIndex = 0;
                        _selectedAircraft = aircrafts.First();
                        btnPlanWithSimbrief.Enabled = true;
                        lblStatus.Text = $"✅ {aircrafts.Count} aircraft available.";
                    }
                    else
                    {
                        lblStatus.Text = $"⚠️ No suitable aircraft available at {_currentAirport}.";
                    }
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = $"❌ Error: {ex.Message}";
            }
            finally
            {
                progressBar.Visible = false;
            }
        }

        private void LstAircraft_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (lstAircraft.SelectedItem is Aircraft aircraft)
            {
                _selectedAircraft = aircraft;
                btnPlanWithSimbrief.Enabled = _selectedFlight != null;
                UpdateTechLogAsync(aircraft);
            }
        }

        /// <summary>
        /// Pinta el estado junto a la matrícula: `HK6247 (A21N)   🔴 NO DESPACHABLE`. Va en el evento
        /// `Format`, que se dispara en cada repintado de la lista, así que no hay control nuevo ni
        /// cambio de disposición: basta con refrescar cuando llega la respuesta.
        /// </summary>
        private void LstAircraft_Format(object sender, ListControlConvertEventArgs e)
        {
            var aircraft = e.ListItem as Aircraft;
            if (aircraft == null) return;

            TechLogStatus status;
            if (!_techLog.TryGetValue(aircraft.Id ?? string.Empty, out status) || !status.IsUsable) return;

            if (status.Badge == TechLogBadge.Red)
                e.Value = e.Value + "   🔴 NO DESPACHABLE";
            else if (status.Badge == TechLogBadge.Amber)
                e.Value = e.Value + "   🟡 CON AVISOS";
        }

        /// <summary>
        /// Consulta el estado al **elegir avión**, que es cuando el piloto ya decidió cuál va a volar
        /// (§3 del contrato). Si el interruptor está apagado o el endpoint no responde, no se pinta
        /// nada y el planificador funciona igual: esto es un extra, nunca un bloqueo (§6).
        /// </summary>
        private async void UpdateTechLogAsync(Aircraft aircraft)
        {
            if (!AppConfig.TechLogEnabled || aircraft == null || string.IsNullOrEmpty(aircraft.Id)) return;
            if (_techLog.ContainsKey(aircraft.Id)) return;

            // Con el VPS lento esto tarda y antes no daba ninguna señal: ahora el cursor de espera y el
            // estado lo dicen mientras la consulta va en curso.
            TechLogStatus status;
            using (BusyScope.Working(this, null, lblStatus, "Consultando el estado del avión…"))
            {
                status = await TechLogService.GetAsync(
                    AppConfig.VmsApiUrl, AppConfig.VmsApiKey, int.Parse(aircraft.Id)).ConfigureAwait(true);
            }

            if (!status.IsUsable) return;

            _techLog[aircraft.Id] = status;
            lstAircraft.Refresh();

            // Un avión **no despachable** no carga OFP: el piloto entró a mano en SimBrief y el botón
            // dejaba traer el plan igualmente (reportado el 04/12/2026 con HK6247). El servidor tiene
            // la última palabra, pero el cliente no debe facilitar el paso que él va a rechazar.
            btnFetchOFP.Enabled = status.Badge != TechLogBadge.Red;

            // El motivo completo, en la línea de estado: es lo que el piloto necesita para decidir.
            if (status.Badge == TechLogBadge.Red)
                lblStatus.Text = "🔴 " + aircraft.Registration + ": NO DESPACHABLE — " + status.Summary;
            else if (status.Badge == TechLogBadge.Amber)
                lblStatus.Text = "🟡 " + aircraft.Registration + ": " + status.Summary;
        }

        private async void BtnPlanWithSimbrief_Click(object sender, EventArgs e)
        {
            if (_selectedFlight == null || _selectedAircraft == null) return;

            try
            {
                progressBar.Visible = true;

                bool hasBid = !string.IsNullOrEmpty(_selectedFlight.BidId);

                if (hasBid)
                {
                    lblStatus.Text = "✅ Using existing bid. Opening SimBrief...";
                    AppendLog($"📋 Using existing bid ID: {_selectedFlight.BidId}");

                    await OpenDispatchAsync();
                }
                else
                {
                    lblStatus.Text = "Assigning flight...";
                    AppendLog($"📋 Creating new bid for flight {_selectedFlight.Airline}{_selectedFlight.FlightNumber}");

                    // El avión va en la reserva (04/12/2026): sin él phpVMS devuelve 400 aircraft-required y,
            // antes de exigirlo, creaba reservas sin aeronave. Si no hay avión elegido, no se reserva.
            if (_selectedAircraft == null || string.IsNullOrEmpty(_selectedAircraft.Id))
            {
                EcamDialog.Show(this, "Elige un avión antes de reservar el vuelo.",
                    "RESERVA", EcamDialogButtons.OK);
                return;
            }

            var (assigned, message) = await _flightService.AssignFlightToPilot(
                _selectedFlight.Id, _currentPilot.Id.ToString(), int.Parse(_selectedAircraft.Id));

                    if (assigned)
                    {
                        string newBidId = await _apiService.GetBidIdForFlight(_selectedFlight.Id);
                        if (!string.IsNullOrEmpty(newBidId))
                        {
                            _selectedFlight.BidId = newBidId;
                            AppendLog($"✅ New bid created: {_selectedFlight.BidId}");
                        }

                        lblStatus.Text = "✅ Flight assigned. Opening SimBrief...";
                        await OpenDispatchAsync();
                    }
                    else
                    {
                        lblStatus.Text = $"❌ Could not assign flight: {message}";
                        AppendLog($"❌ Failed to create bid: {message}");

                        if (message.Contains("maximum number of bids") || message.Contains("active bid"))
                        {
                            AppendLog($"ℹ️ You already have an active bid. Please cancel it first or use the 'My Bids' tab.");

                            var result = EcamDialog.Show(this,
                                "You already have an active bid.\n\nDo you want to view your current bids?",
                                "Active Bid Detected",
                                EcamDialogButtons.YesNo);

                            if (result == DialogResult.Yes)
                            {
                                tabControl.SelectedTab = tabBids;
                                await LoadBidsAsync();
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = $"❌ Error: {ex.Message}";
                AppendLog($"❌ Error in flight planning: {ex.Message}");
            }
            finally
            {
                progressBar.Visible = false;
            }
        }


        /// <summary>
        /// Pide el despacho a phpVMS **al pulsar el botón** y abre la URL que devuelva el servidor,
        /// tal cual. Se llama aquí y no al seleccionar el avión porque el despacho lleva la hora de
        /// salida por defecto («ahora + 40 min» en el servidor): pedirlo antes hace que envejezca
        /// mientras el piloto termina de elegir.
        ///
        /// El cliente no reconstruye ni añade/quita parámetros. Si el endpoint contesta, manda su
        /// URL; el constructor local solo entra cuando no hay respuesta (servidor viejo, 5xx,
        /// timeout, red). La decisión —y su porqué— está en <see cref="SimbriefDispatchPolicy"/>.
        /// </summary>
        private async Task OpenDispatchAsync()
        {
            var dispatch = await _dispatchService.FetchAsync(_selectedFlight.Id, _selectedAircraft?.Id);
            var decision = SimbriefDispatchPolicy.Decide(dispatch);

            switch (decision.Source)
            {
                case SimbriefDispatchSource.ServerUrl:
                    AppendLog($"📋 Dispatch from server ({decision.Reason})");
                    ShowDispatchBriefing(dispatch);
                    System.Diagnostics.Process.Start(dispatch.Url);
                    lblStatus.Text = "✈️ Plan in SimBrief, then click 'FETCH OFP'";
                    break;

                case SimbriefDispatchSource.LocalFallback:
                    AppendLog($"ℹ️ Dispatch endpoint unavailable ({decision.Reason}) — falling back to the local URL builder.",
                        Color.Yellow);
                    string localUrl = _simbriefService.GenerateDispatchUrl(_selectedFlight, _currentPilot, _selectedAircraft);
                    System.Diagnostics.Process.Start(localUrl);
                    lblStatus.Text = "✈️ Plan in SimBrief, then click 'FETCH OFP'";
                    break;

                case SimbriefDispatchSource.Rejected:
                    string message = L._(decision.ErrorKey);
                    AppendLog($"❌ Dispatch rejected ({decision.Reason}): {message}", Color.Red);
                    lblStatus.Text = message;
                    EcamDialog.Show(this, message, "SIMBRIEF DISPATCH", EcamDialogButtons.OK);
                    break;
            }
        }

        /// <summary>
        /// Pinta lo que el servidor ya trae redactado: sus avisos (`notes[]`, cada uno con su
        /// `level`) y su sugerido de pasaje/carga. Se muestran **tal cual** — el cliente no los
        /// reescribe ni recalcula el reparto.
        ///
        /// En charter/ferry (`applicable = false`) hay URL pero **sin `pax`/`cargo`**: ahí no se
        /// pinta nada como si faltara un dato, porque es lo esperado y no un error.
        /// </summary>
        private void ShowDispatchBriefing(SimbriefDispatch dispatch)
        {
            if (!string.IsNullOrWhiteSpace(dispatch.Reason) &&
                !string.Equals(dispatch.Reason, "ok", StringComparison.OrdinalIgnoreCase))
                AppendLog($"   dispatch: {dispatch.Reason} (applicable={dispatch.Applicable})");

            foreach (var note in dispatch.Notes)
                AppendLog($"   [{note.Level}] {note.Text}", DispatchLevelColor(note.Level));

            var s = dispatch.Suggestion;
            if (s != null && (s.Pax.HasValue || s.Cargo.HasValue))
            {
                var line = new StringBuilder("   SUGGESTED  ");
                if (s.Pax.HasValue)          line.Append($"PAX {s.Pax.Value}  ");
                if (s.Cargo.HasValue)        line.Append($"CARGO {s.Cargo.Value:0}  ");
                if (s.MarginPct.HasValue)    line.Append($"MARGIN {s.MarginPct.Value:0.0}%  ");
                if (s.TargetReached.HasValue)
                    line.Append(s.TargetReached.Value ? "TARGET REACHED" : "TARGET NOT REACHED");
                AppendLog(line.ToString(), Color.LightGreen);
            }
        }

        /// <summary>Color del aviso según el `level` que ya trae el servidor (no se reinterpreta).</summary>
        private static Color DispatchLevelColor(string level)
        {
            switch ((level ?? string.Empty).ToLowerInvariant())
            {
                case "danger": return Color.FromArgb(235, 90, 90);
                case "warn":   return Color.FromArgb(235, 190, 80);
                case "ok":     return Color.FromArgb(120, 220, 130);
                default:       return Theme.SecondaryText;
            }
        }

        private void AppendLog(string message, Color? color = null)
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (txtOFPPreview.InvokeRequired)
            {
                txtOFPPreview.Invoke(new Action(() =>
                {
                    if (color.HasValue)
                    {
                        txtOFPPreview.SelectionStart = txtOFPPreview.TextLength;
                        txtOFPPreview.SelectionColor = color.Value;
                        txtOFPPreview.AppendText($"{DateTime.Now:HH:mm:ss} - {message}\n");
                        txtOFPPreview.SelectionColor = txtOFPPreview.ForeColor;
                    }
                    else
                    {
                        txtOFPPreview.AppendText($"{DateTime.Now:HH:mm:ss} - {message}\n");
                    }
                    txtOFPPreview.ScrollToCaret();
                }));
            }
            else
            {
                if (color.HasValue)
                {
                    txtOFPPreview.SelectionStart = txtOFPPreview.TextLength;
                    txtOFPPreview.SelectionColor = color.Value;
                    txtOFPPreview.AppendText($"{DateTime.Now:HH:mm:ss} - {message}\n");
                    txtOFPPreview.SelectionColor = txtOFPPreview.ForeColor;
                }
                else
                {
                    txtOFPPreview.AppendText($"{DateTime.Now:HH:mm:ss} - {message}\n");
                }
                txtOFPPreview.ScrollToCaret();
            }
        }

        private void BtnAccept_Click(object sender, EventArgs e)
        {
            if (_loadedPlan != null)
            {
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
        }

        private async void BtnFetchOFP_Click(object sender, EventArgs e)
        {
            if (_selectedFlight == null || _selectedAircraft == null)
            {
                EcamDialog.Show(this,
                    "Please select a flight and aircraft first.",
                    "WARNING",
                    EcamDialogButtons.OK);
                return;
            }

            string simbriefUser = ConfigPlaceholders.OrEmpty(System.Configuration.ConfigurationManager.AppSettings["simbrief_user"]);
            if (string.IsNullOrEmpty(simbriefUser))
            {
                EcamDialog.Show(this,
                    "Configure 'simbrief_user' in App.config",
                    "ERROR",
                    EcamDialogButtons.OK);
                return;
            }

            progressBar.Visible = true;
            lblStatus.Text = "Fetching OFP from SimBrief...";

            try
            {
                var plan = await _simbriefService.FetchAndParseOFP(simbriefUser);

                if (plan != null)
                {
                    // ===== VALIDACIONES =====
                    // 1. Validar que el plan coincida con el vuelo seleccionado
                    bool originMatch = plan.Origin.Equals(_selectedFlight.Departure, StringComparison.OrdinalIgnoreCase);
                    bool destMatch = plan.Destination.Equals(_selectedFlight.Arrival, StringComparison.OrdinalIgnoreCase);
                    // Contra **todos** los identificadores del OFP: en un 777F el icao_code es B77L
                    // y la familia (base_type/list_type/internal_id) es B77F, que es lo que pide la
                    // licitacion. Comparar solo el primero daba un falso mismatch (27/11/2026).
                    bool aircraftMatch = AircraftTypeMatch.MatchesAny(
                        _selectedAircraft.Type,
                        plan.AircraftIcao, plan.AircraftBaseType, plan.AircraftListType,
                        plan.AircraftInternalId, plan.Aircraft);

                    if (!originMatch || !destMatch || !aircraftMatch)
                    {
                        // **Los dos lados del rechazo, al registro.** El 30/11/2026 el MD11F volvió
                        // a caer con un «OFP MISMATCH» y el reporte no traía ni el tipo licitado ni
                        // los cuatro códigos del plan, así que no se pudo saber si SimBrief publicó
                        // `MD11` en todos ellos (la hipótesis) o algo distinto. El diálogo no cambia
                        // —tocarlo obligaría a claves nuevas—; esto sí, y va al log de ACARS además
                        // del cuadro de la ventana para que el próximo reporte venga con el dato.
                        string diagnostico =
                            $"⛔ OFP MISMATCH — licitación: {_selectedAircraft.Type ?? "(sin tipo)"} | OFP: " +
                            $"icao_code={plan.AircraftIcao ?? "(null)"}, base_type={plan.AircraftBaseType ?? "(null)"}, " +
                            $"list_type={plan.AircraftListType ?? "(null)"}, internal_id={plan.AircraftInternalId ?? "(null)"}, " +
                            $"aircraft={plan.Aircraft ?? "(null)"}";
                        AppendLog(diagnostico, Theme.Warning);
                        _uiService?.AddLog(diagnostico, Theme.Warning);

                        string errorMsg = $"The fetched OFP does not match the selected flight/aircraft.\n\n" +
                            $"Expected: {_selectedFlight.Departure} → {_selectedFlight.Arrival} ({_selectedAircraft.Type})\n" +
                            $"Got: {plan.Origin} → {plan.Destination} ({plan.AircraftIcao})";

                        EcamDialog.Show(this, errorMsg, "OFP MISMATCH", EcamDialogButtons.OK);
                        lblStatus.Text = "❌ OFP mismatch. Please generate the correct plan in SimBrief.";
                        return;
                    }

                    // 2. Validar antigüedad (máximo 2 horas)
                    DateTime planTime = DateTimeOffset.FromUnixTimeSeconds(plan.TimeGenerated).UtcDateTime;
                    if (DateTime.UtcNow - planTime > TimeSpan.FromHours(2))
                    {
                        EcamDialog.Show(this,
                            "The plan is more than 2 hours old. Please generate a new one.",
                            "EXPIRED PLAN",
                            EcamDialogButtons.OK);
                        return;
                    }

                    // 3. Validar que la fecha de salida sea hoy o futura
                    DateTime scheduledOff = DateTimeOffset.FromUnixTimeSeconds(plan.ScheduledOffTime).UtcDateTime.Date;
                    if (scheduledOff < DateTime.UtcNow.Date)
                    {
                        EcamDialog.Show(this,
                            "The scheduled departure date is in the past.",
                            "INVALID DATE",
                            EcamDialogButtons.OK);
                        return;
                    }

                    // 4. Validar que la matrícula coincida
                    if (!plan.Registration.Equals(_selectedAircraft.Registration, StringComparison.OrdinalIgnoreCase))
                    {
                        string errorMsg = $"The fetched OFP does not match the selected aircraft registration.\n\n" +
                            $"Expected: {_selectedAircraft.Registration}\n" +
                            $"Got: {plan.Registration}";

                        EcamDialog.Show(this, errorMsg, "REGISTRATION MISMATCH", EcamDialogButtons.OK);
                        lblStatus.Text = "❌ Aircraft registration mismatch. Please generate the correct plan in SimBrief.";
                        return;
                    }
                    plan.AircraftId = int.Parse(_selectedAircraft.Id);
                    // Si todo está bien
                    plan.FlightId = _selectedFlight.Id;
                    plan.BidId = _selectedFlight.BidId;
                    _loadedPlan = plan;
                    DisplayOFP(plan);
                    lblStatus.Text = $"✅ OFP loaded: {plan.FlightNumber}";

                    // Se habilita por referencia y no buscando el botón por su rótulo: "ACCEPT" dejó de
                    // existir en cuanto el rótulo pasó a los ficheros de idioma (la misma trampa que se
                    // corrigió en `MainForm.btnStartStop`).
                    btnAccept.Enabled = true;
                }
                else
                {
                    lblStatus.Text = "❌ No OFP found. Generate a plan in SimBrief first.";
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = $"❌ Error: {ex.Message}";
            }
            finally
            {
                progressBar.Visible = false;
            }
        }

        private void DisplayOFP(SimbriefPlan plan)
        {
            const int width = 42; // Ancho total de la línea (incluyendo bordes)

            var sb = new StringBuilder();

            // Línea superior
            sb.AppendLine("╔" + new string('═', width - 2) + "╗");

            // Título centrado
            string title = "OPERATIONAL FLIGHT PLAN";
            int padding = (width - 2 - title.Length) / 2;
            sb.AppendLine("║" + new string(' ', padding) + title + new string(' ', width - 2 - title.Length - padding) + "║");

            // Línea separadora
            sb.AppendLine("╠" + new string('═', width - 2) + "╣");

            // Líneas de contenido con formato fijo
            AddContentLine(sb, $"Flight: {plan.Airline}{plan.FlightNumber}", width);
            AddContentLine(sb, $"Route:  {plan.Origin} → {plan.Destination}", width);
            if (!string.IsNullOrEmpty(plan.Alternate))
            {
                AddContentLine(sb, $"Alternate: {plan.Alternate}", width);
            }
            AddContentLine(sb, $"Aircraft: {plan.AircraftIcao} ({plan.Registration})", width);
            AddContentLine(sb, $"Fuel: {plan.BlockFuel:F0} {plan.Units ?? "kg"}", width);
            AddContentLine(sb, $"ZFW: {plan.ZeroFuelWeight:F0} {plan.Units ?? "kg"}", width);
            AddContentLine(sb, $"Distance: {plan.Distance:F1} NM", width);

            // Mostrar tiempo en formato HH:MM
            int hours = plan.EstTimeEnroute / 3600;
            int minutes = (plan.EstTimeEnroute % 3600) / 60;
            AddContentLine(sb, $"Est Time: {hours}h {minutes}m", width);

            AddContentLine(sb, $"Route: {plan.Route}", width);
            // Línea inferior
            sb.AppendLine("╚" + new string('═', width - 2) + "╝");

            txtOFPPreview.Text = sb.ToString();
        }

        private void AddContentLine(StringBuilder sb, string text, int width)
        {
            int padding = width - 2 - text.Length;
            if (padding < 0) padding = 0;
            sb.AppendLine("║ " + text + new string(' ', padding) + " ║");
        }

        public SimbriefPlan GetLoadedPlan() => _loadedPlan;
        public Flight GetSelectedFlight() => _selectedFlight;
    }
}