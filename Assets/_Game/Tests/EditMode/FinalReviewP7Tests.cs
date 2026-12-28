using System.Collections.Generic;
using NUnit.Framework;
using SoulsGame.Core;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.World;
using UnityEngine;

namespace SoulsGame.Tests
{
    // إصلاحات المراجعة النهائية للمرحلة 7. الشيم بلا فيزياء، لذلك يمرّر هذا
    // الملف جسم اللاعب بنفسه على صناديق الكنيسة والسرداب: مشي، صعود، والتفاف.
    public class FinalReviewP7Tests
    {
        private const float BodyRadius = 0.4f;   // CharacterController اللاعب
        private const float BodyHeight = 2f;
        private const float StepOffset = 0.5f;
        private const float Cell = 0.25f;        // دقة شبكة الالتفاف

        [Test]
        public void CryptRoute_WalkableDownAndBackUp()
        {
            var boxes = BuildRouteBoxes(withSeal: false);
            float chapelTop = WorldHeightmap.MarshFloorY + 0.3f;

            // من أمام المذبح شمالاً حتى راحة السرداب ثم رجوعاً
            float bottom = Walk(boxes, 92f, 116f, chapelTop);
            Assert.AreEqual(WorldBuilder.CryptFloorY, bottom, 0.01f, "وصل أرضية السرداب");
            float top = Walk(boxes, 116f, 92f, bottom);
            Assert.AreEqual(chapelTop, top, 0.01f, "وعاد إلى أرضية الكنيسة");
        }

        [Test]
        public void CryptSeal_BlocksTheWholeMouth()
        {
            var boxes = BuildRouteBoxes(withSeal: true);
            float feet = WorldHeightmap.MarshFloorY + 0.3f;
            for (float x = 118f; x <= 122f; x += 0.2f)
                Assert.IsNotNull(FirstBlocker(boxes, x, 94f, feet),
                    $"الختم يسد الفم عند x={x}");
            for (float x = 118.4f; x <= 121.6f; x += 0.4f)
                Assert.IsNull(FirstBlocker(boxes, x, 93f, feet), "الواقف أمامه حر");
        }

        [Test]
        public void SealMessage_ReachableFromStraightInFront()
        {
            var bootstrap = BuildWorld();
            var loop = bootstrap.Loop;
            loop.BeginGame();
            var toast = new GameObject("TestToast").AddComponent<UI.Toast>();
            toast.label = new GameObject("L").AddComponent<UnityEngine.UI.Text>();
            loop.toast = toast;

            var seal = bootstrap.CryptSeal.transform;
            float face = seal.position.z - seal.localScale.z * 0.5f;
            bootstrap.Player.transform.position = new Vector3(
                120f, WorldHeightmap.MarshFloorY + 1.3f, face - BodyRadius - 0.05f);
            loop.HandleInteract();

            StringAssert.Contains("seal holds fast", toast.label.text);
        }

        [Test]
        public void Terrain_OpensOnlyOverTheStairwell()
        {
            var theme = ScriptableObject.CreateInstance<WorldTheme>();
            const float originX = 100f;
            int kept = 0;
            foreach (float originZ in new[] { 50f, 100f }) // القطعتان اللتان يعبرهما السلم
            {
                var mesh = WorldBuilder.GenerateChunkMesh(originX, originZ, theme);
                for (int t = 0; t < mesh.triangles.Length; t += 3)
                {
                    Vector3 centroid = (mesh.vertices[mesh.triangles[t]] +
                        mesh.vertices[mesh.triangles[t + 1]] +
                        mesh.vertices[mesh.triangles[t + 2]]) * (1f / 3f);
                    Assert.IsFalse(WorldBuilder.IsCryptStairOpening(
                        originX + centroid.x, originZ + centroid.z), "مثلث يسقف السلم");
                    kept++;
                }
            }
            // المحذوف بالضبط خلايا الفتحة 4×10م (خلية 2م = مثلثان)
            Assert.AreEqual(2 * 25 * 25 * 2 - 2 * 5 * 2, kept);
        }

        [Test]
        public void Terrain_CoversTheBuriedHall()
        {
            float roofTop = WorldBuilder.CryptFloorY + 9f;
            for (float x = 106f; x <= 134f; x += 1f)
                for (float z = 105f; z <= 152f; z += 1f)
                    Assert.Greater(WorldHeightmap.GetHeight(x, z), roofTop,
                        $"سقف القاعة يخترق المرج عند ({x},{z})");
        }

