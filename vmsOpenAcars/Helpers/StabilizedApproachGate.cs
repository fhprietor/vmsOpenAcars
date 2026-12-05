namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// Clase operativa de la aeronave, para aplicar el criterio de aproximación estabilizada que
    /// corresponde. Es una copia deliberada del `AircraftCategory` de FSUIPC: un helper puro no
    /// puede depender de la capa de servicios, y así se puede probar sin simulador.
    /// </summary>
    internal enum AircraftClass
    {
        Unknown  = 0,
        Jet      = 1,
        Turboprop = 2,
        Piston   = 3,
        Helicopter = 4,
    }

    /// <summary>
    /// **La compuerta de la aproximación estabilizada, por clase de avión** (1.0.6).
    ///
    /// Hasta la 1.0.5 la compuerta estaba **fija en 1.000 ft AGL** y el límite de alabeo en **7°**
    /// para todo el mundo. Eso es el criterio de la aviación comercial por instrumentos (AC 120-71B:
    /// 1.000 ft en IMC, **500 ft en VMC**, alabeo máximo 30°), aplicado a un avión liviano en un
    /// circuito visual. El caso que lo motivó: el PIREP `XwyN6293E3jBqy89`, un **BE58** en SKLC→SKSM
    /// sancionado por «aproximación desestabilizada» en una aproximación sin ILS, donde el alabeo
    /// **ni se evalúa** y la actitud de descenso normal a 1.000 ft entraba en el margen.
    ///
    /// Los valores, y de dónde salen:
    /// - **Compuerta**: 1.000 ft en jets; **500 ft en pistones y turbohélices**. La referencia es la
    ///   AC 120-71B (1.000 IMC / 500 VMC); como el cliente no puede saber de forma fiable si el
    ///   piloto está en VMC —tiene el METAR, no la visibilidad del simulador— se aplica la compuerta
    ///   **baja** a los aviones ligeros, que es el lado conservador: se evalúa antes, no después.
    /// - **Alabeo**: el criterio real es **30°** como máximo. Se reparte por clase —**15°** jet,
    ///   **20°** turbohélice, **30°** pistón— siguiendo el reparto de los manuales de operación.
    ///   Sigue **muy por debajo** de los 30° en jets: no se afloja lo que protegía a la línea aérea.
    /// - **Desconocido** se comporta como hasta la 1.0.5 (1.000 ft y 15°): si el simulador no
    ///   publica la categoría, nadie ve cambiar su puntuación.
    ///
    /// La velocidad ya dependía del peso (Vref del plan) y el descenso excesivo ya tenía su tolerancia
    /// (`ExcessiveDescentTolerance`); no se tocan.
    /// </summary>
    internal static class StabilizedApproachGate
    {
        /// <summary>Compuerta de la aviación comercial (jets, y cualquier clase desconocida).</summary>
        internal const double AirlinerGateAglFt = 1000.0;

        /// <summary>Compuerta de los aviones ligeros (AC 120-71B en VMC).</summary>
        internal const double LightAircraftGateAglFt = 500.0;

        /// <summary>Alabeo máximo del criterio real (AC 120-71B).</summary>
        internal const double AirlinerMaxBankDeg = 30.0;

        /// <summary>
        /// Altitud AGL a la que se evalúa la aproximación estabilizada. **Un valor siempre positivo**:
        /// un 0 o un negativo dejaría el criterio sin compuerta y no penalizaría nunca.
        /// </summary>
        internal static double GateAglFt(AircraftClass aircraftClass)
        {
            // **A partir del 05/12/2026 el servidor manda estas dos cifras** (`stabilized`:
            // `gate_agl_jet_ft` y `gate_agl_light_ft`). Si no hay documento, los valores de compilación de
            // arriba, que son los que la aerolínea tenía antes de este cambio.
            AcarsParamsPolicy.Stabilized fromServer = ScoringParameters.Stabilized();

            switch (aircraftClass)
            {
                case AircraftClass.Piston:
                case AircraftClass.Turboprop:
                case AircraftClass.Helicopter:
                    return fromServer.GateAglLightFt;
                default:
                    // Jet y Unknown: el criterio de siempre.
                    return fromServer.GateAglJetFt;
            }
        }

        /// <summary>
        /// Alabeo máximo admitido en la compuerta. Jet 15° (más estricto que el máximo real de 30°,
        /// como hasta ahora), turbohélice 20°, pistón y helicóptero 30° (el máximo del criterio real).
        ///
        /// El servidor publica **un** `bank_max_deg` (7° para el gate), no uno por clase: por eso **no**
        /// sustituye este reparto. Mezclar un número único con un reparto por clase cambiaría la
        /// puntuación de los ligeros sin que nadie lo hubiera pedido.
        /// </summary>
        internal static double MaxBankDeg(AircraftClass aircraftClass)
        {
            switch (aircraftClass)
            {
                case AircraftClass.Piston:
                case AircraftClass.Helicopter:
                    return AirlinerMaxBankDeg;
                case AircraftClass.Turboprop:
                    return 20.0;
                default:
                    return 15.0;
            }
        }

        /// <summary>
        /// `true` si la aeronave es ligera a efectos de la compuerta (pistón, turbohélice o
        /// helicóptero). Se publica para que el registro diga con qué criterio se evaluó.
        /// </summary>
        internal static bool IsLightAircraft(AircraftClass aircraftClass)
        {
            return aircraftClass == AircraftClass.Piston
                || aircraftClass == AircraftClass.Turboprop
                || aircraftClass == AircraftClass.Helicopter;
        }
    }
}
