using System;
using System.Threading;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// Una sola instancia del ACARS **por sesión de Windows**.
    ///
    /// Por qué (1.0.8): dos instancias leen el mismo FSUIPC, detectan el mismo toque y filean cada una
    /// su PIREP del mismo vuelo; además las dos pintan su OSD y hablan a la vez, y la segunda puede
    /// sorprender al escritor del `.config` justo en el hueco en el que el fichero no existe (ver
    /// <see cref="AtomicFile"/>). El nombre lleva el prefijo `Local\`: el mutex queda en la **sesión**
    /// del usuario, así que dos pilotos con cuentas distintas en el mismo PC pueden seguir volando a
    /// la vez.
    ///
    /// No hay que liberarlo antes de tiempo: Windows lo suelta al morir el proceso y con él se evita
    /// que un cierre a medias deje el ACARS bloqueado para siempre. <see cref="Release"/> existe para
    /// el test y para el cierre ordenado de `Program.Main`.
    /// </summary>
    internal sealed class SingleInstance : IDisposable
    {
        /// <summary>Nombre del mutex. `Local\` = por sesión de usuario, no por máquina.</summary>
        internal const string MutexName = @"Local\vmsOpenACars.instance";

        /// <summary>Evento con el que la segunda instancia despierta a la que ya está abierta.</summary>
        internal const string ActivationEventName = @"Local\vmsOpenACars.activate";

        private readonly string _name;
        private Mutex _mutex;
        private bool _held;

        internal SingleInstance() : this(MutexName) { }

        /// <summary>
        /// El nombre es un parámetro para que el test pueda usar uno propio sin pelearse con una
        /// instancia real del cliente abierta en la máquina. En producción siempre es
        /// <see cref="MutexName"/>.
        /// </summary>
        internal SingleInstance(string name)
        {
            _name = string.IsNullOrWhiteSpace(name) ? MutexName : name;
        }

        /// <summary>
        /// Intenta quedarse con el mutex durante <paramref name="wait"/>. Devuelve `true` si esta
        /// instancia puede arrancar (es decir, si adquirió el mutex) y deja en
        /// <paramref name="acquired"/> el hecho de tenerlo. **Nunca lanza**: si el mutex no se puede
        /// crear (permisos, nombre inválido), devuelve `false` con `acquired=false` y deja que el
        /// llamador decida el *fail-open* —nunca dejar al piloto sin aplicación—.
        ///
        /// `AbandonedMutexException` se trata como **adquirido**: el proceso anterior murió sin
        /// liberar (un cuelgue, un `Task Manager`), y el mutex pasa a ser nuestro. Sin esta rama una
        /// muerte sucia bloquearía todos los arranques siguientes.
        /// </summary>
        internal bool TryAcquire(TimeSpan wait, out bool acquired)
        {
            acquired = false;

            if (_held)
            {
                acquired = true;
                return true;
            }

            try
            {
                if (_mutex == null) _mutex = new Mutex(false, _name);

                bool got;
                try
                {
                    got = wait <= TimeSpan.Zero ? _mutex.WaitOne(0) : _mutex.WaitOne(wait);
                }
                catch (AbandonedMutexException)
                {
                    // El dueño anterior murió sin Release: WaitOne nos lo entrega a nosotros.
                    got = true;
                }

                if (!got) return false;

                _held = true;
                acquired = true;
                return true;
            }
            catch
            {
                // Sin mutex no se puede distinguir «ya hay otra instancia» de «no me dejaron
                // crearlo»; el llamador hará fail-open y la aplicación arranca igual.
                return false;
            }
        }

        /// <summary>Suelta el mutex. Solo tiene efecto si esta instancia lo adquirió.</summary>
        internal void Release()
        {
            if (!_held) return;
            _held = false;
            try { _mutex?.ReleaseMutex(); } catch { /* ya no era nuestro: no hay nada que hacer */ }
        }

        public void Dispose()
        {
            Release();
            try { _mutex?.Dispose(); } catch { /* mejor esfuerzo */ }
            _mutex = null;
        }

        /// <summary>
        /// Crea el evento de activación que escucha la primera instancia. Se llama **después** de
        /// adquirir el mutex; el segundo proceso lo abre con <see cref="SignalExistingInstance"/>.
        /// Devuelve `null` si Windows no lo permite: el ACARS sigue arrancando sin aviso.
        /// </summary>
        internal static EventWaitHandle CreateActivationEvent()
        {
            try
            {
                return new EventWaitHandle(false, EventResetMode.AutoReset, ActivationEventName);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Avisa a la instancia que ya está abierta para que se traiga al frente. Si el evento no
        /// existe todavía (la primera aún está construyendo la ventana) no se hace nada: el proceso
        /// nuevo se va igual y el ACARS existente sigue donde estaba.
        /// </summary>
        internal static void SignalExistingInstance()
        {
            try
            {
                using (EventWaitHandle handle = EventWaitHandle.OpenExisting(ActivationEventName))
                    handle.Set();
            }
            catch
            {
                // Sin evento, sin aviso. Salir de la segunda instancia no depende de esto.
            }
        }
    }

    /// <summary>
    /// Los dos plazos del arranque, separados del mutex para poder probarlos sin abrir ventanas.
    ///
    /// La espera **corta** (1,5 s) es la del doble clic normal: si en ese tiempo no se consigue el
    /// mutex, hay otra instancia viva, se la activa y se sale.
    ///
    /// La espera **larga** (15 s) es la del reinicio de Ajustes. `SettingsForm` arranca el proceso
    /// nuevo **antes** de hacer `Environment.Exit(0)`, así que durante un instante el viejo todavía
    /// tiene el mutex: un «si ya existe, me voy» inmediato mataría el guardado y el piloto volvería a
    /// la ventana anterior sin que sus cambios se aplicaran. Si aun así se agota el plazo, se arranca
    /// igual (*fail-open*): es peor perder la configuración que quedarse sin ACARS.
    /// </summary>
    internal static class SingleInstancePolicy
    {
        internal static readonly TimeSpan NormalWait = TimeSpan.FromMilliseconds(1500);
        internal static readonly TimeSpan RestartWait = TimeSpan.FromSeconds(15);

        /// <summary>Cuánto esperar según cómo se haya lanzado este proceso.</summary>
        internal static TimeSpan WaitFor(bool restart)
        {
            return restart ? RestartWait : NormalWait;
        }

        /// <summary>
        /// Si el proceso debe arrancar aunque no haya conseguido el mutex. Solo el reinicio de
        /// Ajustes es *fail-open*; el doble clic normal activa la instancia existente y se va.
        /// </summary>
        internal static bool ShouldStartAnyway(bool acquired, bool restart)
        {
            return acquired || restart;
        }

        /// <summary>Si hay que avisar a la instancia que ya está abierta y salir.</summary>
        internal static bool ShouldActivateExisting(bool acquired, bool restart)
        {
            return !acquired && !restart;
        }
    }
}
