using System;
using System.Collections.Generic;
using NUnit.Framework;
using SoulsGame.Core;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.Player;
using SoulsGame.World;
using UnityEngine;

namespace SoulsGame.Tests
{
    public class CameraCollisionTests
    {
        private static readonly Vector3 Pivot = new Vector3(0f, 1.5f, 0f);
        private static readonly Vector3 Aim = new Vector3(0f, 2.5f, 0f);
        private static readonly Vector3 Desired = new Vector3(0f, 3f, -5f);

        private static CameraCollision.Probe Free => (o, d, distance) => distance;

        [Test]
        public void OpenSpace_KeepsDesiredPosition()
        {
            var view = new CameraCollision().Resolve(Pivot, Aim, Desired, 0.016f, Free);
            Assert.Less(Vector3.Distance(Desired, view.Position), 0.001f);
        }

        [Test]
        public void Wall_PullsInAtOnce_ThenEasesOut()
        {
            var collision = new CameraCollision();
            collision.Resolve(Pivot, Aim, Desired, 0.016f, Free);
            var blocked = collision.Resolve(Pivot, Aim, Desired, 0.016f,
                (o, d, distance) => d.y > 0.9f ? distance : 1f);
            Assert.AreEqual(1f, Vector3.Distance(blocked.Aim, blocked.Position), 0.001f, "فوراً لا تدريجياً");

            float previous = 1f;
            for (int i = 0; i < 3; i++)
            {
                var view = collision.Resolve(Pivot, Aim, Desired, 0.016f, Free);
                float now = Vector3.Distance(view.Aim, view.Position);
                Assert.Greater(now, previous);
                Assert.Less(now, 4f, "الرجوع متدرج بلا قفزة");
                previous = now;
            }
        }

        [Test]
        public void LowCeiling_LowersTheAimPoint()
        {
            var view = new CameraCollision().Resolve(Pivot, Aim, Desired, 0.016f,
                (o, d, distance) => d.y > 0.9f ? 0.4f : distance);
            Assert.AreEqual(1.9f - CameraCollision.Skin, view.Aim.y, 0.001f, "لا تلامس السقف: الفحص التالي يبدأ حراً");
        }

        [Test]
        public void OnlySolidScenery_BlocksTheCamera()
        {
            var wall = new GameObject("Wall").AddComponent<BoxCollider>();
            var trigger = new GameObject("Trigger").AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            var enemy = new GameObject("Enemy").AddComponent<CharacterController>();

            Assert.IsTrue(CameraCollision.Blocks(wall));
            Assert.IsFalse(CameraCollision.Blocks(trigger), "المشغلات شفافة");
            Assert.IsFalse(CameraCollision.Blocks(enemy), "الشخصيات لا تدفع الكاميرا");

            var npc = new GameObject("Npc");
            npc.AddComponent<SoulsGame.Story.NpcAvatar>();
            Assert.IsFalse(CameraCollision.Blocks(npc.AddComponent<CapsuleCollider>()), "ولا أهل القصة");
        }

        [Test]
        public void CryptStairsAndVestibule_CameraNeverEntersAWall()
        {
            var theme = ScriptableObject.CreateInstance<WorldTheme>();
            var parent = new GameObject("CameraRoute").transform;
            WorldBuilder.BuildChapel(parent, theme);
            WorldBuilder.BuildCrypt(parent, theme);
            var boxes = new List<(Vector3 min, Vector3 max, string name)>();
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                string name = child.gameObject.name;
                if (name == "MarshWater" || name == "CryptSeal" || name.StartsWith("FallenBell"))
                    continue;
                boxes.Add((child.position - child.localScale * 0.5f,
                    child.position + child.localScale * 0.5f, name));
            }

            float top = WorldHeightmap.MarshFloorY + 0.3f;
            CameraCollision.Probe probe = (o, d, distance) => Sweep(boxes, o, d, distance);
            for (float z = 90f; z <= 120f; z += 0.5f)
            {
                float t = Mathf.Clamp01((z - 94f) / 20f);
                float feet = Mathf.Lerp(top, WorldBuilder.CryptFloorY, t);
                var body = new Vector3(120f, feet + 1f, z);
                for (int yaw = 0; yaw < 360; yaw += 15)
                    foreach (float pitch in new[] { -30f, 0f, 15f, 60f })
                    {
                        var aim = body + Vector3.up * ThirdPersonCamera.AimHeight;
                        var view = new CameraCollision().Resolve(
                            body + Vector3.up * ThirdPersonCamera.PivotHeight, aim,
                            aim + Offset(yaw, pitch), 0.016f, probe);
                        foreach (var box in boxes)
                            Assert.IsFalse(Inside(box.min, box.max, view.Position),
                                $"الكاميرا داخل {box.name} عند z={z} yaw={yaw} pitch={pitch}");
                    }
            }
        }

        [Test]
        public void NearClipPlane_FitsInsideTheProbe()
        {
            // زاوية مستوى القص القريب (60° عمودياً، 21:9) يجب ألا تتجاوز كرة الفحص
            float halfHeight = (float)Math.Tan(Math.PI / 6);
            float halfWidth = halfHeight * 21f / 9f;
            float corner = ThirdPersonCamera.NearClip *
                Mathf.Sqrt(1f + halfHeight * halfHeight + halfWidth * halfWidth);
            Assert.Less(corner, CameraCollision.ProbeRadius);
        }

