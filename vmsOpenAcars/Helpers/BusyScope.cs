using System;
using System.Drawing;
using System.Windows.Forms;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// **«Estoy trabajando» para lo que tarda en la red.** Con el VPS de phpVMS lento, pulsar un botón
    /// y no ver nada —ni el botón se deshabilita, ni cambia el cursor, ni hay mensaje— se percibe como
    /// un cliente colgado aunque la petición esté en curso (reportado el 04/12/2026).
    ///
    /// Un `using` hace las tres cosas y las deshace solo, también si el cuerpo lanza:
    ///
    /// <code>
    /// using (BusyScope.Working(this, btnFetchOFP, lblStatus, "Pidiendo el OFP a SimBrief…"))
    /// {
    ///     ... await ...
    /// }
    /// </code>
    ///
    /// Cursor de espera en la ventana, el botón deshabilitado —para que no se pulse dos veces la misma
    /// petición— y el mensaje en el rótulo de estado. Sin hilos ni `DoEvents`: el `await` devuelve el
    /// control al bucle de mensajes y la ventana sigue respondiendo.
    /// </summary>
    internal sealed class BusyScope : IDisposable
    {
        private readonly Control _host;
        private readonly Control _button;
        private readonly Label _status;
        private readonly string _previousStatus;
        private readonly Cursor _previousCursor;

        private BusyScope(Control host, Control button, Label status, string message)
        {
            _host = host;
            _button = button;
            _status = status;

            _previousCursor = host?.Cursor;
            if (host != null) host.Cursor = Cursors.WaitCursor;

            if (button != null) button.Enabled = false;

            if (status != null)
            {
                _previousStatus = status.Text;
                if (!string.IsNullOrEmpty(message)) status.Text = message;
            }
        }

        /// <summary>
        /// Entra en estado ocupado. `status` y `message` son opcionales: sin ellos queda el cursor de
        /// espera y el botón deshabilitado, que ya es la diferencia entre «hace algo» y «no hace nada».
        /// </summary>
        internal static BusyScope Working(Control host, Control button = null, Label status = null, string message = null)
            => new BusyScope(host, button, status, message);

        public void Dispose()
        {
            if (_host != null && !_host.IsDisposed) _host.Cursor = _previousCursor;
            if (_button != null && !_button.IsDisposed) _button.Enabled = true;
            if (_status != null && !_status.IsDisposed && !string.IsNullOrEmpty(_previousStatus))
                _status.Text = _previousStatus;
        }
    }
}
