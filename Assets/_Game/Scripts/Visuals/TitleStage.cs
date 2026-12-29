using SoulsGame.Core;
using UnityEngine;

namespace SoulsGame.Visuals
{
    // خلفية العنوان: الكسوف خلف قلعة الشمال من فوق المرج بكاميرا تنساب ببطء،
    // وبعد البدء يعلن اسم كل منطقة عند دخولها.
    public class TitleStage : MonoBehaviour
    {
        public const float ReannounceSeconds = 240f;

        public static readonly Vector3 Vista = new Vector3(4f, 0f, 45f);

        private static readonly string[] Names =
        {
            "Hollow of Echoes", "The Blind Vigil", "The Drowned Chapel", "Grakh's Palisade", "Cinder Rise",
            "Field of Bones", "The Rotroot Wood", "The Sovereign's Gate", "Silver Rest"
        };

        private GameBootstrap game;
        private bool showing;
        private int announced = -2, pending = -2;
        private float settle, age;
        private readonly System.Collections.Generic.Dictionary<int, float> seen = new System.Collections.Generic.Dictionary<int, float>();

        public static string RegionName(int index) => index < 0 || index >= Names.Length ? "The Withered Meadow" : Names[index];

        public static TitleStage Install(GameBootstrap game)
        {
            if (game == null || game.Loop == null || game.Player == null) return null;
            var s = new GameObject("TitleStage").AddComponent<TitleStage>();
            s.game = game;
            var title = game.Loop.titleScreen;
            if (title != null && title.IsOpen && game.Player.cameraRig != null && SkyDirector.Current != null)
            {
                s.showing = true;
                title.liveBackdrop = true;
                game.Player.cameraRig.enabled = false;
                SkyDirector.Viewpoint = GameBootstrap.BossGrounds[6]; // سماء الشمال
                SkyDirector.Current.Snap();
                s.Frame();
            }
            return s;
        }

        private void OnDestroy() => SkyDirector.Viewpoint = null;

        private void Frame()
        {
            var cam = game.Player.cameraRig.transform;
            float sway = Mathf.Sin(age * 0.045f);
            var at = Vista + new Vector3(sway * 2.5f, 0f, Mathf.Min(6f, age * 0.03f));
            at.y = World.WorldHeightmap.GetHeight(Vista.x, Vista.z) + 3f;
            cam.position = at;
            cam.rotation = Quaternion.Euler(-12.5f + Mathf.Sin(age * 0.06f) * 0.5f, 4f - sway * 1.2f, 0f);
        }

        private void LateUpdate()
        {
            var loop = game != null ? game.Loop : null;
            if (loop == null) return;
            if (showing)
            {
                age += Time.deltaTime;
                if (loop.titleScreen != null && loop.titleScreen.IsOpen) { Frame(); return; }
                showing = false;
                game.Player.cameraRig.enabled = true;
                SkyDirector.Viewpoint = null;
                SkyDirector.Current.Snap();
            }
            Announce(loop);
        }

        // ينتظر استقرار اللاعب في المنطقة ثانيتين كي لا يومض الاسم على الحدود
        private void Announce(GameLoop loop)
        {
            if (SkyDirector.Current == null || loop.areaBanner == null) return;
            int region = SkyDirector.Current.RegionIndex;
            if (region != pending) { pending = region; settle = 0f; }
            settle += Time.deltaTime;
            if (region == announced || settle < 2f || loop.player.Damageable.Health.IsDead) return;
            foreach (var b in loop.AllBosses()) if (b.FightActive) return;
            announced = region;
            if (seen.TryGetValue(region, out float at) && Time.time - at < ReannounceSeconds) return;
            seen[region] = Time.time;
            Audio.Sfx.Flat("region.enter");
            loop.areaBanner.Show(RegionName(region));
        }
    }
}
