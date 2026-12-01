using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.IO;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// Apertura de SQLite con **`busy_timeout` de 5 s** y **WAL**.
    ///
    /// Por qué (1.0.8): `LandingLogService` abría con `Data Source=…;Version=3;` y sin `busy_timeout`
    /// ni WAL; la segunda instancia del ACARS recibía `database is locked` al guardar el aterrizaje y
    /// `SaveFlight` se lo tragaba en un `catch` mudo (línea 400). El piloto perdía el registro del
    /// toque **sin ver nada**. Con dos procesos (o con una lectura del LOGBOOK mientras se escribe)
    /// el segundo escritor espera hasta 5 s en vez de fallar al instante.
    ///
    /// `busy_timeout` es **por conexión** y se aplica en cada apertura. `journal_mode=WAL` es
    /// **persistente en el fichero**, así que se pide **una vez por ruta** y se guarda en memoria.
    /// El modo que devuelve el PRAGMA es el que manda: en una unidad de red o sincronizada (OneDrive,
    /// carpeta del simulador compartida) SQLite puede rechazar WAL; aquí **no se lanza**, la
    /// aplicación sigue con `delete` y el registro se guarda igual. La base no se puede volver
    /// inutilizable por intentar activar un modo que el sistema de ficheros no soporta.
    ///
    /// La cadena lleva `BusyTimeout=5000` (System.Data.SQLite **1.0.119 lo acepta**, comprobado
    /// abriendo una conexión y leyendo `PRAGMA busy_timeout`) y además se reafirma con
    /// `PRAGMA busy_timeout=5000` en cada apertura, que funciona en cualquier versión y deja el
    /// valor consultable por el test.
    /// </summary>
    internal static class SqlitePragma
    {
        internal const int BusyTimeoutMs = 5000;

        private static readonly object Gate = new object();
        private static readonly HashSet<string> WalConfigured =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Abre la conexión y le aplica los pragmas. No lanza por culpa de un PRAGMA.</summary>
        internal static SQLiteConnection Open(string dbPath, bool pooling = false)
        {
            string connectionString = $"Data Source={dbPath};Version=3;BusyTimeout={BusyTimeoutMs};"
                                      + (pooling ? "Pooling=True;" : "");

            var conn = new SQLiteConnection(connectionString);
            conn.Open();

            try { Apply(conn, dbPath); }
            catch
            {
                // Un PRAGMA que no se puede aplicar no puede impedir usar la base: se sigue con lo
                // que haya (la conexión ya está abierta).
            }

            return conn;
        }

        /// <summary>
        /// Aplica los dos pragmas a una conexión ya abierta. `busy_timeout` en cada conexión; WAL una
        /// vez por ruta. Público para el test, que comprueba el valor devuelto por SQLite.
        /// </summary>
        internal static void Apply(SQLiteConnection conn, string dbPath)
        {
            if (conn == null || conn.State != ConnectionState.Open) return;

            Exec(conn, "PRAGMA busy_timeout=" + BusyTimeoutMs.ToString(CultureInfo.InvariantCulture) + ";");

            if (string.IsNullOrWhiteSpace(dbPath)) return;

            string key;
            try { key = Path.GetFullPath(dbPath); }
            catch { key = dbPath; }

            bool first;
            lock (Gate) { first = WalConfigured.Add(key); }
            if (!first) return;

            try
            {
                using (var cmd = conn.CreateCommand())
                {
                    // Devuelve el modo resultante ("wal", "delete", "memory"…). Si la unidad lo
                    // rechaza, SQLite devuelve el que tenga y aquí no se hace nada más.
                    cmd.CommandText = "PRAGMA journal_mode=WAL;";
                    cmd.ExecuteScalar();
                }
            }
            catch
            {
                // Red/sincronizada: se sigue con el modo que ya tuviera el fichero.
            }
        }

        private static void Exec(SQLiteConnection conn, string sql)
        {
            try
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = sql;
                    cmd.ExecuteNonQuery();
                }
            }
            catch
            {
                // Igual que arriba: un pragma no es motivo para tumbar el guardado.
            }
        }

        /// <summary>Solo para los tests: olvida qué ficheros ya pidieron WAL.</summary>
        internal static void ResetForTests()
        {
            lock (Gate) WalConfigured.Clear();
        }
    }
}