        [Test]
        public void CryptGate_CannotBeBypassed()
        {
            var bootstrap = BuildWorld();
            var boxes = BuildRouteBoxes(withSeal: false);
            Vector3 grace = BuildCryptOnly().GracePosition;
            Vector3 boss = bootstrap.Echo.transform.position;

            Assert.IsTrue(Reaches(boxes, grace, boss), "البوابة المفتوحة سالكة");

            // المشغّل كأنه جدار: لا طريق للبوس لا يلمسه
            var gate = bootstrap.Loop.cryptGate;
            var trigger = new Box(gate.transform.position, gate.GetComponent<BoxCollider>().size, "trigger");
            Assert.IsFalse(Reaches(With(boxes, trigger), grace, boss), "لا تسلل حول المشغّل");

            // والحاجز المغلق يمنع الخروج
            var barrierTransform = bootstrap.CryptGateBarrier.transform;
            var barrier = new Box(barrierTransform.position, barrierTransform.localScale, "barrier");
            Assert.IsFalse(Reaches(With(boxes, barrier), boss, grace), "لا خروج أثناء النزال");

            // الحاجز لا يُغلق فوق اللاعب لحظة لمسه المشغّل
            Assert.GreaterOrEqual(trigger.MinZ - BodyRadius - barrier.MaxZ, BodyRadius);
        }

        [Test]
        public void CryptGuards_StandOutsideTheGate_ClearOfWalls()
        {
            var crypt = BuildCryptOnly();
            var boxes = BuildRouteBoxes(withSeal: false);
            foreach (var guard in crypt.GuardPositions)
            {
                Assert.Less(guard.z, crypt.GateCenter.z, "الحارس أمام البوابة لا مع البوس");
                foreach (float dz in new[] { -1f, 0f, 1f }) // مدى الدورية
                    Assert.IsNull(FirstBlocker(boxes, guard.x, guard.z + dz, WorldBuilder.CryptFloorY));
            }
        }

        [Test]
        public void RestDuringFight_ResetsEchoAndGate()
        {
            var bootstrap = BuildWorld();
            bootstrap.Loop.BeginGame();
            bootstrap.Echo.BeginFight();
            bootstrap.Loop.cryptGate.Seal(true);
            Hit(bootstrap.Echo, 300f);

            bootstrap.Loop.RestAtGrace(4);

            Assert.AreEqual(EchoStateId.Dormant, bootstrap.Echo.Brain.CurrentState);
            Assert.AreEqual(1400f, bootstrap.Echo.Damageable.Health.Current, 0.001f);
            Assert.IsFalse(bootstrap.CryptGateBarrier.activeSelf, "والبوابة تنفتح");
        }

        [Test]
        public void EchoPhaseTwo_GlowsBlue_UntilReset()
        {
            var echo = BuildWorld().Echo;
            var material = echo.GetComponent<Renderer>().material;
            var flash = echo.GetComponent<Feel.HitFlash>();
            Color baseTint = material.color;

            echo.BeginFight();
            Hit(echo, 800f);
            flash.Tick(1f); // انتهى وميض الضربة الأبيض
            Assert.IsTrue(echo.Brain.PhaseTwo);
            Assert.AreEqual(EchoAvatar.PhaseTwoTint, material.color, "توهج الطور الثاني");

            Hit(echo, 10f);
            flash.Tick(1f);
            Assert.AreEqual(EchoAvatar.PhaseTwoTint, material.color, "والوميض يعود للتوهج");

            echo.ResetFight();
            flash.Tick(1f);
            Assert.AreEqual(baseTint, material.color);
        }

        // ---- عدة المشي ----

        private readonly struct Box
        {
            public readonly Vector3 Min, Max;
            public readonly string Name;
            public float MinZ => Min.z;
            public float MaxZ => Max.z;

            public Box(Vector3 center, Vector3 size, string name)
            {
                Min = center - size * 0.5f;
                Max = center + size * 0.5f;
                Name = name;
            }

            public bool OverlapsColumn(float x, float z, float radius) =>
                x + radius > Min.x + 0.001f && x - radius < Max.x - 0.001f &&
                z + radius > Min.z + 0.001f && z - radius < Max.z - 0.001f;
        }

