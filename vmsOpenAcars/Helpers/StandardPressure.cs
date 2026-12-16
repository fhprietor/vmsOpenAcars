using System;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// Decide si el altímetro está en **presión estándar** sin depender de que el addon actualice
    /// `0x0330` (Kohlsman) al pulsar STD.
    ///
    /// El caso real es el PIREP `MKal0Z40olvm8ayq` (VHR640, B777F, MSFS 2024, 1.0.23): el piloto
    /// pasó a STD a ~17.500 ft, pero `0x0330` siguió publicando **1007 hPa**, el QNH de MPTO, a
    /// 19.000 ft. `CheckStdPressure` vio Δ6 hPa y cobró −5 cuando el avión ya iba en STD. FSUIPC
    /// publica dos señales independientes del Kohlsman: `0x3324` es la lectura del altímetro
    /// (indicada) y `0x34B0` la altitud de presión (la indicada si el altímetro estuviera a
    /// 1013,2 hPa). Con el altímetro en STD coinciden; con QNH 1007 la indicada va ~170 ft por
    /// encima de la de presión. La tolerancia de 60 ft cubre los 2 hPa que el criterio ya permite
    /// (2 hPa ≈ 54 ft) y deja fuera el QNH de este vuelo.
    ///
    /// **Sin dato no se afirma nada**: si alguna lectura no es positiva o no es finita, devuelve
    /// `false` y el llamante sigue decidiendo con el Kohlsman de siempre. La regla no sustituye
    /// el criterio; solo le da una segunda procedencia cuando el Kohlsman miente.
    /// </summary>
    internal static class StandardPressure
    {
        /// <summary>Diferencia máxima indicada/presión que se considera «en STD»: 2 hPa ≈ 54 ft.</summary>
        internal const double MaxDifferenceFt = 60.0;

        internal static bool IsApplied(double indicatedFt, double pressureAltitudeFt)
        {
            if (double.IsNaN(indicatedFt) || double.IsInfinity(indicatedFt) ||
                double.IsNaN(pressureAltitudeFt) || double.IsInfinity(pressureAltitudeFt))
                return false;
            if (indicatedFt <= 0.0 || pressureAltitudeFt <= 0.0) return false;

            return Math.Abs(indicatedFt - pressureAltitudeFt) <= MaxDifferenceFt;
        }
    }
}
