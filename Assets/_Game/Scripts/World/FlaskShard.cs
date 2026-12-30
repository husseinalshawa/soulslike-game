using SoulsGame.Combat;
using SoulsGame.Player;
using SoulsGame.UI;
using UnityEngine;

namespace SoulsGame.World
{
    // شظية قارورة مخفية في العالم: قارورة إضافية للأبد، وتمتلئ القوارير كلها.
    public class FlaskShard : MonoBehaviour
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
            player.Flasks.Grow();
            toast?.Show($"Flask Shard — you now carry {player.Flasks.Max} flasks");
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
