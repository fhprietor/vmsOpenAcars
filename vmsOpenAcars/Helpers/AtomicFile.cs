using System;
using System.IO;
using System.Text;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// Escritura **atómica** de un fichero: o queda el contenido viejo entero, o el nuevo entero;
    /// nunca un hueco en el que el fichero no exista.
    ///
    /// Por qué (1.0.8): el patrón que había en `ConfigFileWriter` y en `ApiKeyStore` era
    /// `WriteAllText(temp)` → **`File.Delete(destino)`** → `File.Move(temp, destino)`. Entre el
    /// `Delete` y el `Move` el `.config` **no existe**, y `ConfigBootstrap.InstallIfMissing` copia la
    /// plantilla justo cuando no hay config: si otra instancia guardaba Ajustes en ese hueco, la que
    /// arrancaba le plantaba `App.Release.config` encima y el piloto perdía URL, aerolínea y claves.
    /// Lo mismo con `api_key.bin`.
    ///
    /// `File.Replace` sustituye el destino **en una sola operación** del sistema de ficheros —el
    /// fichero nunca falta— y además conserva la identidad del destino. `File.Move` se usa solo
    /// cuando el destino todavía no existe. El temporal se escribe en la **misma carpeta** que el
    /// destino: `File.Replace` no cruza volúmenes.
    /// </summary>
    internal static class AtomicFile
    {
        internal static void WriteAllText(string path, string contents)
        {
            WriteAllText(path, contents, new UTF8Encoding(false));
        }

        internal static void WriteAllText(string path, string contents, Encoding encoding)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            Write(path, temp => File.WriteAllText(temp, contents ?? string.Empty, encoding));
        }

        internal static void WriteAllBytes(string path, byte[] bytes)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            Write(path, temp => File.WriteAllBytes(temp, bytes ?? new byte[0]));
        }

        private static void Write(string path, Action<string> writeTemp)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            string temp = path + ".tmp";
            try
            {
                writeTemp(temp);

                if (File.Exists(path))
                {
                    // Reemplazo atómico: el destino no desaparece ni un instante.
                    File.Replace(temp, path, null);
                }
                else
                {
                    File.Move(temp, path);
                }
            }
            catch
            {
                // Si el reemplazo falló, el `.tmp` no debe quedarse al lado del fichero bueno.
                try { if (File.Exists(temp)) File.Delete(temp); } catch { /* mejor esfuerzo */ }
                throw;
            }
        }
    }
}
