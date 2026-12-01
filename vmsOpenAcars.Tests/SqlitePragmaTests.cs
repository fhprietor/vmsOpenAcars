using System;
using System.Data.SQLite;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Services;

namespace vmsOpenACars.Tests
{
    /// <summary>
    /// **SQLite sin bloqueos silenciosos** (1.0.8). `LandingLogService` abría con
    /// `Data Source=…;Version=3;` —sin `busy_timeout` ni WAL—; el segundo proceso recibía
    /// `database is locked`, `SaveFlight` lo tragaba en un `catch` mudo y el aterrizaje se perdía sin
    /// que el piloto viera nada. La base es temporal y se borra al terminar.
    ///
    /// Lo que se fija: tras abrir con <see cref="SqlitePragma"/>, `PRAGMA journal_mode` dice `wal` y
    /// `PRAGMA busy_timeout` dice **5000 ms**. Y si el motor no puede activar WAL (memoria, unidad de
    /// red) **no lanza**: devuelve el modo que tenga y la aplicación sigue.
    /// </summary>
    [TestClass]
    public class SqlitePragmaTests
    {
        private string _dbPath;

        [TestInitialize]
        public void CrearRuta()
        {
            SqlitePragma.ResetForTests();
            _dbPath = Path.Combine(Path.GetTempPath(),
                                   "vmsopenacars_pragma_" + Guid.NewGuid().ToString("N") + ".sqlite");
        }

        [TestCleanup]
        public void BorrarBase()
        {
            SqlitePragma.ResetForTests();
            foreach (string sufijo in new[] { "", "-wal", "-shm" })
            {
                try { if (File.Exists(_dbPath + sufijo)) File.Delete(_dbPath + sufijo); }
                catch { /* temporal */ }
            }
        }

        private static object Leer(SQLiteConnection conn, string sql)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                return cmd.ExecuteScalar();
            }
        }

        [TestMethod]
        public void AlAbrir_QuedaWalYBusyTimeoutDeCincoSegundos()
        {
            using (var conn = SqlitePragma.Open(_dbPath))
            {
                Assert.AreEqual("wal", Convert.ToString(Leer(conn, "PRAGMA journal_mode;")),
                    "el journal debe ser WAL tras la primera apertura");
                Assert.AreEqual(5000, Convert.ToInt32(Leer(conn, "PRAGMA busy_timeout;")),
                    "el segundo escritor debe esperar 5 s, no fallar al instante");
            }

            // WAL es persistente en el fichero: una segunda conexión lo sigue viendo. El
            // busy_timeout se vuelve a aplicar porque es por conexión.
            using (var conn = SqlitePragma.Open(_dbPath))
            {
                Assert.AreEqual("wal", Convert.ToString(Leer(conn, "PRAGMA journal_mode;")));
                Assert.AreEqual(5000, Convert.ToInt32(Leer(conn, "PRAGMA busy_timeout;")));
            }
        }

        [TestMethod]
        public void LandingLogService_AbreLaBaseEnWal()
        {
            // Prueba el cableado real, no solo el helper: el servicio se construye y su primera
            // apertura deja el fichero en WAL.
            new LandingLogService(_dbPath);

            using (var conn = new SQLiteConnection($"Data Source={_dbPath};Version=3;"))
            {
                conn.Open();
                Assert.AreEqual("wal", Convert.ToString(Leer(conn, "PRAGMA journal_mode;")),
                    "LandingLogService tiene que abrir con SqlitePragma");
            }
        }

        [TestMethod]
        public void SiElMotorNoPuedeActivarWal_NoLanzaYDevuelveSuModo()
        {
            // `:memory:` no admite WAL: devuelve "memory". Lo importante es que Apply no propague
            // la excepción y la base siga siendo utilizable, como en una unidad de red.
            using (var conn = new SQLiteConnection("Data Source=:memory:;Version=3;"))
            {
                conn.Open();
                SqlitePragma.Apply(conn, ":memory:");

                object modo = Leer(conn, "PRAGMA journal_mode;");
                Assert.IsNotNull(modo);
                Assert.AreNotEqual("wal", Convert.ToString(modo).ToLowerInvariant());
                Assert.AreEqual(5000, Convert.ToInt32(Leer(conn, "PRAGMA busy_timeout;")));
            }
        }
    }
}