        private static List<Box> BuildRouteBoxes(bool withSeal)
        {
            var theme = ScriptableObject.CreateInstance<WorldTheme>();
            var parent = new GameObject("RouteParent").transform;
            WorldBuilder.BuildChapel(parent, theme);
            WorldBuilder.BuildCrypt(parent, theme);

            var boxes = new List<Box>();
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                string name = child.gameObject.name;
                if (name == "MarshWater" || name.StartsWith("FallenBell"))
                    continue; // بلا تصادم / مائلة قرب الجدران
                if (name == "CryptSeal" && !withSeal)
                    continue;
                boxes.Add(new Box(child.position, child.localScale, name));
            }

            // التضاريس فوق السلم والقاعة: قشرة رقيقة عند أرضية الحوض حيث لا فتحة
            float marsh = WorldHeightmap.MarshFloorY;
            for (float x = 107f; x < 134f; x += 2f)
                for (float z = 71f; z < 116f; z += 2f)
                    if (!WorldBuilder.IsCryptStairOpening(x, z))
                        boxes.Add(new Box(new Vector3(x, marsh - 0.01f, z),
                            new Vector3(2f, 0.02f, 2f), "Terrain"));
            return boxes;
        }

        private static WorldBuilder.CryptBuildResult BuildCryptOnly() =>
            WorldBuilder.BuildCrypt(new GameObject("CryptOnly").transform,
                ScriptableObject.CreateInstance<WorldTheme>());

        private static List<Box> With(List<Box> boxes, Box extra) => new List<Box>(boxes) { extra };

        // أول صندوق يعترض الجسم فوق ارتفاع الخطوة — null إن كان الموضع حراً.
        private static string FirstBlocker(List<Box> boxes, float x, float z, float feet)
        {
            foreach (var box in boxes)
                if (box.OverlapsColumn(x, z, BodyRadius) &&
                    box.Max.y > feet + StepOffset && box.Min.y < feet + BodyHeight)
                    return box.Name;
            return null;
        }

        private static float Walk(List<Box> boxes, float fromZ, float toZ, float feet)
        {
            const float step = 0.05f;
            float direction = Mathf.Sign(toZ - fromZ);
            int count = Mathf.CeilToInt(Mathf.Abs(toZ - fromZ) / step);
            for (int i = 0; i <= count; i++)
            {
                float z = fromZ + direction * step * i;
                float ground = float.MinValue;
                foreach (var box in boxes)
                    if (box.OverlapsColumn(120f, z, 0.05f) &&
                        box.Max.y <= feet + StepOffset && box.Max.y > ground)
                        ground = box.Max.y;
                Assert.Greater(ground, feet - StepOffset, $"حفرة أو هبوط بلا عودة عند z={z:0.00}");
                feet = ground;
                Assert.IsNull(FirstBlocker(boxes, 120f, z, feet), $"المسار مسدود عند z={z:0.00}");
            }
            return feet;
        }

        // غمر أفقي على مستوى أرضية السرداب من نقطة إلى أخرى.
        private static bool Reaches(List<Box> boxes, Vector3 from, Vector3 to)
        {
            float feet = WorldBuilder.CryptFloorY;
            (int x, int z) Key(Vector3 p) =>
                ((int)System.Math.Round(p.x / Cell), (int)System.Math.Round(p.z / Cell));
            var goal = Key(to);
            var queue = new Queue<(int x, int z)>();
            var seen = new HashSet<(int, int)>();
            queue.Enqueue(Key(from));
            seen.Add(Key(from));
            while (queue.Count > 0)
            {
                var (x, z) = queue.Dequeue();
                if ((x, z) == goal)
                    return true;
                foreach (var next in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
                {
                    float wx = next.Item1 * Cell, wz = next.Item2 * Cell;
                    if (wx < 100f || wx > 140f || wz < 114f || wz > 158f || seen.Contains(next))
                        continue;
                    if (FirstBlocker(boxes, wx, wz, feet) != null)
                        continue;
                    seen.Add(next);
                    queue.Enqueue(next);
                }
            }
            return false;
        }

        private static void Hit(EchoAvatar echo, float damage) =>
            echo.Damageable.ApplyDamage(new Combat.DamagePacket(damage, 0f, Vector3.zero));

        private static GameBootstrap BuildWorld()
        {
            var go = new GameObject("Bootstrap_FinalP7");
            go.SetActive(false);
            var bootstrap = go.AddComponent<GameBootstrap>();
            go.SetActive(true);
            return bootstrap;
        }
    }
}
