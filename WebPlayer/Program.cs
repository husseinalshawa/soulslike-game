using System;
using System.Runtime.InteropServices.JavaScript;
using SoulsGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

public static partial class WebGame
{
    private static GameBootstrap bootstrap;

    // النص يختاره save.js (الجهاز أو الحساب) عند البدء، والكتابة تعود إليه.
    private class PageStore : ISaveStore
    {
        public string Text;
        public string Read() => Text;
        public bool Write(string text)
        {
            Text = text;
            return Web.Bridge.JsSave(text);
        }
    }

    private static readonly PageStore store = new();

    public static void Main() { }

    [JSExport]
    internal static void Boot()
    {
        GameBootstrap.CreateStore = () => store;
        bootstrap = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
        bootstrap.Loop.titleScreen.hintLabel.text = ""; // القائمة حول اللعبة تتولى البدء
        WireSounds();
        Web.Bridge.Sync();
    }

    // متابعة نص محفوظ، أو رحلة جديدة (بلا نص أو fresh).
    [JSExport]
    internal static void Start(string save, bool fresh)
    {
        store.Text = save;
        bootstrap.Loop.BeginGame(fresh);
    }

    // جولة تفرّج: تبدأ من أي موقع ولا تُحفظ أبداً.
    [JSExport]
    internal static void Tour(double x, double y, double z)
    {
        bootstrap.Loop.Saves = null;
        bootstrap.Loop.BeginGame();
        Teleport(x, y, z);
    }

    [JSExport] internal static void Flush() => bootstrap.Saves.Flush();

    // ما تعرضه القائمة عن نص محفوظ دون تشغيله
    [JSExport]
    internal static string SaveInfo(string text)
    {
        if (!SaveData.TryRead(text, out var save))
            return "{\"state\":\"unreadable\"}";
        int points = 0, basis = bootstrap.Player.Progression.BaseStat;
        foreach (int stat in new[] { save.Vigor, save.Endurance, save.Strength, save.Mind })
            points += Math.Max(0, stat - basis);
        string place = save.LastRest >= 0 && save.LastRest < placeNames.Length ? placeNames[save.LastRest] : "";
        return FormattableString.Invariant(
            $"{{\"state\":\"ok\",\"at\":{save.SavedAt},\"level\":{1 + points},\"place\":\"{place}\"}}");
    }

    private static void WireSounds()
    {
        var player = bootstrap.Player;
        // السلاح الثقيل يُسمع ثقيلاً حتى في ضربته الخفيفة
        bool Weighty() => player.Brain.CurrentWeapon.lightPoiseDamage >= 30f;
        player.Brain.HitboxOpen += type =>
            Web.Bridge.JsSound(type == SoulsGame.Combat.AttackType.Heavy || Weighty() ? "heavy" : "swing");
        player.Brain.HitBlocked += _ => Web.Bridge.JsSound("block");
        void Struck(SoulsGame.Combat.Damageable target)
        {
            target.Damaged += hit => Web.Bridge.JsSound(target.Health.IsDead ? "kill"
                : hit.PoiseDamage >= GameBootstrap.HeavyPoise ? "hitHeavy" : "hit");
            target.PoiseBroken += () => Web.Bridge.JsSound("crack");
        }
        player.Brain.SkillWindowOpen += () => Web.Bridge.JsSound("heavy");
        player.Brain.SpellReleased += _ => Web.Bridge.JsSound("cast");
        player.Brain.GuardBroken += () => Web.Bridge.JsSound("slam");
        player.Brain.StateChanged += state =>
        {
            if (state == SoulsGame.Player.PlayerStateId.Dodge) Web.Bridge.JsSound("dodge");
            if (state == SoulsGame.Player.PlayerStateId.Death) Web.Bridge.JsSound("death");
        };
        player.Brain.FlaskDrunk += () => Web.Bridge.JsSound("drink");
        player.Brain.FlaskRejected += () => Web.Bridge.JsSound("empty");
        player.Damageable.Damaged += _ => Web.Bridge.JsSound("hurt");
        foreach (var enemy in bootstrap.AllEnemies)
        {
            Struck(enemy.Damageable);
            enemy.Brain.HitboxOpen += () => Web.Bridge.JsSound("swing");
        }
        Struck(bootstrap.Boss.Damageable);
        bootstrap.Boss.Brain.HitboxOpen += _ => Web.Bridge.JsSound("heavy");
        bootstrap.Boss.SlamLanded += () => Web.Bridge.JsSound("slam");
        bootstrap.Boss.Defeated += () => Web.Bridge.JsSound("fell");
        Struck(bootstrap.Echo.Damageable);
        bootstrap.Echo.Brain.HitboxOpen += _ => Web.Bridge.JsSound("swing");
        bootstrap.Echo.WaveLanded += () => Web.Bridge.JsSound("bell");
        bootstrap.Echo.Defeated += () => Web.Bridge.JsSound("fell");
        Struck(bootstrap.Knight.Damageable);
        bootstrap.Knight.Brain.HitboxOpen += _ => Web.Bridge.JsSound("swing");
        bootstrap.Knight.HeavyLanded += () => Web.Bridge.JsSound("fell");
        bootstrap.Knight.HorseFell += () => Web.Bridge.JsSound("fell");
        bootstrap.Loop.levelUpMenu.Reinforced += () => Web.Bridge.JsSound("bell");
        bootstrap.Loop.Story.FlagChanged += _ => Web.Bridge.JsSound("bell");
    }

