using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulsGame.Visuals
{
    // كتالوج الشخصيات والأسلحة والحركات والمؤثرات (كلها CC0). يُملأ من قائمة
    // Tools/SoulsGame/4 ويُحمّل من Resources؛ غيابه يعني بقاء الأشكال البدائية.
    public class CharacterCatalog : ScriptableObject
    {
        public const string ResourcePath = "CharacterCatalog";

        [Serializable]
        public class Character
        {
            public string id;
            public GameObject prefab;
            public float height;        // ارتفاع الشبكة في وضع السكون (متر Unity)
            public float footY;         // أدنى نقطة نسبةً لجذر النموذج
            public bool humanoid;
            public Move[] moves;        // حركات النموذج الخاصة (المخلوقات غير البشرية)
        }

        // حركة مع لحظة الضربة فيها: بين strikeStart وstrikeEnd تكون اليد في أقصى سرعتها
        [Serializable]
        public class Move
        {
            public string id;
            public AnimationClip clip;
            public float strikeStart;
            public float strikeEnd;
        }

        [Serializable]
        public class Weapon
        {
            public string id;
            public GameObject prefab;
            public float tip; // بُعد رأس السلاح عن القبضة
        }

        [Serializable]
        public class NamedMaterial
        {
            public string id;
            public Material material;
        }

        public Character[] characters = Array.Empty<Character>();
        public Move[] humanMoves = Array.Empty<Move>();
        public Weapon[] weapons = Array.Empty<Weapon>();
        public NamedMaterial[] materials = Array.Empty<NamedMaterial>();
        public GameObject statue;
        public GameObject lantern;

        private Dictionary<string, Move> moveIndex;

        public static CharacterCatalog Load() => Resources.Load<CharacterCatalog>(ResourcePath);

        public Character FindCharacter(string id) => Array.Find(characters, c => c.id == id);
        public Weapon FindWeapon(string id) => Array.Find(weapons, w => w.id == id);
        public Material FindMaterial(string id) => Array.Find(materials, m => m.id == id)?.material;

        public Move FindHumanMove(string id)
        {
            if (moveIndex == null)
            {
                moveIndex = new Dictionary<string, Move>();
                foreach (var m in humanMoves) moveIndex[m.id] = m;
            }
            return moveIndex.TryGetValue(id, out var move) ? move : null;
        }
    }
}
