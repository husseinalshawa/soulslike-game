using System.Collections.Generic;
using NUnit.Framework;
using SoulsGame.World;
using UnityEngine;

namespace SoulsGame.Tests
{
    // المرحلة 9-1: مخطط غابة الرماد وبرج الجرس — مواضع خالصة قبل أي بناء.
    public class AshForestTests
    {
        private static float Flat(Vector3 a, Vector3 b) =>
            Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        [Test]
        public void Trees_AreDense_AndTheSameEveryRun()
        {
            var first = AshForest.Trees();
            var second = AshForest.Trees();
            Assert.GreaterOrEqual(first.Count, 170, "غابة لا بستان");
            Assert.AreEqual(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++)
                Assert.AreEqual(first[i].Position, second[i].Position);
        }

        [Test]
        public void EveryTrail_StoneAndEnemySpot_IsClearOfTrees()
        {
            var trees = AshForest.Trees();
            foreach (var trail in AshForest.Trails)
                for (int i = 0; i + 1 < trail.Length; i++)
                    for (float t = 0f; t <= 1f; t += 0.05f)
                    {
                        Vector3 p = trail[i] + (trail[i + 1] - trail[i]) * t;
                        foreach (var tree in trees)
                            Assert.GreaterOrEqual(Flat(tree.Position, p), 2f, $"شجرة تسد الطريق عند {p}");
                    }
            var spots = new List<Vector3>(AshForest.StoneSpots) { AshForest.GraceSpot };
            spots.AddRange(AshForest.ArcherSpots);
            spots.AddRange(AshForest.SoldierSpots);
            foreach (var spot in spots)
                foreach (var tree in trees)
                    Assert.GreaterOrEqual(Flat(tree.Position, spot), 1.6f, $"شجرة فوق {spot}");
        }

        [Test]
        public void Grace_IsOutOfEveryArchersSight()
        {
            foreach (var spot in AshForest.ArcherSpots)
                Assert.Greater(Vector3.Distance(spot, AshForest.GraceSpot) - 0.8f, SoulsGame.Enemies.EnemyAvatar.ArcherSight, $"{spot}");
        }

        [Test]
        public void MainTrail_ReachesTheGate_AndBranchesEndAtStones()
        {
            var main = AshForest.Trails[0];
            Assert.LessOrEqual(Flat(main[main.Length - 1], AshForest.GateCenter), 1.5f);
            Assert.AreEqual(4, AshForest.StoneSpots.Length);
            for (int i = 0; i < 4; i++)
            {
                var branch = AshForest.Trails[i + 1];
                Assert.LessOrEqual(Flat(branch[branch.Length - 1], AshForest.StoneSpots[i]), 1f, $"الفرع {i}");
            }
        }

        [Test]
        public void Arena_IsFlat_AndFreeOfTrees()
        {
            Vector3 c = AshForest.ArenaCenter;
            float level = WorldHeightmap.GetHeight(c.x, c.z);
            for (int a = 0; a < 360; a += 15)
                for (float r = 0f; r <= AshForest.ArenaRadius; r += 4f)
                    Assert.AreEqual(level, WorldHeightmap.GetHeight(
                        c.x + r * Mathf.Cos(a * Mathf.Deg2Rad), c.z + r * Mathf.Sin(a * Mathf.Deg2Rad)), 0.001f);
            foreach (var tree in AshForest.Trees())
                Assert.Greater(Flat(tree.Position, c), AshForest.ArenaRadius + 1.5f);
        }

        // السياج دائرة بلا ثغرة: أي نقطة على محيطه مغطاة إلا المدخل.
        [Test]
        public void Thicket_ClosesTheArena_ExceptTheGate()
        {
            var walls = AshForest.ThicketSegments();
            for (float a = 0f; a < 360f; a += 0.5f)
            {
                var p = AshForest.ArenaCenter + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad))
                    * AshForest.ThicketRadius;
                bool covered = false;
                foreach (var wall in walls)
                {
                    // عكس دوران Yaw حول y (الشيم لا يحسب الدوران)
                    Vector3 d = p - wall.Position;
                    float cos = Mathf.Cos(wall.Yaw * Mathf.Deg2Rad), sin = Mathf.Sin(wall.Yaw * Mathf.Deg2Rad);
                    var local = new Vector3(d.x * cos - d.z * sin, 0f, d.x * sin + d.z * cos);
                    if (Mathf.Abs(local.x) <= wall.Scale.x * 0.5f && Mathf.Abs(local.z) <= wall.Scale.z * 0.5f)
                        covered = true;
                }
                bool gate = a < 4f || a > 356f;
                bool edge = !gate && (a < 6f || a > 354f);
                if (!edge) Assert.AreEqual(!gate, covered, $"عند الزاوية {a}");
            }
        }

        [Test]
        public void Fog_ThickensInside_ThinsInTheArena_AndIsAbsentOutside()
        {
            Assert.AreEqual(0f, AshForest.FogAt(Vector3.zero));
            Assert.AreEqual(0f, AshForest.FogAt(new Vector3(-10f, 0f, 60f)));
            float inside = AshForest.FogAt(new Vector3(-88f, 0f, 104f));
            float arena = AshForest.FogAt(AshForest.ArenaCenter);
            Assert.AreEqual(1f, inside, 0.001f);
            Assert.That(arena, Is.InRange(0.1f, 0.5f), "خصم يأتي من 20م يجب أن يُرى");
        }

        [Test]
        public void OldScatter_LeavesTheForestAndTowerEmpty()
        {
            foreach (var item in WorldScatter.Generate(new Vector3[0], new float[0]))
            {
                Assert.Greater(Flat(item.Position, AshForest.Center), AshForest.Radius);
                Assert.Greater(Flat(item.Position, BellTower.Center), BellTower.ClearRadius);
            }
        }
    }
}
