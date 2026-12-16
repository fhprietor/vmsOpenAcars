using System;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// **Un cambio de banda no es siempre un cambio de detente**: el portero de flaps trabaja con
    /// `FlapsScale.BandKey` sobre el porcentaje del mando, y el addon puede cruzar una frontera
    /// de banda dentro del mismo notch.
    ///
    /// En el PIREP `MKal0Z40olvm8ayq` (VHR640, B777F, MSFS 2024) el registro de 1.0.23 escribió
    /// `Flaps: 5 → 15` a las 11:41:03 con el mando todavía en 5: el detente real `0x0BFC` era 2,
    /// pero el porcentaje cruzó el umbral de la banda y el rótulo antiguo (por porcentaje) dijo
    /// 15. Al pasar a rotular por el detente, el portero seguiría disparando por la banda y
    /// escribiría `5 → 5`. Esta regla lo evita: **solo se anuncia si el rótulo cambia**; el estado
    /// del portero sigue avanzando para que el siguiente cambio real no se pierda.
    /// </summary>
    internal static class FlapChangePolicy
    {
        internal static bool ShouldAnnounce(string previousLabel, string currentLabel)
            => !string.Equals(previousLabel ?? string.Empty,
                              currentLabel ?? string.Empty,
                              StringComparison.Ordinal);
    }
}
