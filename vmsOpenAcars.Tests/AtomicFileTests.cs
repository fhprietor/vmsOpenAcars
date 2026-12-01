using System;
using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenACars.Tests
{
    /// <summary>
    /// **Escrituras atómicas** (1.0.8). El patrón viejo era `WriteAllText(temp)` → `File.Delete(destino)`
    /// → `File.Move(temp, destino)`: entre el `Delete` y el `Move` **el fichero no existía**, y
    /// `ConfigBootstrap.InstallIfMissing` copia la plantilla justo cuando no hay config. Si otra
    /// instancia guardaba Ajustes en ese hueco, se quedaba sin URL, aerolínea y claves.
    ///
    /// Aquí se comprueban las dos ramas de <see cref="AtomicFile"/>: destino nuevo (`Move`) y destino
    /// existente (`File.Replace`), y que **no quede `.tmp`** ni contenido viejo a medias.
    /// </summary>
    [TestClass]
    public class AtomicFileTests
    {
        private string _dir;

        [TestInitialize]
        public void CrearCarpeta()
        {
            _dir = Path.Combine(Path.GetTempPath(), "vmsacars-atomic-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TestCleanup]
        public void BorrarCarpeta()
        {
            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
            catch { /* temporal */ }
        }

        private string Ruta(string nombre) { return Path.Combine(_dir, nombre); }

        [TestMethod]
        public void DestinoQueNoExiste_SeCreaConElContenidoNuevo()
        {
            string path = Ruta("nuevo.txt");

            AtomicFile.WriteAllText(path, "contenido nuevo");

            Assert.IsTrue(File.Exists(path));
            Assert.AreEqual("contenido nuevo", File.ReadAllText(path));
            Assert.IsFalse(File.Exists(path + ".tmp"), "el temporal se consume al mover");
        }

        [TestMethod]
        public void DestinoQueExiste_SeReemplazaSinDejarTemporalNiRestosDelViejo()
        {
            string path = Ruta("config.txt");
            File.WriteAllText(path, "contenido viejo que no puede sobrevivir");

            AtomicFile.WriteAllText(path, "nuevo");

            Assert.AreEqual("nuevo", File.ReadAllText(path));
            Assert.IsFalse(File.Exists(path + ".tmp"), "no puede quedar un .tmp al lado del bueno");
            Assert.AreEqual(1, Directory.GetFiles(_dir).Length,
                "en la carpeta solo debe quedar el destino: ni temporal ni copia de seguridad");
        }

        [TestMethod]
        public void Bytes_ReemplazanElFicheroExistenteYNoQuedaTemporal()
        {
            string path = Ruta("api_key.bin");
            File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4, 5, 6 });

            byte[] nuevo = Encoding.UTF8.GetBytes("clave cifrada nueva");
            AtomicFile.WriteAllBytes(path, nuevo);

            CollectionAssert.AreEqual(nuevo, File.ReadAllBytes(path));
            Assert.IsFalse(File.Exists(path + ".tmp"));
        }

        [TestMethod]
        public void TextoConAcentos_SeEscribeEnUtf8SinBom()
        {
            string path = Ruta("config2.txt");

            AtomicFile.WriteAllText(path, "aerolínea");

            byte[] bytes = File.ReadAllBytes(path);
            Assert.AreEqual((byte)'a', bytes[0], "UTF-8 sin BOM: el .config no lleva marca al principio");
            Assert.AreEqual("aerolínea", File.ReadAllText(path, new UTF8Encoding(false)));
        }
    }
}