        // ---- ثانويات المرحلة 7 ----

        [Test]
        public void EchoGiftStagger_NotShortenedByPoiseBreakFromSameHit()
        {
            var brain = new EchoBrain();
            brain.Activate();
            brain.NotifyHealthRatio(0.5f);
            brain.NotifyPoiseBroken();
            brain.Tick(0.9f, 2f);
            Assert.AreEqual(EchoStateId.Stagger, brain.CurrentState, "الهدية ثانية كاملة");
            brain.Tick(0.2f, 2f);
            Assert.AreNotEqual(EchoStateId.Stagger, brain.CurrentState);
        }

        [Test]
        public void MarshSlow_StopsBelowTheMarshFloor()
        {
            var bootstrap = BuildWorld();
            float marsh = WorldHeightmap.MarshFloorY;
            Assert.IsTrue(bootstrap.Player.marsh.Contains(new Vector3(120f, marsh + 1.3f, 92f)));
            Assert.IsFalse(bootstrap.Player.marsh.Contains(
                new Vector3(120f, WorldBuilder.CryptFloorY + 1f, 110f)), "السلم والسرداب جافان");
        }

        [Test]
        public void CryptGuards_IgnoreAPlayerRestingAtTheGrace()
        {
            var crypt = WorldBuilder.BuildCrypt(new GameObject("Crypt").transform,
                ScriptableObject.CreateInstance<WorldTheme>());
            foreach (var guard in crypt.GuardPositions)
                foreach (float dx in new[] { -1f, 1f })
                    foreach (float dz in new[] { -1f, 1f })
                        Assert.Greater(Vector3.Distance(crypt.GracePosition,
                            guard + new Vector3(dx, 0f, dz)), 10f, "خارج مدى رصد الحراس (10م)");
        }

        [Test]
        public void MarshWater_LeavesTheStairwellDry()
        {
            var mesh = WorldBuilder.GenerateMarshWaterMesh();
            float area = 0f;
            for (int i = 0; i < mesh.triangles.Length; i += 3)
            {
                Vector3 a = mesh.vertices[mesh.triangles[i]], b = mesh.vertices[mesh.triangles[i + 1]],
                    c = mesh.vertices[mesh.triangles[i + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a);
                Assert.Greater(normal.y, 0f, "الوجه للأعلى");
                area += normal.magnitude * 0.5f;
                Vector3 centroid = (a + b + c) * (1f / 3f) + WorldHeightmap.MarshCenter;
                Assert.IsFalse(WorldBuilder.IsCryptStairOpening(centroid.x, centroid.z));
            }
            float disc = Mathf.PI * WorldHeightmap.MarshRadius * WorldHeightmap.MarshRadius;
            Assert.AreEqual(disc - 4f * 10f, area, disc * 0.01f, "القرص كاملاً ناقص فتحة السلم");
        }

        private static Vector3 Offset(float yawDegrees, float pitchDegrees)
        {
            float yaw = yawDegrees * Mathf.Deg2Rad, pitch = pitchDegrees * Mathf.Deg2Rad;
            var forward = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), -Mathf.Sin(pitch),
                Mathf.Cos(yaw) * Mathf.Cos(pitch));
            return forward * -5f + Vector3.up * 0.5f;
        }

        private static bool Inside(Vector3 min, Vector3 max, Vector3 p) =>
            p.x > min.x && p.x < max.x && p.y > min.y && p.y < max.y && p.z > min.z && p.z < max.z;

        // كرة ضد صندوق ≈ شعاع ضد الصندوق مكبّراً بنصف القطر (أشد قليلاً من الحقيقة)
        private static float Sweep(List<(Vector3 min, Vector3 max, string name)> boxes,
            Vector3 o, Vector3 d, float distance)
        {
            float best = distance;
            foreach (var box in boxes)
            {
                float near = 0f, far = best;
                bool hit = Slab(o.x, d.x, box.min.x, box.max.x, ref near, ref far) &&
                    Slab(o.y, d.y, box.min.y, box.max.y, ref near, ref far) &&
                    Slab(o.z, d.z, box.min.z, box.max.z, ref near, ref far);
                if (hit) best = near;
            }
            return best;
        }

        private static bool Slab(float o, float d, float min, float max, ref float near, ref float far)
        {
            min -= CameraCollision.ProbeRadius;
            max += CameraCollision.ProbeRadius;
            if (Mathf.Abs(d) < 1e-6f) return o > min && o < max;
            float a = (min - o) / d, b = (max - o) / d;
            near = Mathf.Max(near, Mathf.Min(a, b));
            far = Mathf.Min(far, Mathf.Max(a, b));
            return near <= far;
        }

        private static GameBootstrap BuildWorld()
        {
            var go = new GameObject("Bootstrap_Camera");
            go.SetActive(false);
            var bootstrap = go.AddComponent<GameBootstrap>();
            go.SetActive(true);
            return bootstrap;
        }
    }
}
