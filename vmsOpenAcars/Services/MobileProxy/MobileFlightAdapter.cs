using System;
using vmsOpenAcars.Core.Flight;
using vmsOpenAcars.Models;
using vmsOpenAcars.Models.Mobile;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Adaptador de `GET /api/v1/flight` (§4.4). El resumen del plan no lleva waypoints ni las
    /// rutas locales del OFP (`LocalPdfPath`, `PdfUrl`): el móvil no ve el disco del PC.
    ///
    /// La aeronave prefiere el título/modelo del simulador (lo que el piloto tiene cargado) y
    /// cae al plan si el simulador no lo publica; la matrícula y el tipo del plan son los del
    /// vuelo licitado. Sin plan no se fabrica un `plan` vacío con ceros: se devuelve `null`.
    /// </summary>
    internal static class MobileFlightAdapter
    {
        internal static MobileFlightSnapshot From(FlightManager flightManager, FsuipcService fsuipc)
        {
            if (flightManager == null)
                return new MobileFlightSnapshot { Active = false };

            return From(
                flightManager.ActivePlan,
                flightManager.ActivePilot,
                flightManager.ActivePirepId,
                fsuipc != null ? fsuipc.AircraftTitle : null,
                fsuipc != null ? fsuipc.AircraftIcao : null,
                fsuipc != null ? fsuipc.AircraftModel : null);
        }

        internal static MobileFlightSnapshot From(
            SimbriefPlan plan, Pilot pilot, string activePirepId,
            string simulatorTitle = null, string simulatorIcao = null, string simulatorModel = null)
        {
            bool active = !string.IsNullOrEmpty(activePirepId);

            MobileAircraft aircraft = null;
            if (plan != null)
            {
                aircraft = new MobileAircraft
                {
                    Title = FirstMeaningful(simulatorTitle, plan.Aircraft),
                    Registration = FirstMeaningful(plan.Registration),
                    Icao = FirstMeaningful(plan.AircraftIcao, simulatorIcao),
                    Model = FirstMeaningful(simulatorModel)
                };
            }
            else if (!string.IsNullOrEmpty(simulatorTitle) || !string.IsNullOrEmpty(simulatorIcao))
            {
                aircraft = new MobileAircraft
                {
                    Title = FirstMeaningful(simulatorTitle),
                    Icao = FirstMeaningful(simulatorIcao),
                    Model = FirstMeaningful(simulatorModel)
                };
            }

            MobilePilot mobilePilot = null;
            if (pilot != null)
            {
                mobilePilot = new MobilePilot
                {
                    Id = !string.IsNullOrEmpty(pilot.PilotId) ? pilot.PilotId : pilot.Id.ToString(),
                    Name = pilot.Name
                };
            }

            MobilePlanSummary summary = null;
            if (plan != null)
            {
                summary = new MobilePlanSummary
                {
                    Origin = plan.Origin,
                    Destination = plan.Destination,
                    Alternate = plan.Alternate,
                    Route = plan.Route,
                    CruiseAltitudeFt = plan.CruiseAltitude,
                    DistanceNm = plan.Distance,
                    OriginRunway = FirstMeaningful(plan.OriginRunway),
                    DestinationRunway = FirstMeaningful(plan.DestinationRunway),
                    Sid = FirstMeaningful(plan.SidName),
                    Star = FirstMeaningful(plan.StarName),
                    VrefKt = plan.VrefKt
                };
            }

            return new MobileFlightSnapshot
            {
                Active = active,
                PirepId = active ? activePirepId : null,
                FlightNumber = plan != null ? plan.FlightNumber : null,
                Pilot = mobilePilot,
                Aircraft = aircraft,
                Plan = summary
            };
        }

        /// <summary>Los centinelas del cliente (`Unknown`, `????`, `N-ACARS`) no son datos.</summary>
        private static string FirstMeaningful(params string[] values)
        {
            foreach (string value in values)
            {
                if (string.IsNullOrWhiteSpace(value)) continue;
                string trimmed = value.Trim();
                if (string.Equals(trimmed, "Unknown", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(trimmed, "N-ACARS", StringComparison.OrdinalIgnoreCase) ||
                    trimmed == "????")
                    continue;
                return trimmed;
            }
            return null;
        }
    }
}
