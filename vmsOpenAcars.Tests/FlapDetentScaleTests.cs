using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **La escala de flaps del panel depende del avión.** Estos tests fijan las etiquetas cortas y los
    /// finales de banda de las cuatro familias que el cliente modela, y que una familia desconocida no
    /// inventa una escala: el panel pinta entonces solo el porcentaje.
    /// </summary>
    [TestClass]
    public class FlapDetentScaleTests
    {
        [TestMethod]
        public void A320_EscalaConf()
        {
            CollectionAssert.AreEqual(new[] { "0", "1+F", "2", "3", "FULL" },
                FlapSetting.DetentLabels("A20N"));
            CollectionAssert.AreEqual(new[] { "0", "1+F", "2", "3", "FULL" },
                FlapSetting.DetentLabels("A320"));
        }

        [TestMethod]
        public void B737_EtiquetasBoeing()
        {
            CollectionAssert.AreEqual(new[] { "UP", "1", "2", "5", "10", "15", "25", "30", "40" },
                FlapSetting.DetentLabels("B738"));
            CollectionAssert.AreEqual(new[] { "UP", "1", "2", "5", "10", "15", "25", "30", "40" },
                FlapSetting.DetentLabels("B737"));
        }

        [TestMethod]
        public void B777_Tiene15_Y_B747_Tiene10()
        {
            CollectionAssert.AreEqual(new[] { "UP", "1", "5", "15", "20", "25", "30" },
                FlapSetting.DetentLabels("B777"));
            CollectionAssert.AreEqual(new[] { "UP", "1", "5", "15", "20", "25", "30" },
                FlapSetting.DetentLabels("B77F"));
            CollectionAssert.AreEqual(new[] { "UP", "1", "5", "10", "20", "25", "30" },
                FlapSetting.DetentLabels("B747"));
        }

        [TestMethod]
        public void ElUltimoFinalDeBanda_EsUno()
        {
            foreach (string fam in new[] { "A20N", "B738", "B747", "B777" })
            {
                double[] ends = FlapSetting.DetentEnds(fam);
                Assert.IsNotNull(ends, fam);
                Assert.AreEqual(1.0, ends[ends.Length - 1], 0.0001, fam + ": la banda FULL acaba en 100 %");
                for (int i = 1; i < ends.Length; i++)
                    Assert.IsTrue(ends[i] > ends[i - 1], fam + ": las bandas van en orden");
            }
        }

        [TestMethod]
        public void FamiliaDesconocida_NoInventaEscala()
        {
            Assert.IsNull(FlapSetting.DetentLabels("XXXX"));
            Assert.IsNull(FlapSetting.DetentEnds("XXXX"));
            Assert.IsNull(FlapSetting.DetentLabels(""));
        }
    }
}