using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SoulsGame.Audio;
using SoulsGame.Combat;
using SoulsGame.Core;
using SoulsGame.Enemies;
using SoulsGame.Visuals;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulsGame.Tests
{
    // هل يصدر الصوت الصحيح في لحظته؟ نسجّل ما طُلب تشغيله في لعبة حية
    public class AudioTests
    {
        private GameBootstrap game;
        private readonly List<string> heard = new List<string>();
        private void Hear(string id) => heard.Add(id);

        [SetUp]
        public void Clean()
        {
            SceneCleanupAttribute.Wipe();
            heard.Clear();
            Sfx.Played += Hear;
        }

        [TearDown]
        public void After()
        {
            Sfx.Played -= Hear;
            Time.timeScale = 1f;
        }

        private IEnumerator Begin(bool play = true)
        {
            game = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            yield return null;
            new GameObject("DarkAtmosphere").AddComponent<DarkAtmosphere>();
            yield return null;
            yield return null;
            Assert.IsNotNull(AudioDirector.Current, "مدير الصوت يعمل");
            if (!play) yield break;
            game.Loop.BeginGame();
            for (int i = 0; i < 4; i++) yield return null; // الكاميرا (الأذن) تعود من مشهد العنوان إلى اللاعب
        }

        private static DamagePacket Blow(float damage, float poise = 10f) => new DamagePacket(damage, poise, Vector3.zero);

        [Test]
        public void Bank_HasEverySound_TheGameAsksFor()
        {
            var bank = SoundBank.Load();
            Assert.IsNotNull(bank);
            var need = new List<string>
            {
                "swing.light", "swing.heavy", "swing.beast", "hit.flesh", "hit.armor", "hit.bone", "hit.stone", "hit.wood", "hit.heavy", "block", "guard.break",
                "equip", "ground.slam", "player.hurt", "player.death", "dodge", "heartbeat", "step.dirt", "step.stone", "step.water", "step.armor", "step.giant",
                "body.fall", "horse.hoof", "horse.summon", "horse.jump", "spell.cast", "spell.bolt", "spell.buff", "spell.impact", "effect.Burn", "effect.Bleed",
                "effect.Frost", "effect.Leech", "effect.Moon", "flame.death", "nova", "volley", "grace.light", "grace.rest", "souls.gain", "souls.recover",
                "item.pickup", "weapon.found", "altar", "level.up", "death.sting", "boss.felled", "region.enter", "thunder.near", "thunder.far", "creak",
                "ui.move", "ui.click", "ui.open", "ui.close", "ui.denied", "ui.begin", "music.title", "music.battle", "music.dawn",
                "amb.rain", "amb.wind", "amb.storm", "amb.water", "amb.ghost", "amb.cave", "amb.drips", "amb.dawn", "amb.fire"
            };
            foreach (string who in new[] { "goblin", "ghoul", "skeleton", "hollow", "shade", "chanter" })
                foreach (string what in new[] { "alert", "attack", "hurt", "death" }) need.Add(who + "." + what);
            foreach (string id in new[] { BossLibrary.Warden, BossLibrary.GoblinKing, BossLibrary.Eyeless, BossLibrary.Colossus, BossLibrary.DrownedKnight, BossLibrary.BoneKing, BossLibrary.Rotroot, BossLibrary.Sovereign })
                need.AddRange(new[] { "roar." + id, "voice." + id, "fall." + id, "music.boss." + id });
            for (int r = -1; r <= 8; r++) if (AudioDirector.RegionTrack(r) != null) need.Add(AudioDirector.RegionTrack(r));

            var missing = need.Where(id => bank.Find(id) == null || bank.Find(id).clips.Length == 0 || bank.Find(id).clips.Any(c => c == null)).ToArray();
            Assert.IsEmpty(missing, string.Join(", ", missing));
        }

        [Test]
        public void EveryBoss_HasItsOwnMusic()
        {
            var bank = SoundBank.Load();
            var tracks = bank.cues.Where(c => c.id.StartsWith("music.boss.")).Select(c => c.clips[0]).ToArray();
            Assert.AreEqual(8, tracks.Length);
            Assert.AreEqual(8, tracks.Distinct().Count());
        }

        [Test]
        public void Music_FollowsPriority()
        {
            Assert.AreEqual("music.title", AudioDirector.Choose(true, false, "Eyeless", false, true, false, 1));
            Assert.IsNull(AudioDirector.Choose(false, true, "Eyeless", false, true, false, 1), "الموت صمت");
            Assert.AreEqual("music.boss.Eyeless", AudioDirector.Choose(false, false, "Eyeless", true, true, true, 1));
            Assert.IsNull(AudioDirector.Choose(false, false, null, true, true, false, 1), "صمت بعد النصر");
            Assert.AreEqual("music.battle", AudioDirector.Choose(false, false, null, false, true, false, 1));
            Assert.AreEqual("music.dawn", AudioDirector.Choose(false, false, null, false, false, true, 1));
            Assert.AreEqual("music.marsh", AudioDirector.Choose(false, false, null, false, false, false, 2));
            Assert.IsNull(AudioDirector.Choose(false, false, null, false, false, false, 0), "الكهف بلا موسيقى");
        }

        [Test]
        public void Hooves_BeatTheGait()
        {
            Assert.AreEqual(4, HorseDriver.BeatsBetween("Walk", 0.1f, 1.1f));
            Assert.AreEqual(2, HorseDriver.BeatsBetween("Run_Trot", 0.1f, 1.1f));
            Assert.AreEqual(4, HorseDriver.BeatsBetween("Run_Gallop", 0.1f, 1.1f));
            Assert.AreEqual(0, HorseDriver.BeatsBetween("Run_Gallop", 0.5f, 0.9f), "تعليق في الهواء");
        }

        [UnityTest]
        public IEnumerator Title_ThenPlay_SwitchesMusic()
        {
            yield return Begin(false);
            yield return null;
            Assert.AreEqual("music.title", AudioDirector.Current.MusicId);
            game.Loop.BeginGame();
            yield return null;
            yield return null;
            Assert.Contains("ui.begin", heard);
            Assert.AreNotEqual("music.title", AudioDirector.Current.MusicId);
        }

        [UnityTest]
        public IEnumerator Strike_Dodge_AndHit_AreHeard()
        {
            yield return Begin();
            var enemy = game.AllEnemies.First(e => e.TryGetComponent(out EnemyDriver _));
            enemy.transform.position = game.Player.transform.position + Vector3.forward * 4f;
            yield return null;
            game.Player.Brain.RequestLightAttack();
            for (float t = 0f; t < 2f && !heard.Contains("swing.light"); t += Time.deltaTime) yield return null;
            Assert.Contains("swing.light", heard);
            for (float t = 0f; t < 2f && game.Player.Brain.CurrentState != Player.PlayerStateId.Locomotion; t += Time.deltaTime) yield return null;
            game.Player.Brain.RequestDodge();
            Assert.Contains("dodge", heard);

            heard.Clear();
            enemy.Damageable.ApplyDamage(Blow(1f, 40f));
            Assert.IsTrue(heard.Any(h => h.StartsWith("hit.") && h != "hit.heavy"), string.Join(",", heard));
            Assert.Contains("hit.heavy", heard);
            enemy.Damageable.ApplyDamage(Blow(100000f));
            Assert.IsTrue(heard.Any(h => h.EndsWith(".death")), string.Join(",", heard));
        }

        [UnityTest]
        public IEnumerator Block_RingsInsteadOfPain()
        {
            yield return Begin();
            game.Player.Brain.SetBlockHeld(true);
            heard.Clear();
            game.Player.Damageable.ApplyDamage(Blow(5f));
            Assert.Contains("block", heard);
            Assert.IsFalse(heard.Contains("player.hurt"));
        }

        [UnityTest]
        public IEnumerator BossFight_HasRoarMusicAndVictorySting()
        {
            yield return Begin();
            var boss = game.WorldBosses[2];
            var body = game.Player.GetComponent<CharacterController>();
            body.enabled = false;
            game.Player.transform.position = boss.transform.position + Vector3.right * 9f;
            body.enabled = true;
            for (float t = 0f; t < 5f && !boss.FightActive; t += Time.deltaTime) yield return null;
            Assert.IsTrue(boss.FightActive);
            yield return null;
            string id = AudioDirector.BossId(boss);
            Assert.AreEqual("music.boss." + id, AudioDirector.Current.MusicId);
            for (float t = 0f; t < 3f && !heard.Contains("roar." + id); t += Time.deltaTime) yield return null;
            Assert.Contains("roar." + id, heard);
            boss.Damageable.ApplyDamage(Blow(1000000f));
            yield return null;
            Assert.Contains("fall." + id, heard);
            Assert.Contains("boss.felled", heard);
            Assert.IsNull(AudioDirector.Current.MusicId, "صمت بعد السقوط");
        }

        [UnityTest]
        public IEnumerator Marsh_BringsRainAndThunder_CaveSilencesThem()
        {
            yield return Begin();
            game.Player.cameraRig.enabled = false;
            game.Player.GetComponent<Player.PlayerMotor>().enabled = false;
            var body = game.Player.GetComponent<CharacterController>();
            body.enabled = false;
            Vector3 marsh = World.WorldHeightmap.MarshCenter;
            Place(marsh);
            Time.timeScale = 6f;
            for (float t = 0f; t < 6f && AudioDirector.Current.BedLevel("rain") < 0.7f; t += Time.unscaledDeltaTime) { Place(marsh); yield return null; }
            Assert.Greater(AudioDirector.Current.BedLevel("rain"), 0.7f);
            Assert.Greater(AudioDirector.Current.BedLevel("water"), 0.5f);
            SkyDirector.Current.Strike();
            for (float t = 0f; t < 4f && !heard.Any(h => h.StartsWith("thunder")); t += Time.unscaledDeltaTime) { Place(marsh); yield return null; }
            Assert.IsTrue(heard.Any(h => h.StartsWith("thunder")));

            var cave = new Vector3(-152f, 0f, 20f);
            for (float t = 0f; t < 6f && AudioDirector.Current.BedLevel("rain") > 0.15f; t += Time.unscaledDeltaTime) { Place(cave); yield return null; }
            Assert.Less(AudioDirector.Current.BedLevel("rain"), 0.15f);
            Assert.Greater(AudioDirector.Current.BedLevel("cave"), 0.5f);
        }

        private void Place(Vector3 p)
        {
            p.y = World.WorldHeightmap.GetHeight(p.x, p.z) + 1f;
            game.Player.transform.position = p;
            Camera.main.transform.position = p + Vector3.up;
        }

        [UnityTest]
        public IEnumerator Pause_SilencesWorld_KeepsMenu_AndVolumeButtonsWork()
        {
            yield return Begin();
            int before = AudioLevels.Get(AudioChannel.Effects);
            game.Loop.pauseMenu.Open();
            yield return null;
            Assert.IsTrue(AudioListener.pause);
            Assert.Contains("ui.open", heard);
            game.Loop.pauseMenu.ChangeVolume(AudioChannel.Effects, before > 5 ? -1 : 1);
            Assert.AreEqual(AudioLevels.Get(AudioChannel.Effects).ToString(), game.Loop.pauseMenu.volumeLabels[2].text);
            AudioLevels.Set(AudioChannel.Effects, before);
            game.Loop.pauseMenu.Close();
            yield return null;
            Assert.IsFalse(AudioListener.pause);
        }

        [UnityTest]
        public IEnumerator Voices_NeverExceedThePool()
        {
            yield return Begin();
            for (int i = 0; i < 200; i++)
            {
                Sfx.At("hit.flesh", game.Player.transform.position);
                Sfx.At("step.dirt", game.Player.transform.position);
                if (i % 5 == 0) yield return null;
            }
            Assert.AreEqual(Sfx.WorldVoices + Sfx.FlatVoices, Sfx.Instance.GetComponentsInChildren<AudioSource>().Length);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Length);
        }
    }
}
