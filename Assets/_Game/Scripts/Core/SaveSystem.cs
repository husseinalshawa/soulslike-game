using System;
using System.Collections.Generic;
using SoulsGame.Data;
using SoulsGame.Progression;
using SoulsGame.Story;

namespace SoulsGame.Core
{
    // يراقب الرحلة ويكتبها: مقارنة كل ثانيتين، ونقاط فورية (راحة، موت، سفر، علم قصة).
    // لا يكتب شيئاً قبل أن يختار اللاعب «متابعة» أو «لعبة جديدة».
    public class SaveSystem
    {
        public const float CheckEverySeconds = 2f;

        private readonly GameBootstrap game;
        private readonly ISaveStore store;
        private string run;
        private int seq;
        private string written;
        private float untilCheck;
        private bool warned;

        public bool Active { get; private set; }

        public SaveSystem(GameBootstrap game, ISaveStore store)
        {
            this.game = game;
            this.store = store;
        }

        public bool HasText => !string.IsNullOrEmpty(store?.Read());
        public bool HasJourney => SaveData.TryRead(store?.Read(), out _);
        public bool Unreadable => HasText && !HasJourney;

        public void StartNew()
        {
            run = Guid.NewGuid().ToString("N");
            seq = 0;
            Begin();
        }

        public bool Continue()
        {
            if (!SaveData.TryRead(store?.Read(), out var data))
                return false;
            game.RestoreJourney(data);
            run = data.Run;
            seq = data.Seq;
            Begin();
            return true;
        }

        private void Begin()
        {
            Active = store != null;
            written = null;
            untilCheck = 0f;
        }

        public void RequestCheck() => untilCheck = 0f;

        public void Tick(float dt)
        {
            if (!Active)
                return;
            untilCheck -= dt;
            if (untilCheck <= 0f)
                Flush();
        }

        // يكتب إن تغيّر شيء منذ آخر كتابة ناجحة.
        public void Flush()
        {
            if (!Active)
                return;
            untilCheck = CheckEverySeconds;
            var data = Capture();
            string body = data.Body();
            if (body == written)
                return;
            data.Seq = seq + 1;
            data.SavedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (store.Write(data.Write()))
            {
                seq = data.Seq;
                written = body;
                warned = false;
            }
            else if (!warned)
            {
                warned = true;
                game.Loop.toast?.Show("Your journey could not be saved");
            }
        }

        public SaveData Capture()
        {
            var player = game.Player;
            var loop = game.Loop;
            var p = player.Progression;
            var data = new SaveData
            {
                Run = run ?? "",
                LastRest = loop.Graces.LastRestId,
                Sites = loop.Graces.DiscoveredIds(),
                Souls = player.Wallet.Current,
                Vigor = p.GetStat(StatId.Vigor), Endurance = p.GetStat(StatId.Endurance),
                Strength = p.GetStat(StatId.Strength), Mind = p.GetStat(StatId.Mind),
                KeyItems = Sorted(player.KeyItems.Items),
                Weapon = player.Weapons.Current?.weaponName ?? "",
                Armor = player.Armors.Current?.armorName ?? "",
                Spell = player.Spells.Current?.spellName ?? "",
                CacheTaken = game.Cache != null && game.Cache.Collected,
                Stones = player.Upgrades.Stones
            };
            foreach (StoryFlag flag in Enum.GetValues(typeof(StoryFlag)))
                if (loop.Story.IsSet(flag))
                    data.Flags.Add(flag.ToString());
            foreach (WeaponData weapon in player.Weapons.Items) data.Weapons.Add(weapon.weaponName);
            foreach (ArmorData armor in player.Armors.Items) data.Armors.Add(armor.armorName);
            foreach (var shard in game.Shards)
                if (shard.Collected)
                    data.Shards.Add(shard.id);
            foreach (var stone in game.Stones)
                if (stone.Collected)
                    data.StoneIds.Add(stone.id);
            foreach (var pair in player.Upgrades.Levels) data.Levels[pair.Key] = pair.Value;
            if (loop.Ledger.HasStain)
            {
                data.StainSouls = loop.Ledger.Amount;
                data.Stain = loop.Ledger.Position;
            }
            return data;
        }

        private static List<string> Sorted(IEnumerable<string> names)
        {
            var list = new List<string>(names);
            list.Sort(string.CompareOrdinal);
            return list;
        }
    }
}
