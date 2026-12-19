using System;
using vmsOpenAcars.Models;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// **El modo circular/visual de la compuerta de aproximación estabilizada** (revisión de
    /// parámetros `2026-12-19.1`, phpVMS).
    ///
    /// Hasta aquí la compuerta de recta se aplicaba a cualquier aproximación: 1.000 ft AGL para jets
    /// (500 ft para ligeros) y, al cruzarla, velocidad, tasa de descenso, alabeo, cabeceo, tren y
    /// flaps. En una circular el avión se aproxima a una pista y aterriza otra; al cruzar la
    /// compuerta de recta puede llevar más de 30° fuera del eje de la pista de aterrizaje y estar
    /// todavía maniobrando. La referencia (AC 120-71B) admite hasta **30°** de alabeo en el círculo,
    /// y ni la velocidad ni la tasa de descenso tienen una ventana de final que describa un círculo
    /// (dependen del fabricante, del peso, de la configuración, del viento y de la destreza).
    ///
    /// La regla cerrada con el servidor (19/12/2026):
    /// - **Detección**: más de `circling_axis_deg` (30°) respecto al eje verdadero de la **pista de
    ///   aterrizaje del OFP**, sostenido `circling_detect_dwell_s` (10 s) dentro de la banda que va
    ///   desde `circling_detect_agl_ft` (1.500 ft) hasta la compuerta de recta, y **confirmado al
    ///   cruzar** esa compuerta. Sin pista en el OFP no hay detección.
    /// - **Veto**: solo si el METAR del destino es explícitamente **IMC**; `MVMC` y `Unknown` no
    ///   vetan.
    /// - **Efecto**: compuerta `gate_agl_circling_ft` (400 ft), alabeo máximo
    ///   `circling_bank_max_deg` (30°), para todas las clases; **no** se evalúan velocidad ni tasa
    ///   de descenso.
    ///
    /// Estos helpers son puros (sin red ni UI) y se prueban con la geometría real de pista de los
    /// fixtures. El estado que sobrevive entre ciclos vive en <see cref="CirclingOffAxisTracker"/>.
    /// </summary>
    internal static class CirclingApproachGate
    {
        internal const double DefaultGateAglFt = 400.0;
        internal const double DefaultAxisDeg = 30.0;
        internal const double DefaultBankMaxDeg = 30.0;
        internal const double DefaultDetectAglFt = 1500.0;
        internal const double DefaultDwellSec = 10.0;

        /// <summary>`true` solo cuando el METAR dice **IMC** de forma explícita. `MVMC` y `Unknown` no vetan.</summary>
        internal static bool IsImcVeto(MetarCondition condition)
            => condition == MetarCondition.IMC;

        /// <summary>Diferencia angular entre el rumbo verdadero del avión y el eje verdadero de la pista.</summary>
        internal static double OffAxisDeg(double headingTrueDeg, double runwayTrueBearingDeg)
            => GeoMath.BearingDiffDeg(headingTrueDeg, runwayTrueBearingDeg);

        /// <summary>Está fuera del eje cuando la diferencia **supera** el umbral (30,0° exactos no cuenta).</summary>
        internal static bool IsOffAxis(double headingTrueDeg, double runwayTrueBearingDeg, double axisDeg)
            => OffAxisDeg(headingTrueDeg, runwayTrueBearingDeg) > axisDeg;

        /// <summary>
        /// La decisión de entrar en circular, con sus cuatro condiciones separadas para que el test
        /// pueda fijar cada una: fuera de eje en la compuerta, sostenido el tiempo mínimo, sin veto
        /// IMC y con un eje de pista conocido.
        /// </summary>
        internal static bool ShouldEnterCircling(
            bool offAxisAtGate, bool sustainedOffAxis, bool imcVeto, bool hasRunwayBearing)
            => offAxisAtGate && sustainedOffAxis && !imcVeto && hasRunwayBearing;
    }

    /// <summary>
    /// **Cuánto lleva la desviación fuera del eje** dentro de la banda de detección: el reloj que
    /// convierte «está a 31°» en «lleva 10 s a 31°». Se re-arma cuando el avión vuelve al eje; un
    /// pico aislado no cuenta.
    ///
    /// Se usa desde `ApproachValidator` en cada ciclo de telemetría (20 Hz) y, en la confirmación,
    /// con la muestra de la compuerta de recta: por eso <see cref="IsSustained"/> recibe también
    /// `offAxisAtGate` y `nowUtc` de ese instante, en vez de guardar su propia última muestra.
    /// </summary>
    internal sealed class CirclingOffAxisTracker
    {
        private DateTime? _sinceUtc;

        internal void Reset() => _sinceUtc = null;

        /// <summary>
        /// Registra una muestra **dentro de la banda** (por encima de la compuerta de recta). Si el
        /// avión vuelve al eje se pierde el arranque, aunque las siguientes muestras también estén
        /// fuera: dos tramos separados no son un sostenimiento.
        /// </summary>
        internal void Observe(bool offAxis, DateTime nowUtc)
        {
            if (!offAxis)
            {
                _sinceUtc = null;
                return;
            }
            if (!_sinceUtc.HasValue) _sinceUtc = nowUtc;
        }

        /// <summary>
        /// ¿La desviación lleva al menos <paramref name="dwellSec"/> segundos y sigue presente en la
        /// muestra de la compuerta? Sin arranque previo no hay sostenimiento; tampoco si la muestra
        /// de la compuerta ya está alineada.
        /// </summary>
        internal bool IsSustained(bool offAxisAtGate, DateTime nowUtc, double dwellSec)
        {
            if (!offAxisAtGate || !_sinceUtc.HasValue) return false;
            return (nowUtc - _sinceUtc.Value).TotalSeconds >= dwellSec;
        }
    }
}