    [JSExport]
    internal static void Frame(double dt)
    {
        Scene.Step((float)Math.Clamp(dt, 0.0, 0.05));
        Web.Bridge.Sync();
    }

    // إعداد النظام «تقليل الحركة» يطفئ اهتزاز الكاميرا
    [JSExport] internal static void ReducedMotion(bool on) => bootstrap.Player.cameraRig.Shake.Strength = on ? 0f : 1f;
    [JSExport] internal static void Key(string path, bool down) => Devices.Set(path, down);
    [JSExport] internal static void ReleaseKeys() => Devices.ReleaseAll();
    [JSExport] internal static void MouseDelta(double x, double y) => Devices.Mouse += new Vector2((float)x, (float)y);
    [JSExport] internal static void Sticks(double lx, double ly, double rx, double ry)
    {
        Devices.LeftStick = new Vector2((float)lx, (float)ly);
        Devices.RightStick = new Vector2((float)rx, (float)ry);
    }
    [JSExport] internal static void Click(int id) => Web.Bridge.Click(id);

    // للاختبار الآلي وأدوات الفحص: نقل اللاعب وقراءة حاله
    [JSExport]
    internal static void Teleport(double x, double y, double z)
    {
        if (bootstrap.Player.IsRiding) bootstrap.Player.ForceDismount();
        bootstrap.Player.transform.position = new Vector3((float)x, (float)y, (float)z);
    }

    private static readonly string[] placeNames = { "بوابة الحصن", "المرج", "الكهف", "الكنيسة الغارقة", "السرداب", "غابة الرماد" };

    // مواقع الراحة نفسها، لقائمة «انتقل مباشرة»
    [JSExport]
    internal static string Places()
    {
        var rows = new System.Collections.Generic.List<string>();
        for (int i = 0; i < placeNames.Length; i++)
        {
            var p = bootstrap.Loop.Graces.PositionOf(i);
            rows.Add(FormattableString.Invariant($"{{\"name\":\"{placeNames[i]}\",\"x\":{p.x},\"y\":{p.y},\"z\":{p.z}}}"));
        }
        return "[" + string.Join(",", rows) + "]";
    }

    [JSExport]
    internal static string State()
    {
        var p = bootstrap.Player;
        var t = p.transform.position;
        string locked = p.lockOn.CurrentTarget is UnityEngine.Component c ? c.gameObject.name : "";
        Vector3 to = p.lockOn.CurrentTarget is UnityEngine.Component aim ? aim.transform.position - t : Vector3.zero;
        to.y = 0f;
        return FormattableString.Invariant(
            $"{{\"gap\":{to.magnitude:0.00},\"aim\":{Vector3.Angle(p.transform.forward, to):0},\"x\":{t.x:0.00},\"y\":{t.y:0.00},\"z\":{t.z:0.00},\"state\":\"{p.Brain.CurrentState}\",\"hp\":{p.Damageable.Health.Current:0},\"hpMax\":{p.Damageable.Health.Max:0},\"stamina\":{p.Stamina.Current:0},\"souls\":{p.Wallet.Current},\"flasks\":{p.Flasks.Charges},\"flaskMax\":{p.Flasks.Max},\"rest\":{bootstrap.Loop.Graces.LastRestId},\"level\":{p.Progression.Level},\"menu\":{(bootstrap.Loop.levelUpMenu.IsOpen ? "true" : "false")},\"locked\":\"{locked}\",\"riding\":{(p.IsRiding ? "true" : "false")},\"boss\":\"{bootstrap.Boss.Brain.CurrentState}\",\"bossHp\":{bootstrap.Boss.Damageable.Health.Current:0},\"echo\":\"{bootstrap.Echo.Brain.CurrentState}\",\"echoHp\":{bootstrap.Echo.Damageable.Health.Current:0},\"knight\":\"{bootstrap.Knight.Brain.CurrentState}\",\"knightAttack\":\"{bootstrap.Knight.Brain.CurrentAttack}\",\"knightHp\":{bootstrap.Knight.Damageable.Health.Current:0},\"kx\":{bootstrap.Knight.transform.position.x:0.00},\"kz\":{bootstrap.Knight.transform.position.z:0.00},\"kyaw\":{Mathf.Atan2(bootstrap.Knight.transform.forward.x, bootstrap.Knight.transform.forward.z) * Mathf.Rad2Deg:0},\"stones\":{p.Upgrades.Stones},\"grounded\":{(p.GetComponent<CharacterController>().isGrounded ? "true" : "false")}}}");
    }

    [JSExport]
    internal static void Cheat(string what)
    {
        switch (what)
        {
            case "ash": bootstrap.Loop.Story.Set(SoulsGame.Story.StoryFlag.AshPlaced); break;
            case "die": bootstrap.Player.Damageable.Health.TakeDamage(99999f); break;
            case "heal": bootstrap.Player.Damageable.ResetToFull(); break;
            case "hurt": bootstrap.Player.Damageable.Health.TakeDamage(60f); break;
            case "echo": bootstrap.Echo.Damageable.Health.TakeDamage(99999f); break;
            case "knight": bootstrap.Knight.Damageable.Health.TakeDamage(99999f); break;
            case "knightHalf": bootstrap.Knight.Damageable.ApplyDamage(new SoulsGame.Combat.DamagePacket(626f, 0f, bootstrap.Player.transform.position)); break;
            case "stones": bootstrap.Player.Upgrades.AddStones(6); bootstrap.Player.Wallet.Add(5000); break;
            case "boss": bootstrap.Boss.Damageable.Health.TakeDamage(99999f); break;
        }
    }
}
