namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// **Beacon en tierra, con motor en marcha** (1.0.7).
    ///
    /// El caso que lo motiva: un piloto del BE58 reportó que «si enciendo el motor sin las beacon ni
    /// las nav no penaliza», y tenía razón. `FlightManager` llamaba a `CheckViolations` **solo con el
    /// avión en el aire** (`if (!data.IsOnGround)`), así que el beacon —que es la luz que se enciende
    /// **antes de arrancar**— solo se penalizaba si el avión **despegaba** con él apagado. Arrancar
    /// motores, rodar y esperar en la pista sin beacon no costaba nada.
    ///
    /// La regla: con el **PIREP activo**, el avión **en tierra** y **algún motor en marcha**, el beacon
    /// tiene que estar encendido. Es la maniobra que el beacon existe para señalar.
    ///
    /// Lo que **no** se admite: el *hotel mode*. Antes la comprobación de vuelo lo eximía, y con eso un
    /// ATR podía liberar hélices en hotel mode con el beacon apagado sin coste. El hotel mode sigue
    /// siendo legítimo para el motor; **el beacon se enciende igual**, porque las hélices giran.
    ///
    /// Lo que **sí** se admite: la aeronave con **switch único beacon/strobe** (`DH8D`, ver
    /// `FlightManager.BeaconStrobeSharedAircraft`). Ahí encender los strobes **apaga** el beacon por
    /// hardware, así que exigirlo sería pedir algo imposible; con los strobes encendidos no hay
    /// infracción, igual que en la comprobación de vuelo.
    ///
    /// Se **engancha**: una vez cobrada, no se repite hasta que el beacon se encienda. Y la cuenta
    /// empieza con el **PIREP activo**, no con el motor, para no penalizar a quien retoma un vuelo que
    /// ya venía con los motores en marcha (`ENG1 pre-arrancado` en el registro del 30/11/2026).
    /// </summary>
    internal static class GroundBeaconPolicy
    {
        /// <summary>Puntos de una infracción de luces (una sola vez, `LightsViolationCount`).</summary>
        internal const int ViolationPoints = 5;

        /// <summary>
        /// `true` si hay que cobrar la infracción **en este ciclo**: PIREP activo, en tierra, algún
        /// motor en marcha, beacon apagado y sin la exención de switch compartido.
        /// </summary>
        /// <summary>
        /// `true` si hay que cobrar la infracción **en este ciclo**. `hotelMode` **exime**: en un ATR
        /// con el freno de hélice puesto el motor gira y el beacon puede estar apagado. Lo que no se
        /// exime es **liberar la hélice**: salir del hotel mode con el motor en marcha vuelve a
        /// exigir beacon, y eso lo resuelve este mismo parámetro, porque `hotelMode` pasa a `false`
        /// en el momento en que se suelta el freno de hélice.
        /// </summary>
        internal static bool IsViolation(bool pirepActive, bool onGround, bool enginesRunning,
                                         bool beaconOn, bool sharedSwitchExempt, bool hotelMode)
        {
            if (!pirepActive || !onGround || !enginesRunning) return false;
            if (beaconOn || sharedSwitchExempt || hotelMode) return false;
            return true;
        }

        /// <summary>
        /// La exención por hardware: aeronave con switch único beacon/strobe **y** strobes encendidos.
        /// El hotel mode **no** entra aquí a propósito (1.0.7).
        /// </summary>
        internal static bool IsSharedSwitchExempt(bool sharedSwitchAircraft, bool strobeOn)
        {
            return sharedSwitchAircraft && strobeOn;
        }
    }
}
