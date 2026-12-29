using UnityEngine;

namespace SoulsGame.Feel
{
    // شرر الإصابات وأثر النصل: مكعبات صغيرة من تجمّع ثابت يُعاد استعماله.
    // عرض فقط وحتمي (زاوية ذهبية بدل العشوائية) — لا يمس القتال.
    public class CombatEffects : MonoBehaviour
    {
        public const int PoolSize = 96; // النصف الأول شرر والثاني أثر
        private const int Half = PoolSize / 2;
        private const float TrailAlpha = 0.4f;
        private const float SparkLife = 0.34f;
        private const float TrailLife = 0.13f;
        private const float Gravity = 11f;

        private struct Bit
        {
            public Transform Body;
            public Renderer Renderer;
            public Vector3 Velocity;
            public Vector3 Size;
            public float Life;
            public float Remaining;
        }

        private readonly Bit[] pool = new Bit[PoolSize];
        private int nextSpark;
        private int nextTrail;
        private int turn;

        public int LiveSparks { get { return Count(false); } }
        public int LiveTrail { get { return Count(true); } }

        private int Count(bool trail)
        {
            int live = 0;
            for (int i = trail ? Half : 0; i < (trail ? PoolSize : Half); i++)
                if (pool[i].Remaining > 0f) live++;
            return live;
        }

        // رشقة من نقطة الإصابة، مخروطها باتجاه الضربة.
        public void Sparks(Vector3 position, Vector3 direction, Color color, int count, float speed = 4.5f)
        {
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            Vector3 side = new Vector3(direction.z, 0f, -direction.x);
            for (int i = 0; i < count; i++)
            {
                float angle = turn++ * 2.39996f;                  // الزاوية الذهبية: توزع بلا تكرار
                float spread = 0.35f + 0.65f * ((turn * 7 % 10) / 10f);
                Vector3 velocity = (direction * 0.8f + side * (Mathf.Cos(angle) * spread)
                    + Vector3.up * (0.45f + Mathf.Sin(angle) * spread * 0.7f)) * (speed * (0.6f + 0.5f * spread));
                float size = 0.035f + 0.035f * spread;
                Spawn(position, Quaternion.LookRotation(velocity, Vector3.up),
                    new Vector3(size, size, size * 3.2f), velocity, SparkLife * (0.6f + 0.4f * spread), color, false);
            }
        }

        // قطعة من شريط القوس الذي يقطعه النصل بين إطارين.
        public void Trail(Vector3 from, Vector3 to, Vector3 bladeDirection, float height, Color color)
        {
            Vector3 along = to - from;
            float length = along.magnitude;
            if (length < 0.01f)
                return;
            Spawn(from + along * 0.5f, Quaternion.LookRotation(along, bladeDirection),
                new Vector3(0.012f, height, length), Vector3.zero, TrailLife, color, true);
        }

        private void Spawn(Vector3 position, Quaternion rotation, Vector3 size, Vector3 velocity,
            float life, Color color, bool trail)
        {
            int slot = trail ? Half + nextTrail : nextSpark;
            if (trail) nextTrail = (nextTrail + 1) % Half;
            else nextSpark = (nextSpark + 1) % Half;
            if (pool[slot].Body == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = trail ? "CombatTrail" : "CombatSpark";
                go.transform.SetParent(transform, false);
                var solid = go.GetComponent<Collider>();
                if (solid != null)
                {
                    solid.enabled = false;
                    Destroy(solid);
                }
                pool[slot].Body = go.transform;
                pool[slot].Renderer = go.GetComponent<Renderer>();
                pool[slot].Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var unlit = trail ? World.WorldBuilder.TransparentUnlit(color) : World.WorldBuilder.Unlit(color);
                if (unlit != null) pool[slot].Renderer.material = unlit;
                else if (trail) pool[slot].Renderer.forceRenderingOff = true; // أثر مصمت أسوأ من لا أثر
            }
            var body = pool[slot].Body;
            body.position = position;
            body.rotation = rotation;
            body.localScale = size;
            pool[slot].Renderer.material.color = trail ? new Color(color.r, color.g, color.b, TrailAlpha) : color;
            pool[slot].Renderer.enabled = true;
            pool[slot].Velocity = velocity;
            pool[slot].Size = size;
            pool[slot].Life = life;
            pool[slot].Remaining = life;
        }

        // الشرر بالزمن الحقيقي (يتطاير أثناء تجميد الإصابة)، والأثر بزمن اللعبة (يتجمد مع النصل).
        private void Update() => Tick(Time.unscaledDeltaTime, Time.deltaTime);

        public void Tick(float dt) => Tick(dt, dt);

        public void Tick(float sparkDt, float trailDt)
        {
            for (int i = 0; i < PoolSize; i++)
            {
                if (pool[i].Remaining <= 0f)
                    continue;
                bool trail = i >= Half;
                float dt = trail ? trailDt : sparkDt;
                pool[i].Remaining -= dt;
                if (pool[i].Remaining <= 0f)
                {
                    pool[i].Renderer.enabled = false;
                    continue;
                }
                float left = pool[i].Remaining / pool[i].Life;
                Vector3 size = pool[i].Size;
                if (trail)
                {
                    pool[i].Body.localScale = new Vector3(size.x, size.y * left, size.z);
                    continue;
                }
                pool[i].Velocity += Vector3.up * (-Gravity * dt);
                pool[i].Body.position += pool[i].Velocity * dt;
                pool[i].Body.localScale = size * left;
            }
        }
    }
}
