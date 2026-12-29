using System;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// Geometría de los indicadores del panel Flight Information: el arco de 270° de un reloj y la
    /// cinta vertical de una escala.
    ///
    /// Vive aquí, y no dentro del control que pinta, porque la regla del proyecto es un helper puro
    /// por regla con su test. El control solo convierte grados o píxeles en coordenadas; no decide
    /// dónde cae un valor en la escala.
    ///
    /// El arco arranca a **225°** (abajo a la izquierda) y barre **270°** en sentido horario hasta
    /// 495° (abajo a la derecha): es el hueco de los diales de 270° que deja libre abajo el valor
    /// digital. El 0 % cae en 225°, el 50 % en 360° (arriba) y el 100 % en 495°.
    /// </summary>
    internal static class InstrumentGeometry
    {
        internal const double ArcStartDeg = 225.0;
        internal const double ArcSweepDeg = 270.0;

        /// <summary>Fracción 0..1 de un valor dentro de una escala, recortada a los extremos.</summary>
        internal static double Fraction(double value, double min, double max)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return 0.0;
            if (max <= min) return 0.0;

            double f = (value - min) / (max - min);
            if (f < 0.0) return 0.0;
            if (f > 1.0) return 1.0;
            return f;
        }

        /// <summary>
        /// Ángulo en grados (0 = este, sentido horario como en GDI+) para un valor. Se usa para la
        /// aguja; el arco relleno se pide aparte con `ArcSweepFor`.
        /// </summary>
        internal static double ArcAngleDeg(double value, double min, double max)
            => ArcStartDeg + ArcSweepDeg * Fraction(value, min, max);

        /// <summary>Barrido en grados desde `ArcStartDeg` hasta el valor.</summary>
        internal static double ArcSweepFor(double value, double min, double max)
            => ArcSweepDeg * Fraction(value, min, max);

        /// <summary>
        /// Desplazamiento vertical de un valor en una cinta centrada: **positivo hacia abajo** (pantalla),
        /// recortado a la ventana visible. Es el mismo cálculo para IAS y para altura; lo que cambia es
        /// la escala que pasa quien llama.
        /// </summary>
        internal static double TapeOffsetPx(double value, double centre, double halfSpan, double halfHeightPx)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return 0.0;
            if (halfSpan <= 0.0) return 0.0;

            double px = (value - centre) / halfSpan * halfHeightPx;
            if (px < -halfHeightPx) return -halfHeightPx;
            if (px > halfHeightPx) return halfHeightPx;
            return px;
        }

        /// <summary>Posición 0..1 en una escala de detentes; `ends` son los finales de banda.</summary>
        internal static double DetentFraction(double percent, double[] ends)
        {
            if (ends == null || ends.Length == 0) return 0.0;
            return Fraction(percent, 0.0, 100.0);
        }
    }
}
