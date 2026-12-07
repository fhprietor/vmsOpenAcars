using System;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// **El descenso excesivo de la compuerta de 1.000 ft AGL tiene 50 fpm de banda.**
    ///
    /// En el PIREP real `YxzZxO92Qnbxlqla` (B738 SSW, MSFS 2024, MPTO→SKCG, v0.9.79) el criterio
    /// saltó a las 03:24:14 con `Excessive descent -1007 fpm (−5)`: **7 fpm** por debajo del umbral
    /// nominal de −1.000 fpm, y costó **5 puntos**. Siete pies por minuto no son una maniobra
    /// inestable; son el ruido de la tasa vertical que publica el simulador. El piloto frustró la
    /// aproximación después, y esa frustración sí fue legítima por otras razones, pero este disparo
    /// no lo era.
    ///
    /// **El umbral efectivo pasa a −1.050 fpm** (los −1.000 nominales menos 50 fpm de margen):
    /// **−1.007 no cuenta** y **−1.200 sigue contando**. El resto de criterios de la compuerta
    /// —velocidad, bank, pitch, gear y flaps— **no se mueven**.
    ///
    /// Se compara con `<` estricto contra el umbral efectivo, así que exactamente −1.050 fpm no se
    /// marca: el criterio es «**más de** 50 fpm por debajo».
    /// </summary>
    internal static class ExcessiveDescentTolerance
    {
        /// <summary>Umbral nominal histórico de la compuerta, en fpm. No se mueve.</summary>
        internal const int ThresholdFpm = -1000;

        /// <summary>
        /// Banda de 50 fpm. Cubre el ruido de la tasa vertical sin perdonar un descenso de verdad:
        /// −1.200 fpm sigue siendo excesivo.
        /// </summary>
        internal const int ToleranceFpm = 50;

        /// <summary>
        /// El umbral que se compara y se publica: −1.050 fpm. Es la cifra que lleva el mensaje para
        /// que el registro sea transparente sobre por qué cuenta o no.
        /// </summary>
        internal const int EffectiveThresholdFpm = ThresholdFpm - ToleranceFpm;

        /// <summary>¿La tasa vertical supera el umbral efectivo hacia abajo?</summary>
        internal static bool IsExcessive(int vsFpm) => vsFpm < EffectiveThresholdFpm;

        /// <summary>
        /// La misma pregunta con el **nominal que manda el servidor** (`stabilized.sink_max_fpm`). La
        /// banda de 50 fpm se mantiene: cubre el ruido de la tasa vertical, no afloja el criterio.
        ///
        /// **El documento lo publica como magnitud positiva** (`sink_max_fpm: 1000` = «hasta 1.000 fpm
        /// de hundimiento»), mientras que la tasa vertical del simulador es **negativa al descender**.
        /// La conversión de signo se hace aquí, y no en el llamador, para que no pueda repetirse en
        /// otro sitio.
        ///
        /// En la 1.0.16 y la 1.0.17 se comparaba `ctx.VS &lt; 1000 + 50`, o sea contra **+1.050 fpm
        /// positivos**: el criterio disparaba en **todos** los vuelos, porque cualquier descenso (y
        /// hasta el vuelo nivelado) es menor que +1.050. El caso medido es el PIREP
        /// `JQZxdGR0vNamkZ9p` (A320, SKBO→SKAR, v1.0.17): **−809 fpm** —la senda normal de 3°— restó
        /// 5 puntos con el registro «Excessive descent −809 fpm (effective threshold 1050 fpm)», y el
        /// umbral publicado salió **positivo**, que es la firma del error. Sin documento no se llega
        /// aquí: manda `IsExcessive(vs)`.
        /// </summary>
        internal static bool IsExcessive(int vsFpm, double nominalFpm)
            => vsFpm < -System.Math.Abs(nominalFpm) - ToleranceFpm;

        /// <summary>
        /// El umbral efectivo para el mensaje, con el nominal del servidor. Sale **negativo**
        /// (−1.050 con el 1.000 del documento), como la tasa vertical que se compara.
        /// </summary>
        internal static int EffectiveThresholdFor(double nominalFpm)
            => (int)System.Math.Round(-System.Math.Abs(nominalFpm) - ToleranceFpm);
    }
}
