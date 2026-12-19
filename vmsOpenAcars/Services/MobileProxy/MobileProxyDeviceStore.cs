using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Persistencia de los dispositivos emparejados. El servidor guarda **solo el hash SHA-256**
    /// del `device_token`; el token en claro solo existe en la respuesta de `/pair` y en el móvil.
    /// Revocar es borrar la entrada: a partir de ese momento el bearer no autentica nada.
    /// </summary>
    internal sealed class MobileProxyDeviceStore
    {
        private readonly string _path;
        private readonly object _gate = new object();
        private List<MobilePairedDevice> _devices;

        internal MobileProxyDeviceStore(string path)
        {
            _path = path;
            _devices = Load();
        }

        internal IList<MobilePairedDevice> Devices
        {
            get
            {
                lock (_gate)
                {
                    var copy = new List<MobilePairedDevice>(_devices.Count);
                    foreach (MobilePairedDevice d in _devices)
                    {
                        copy.Add(new MobilePairedDevice
                        {
                            DeviceId = d.DeviceId,
                            Name = d.Name,
                            TokenHash = d.TokenHash,
                            CreatedUtc = d.CreatedUtc
                        });
                    }
                    return copy;
                }
            }
        }

        /// <summary>Registra un dispositivo y devuelve su token en claro por `out`.</summary>
        internal MobilePairedDevice Register(string deviceName, DateTime createdUtc, out string deviceToken)
        {
            deviceToken = MobileProxySecurity.NewToken("d3", 32);
            var device = new MobilePairedDevice
            {
                DeviceId = MobileProxySecurity.NewDeviceId(),
                Name = string.IsNullOrWhiteSpace(deviceName) ? "Android" : deviceName.Trim(),
                TokenHash = MobileProxySecurity.Sha256Hex(deviceToken),
                CreatedUtc = MobileTime.Utc(createdUtc)
            };

            lock (_gate)
            {
                _devices.Add(device);
                Save();
            }
            return device;
        }

        /// <summary>El dispositivo dueño del bearer, o `null` si no existe o fue revocado.</summary>
        internal MobilePairedDevice FindByToken(string token)
        {
            if (string.IsNullOrEmpty(token)) return null;
            lock (_gate)
            {
                foreach (MobilePairedDevice d in _devices)
                {
                    if (MobileProxySecurity.TokenMatchesHash(token, d.TokenHash))
                        return d;
                }
            }
            return null;
        }

        internal bool Revoke(string deviceId)
        {
            if (string.IsNullOrWhiteSpace(deviceId)) return false;
            lock (_gate)
            {
                int removed = _devices.RemoveAll(d =>
                    string.Equals(d.DeviceId, deviceId, StringComparison.Ordinal));
                if (removed == 0) return false;
                Save();
                return true;
            }
        }

        private List<MobilePairedDevice> Load()
        {
            try
            {
                if (!File.Exists(_path)) return new List<MobilePairedDevice>();
                string json = File.ReadAllText(_path);
                var list = JsonConvert.DeserializeObject<List<MobilePairedDevice>>(json);
                return list ?? new List<MobilePairedDevice>();
            }
            catch
            {
                // Un fichero corrupto no deja el proxy inservible: se empieza sin dispositivos y
                // el piloto vuelve a emparejar. No se propaga el error al arranque.
                return new List<MobilePairedDevice>();
            }
        }

        private void Save()
        {
            try
            {
                AtomicFile.WriteAllText(_path, JsonConvert.SerializeObject(_devices, Formatting.Indented));
            }
            catch
            {
                // Si no se puede escribir, el emparejamiento vale para esta sesión; no se rompe el
                // vuelo ni la UI. El piloto lo notará al reiniciar y volverá a emparejar.
            }
        }
    }
}
