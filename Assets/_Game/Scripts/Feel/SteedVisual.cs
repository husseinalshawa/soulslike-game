using UnityEngine;

namespace SoulsGame.Feel
{
    // هيئة الحصان: رقبة ورأس وذيل وأربع قوائم تتأرجح مع الركض — عرض فقط.
    public class SteedVisual : MonoBehaviour
    {
        private readonly Transform[] legs = new Transform[4];
        private Vector3 lastPosition;
        private float galloped;
        private float speed;

        public static SteedVisual Attach(GameObject steed, Color coat)
        {
            var visual = steed.AddComponent<SteedVisual>();
            var dark = new Color(coat.r * 0.5f, coat.g * 0.5f, coat.b * 0.5f);
            visual.Add(steed.transform, new Vector3(0f, 0.62f, 0.86f), new Vector3(0.28f, 0.8f, 0.36f), Quaternion.Euler(32f, 0f, 0f), coat);
            visual.Add(steed.transform, new Vector3(0f, 0.98f, 1.24f), new Vector3(0.24f, 0.26f, 0.62f), Quaternion.Euler(28f, 0f, 0f), coat);
            visual.Add(steed.transform, new Vector3(0f, 0.78f, 0.7f), new Vector3(0.08f, 0.8f, 0.16f), Quaternion.Euler(32f, 0f, 0f), dark);
            visual.Add(steed.transform, new Vector3(0f, 0.02f, -1f), new Vector3(0.1f, 0.7f, 0.12f), Quaternion.Euler(18f, 0f, 0f), dark);
            for (int i = 0; i < 4; i++)
            {
                var hip = new GameObject("Hip");
                hip.transform.SetParent(steed.transform, false);
                hip.transform.localPosition = new Vector3(i % 2 == 0 ? -0.24f : 0.24f, -0.12f, i < 2 ? 0.6f : -0.6f);
                visual.Add(hip.transform, new Vector3(0f, -0.38f, 0f), new Vector3(0.15f, 0.8f, 0.17f), Quaternion.identity, dark);
                visual.legs[i] = hip.transform;
            }
            return visual;
        }

        private void Add(Transform parent, Vector3 position, Vector3 scale, Quaternion rotation, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "SteedPart";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            var solid = go.GetComponent<Collider>();
            if (solid != null)
            {
                solid.enabled = false;
                Destroy(solid);
            }
            var partRenderer = go.GetComponent<Renderer>();
            if (partRenderer != null) partRenderer.material.color = color;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            Vector3 step = transform.position - lastPosition;
            lastPosition = transform.position;
            step.y = 0f;
            float moved = Mathf.Min(step.magnitude, 1f);
            galloped += moved;
            speed = Mathf.Lerp(speed, moved / dt, 8f * dt);
            for (int i = 0; i < legs.Length; i++)
            {
                float phase = galloped * 1.1f + (i < 2 ? 0f : 2.2f) + (i % 2) * 0.5f;
                legs[i].localRotation = Quaternion.Euler(Mathf.Sin(phase) * Mathf.Clamp01(speed / 8f) * 42f, 0f, 0f);
            }
        }
    }
}
