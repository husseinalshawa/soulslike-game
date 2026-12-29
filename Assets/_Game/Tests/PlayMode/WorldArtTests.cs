using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SoulsGame.Core;
using SoulsGame.Story;
using SoulsGame.Visuals;
using SoulsGame.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulsGame.Tests
{
    // تحرس جمال العالم من أن يكسر اللعب: التفاصيل لا تسد طريقاً ولا حلبة،
    // ولكل منطقة قمرها، والكتالوج كامل.
    public class WorldArtTests
    {
        [Test]
        public void Library_HasTheWholeWorldKit()
        {
            var art = ArtLibrary.Load();
            Assert.IsNotNull(art.kit, "شغّل Tools/SoulsGame/5");
            Assert.AreEqual(47, art.kit.transform.childCount);
            foreach (var m in new[] { art.groundLayers, art.grass, art.water, art.nightSky, art.farSilhouette, art.kitStone, art.kitMossy, art.kitWood, art.caveRock })
            {
                Assert.IsNotNull(m);
                Assert.IsTrue(m.shader.name.StartsWith("SoulsGame/") && m.shader.isSupported, m.name);
            }
            Assert.IsTrue(art.grass.enableInstancing);
            Assert.AreEqual(7, art.groundAlbedo.Count(t => t != null));
            Assert.AreEqual(7, art.groundNormal.Count(t => t != null));
            foreach (var r in art.kit.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var m in r.sharedMaterials) Assert.IsTrue(m != null && m.shader.name.StartsWith("SoulsGame/"), r.name);
        }

        [Test]
        public void EveryBossGround_HasItsOwnMoon()
        {
            var moons = new HashSet<string>();
            foreach (var g in GameBootstrap.BossGrounds) moons.Add(SkyMoods.Mood(SkyMoods.IndexAt(g, -1)).name);
            Assert.AreEqual(GameBootstrap.BossGrounds.Length, moons.Count, string.Join(",", moons));
            Assert.IsFalse(moons.Contains(SkyMoods.Plain.name));
            Assert.AreEqual(-1, SkyMoods.IndexAt(new Vector3(0f, 0f, -12f), -1), "البداية تحت القمر الأحمر");
            Assert.Greater(SkyMoods.Plain.moon.r, SkyMoods.Plain.moon.g * 3f);
        }

        [Test]
        public void RegionBorder_DoesNotFlicker()
        {
            var r = SkyMoods.Regions[7];
            var edge = r.center + Vector3.right * (r.radius + 3f);
            Assert.AreNotEqual(7, SkyMoods.IndexAt(edge, -1));
            Assert.AreEqual(7, SkyMoods.IndexAt(edge, 7));
        }

        [Test]
        public void Roads_AreClearOfGrass_AndLeadToEveryBoss()
        {
            foreach (var g in GameBootstrap.BossGrounds)
            {
                float best = GroundMap.Roads.SelectMany(p => p).Min(p => Vector2.Distance(p, new Vector2(g.x, g.z)));
                Assert.Less(best, 22f, "لا طريق إلى " + g);
            }
            Assert.AreEqual(1f, GroundMap.Path(-138f, 20f), 0.01f);
            int road = 0;
            for (float x = -180f; x < 180f; x += 3f)
                for (float z = -180f; z < 180f; z += 3f)
                    if (GroundMap.Path(x, z) > 0.99f) { road++; Assert.Less(GroundMap.Grass(x, z), 0.02f); }
            Assert.Greater(road, 200);
        }

        [UnityTest]
        public IEnumerator Details_BlockNoRoad_NoArena_AndNoActor()
        {
            var game = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            yield return null;
            var details = WorldDetails.Build(ArtLibrary.Load(), game);
            Assert.Greater(details.Placed, 1200);
            StageDirector.Install(game, CharacterCatalog.Load());
            yield return null;
            Physics.SyncTransforms();

            var blocked = new List<string>();
            void Check(float x, float z, float r, string where)
            {
                var p = new Vector3(x, WorldHeightmap.GetHeight(x, z) + 1.3f, z);
                foreach (var c in Physics.OverlapSphere(p, r, ~0, QueryTriggerInteraction.Ignore))
                    if (IsDetail(c.transform)) blocked.Add($"{where} ({x:F0},{z:F0}) {c.name}");
            }
            for (int i = 0; i < GroundMap.Roads.Length; i++)
                for (int k = 1; k < GroundMap.Roads[i].Length; k++)
                    for (float t = 0f; t <= 1f; t += 0.02f)
                    {
                        var p = Vector2.Lerp(GroundMap.Roads[i][k - 1], GroundMap.Roads[i][k], t);
                        // محور الطريق المرسوم متموج: نتبع أقرب نقطة عليه
                        p = GroundMap.SnapToRoad(p);
                        Check(p.x, p.y, 0.6f, "طريق " + i);
                    }
            foreach (var g in GameBootstrap.BossGrounds)
                for (float a = 0f; a < 6.28f; a += 0.4f)
                    for (float d = 0f; d < 12f; d += 2f) Check(g.x + Mathf.Cos(a) * d, g.z + Mathf.Sin(a) * d, 0.6f, "حلبة");
            foreach (var e in game.AllEnemies) Check(e.transform.position.x, e.transform.position.z, 1f, "عدو");
            foreach (var w in GameBootstrap.WeaponSpots) Check(w.x, w.z, 0.6f, "سلاح");
            Check(0f, -12f, 1.5f, "البداية");
            Assert.IsEmpty(blocked, string.Join("\n", blocked.Distinct().Take(25)));
        }

        [UnityTest]
        public IEnumerator Sky_ChangesMoonByRegion_ThenTurnsToDawn()
        {
            var game = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            yield return null;
            var sky = SkyDirector.Install(game, ArtLibrary.Load());
            Assert.AreEqual("BloodMoon", sky.Now.name);
            game.Player.GetComponent<CharacterController>().enabled = false;
            game.Player.enabled = false;
            game.Player.GetComponent<SoulsGame.Player.PlayerMotor>().enabled = false;
            game.Player.transform.position = WorldBuilder.OnGround(GameBootstrap.BossGrounds[3].x, GameBootstrap.BossGrounds[3].z, 1.1f);
            sky.Snap();
            Assert.AreEqual("DrownedTeal", sky.Now.name);
            Assert.AreEqual(1f, sky.Rain, 0.01f, "المستنقع ممطر");
            yield return null;
            Assert.AreEqual("DrownedTeal", sky.Now.name);
            game.Loop.Story.Set(StoryFlag.AshPlaced);
            yield return null;
            sky.Snap();
            Assert.AreEqual("Dawn", sky.Now.name, "بعد نار المذبح يطلع الفجر");
        }

        private static bool IsDetail(Transform t)
        {
            for (; t != null; t = t.parent) if (t.name == "WorldDetails" || t.name == "StatueBlock") return true;
            return false;
        }

        [UnityTearDown]
        public IEnumerator Clean()
        {
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (!root.name.Contains("tests runner")) Object.DestroyImmediate(root);
            yield return null;
        }
    }
}
