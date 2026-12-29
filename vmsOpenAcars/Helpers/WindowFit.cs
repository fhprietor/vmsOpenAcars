using System;
using System.Drawing;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// **La ventana no puede quedar debajo de la barra de tareas.**
    ///
    /// Con una pantalla de **768 px de alto** y la barra de tareas de Windows ocupando ~40 px, el área
    /// de trabajo se queda en ~728. La ventana pedía 768 de alto y el piloto solo veía hasta el borde
    /// inferior de los botones: la **fila de estado (26 px)** quedaba tapada por la barra de tareas.
    ///
    /// `Screen.WorkingArea` ya descuenta la barra de tareas; lo que faltaba era recortar la ventana a
    /// esa área. La ventana se mide en **píxeles de ventana** (`Size`), y el área de trabajo en píxeles
    /// de pantalla: a 100 % de escalado son lo mismo, que es el caso de estas pantallas.
    ///
    /// **Nunca por debajo del mínimo** salvo que el propio escritorio sea más pequeño que el mínimo: en
    /// ese caso manda el escritorio, porque un mínimo que no cabe deja la fila de estado fuera otra vez.
    /// Función pura, sin WinForms, con test.
    /// </summary>
    internal static class WindowFit
    {
        /// <summary>
        /// Ajusta un rectángulo deseado al área de trabajo de una pantalla.
        /// - El **tamaño** no excede el área de trabajo y no baja del mínimo (si cabe).
        /// - La **posición** se empuja para que la ventana quede entera dentro del área, con el borde
        ///   inferior por encima de la barra de tareas.
        /// </summary>
        internal static Rectangle Fit(Rectangle desired, Rectangle workingArea, Size minimum)
        {
            if (workingArea.Width <= 0 || workingArea.Height <= 0) return desired;

            int minW = Math.Min(minimum.Width, workingArea.Width);
            int minH = Math.Min(minimum.Height, workingArea.Height);

            int width  = Math.Max(minW, Math.Min(desired.Width,  workingArea.Width));
            int height = Math.Max(minH, Math.Min(desired.Height, workingArea.Height));

            int x = Math.Min(Math.Max(desired.Left, workingArea.Left), workingArea.Right  - width);
            int y = Math.Min(Math.Max(desired.Top,  workingArea.Top),  workingArea.Bottom - height);

            return new Rectangle(x, y, width, height);
        }
    }
}
