using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SoulsGame.Core;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.Visuals;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulsGame.Tests
{
    // تحرس طبقة العرض: كل اسم يطلبه الكود موجود في الكتالوج، والحركات تتحرك
    // فعلاً وباتجاهها الصحيح — أعطال صامتة لا يكشفها المترجم.
    public class CharacterCatalogTests
    {
        private CharacterCatalog catalog;

        [SetUp]
        public void Load()
        {
            catalog = CharacterCatalog.Load();
            Assert.IsNotNull(catalog, "شغّل Tools/SoulsGame/4");
        }

        [Test]
        public void EveryGameWeapon_HasAModel()
        {
            foreach (var w in GearLibrary.WorldFinds().Concat(GearLibrary.BossDrops()))
            {
                var (right, left) = Casting.WeaponModel(w.weaponName);
                Assert.AreNotEqual("Longsword", right, w.weaponName + " سقط على النموذج الافتراضي");
                Assert.IsNotNull(catalog.FindWeapon(right)?.prefab, right);
                if (left != null) Assert.IsNotNull(catalog.FindWeapon(left)?.prefab, left);
            }
        }

        [Test]
        public void EveryHumanMoveNamedInDrivers_Exists()
        {
            string source = File.ReadAllText("Assets/_Game/Scripts/Visuals/ActorDrivers.cs");
            var names = Regex.Matches(source, "Human\\(\"([A-Za-z0-9_]+)\"\\)|\"((?:Sword|Zombie|Melee|Spell)_[A-Za-z0-9_]+)\"")
                .Cast<Match>().Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Distinct().ToArray();
            Assert.Greater(names.Length, 15);
            foreach (var n in names) Assert.IsNotNull(catalog.FindHumanMove(n)?.clip, n);
        }

        [UnityTest]
        public IEnumerator HumanMoves_HangArmsDown_AndActuallyMove()
        {
            var go = Object.Instantiate(catalog.FindCharacter("Knight").prefab);
            try
            {
                var animator = go.GetComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // لا كاميرا تراه هنا
                Transform upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                var clips = new ClipPlayer(animator, "test");

                clips.Loop(catalog.FindHumanMove("Idle_Loop"), 1f, 0f);
                clips.Tick(0.1f);
                yield return null;
                Assert.Less(hand.position.y, upper.position.y - 0.25f, "الذراع في السكون تتدلى — مقلوبة تعني هيكل حركات معكوساً");

                clips.Once(catalog.FindHumanMove("Sword_Regular_A"), 1f, 0.01f);
                clips.Tick(0.05f); yield return null;
                Vector3 start = hand.position;
                float travel = 0f;
                for (int i = 0; i < 18; i++) { clips.Tick(0.05f); yield return null; travel = Mathf.Max(travel, Vector3.Distance(start, hand.position)); }
                Assert.Greater(travel, 0.3f, "الضربة ثابتة لا تتحرك");
                clips.Destroy();
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void StrikeWindow_LandsInsideActivePhase()
        {
            Assert.AreEqual(0.4f, ClipPlayer.MapStrike(0.5f, 0.5f, 0.2f, 0.3f, 0.4f, 0.6f, 1f), 1e-4f);
            Assert.AreEqual(0.6f, ClipPlayer.MapStrike(0.7f, 0.5f, 0.2f, 0.3f, 0.4f, 0.6f, 1f), 1e-4f);
            Assert.AreEqual(1f, ClipPlayer.MapStrike(2f, 0.5f, 0.2f, 0.3f, 0.4f, 0.6f, 1f), 1e-4f);
        }

        // التشغيل الثاني بلا إعادة تحميل كان يُخفي كل الجدران (شبكات مخزنة أُتلفت)
        [Test]
        public void Walls_KeepTheirMesh_AfterCachedMeshesAreDestroyed()
        {
            for (int run = 0; run < 2; run++)
            {
                new GameObject("Bootstrap").AddComponent<GameBootstrap>();
                WorldDresser.Dress(ArtLibrary.Load());
                var mesh = GameObject.Find("Wall_E").GetComponent<MeshFilter>().sharedMesh;
                Assert.IsTrue(mesh != null, "جولة " + (run + 1));
                Object.DestroyImmediate(mesh);
                foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (!root.name.Contains("tests runner")) Object.DestroyImmediate(root);
            }
        }
    }
}
