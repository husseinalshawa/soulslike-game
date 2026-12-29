using System.Collections;
using System.Linq;
using NUnit.Framework;
using SoulsGame.Core;
using SoulsGame.Visuals;
using SoulsGame.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulsGame.Tests
{
    // الحصان الحقيقي: كامل الحركات، والفارس على سرجه، والكبسولة لا تظهر.
    public class HorseVisualTests
    {
        private GameBootstrap game;

        private IEnumerator Ride()
        {
            game = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            yield return null;
            game.Loop.BeginGame(); // تجاوز شاشة العنوان
            StageDirector.Install(game, CharacterCatalog.Load());
            game.Player.GetComponent<CharacterController>().enabled = false;
            game.Player.transform.position = WorldBuilder.OnGround(-30f, -70f, 1.1f);
            game.Player.GetComponent<CharacterController>().enabled = true;
            yield return null;
            Assert.IsTrue(game.Player.TrySummonHorse(), "أرض مفتوحة: الاستدعاء مسموح");
            yield return null;
            yield return null;
        }

        [Test]
        public void Horse_HasEveryMove_AndRealSize()
        {
            var horse = CharacterCatalog.Load().FindCharacter("Horse");
            Assert.IsNotNull(horse, "شغّل Tools/SoulsGame/4");
            foreach (var id in new[] { "Idle", "Walk", "Run_Trot", "Run_Gallop", "Jump", "Rear" })
            {
                var m = horse.moves.FirstOrDefault(x => x.id == id);
                Assert.IsNotNull(m, id);
                Assert.AreEqual(id != "Jump" && id != "Rear", m.clip.isLooping, id);
            }
            Assert.That(horse.height, Is.InRange(1.8f, 2.4f));
            Assert.That(horse.footY, Is.InRange(-0.08f, 0.08f));
        }

        [Test]
        public void Gait_FollowsSpeed()
        {
            Assert.AreEqual("Walk", HorseDriver.GaitFor(1f));
            Assert.AreEqual("Run_Trot", HorseDriver.GaitFor(4f));
            Assert.AreEqual("Run_Gallop", HorseDriver.GaitFor(HorseAvatar.GallopSpeed));
        }

        [UnityTest]
        public IEnumerator Rider_SitsAstride_AndCapsuleIsHidden()
        {
            yield return Ride();
            var horse = game.Horse;
            Assert.IsFalse(horse.transform.Find("Body").GetComponent<Renderer>().enabled);
            var driver = horse.GetComponent<HorseDriver>();
            var model = game.Player.GetComponentsInChildren<ActorBody>().First(b => b.Look.character == "Knight");
            var rig = model.GetComponent<Animator>();
            for (int i = 0; i < 5; i++) yield return null;
            Vector3 hips = rig.GetBoneTransform(HumanBodyBones.Hips).position;
            Assert.Less(Vector3.Distance(hips, driver.SeatPosition), 0.3f);
            Vector3 left = horse.transform.InverseTransformPoint(rig.GetBoneTransform(HumanBodyBones.LeftFoot).position);
            Vector3 right = horse.transform.InverseTransformPoint(rig.GetBoneTransform(HumanBodyBones.RightFoot).position);
            Assert.Less(left.x, -0.25f);
            Assert.Greater(right.x, 0.25f);
            game.Player.ForceDismount();
            yield return null;
            Assert.AreEqual(1f, game.Player.transform.lossyScale.x, 0.001f);
            Assert.IsFalse(horse.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Riding_Gallops_AndJumps()
        {
            yield return Ride();
            var driver = game.Horse.GetComponent<HorseDriver>();
            game.Player.enabled = false; // الإدخال من الاختبار لا من اللوحة
            float end = Time.time + 1.6f;
            while (Time.time < end) { game.Horse.MoveInput = Vector2.up; yield return null; }
            Assert.AreEqual("Run_Gallop", driver.Gait);
            float wait = Time.time + 2f;
            while (!game.Horse.IsGrounded && Time.time < wait) yield return null;
            game.Horse.Jump();
            yield return null;
            Assert.AreEqual("Jump", driver.Gait);
        }

        [UnityTest]
        public IEnumerator NoPlainShape_IsLeftInTheWorld()
        {
            game = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            yield return null;
            StageDirector.Install(game, CharacterCatalog.Load());
            yield return null;
            foreach (var t in new[] { game.BellPickup.transform, game.Cache.transform, GameObject.Find("Campfire").transform })
            {
                string mesh = t.GetComponent<MeshFilter>().sharedMesh.name;
                Assert.IsFalse(mesh.StartsWith("Cube") || mesh.StartsWith("Capsule"), t.name + " " + mesh);
                Assert.IsTrue(t.GetComponent<Renderer>().enabled, t.name);
            }
            Assert.Greater(game.Cache.TryCollect(game.Cache.transform.position), 0);
            Assert.IsFalse(game.Cache.GetComponent<Renderer>().enabled, "تختفي عند الالتقاط");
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
