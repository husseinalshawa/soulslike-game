using UnityEngine;

namespace SoulsGame.World
{
    // كنز أرواح الكهف: بلورة تُلمس مرة واحدة — لا تعود بالراحة
    // ولا بالحفظ.
    public class SoulsCache : MonoBehaviour
    {
        public const float CollectRadius = 1.5f;

        public int amount = 800;

        public bool Collected { get; private set; }

        // يعيد المبلغ عند أول لمسة ضمن النطاق، وإلا صفراً.
        public int TryCollect(Vector3 playerPosition)
        {
            if (Collected || Vector3.Distance(playerPosition, transform.position) > CollectRadius)
                return 0;

            MarkCollected();
            return amount;
        }

        public void MarkCollected()
        {
            Collected = true;
            var renderer = GetComponent<Renderer>();
            if (renderer != null) renderer.enabled = false;
        }
    }
}
