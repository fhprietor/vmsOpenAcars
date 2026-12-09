using vmsOpenAcars.Models;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// **Qué código de estado lleva una línea de log cuando viaja al ACARS.**
    ///
    /// Hasta la 1.0.20 iba `SCH` fijo, así que las 213 líneas de un vuelo llegaban todas iguales y la
    /// fase de cada una **se perdía** en el servidor: las posiciones sí la llevaban en `status`, los
    /// logs no. Medido en el dump del VHR672 (`m2k3Nlla6KXje4Vo`, 08/12/2026): **213 de 213 con
    /// `SCH`**.
    ///
    /// phpVMS **no valida** ese campo —lo confirmaron el 09/12/2026—: guarda lo que se le mande. Así
    /// que se manda la fase con el **mismo** `FlightPhaseHelper.GetStatusCode` que usan las
    /// posiciones, para que log y posición no puedan desincronizarse al añadir una fase.
    ///
    /// `SCH` queda solo para cuando no hay vuelo. En la práctica no se manda nunca —sin PIREP activo
    /// la línea ni se espeja—, pero el valor tiene que existir para que esto sea una decisión y no un
    /// accidente.
    /// </summary>
    internal static class AcarsLogStatus
    {
        /// <summary>Código histórico, solo fuera de un vuelo.</summary>
        internal const string NoFlight = "SCH";

        /// <summary>
        /// El código de la línea. `hasFlight` es «hay PIREP con el que espejar»; la fase solo se mira
        /// en ese caso, porque fuera de un vuelo `CurrentPhase` es `Idle` y no describe nada.
        /// </summary>
        internal static string For(bool hasFlight, FlightPhase phase)
            => hasFlight ? FlightPhaseHelper.GetStatusCode(phase) : NoFlight;
    }
}
