using NUnit.Framework;
using SoulsGame.Data;
using SoulsGame.World;
using UnityEngine;

namespace SoulsGame.Tests
{
    public class ChapelWorldTests
    {
        [Test]
        public void Marsh_FlatSunkenBasin_AtFloorHeight()
        {
            Vector3 c = WorldHeightmap.MarshCenter;
            Assert.AreEqual(WorldHeightmap.MarshFloorY, WorldHeightmap.GetHeight(c.x, c.z), 0.001f,
                "مركز المستنقع عند أرضية الحوض");
            Assert.AreEqual(WorldHeightmap.MarshFloorY, WorldHeightmap.GetHeight(c.x + 10f, c.z), 0.001f,
                "الحوض مسطح داخل نصف القطر (أرضية الكنيسة)");
            Assert.AreEqual(35f, WorldHeightmap.MarshRadius);
        }

        [Test]
        public void Marsh_WaterBetweenFloorAndRim()
        {
            Assert.Greater(WorldHeightmap.MarshWaterY, WorldHeightmap.MarshFloorY,
                "الماء فوق الأرضية");
            Assert.Less(WorldHeightmap.MarshWaterY,
                WorldHeightmap.MarshFloorY + WorldHeightmap.MarshDepth,
                "الماء تحت حافة الحوض");
        }

        [Test]
        public void Scatter_ExcludesMarshCircle()
        {
            var items = WorldScatter.Generate(new Vector3[0], new float[0]);
            float limit = WorldHeightmap.MarshRadius + 4f;
            foreach (var item in items)
            {
                float dx = item.Position.x - WorldHeightmap.MarshCenter.x;
                float dz = item.Position.z - WorldHeightmap.MarshCenter.z;
                Assert.Greater(dx * dx + dz * dz, limit * limit,
                    "لا نثر داخل المستنقع — الكنيسة تحتاج أرضاً خالية");
            }
        }

        [Test]
        public void Crypt_GeometryPinned()
        {
            var theme = ScriptableObject.CreateInstance<WorldTheme>();
            var parent = new GameObject("CryptParent");

            var crypt = WorldBuilder.BuildCrypt(parent.transform, theme);

            float floorY = WorldBuilder.CryptFloorY;
            Assert.AreEqual(WorldHeightmap.MarshFloorY - 10f, floorY, 0.001f,
                "أرضية السرداب 10م تحت أرضية المستنقع");

            Assert.AreEqual(new Vector3(120f, floorY + 1.8f, 140f), crypt.BossSpawn);
            Assert.AreEqual(new Vector3(120f, floorY + 1.1f, 116f), crypt.GracePosition,
                "راحة إعادة المحاولة أسفل السلم");
            Assert.AreEqual(94f, crypt.SealPosition.z, 0.001f, "الختم خلف المذبح");
            Assert.AreEqual(121.5f, crypt.GateCenter.z, 0.001f, "بوابة الضباب على مدخل القاعة");
            Assert.AreEqual(2, crypt.GuardPositions.Length);
            Assert.AreEqual(new Vector3(116f, floorY + 1.1f, 120f), crypt.GuardPositions[0]);
            Assert.AreEqual(new Vector3(124f, floorY + 1.1f, 122f), crypt.GuardPositions[1]);
            Assert.IsNotNull(crypt.Seal, "كتلة الختم موجودة");
            Assert.IsTrue(crypt.Seal.activeSelf, "ومفعلة قبل الخاتمة");
        }

        [Test]
        public void Crypt_FourFallenBells()
        {
            var theme = ScriptableObject.CreateInstance<WorldTheme>();
            var parent = new GameObject("CryptParent2");

            WorldBuilder.BuildCrypt(parent.transform, theme);

            int bells = 0;
            for (int i = 0; i < parent.transform.childCount; i++)
                if (parent.transform.GetChild(i).gameObject.name.StartsWith("FallenBell"))
                    bells++;
            Assert.AreEqual(4, bells, "أربعة أجراس برونزية ساقطة في القاعة");
        }

        [Test]
        public void BuildChapel_ReturnsAltarAndWater()
        {
            var theme = ScriptableObject.CreateInstance<WorldTheme>();
            var parent = new GameObject("ChapelParent");

            var result = WorldBuilder.BuildChapel(parent.transform, theme);

            Assert.AreEqual(120f, result.AltarPosition.x, 0.001f);
            Assert.AreEqual(90f, result.AltarPosition.z, 0.001f, "المذبح في الصدر الشمالي");
            Assert.Greater(result.AltarPosition.y, WorldHeightmap.MarshFloorY,
                "المذبح فوق أرضية الحوض");
            Assert.IsNotNull(result.WaterPlane, "سطح الماء بُني");
            Assert.AreEqual(WorldHeightmap.MarshWaterY, result.WaterPlane.transform.position.y, 0.001f);
        }
    }
}
