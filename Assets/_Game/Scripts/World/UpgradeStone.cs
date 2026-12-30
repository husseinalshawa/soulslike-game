using SoulsGame.Combat;
using SoulsGame.Player;
using SoulsGame.UI;
using UnityEngine;

namespace SoulsGame.World
{
    // حجر رماد مخفي: يُلتقط مرة واحدة ويُنفق عند الراحة لتقوية السلاح.
    public class UpgradeStone : MonoBehaviour
    {
        public const float CollectRadius = 1.5f;

        public int id;
        public PlayerAvatar player;
        public Toast toast;

        public bool Collected { get; private set; }

        public bool TryCollect(Vector3 playerPosition)
        {
            if (Collected || player == null || player.Damageable.Health.IsDead ||
                Vector3.Distance(playerPosition, transform.position) > CollectRadius)
                return false;

            MarkCollected();
            player.Upgrades.AddStones(1);
            toast?.Show($"Ash Stone ({player.Upgrades.Stones}) — reinforce your weapon at any grace");
            return true;
        }

        public void MarkCollected()
        {
            Collected = true;
            var renderer = GetComponent<Renderer>();
            if (renderer != null) renderer.enabled = false;
        }

        private void Update()
        {
            if (!Collected && player != null)
                TryCollect(player.transform.position);
        }
    }
}
