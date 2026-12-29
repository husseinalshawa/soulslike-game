using System.Collections.Generic;
using SoulsGame.Core;
using SoulsGame.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoulsGame.Visuals
{
    // معالم العالم وتفاصيله من طقم Blender: قرية، مقابر، معسكرات، أطلال، وإطار
    // خاص لكل حلبة زعيم. كل قطعة صلبة تتجنب الأعداء والغنائم والشخصيات تلقائياً.
    public class WorldDetails
    {
        public static readonly Vector3 Village = new Vector3(38f, 0f, -114f);

        private enum Solid { None, Box, Mesh, Trunk }

        private readonly ArtLibrary art;
        private readonly Transform root;
        private readonly System.Random rng = new System.Random(4242);
        private readonly List<(Vector3 p, float r)> keepClear = new List<(Vector3, float)>();
        private readonly List<(Vector3 p, float r)> taken = new List<(Vector3, float)>();
        public int Placed { get; private set; }

        private WorldDetails(ArtLibrary art, GameBootstrap game)
        {
            this.art = art;
            root = new GameObject("WorldDetails").transform;
            if (game == null) return;
            foreach (var e in game.AllEnemies) if (e != null) keepClear.Add((e.transform.position, 6f));
            foreach (var p in game.Pickups) if (p != null) keepClear.Add((p.transform.position, 2.2f));
            foreach (var p in game.WorldWeapons) if (p != null) keepClear.Add((p.transform.position, 2.2f));
            if (game.Loop.graceMarkers != null) foreach (var g in game.Loop.graceMarkers) if (g != null) keepClear.Add((g.transform.position, 3.5f));
            if (game.Loop.npcs != null) foreach (var n in game.Loop.npcs) if (n != null) keepClear.Add((n.transform.position, 2.8f));
            foreach (var b in GameBootstrap.BossGrounds) keepClear.Add((b, GameBootstrap.BossGroundRadius + 0.5f));
            keepClear.Add((new Vector3(0f, 0f, -12f), 3f));
            keepClear.Add((new Vector3(5f, 0f, -30f), 4f)); // الحصان
        }

        public static WorldDetails Build(ArtLibrary art, GameBootstrap game)
        {
            if (art == null || art.kit == null) return null;
            var d = new WorldDetails(art, game);
            d.BuildFort(); d.BuildVillage(); d.BuildGraveyard(); d.BuildGoblinCamp(); d.BuildEmber(); d.BuildEyeless();
            d.BuildMarsh(); d.BuildRotroot(); d.BuildNorth(); d.BuildCamps(); d.BuildCave(); d.BuildWaysides(); d.BuildForests(); d.BuildUndergrowth();
            return d;
        }

        private float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        private T Pick<T>(params T[] o) => o[rng.Next(o.Length)];

        public bool Blocked(float x, float z, float radius)
        {
            foreach (var (p, r) in keepClear)
            {
                float dx = p.x - x, dz = p.z - z, k = r + radius;
                if (dx * dx + dz * dz < k * k) return true;
            }
            return false;
        }

        private bool Crowded(float x, float z, float radius)
        {
            foreach (var (p, r) in taken)
            {
                float dx = p.x - x, dz = p.z - z, k = r + radius;
                if (dx * dx + dz * dz < k * k) return true;
            }
            return false;
        }

        private Transform Put(string piece, float x, float z, float yaw, float scale = 1f, Solid solid = Solid.None, float radius = 0f, float y = float.NaN, float tilt = 0f)
        {
            if (radius > 0f && Blocked(x, z, radius)) return null;
            if (solid != Solid.None && radius > 0f && radius < 2f && !OffRoad(x, z, radius)) return null;
            var source = art.kit.transform.Find(piece);
            if (source == null) { Debug.LogWarning("WorldDetails: قطعة ناقصة " + piece); return null; }
            if (float.IsNaN(y))
            {
                // القطع العريضة تجلس على أخفض نقطة تحتها كي لا تطفو على المنحدر
                float h = WorldHeightmap.GetHeight(x, z), e = Mathf.Max(0.3f, radius * 0.7f);
                y = Mathf.Min(h, Mathf.Min(Mathf.Min(WorldHeightmap.GetHeight(x + e, z), WorldHeightmap.GetHeight(x - e, z)),
                    Mathf.Min(WorldHeightmap.GetHeight(x, z + e), WorldHeightmap.GetHeight(x, z - e)))) - 0.04f;
            }
            var holder = new GameObject(piece).transform;
            holder.SetParent(root, false);
            var body = Object.Instantiate(source.gameObject, holder);
            body.transform.localPosition = Vector3.zero;
            holder.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(tilt, yaw, 0f));
            holder.localScale = Vector3.one * scale;
            Finish(holder.gameObject, body.GetComponentInChildren<MeshFilter>(), solid);
            if (radius > 0f) taken.Add((new Vector3(x, 0f, z), radius));
            Placed++;
            return holder;
        }

        private static void Finish(GameObject holder, MeshFilter filter, Solid solid)
        {
            var r = filter.GetComponent<MeshRenderer>();
            float size = r.bounds.size.magnitude;
            var lod = holder.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(size > 7f ? 0.012f : 0.018f, new Renderer[] { r }) });
            lod.RecalculateBounds();
            if (size < 1.4f) r.shadowCastingMode = ShadowCastingMode.Off;
            if (solid == Solid.Mesh) filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            else if (solid == Solid.Box) filter.gameObject.AddComponent<BoxCollider>();
            else if (solid == Solid.Trunk)
            {
                var c = holder.AddComponent<CapsuleCollider>();
                c.radius = 0.38f; c.height = 5f; c.center = Vector3.up * 2.2f;
            }
        }

        private void Scan(GameObject[] prefabs, float x, float z, float size, float sink = 0.1f, float y = float.NaN, bool solid = false)
        {
            if (prefabs == null || prefabs.Length == 0) return;
            if (solid && Blocked(x, z, size * 0.5f)) return;
            if (float.IsNaN(y)) y = WorldHeightmap.GetHeight(x, z);
            var go = Object.Instantiate(prefabs[rng.Next(prefabs.Length)], root);
            go.transform.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f) * go.transform.rotation;
            var rs = go.GetComponentsInChildren<Renderer>();
            // مسح ضوئي متعدد القطع: قطعة واحدة عشوائية تكفي
            if (rs.Length > 1) { int keep = rng.Next(rs.Length); for (int i = 0; i < rs.Length; i++) if (i != keep) Object.DestroyImmediate(rs[i].gameObject); rs = go.GetComponentsInChildren<Renderer>(); }
            if (rs.Length == 0) { Object.Destroy(go); return; }
            float big = Mathf.Max(rs[0].bounds.size.x, Mathf.Max(rs[0].bounds.size.y, rs[0].bounds.size.z));
            if (big < 1e-4f) return;
            go.transform.localScale *= size / big;
            var b = rs[0].bounds;
            go.transform.position += new Vector3(x - b.center.x, y - b.min.y - b.size.y * sink, z - b.center.z);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            if (solid) rs[0].gameObject.AddComponent<BoxCollider>();
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(size > 3f ? 0.012f : 0.022f, rs) }); lod.RecalculateBounds();
            if (size < 1.2f) rs[0].shadowCastingMode = ShadowCastingMode.Off;
            Placed++;
        }

        private void Glow(Vector3 p, Color c, float range, float power, bool flicker = true)
        {
            var l = new GameObject("DetailLight").AddComponent<Light>();
            l.transform.SetParent(root, false); l.transform.position = p;
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = power; l.shadows = LightShadows.None;
            if (flicker) l.gameObject.AddComponent<Flicker>();
        }

        private static readonly Color Fire = new Color(1f, 0.55f, 0.2f);

        private void Torch(float x, float z, string piece = "Torch")
        {
            var t = Put(piece, x, z, R(0f, 360f), 1f, Solid.None, 0.3f);
            if (t != null) Glow(t.position + Vector3.up * (piece == "Torch" ? 2.3f : 1.7f), Fire, 9f, 2.4f);
        }

        // يوزع حول مركز مع فتحة نحو الطريق
        private void Ring(Vector3 c, float radius, int count, float gapAzimuth, float gap, System.Action<float, float, float> place, float jitter = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = 360f * i / count + R(-jitter, jitter);
                if (Mathf.Abs(Mathf.DeltaAngle(a, gapAzimuth)) < gap) continue;
                float rad = a * Mathf.Deg2Rad, r = radius + R(-jitter, jitter) * 0.1f;
                place(c.x + Mathf.Sin(rad) * r, c.z + Mathf.Cos(rad) * r, a);
            }
        }

        // ---- المواقع ----

        private void BuildFort()
        {
            const float w = 20.5f;
            float y = WorldHeightmap.FortPlateauHeight;
            // شرفات فوق الأسوار: شبكة واحدة مدمجة
            var parts = new List<CombineInstance>();
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            void Block(Vector3 p, Vector3 s) => parts.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(p, Quaternion.Euler(R(-1.5f, 1.5f), R(-3f, 3f), R(-1.5f, 1.5f)), s) });
            for (float t = -w; t <= w; t += 1.9f)
                foreach (float s in new[] { -1f, 1f })
                {
                    if (rng.NextDouble() < 0.16) continue;
                    if (!(s < 0f && Mathf.Abs(t) < 3.4f) && !(s > 0f && t > 1.4f && t < 6.6f)) Block(new Vector3(t, y + 4.4f, s * w), new Vector3(1.05f, 0.95f, 1.15f));
                    Block(new Vector3(s * w, y + 4.4f, t), new Vector3(1.15f, 0.95f, 1.05f));
                }
            var merlons = new Mesh { name = "Merlons" };
            merlons.CombineMeshes(parts.ToArray(), true, true);
            var go = new GameObject("Merlons"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = merlons; go.AddComponent<MeshRenderer>().sharedMaterial = art.kitMossy;

            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f }) Put("Tower", sx * 23.4f, sz * 23.4f, 45f * sx * sz + (sz < 0 ? 0f : 180f), 0.72f, Solid.Mesh, 0.1f);
                foreach (float z in new[] { -13f, -4f, 13f }) { Put("Banner", sx * 19.4f, z, 90f * sx, 0.85f); }
                foreach (float z in new[] { -8.5f, 8.5f }) Torch(sx * 19.2f, z);
                foreach (float z in new[] { -17.5f, 17.5f }) Put(z < 0 ? "Column" : "ColumnBroken", sx * 17f, z, R(0f, 360f), 0.8f, Solid.Box, 0.6f);
                Put("Rubble", sx * 18.4f, 1.5f * sx + 5f, R(0f, 360f), 0.7f);
                Torch(sx * 4.6f, -22.4f, "Brazier");
                Put("Banner", sx * 6.4f, -21.5f, 0f);
                Put("Fence", sx * 9f, -27f, 12f * sx); Put("Cart", sx * 14f, -28f, 70f * sx, 1f, Solid.Box, 1.6f);
            }
            Arch(0f, -36f, 0f, 1.1f);
            Put("Skulls", -15.5f, 15f, 20f); Put("Candles", 15.6f, 15.8f, 0f); Put("Candles", -16.5f, -16.2f, 70f);
        }

        private void BuildVillage()
        {
            Vector3 v = Village;
            Put("Well", v.x, v.z, 25f, 1f, Solid.Mesh, 1.5f);
            var houses = new (string n, float a, float r)[] { ("House_A", 20f, 13f), ("House_Ruin", 78f, 14f), ("House_B", 128f, 13.5f), ("Barn_Ruin", 186f, 16f), ("House_B", 250f, 14f) };
            foreach (var (n, a, r) in houses)
            {
                float rad = a * Mathf.Deg2Rad, x = v.x + Mathf.Sin(rad) * r, z = v.z + Mathf.Cos(rad) * r;
                var h = Put(n, x, z, a, 1f, Solid.Mesh, 4.6f); // الباب نحو الساحة
                if (h != null && !n.Contains("Ruin")) Glow(new Vector3(x - Mathf.Sin(rad) * 4.2f, h.position.y + 1.9f, z - Mathf.Cos(rad) * 4.2f), new Color(1f, 0.6f, 0.28f), 8f, 2f, false);
            }
            Put("Cart", v.x + 5f, v.z - 4f, 60f, 1f, Solid.Box, 1.6f);
            for (int i = 0; i < 7; i++) Put("Crate", v.x + R(-9f, 9f), v.z + R(-9f, 9f), R(0f, 90f), R(0.7f, 1.05f), Solid.Box, 0.7f);
            Ring(v, 22f, 26, 330f, 26f, (x, z, a) => { if (GroundMap.Path(x, z) < 0.2f && !Crowded(x, z, 1f)) Put("Fence", x, z, a + R(-6f, 6f), 1f, Solid.Box, 0.5f); }, 2f);
            Torch(v.x - 4f, v.z + 5f); Torch(v.x + 4.5f, v.z + 4f); Torch(v.x + 1f, v.z - 6.5f);
            Put("Signpost", 6f, -101.5f, 40f); Put("Cage", v.x - 8f, v.z + 8f, 200f, 1f, Solid.None, 0.4f);
        }

        private void BuildGraveyard()
        {
            Vector3 c = GameBootstrap.BossGrounds[4];
            const float road = 85f;
            string[] stones = { "Grave_A", "Grave_B", "Grave_C", "Grave_Cross", "Grave_A", "Tomb" };
            foreach (float r in new[] { 17.5f, 21f, 24.5f, 28f, 32f })
                Ring(c, r, Mathf.RoundToInt(r * 1.35f), road, 13f, (x, z, a) =>
                {
                    if (rng.NextDouble() < 0.24 || Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) > 190f || Crowded(x, z, 1f)) return;
                    string n = Pick(stones);
                    Put(n, x, z, a + R(-9f, 9f), R(0.85f, 1.2f), n == "Grave_Cross" || n == "Tomb" ? Solid.Box : Solid.None, 0.7f, float.NaN, R(-5f, 5f));
                }, 1.5f);
            foreach (float a in new[] { 20f, 150f, 235f, 310f })
            {
                float rad = a * Mathf.Deg2Rad, x = c.x + Mathf.Sin(rad) * 37f, z = c.z + Mathf.Cos(rad) * 37f;
                Put("Crypt", x, z, a, 1.1f, Solid.Mesh, 4f);
                Put("Candles", x - Mathf.Sin(rad) * 4.6f, z - Mathf.Cos(rad) * 4.6f, 0f);
                Glow(new Vector3(x - Mathf.Sin(rad) * 4.6f, WorldHeightmap.GetHeight(x, z) + 1f, z - Mathf.Cos(rad) * 4.6f), new Color(0.7f, 0.6f, 1f), 7f, 1.8f);
            }
            Ring(c, 44f, 60, road, 8f, (x, z, a) => { if (rng.NextDouble() > 0.2 && Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < 192f && !Crowded(x, z, 1.6f)) Put("IronFence", x, z, a, 1f, Solid.Box, 0.6f); });
            float ga = road * Mathf.Deg2Rad;
            Arch(c.x + Mathf.Sin(ga) * 43f, c.z + Mathf.Cos(ga) * 43f, road, 1.1f);
            for (int i = 0; i < 9; i++) { float a = R(0f, 360f) * Mathf.Deg2Rad, r = R(16f, 40f); Put(Pick("DeadTree_A", "DeadTree_B", "DeadTree_D"), c.x + Mathf.Sin(a) * r, c.z + Mathf.Cos(a) * r, R(0f, 360f), R(0.8f, 1.2f), Solid.Trunk, 1.2f); }
            Ring(c, 15.6f, 12, road, 14f, (x, z, a) => Put(Pick("Skulls", "Candles", "Skulls"), x, z, a, R(1f, 1.5f)), 6f);
        }

        private void BuildGoblinCamp()
        {
            Vector3 c = GameBootstrap.BossGrounds[0];
            const float road = 270f;
            Ring(c, 24f, 32, road, 16f, (x, z, a) => { if (rng.NextDouble() > 0.12) Put("Palisade", x, z, a, R(0.95f, 1.15f), Solid.Box, 0.5f); });
            Ring(c, 18.5f, 7, road, 30f, (x, z, a) => Put("Tent", x, z, a + 90f + R(-15f, 15f), R(1f, 1.25f), Solid.Box, 2.2f), 7f);
            Ring(c, 27.5f, 14, road, 20f, (x, z, a) => Put("Spikes", x, z, a + 180f, 1.1f, Solid.None, 0.8f), 5f);
            Ring(c, 15.4f, 8, road, 20f, (x, z, a) => Put(Pick("Skulls", "Banner", "Crate"), x, z, a, 1f), 8f);
            foreach (float s in new[] { -1f, 1f })
            {
                Torch(c.x - 23f, c.z + s * 6.4f, "Brazier"); Put("Banner", c.x - 24.5f, c.z + s * 5.4f, 90f, 1.15f);
                Put("Cage", c.x - 17f, c.z + s * 9.5f, s * 90f, 1f, Solid.None, 0.5f);
            }
        }

        private void BuildEmber()
        {
            Vector3 c = GameBootstrap.BossGrounds[2];
            Put("GiantRibs", c.x + 4f, c.z + 27f, 80f, 1.3f, Solid.None, 3f);
            Put("GiantRibs", c.x + 22f, c.z - 14f, 110f, 1.1f, Solid.None, 3f);
            Ring(c, 17f, 10, 275f, 20f, (x, z, a) =>
            {
                var t = Put(Pick("Obelisk", "ColumnBroken", "Brazier"), x, z, a, R(0.9f, 1.2f), Solid.Box, 0.7f);
                if (t != null && t.name == "Brazier") Glow(t.position + Vector3.up * 1.8f, Fire, 10f, 3f);
            }, 5f);
            for (int i = 0; i < 26; i++)
            {
                float a = R(0f, 360f) * Mathf.Deg2Rad, r = R(19f, 48f), x = c.x + Mathf.Sin(a) * r, z = c.z + Mathf.Cos(a) * r;
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) > 192f || GroundMap.Path(x, z) > 0.1f || Crowded(x, z, 1.4f)) continue;
                if (i % 3 == 0) Put(Pick("RuinWall_A", "RuinWall_B", "RuinWall_C"), x, z, R(0f, 360f), 1f, Solid.Mesh, 3f);
                else if (i % 3 == 1) Put(Pick("DeadTree_C", "DeadTree_D"), x, z, R(0f, 360f), R(0.8f, 1.1f), Solid.Trunk, 1.2f);
                else Scan(art.boulders, x, z, R(2f, 5f), 0.25f, float.NaN, true);
            }
        }

        private void BuildEyeless()
        {
            Vector3 c = GameBootstrap.BossGrounds[1];
            Ring(c, 16.5f, 9, 90f, 16f, (x, z, a) =>
            {
                var t = Put("Obelisk", x, z, a, R(0.9f, 1.35f), Solid.Box, 0.8f, float.NaN, R(-7f, 7f));
                if (t != null) Glow(t.position + new Vector3(c.x - x, 0f, c.z - z).normalized * 1.3f + Vector3.up * 2.2f, new Color(0.3f, 0.75f, 1f), 7f, 1.6f, false);
            }, 3f);
            Ring(c, 15.2f, 14, 90f, 14f, (x, z, a) => Put(Pick("Candles", "Skulls", "Shrooms"), x, z, a), 9f);
            Ring(c, 23f, 9, 90f, 25f, (x, z, a) => Scan(art.boulders, x, z, R(2.4f, 5.5f), 0.25f, float.NaN, true), 9f);
        }

        private void BuildMarsh()
        {
            Vector3 m = WorldHeightmap.MarshCenter, k = GameBootstrap.BossGrounds[3];
            Ring(k, 16.5f, 12, 215f, 18f, (x, z, a) =>
            {
                float d = Vector2.Distance(new Vector2(x, z), new Vector2(m.x, m.z));
                Put(Pick("ColumnBroken", "Column", "Tomb", "RuinWall_B"), x, z, a, 0.95f, Solid.Box, d < 35f ? 0.9f : 1.4f);
            }, 4f);
            Ring(m, 40f, 26, 215f, 14f, (x, z, a) =>
            {
                if (Crowded(x, z, 1.5f)) return;
                int k2 = rng.Next(5);
                if (k2 == 0) Put(Pick("RuinWall_A", "RuinWall_B"), x, z, a, 1f, Solid.Mesh, 2.6f);
                else if (k2 < 3) Put(Pick("DeadTree_B", "DeadTree_D", "DeadTree_A"), x, z, R(0f, 360f), R(0.8f, 1.2f), Solid.Trunk, 1.1f);
                else Scan(art.boulders, x, z, R(1.5f, 3.4f), 0.3f, float.NaN, true);
            }, 5f);
            // أشجار غارقة داخل الماء بعيداً عن الكنيسة
            Ring(m, 27f, 13, 215f, 20f, (x, z, a) => { if (Mathf.Abs(x - m.x) > 13f) Put(Pick("DeadTree_B", "DeadTree_D"), x, z, R(0f, 360f), R(0.6f, 1f), Solid.Trunk, 1f); }, 9f);
            float fy = WorldHeightmap.MarshFloorY + 0.3f;
            foreach (float s in new[] { -1f, 1f })
            {
                Put("Candles", m.x + s * 2.2f, m.z + 11.4f, 0f, 1.2f, Solid.None, 0f, fy);
                Put("Candles", m.x + s * 5.6f, m.z + 2f, 90f, 1f, Solid.None, 0f, fy);
                Glow(new Vector3(m.x + s * 5.6f, fy + 1.2f, m.z + 2f), new Color(1f, 0.7f, 0.4f), 8f, 2f);
                Glow(new Vector3(m.x + s * 5.6f, fy + 2f, m.z - 7f), new Color(0.4f, 1f, 0.85f), 9f, 1.8f, false);
                Put("Rubble", m.x + s * 8f, m.z + 5f, R(0f, 360f), 0.9f, Solid.None, 0f, fy - 0.2f);
                Put("Banner", m.x + s * 6f, m.z + 16.8f, 180f, 0.9f, Solid.None, 0f, fy);
            }
            Glow(new Vector3(m.x, fy + 1.8f, m.z + 11.5f), new Color(0.5f, 1f, 0.85f), 13f, 2.4f);
        }

        private void BuildRotroot()
        {
            Vector3 c = GameBootstrap.BossGrounds[5];
            Ring(c, 17f, 13, 130f, 20f, (x, z, a) => Put(Pick("DeadTree_A", "DeadTree_C", "DeadTree_C"), x, z, R(0f, 360f), R(1.1f, 1.7f), Solid.Trunk, 1.1f), 5f);
            Ring(c, 15.4f, 16, 130f, 12f, (x, z, a) =>
            {
                var t = Put("Shrooms", x, z, a, R(1f, 2.4f));
                if (t != null && rng.NextDouble() < 0.5) Glow(t.position + Vector3.up * 0.7f, new Color(0.3f, 1f, 0.6f), 6f, 1.6f, false);
            }, 8f);
        }

        private void BuildNorth()
        {
            Vector3 c = GameBootstrap.BossGrounds[6];
            // جادة أعمدة تقود إلى الحلبة
            for (int i = 0; i < 5; i++)
                foreach (float s in new[] { -1f, 1f })
                {
                    float z = c.z - 18f - i * 6.5f, x = GroundMap.SnapToRoad(new Vector2(z > 130f ? 30f - (z - 130f) * 0.235f : 46f - (z - 98f) * 0.5f, z)).x + s * 5.6f;
                    Put(rng.NextDouble() < 0.3 ? "ColumnBroken" : "Column", x, z, R(0f, 360f), 1.25f, Solid.Box, 0.8f);
                    if (i % 2 == 0) Torch(x - s * 1.4f, z, "Brazier");
                }
            Arch(27f, c.z - 15.8f, 0f, 1.2f);
            Ring(c, 17f, 12, 180f, 22f, (x, z, a) => Put(Pick("Column", "Banner", "Obelisk", "Column"), x, z, a, 1.3f, Solid.Box, 0.7f));
            Ring(c, 23f, 9, 180f, 26f, (x, z, a) => Put(Pick("RuinWall_A", "RuinWall_C"), x, z, a, 1.1f, Solid.Mesh, 3f), 3f);
            Put("Altar", c.x, c.z + 16.5f, 0f, 1.2f, Solid.Box); Put("Candles", c.x, c.z + 15.2f, 0f, 1.3f);
        }

        private void BuildCamps()
        {
            foreach (var c in new[] { GameBootstrap.Camp1Center, GameBootstrap.Camp2Center })
            {
                Ring(c, 9f, 5, 200f, 20f, (x, z, a) => Put("Tent", x, z, a + 90f, 1f, Solid.Box, 2f), 14f);
                Ring(c, 14f, 14, 200f, 32f, (x, z, a) => Put(Pick("Palisade", "Spikes", "Palisade"), x, z, a + 180f, 1f, Solid.None, 0.6f), 5f);
                Ring(c, 6f, 6, 200f, 10f, (x, z, a) => Put(Pick("Crate", "Skulls", "Crate"), x, z, a, 0.8f), 15f);
                Put("Banner", c.x + 3.5f, c.z + 4f, 30f, 1f, Solid.None, 0.3f); Put("Cage", c.x - 7f, c.z - 6f, 120f, 1f, Solid.None, 0.4f);
            }
        }

        private void BuildCave()
        {
            Vector3 m = WorldHeightmap.CaveMouthCenter, r = WorldBuilder.CaveRoomCenter;
            float y = WorldHeightmap.GetHeight(m.x, m.z);
            // كومة صخرية تخفي صندوق النفق وتجعله تلاً
            for (float x = -170f; x <= -135f; x += 3.1f)
            {
                bool room = x < -153f;
                foreach (float s in new[] { -1f, 1f }) Scan(art.cliffs, x, m.z + s * (room ? 10.6f : 7.4f), R(6f, 8.5f), 0.2f, y);
                for (float z = room ? -6f : -3.5f; z <= 6f; z += 4f) Scan(art.boulders, x, m.z + z, R(5f, 7f), 0.35f, y + 4.9f);
            }
            for (float z = -8f; z <= 8f; z += 4f) Scan(art.cliffs, -173f, m.z + z, R(6f, 9f), 0.2f, y);
            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i < 3; i++) Scan(art.boulders, -135.5f + i * 1.8f, m.z + s * (7.2f + i * 0.9f), 7f - i * 1.3f, 0.2f, y);
                Torch(-128.5f, m.z + s * 5.4f);
            }
            for (float z = -5f; z <= 5f; z += 2.5f) Scan(art.boulders, -134.6f, m.z + z, R(4.4f, 5.6f), 0.3f, y + 3.9f);
            for (int i = 0; i < 12; i++)
            {
                float x = R(-168f, -145f), z = m.z + (rng.Next(2) * 2 - 1) * (x < -156f ? R(4.5f, 6.4f) : R(3.2f, 3.7f));
                var t = Put(i % 4 == 3 ? "Skulls" : "Shrooms", x, z, R(0f, 360f), R(0.9f, 1.7f), Solid.None, 0f, y);
                if (i % 4 == 0) Glow(t.position + Vector3.up * 0.8f, new Color(0.3f, 1f, 0.85f), 7f, 1.8f, false);
            }
            Glow(new Vector3(r.x, y + 2.6f, r.z), new Color(0.35f, 0.7f, 1f), 11f, 1.4f, false);
        }

        // بوابة قوطية يمر الطريق من وسط فتحتها تماماً
        private void Arch(float x, float z, float yaw, float scale)
        {
            var p = GroundMap.SnapToRoad(new Vector2(x, z));
            Put("GothicArch", p.x, p.y, yaw, scale, Solid.Mesh);
        }

        // هل تحيط بالموضع أرض خالية من الطرق (القطع الطويلة لا تسد طريقاً)
        private static bool OffRoad(float x, float z, float r)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                if (GroundMap.Path(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r) > 0.3f) return false;
            }
            return true;
        }

        private void BuildWaysides()
        {
            Put("ChapelRuin", -48f, 26f + 34f, 150f, 1.1f, Solid.Mesh, 8f);
            Put("Tower", 78f, -26f, 200f, 1f, Solid.Mesh, 5f); Put("Tower", -134f, 66f, 90f, 1.1f, Solid.Mesh, 5f); Put("Tower", -28f, -150f, 10f, 1f, Solid.Mesh, 5f);
            Put("ChapelRuin", 160f, -30f, 250f, 1f, Solid.Mesh, 8f); Put("House_Ruin", 77f, 74f, 200f, 1f, Solid.Mesh, 5f); Put("Barn_Ruin", -60f, -22f, 30f, 1f, Solid.Mesh, 6f);
            Arch(-61f, 101.5f, 68f, 1.15f); Arch(112f, -140.6f, 100f, 1.15f);
            Put("Signpost", 6.5f, -46f, 200f); Put("Signpost", 48f, -84f, 90f); Put("Signpost", 70f, 4f, 30f); Put("Signpost", 42f, 100f, 300f); Put("Signpost", -96f, -10f, 0f);
            // على جانبي كل طريق: سياج مكسور، أطلال، صخور، مشاعل متباعدة
            int step = 0;
            foreach (var road in GroundMap.Roads)
                for (int i = 1; i < road.Length; i++)
                {
                    Vector2 a = road[i - 1], d = road[i] - a; float len = d.magnitude; d /= len;
                    var side = new Vector2(-d.y, d.x); float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                    for (float t = 5f; t < len; t += 7.5f, step++)
                    {
                        float s = step % 2 == 0 ? 1f : -1f; var p = a + d * t + side * (s * R(4.6f, 7.5f));
                        if (Mathf.Abs(p.x) < 27f && p.y > -29f && p.y < 46f) continue;
                        if (GroundMap.Path(p.x, p.y) > 0.05f || Crowded(p.x, p.y, 1.5f)) continue;
                        switch (step % 9)
                        {
                            case 0: if (OffRoad(p.x, p.y, 3.4f)) Put("RuinWall_B", p.x, p.y, yaw + 90f, 1f, Solid.Mesh, 2f); break;
                            case 1: case 5: Put("Fence", p.x, p.y, yaw + 90f + R(-8f, 8f), 1f, Solid.None, 0.8f); break;
                            case 2: Put(Pick("DeadTree_A", "DeadTree_B", "DeadTree_C"), p.x, p.y, R(0f, 360f), R(0.85f, 1.25f), Solid.Trunk, 1.1f); break;
                            case 3: Torch(p.x, p.y); break;
                            case 4: Scan(art.boulders, p.x, p.y, R(1.6f, 3.6f), 0.3f, float.NaN, true); break;
                            case 6: Put(Pick("Grave_Cross", "Grave_A", "Skulls"), p.x, p.y, yaw + 90f, 1f, Solid.None, 0.6f); break;
                            case 7: Put(Pick("Cart", "ColumnBroken", "Cage"), p.x, p.y, R(0f, 360f), 1f, Solid.None, 1f); break;
                            default: Put("Rubble", p.x, p.y, R(0f, 360f), 0.8f, Solid.None, 0.8f); break;
                        }
                    }
                }
        }

        private void BuildForests()
        {
            string[] pines = { "Pine_A", "Pine_B", "Pine_C", "Pine_D", "Pine_B" };
            Vector3 f = GameBootstrap.DarkForestCenter;
            Scatter(170, () => { float a = R(0f, 6.28f), d = Mathf.Sqrt(R(0f, 1f)) * 62f; return new Vector2(f.x + Mathf.Cos(a) * d, f.z + Mathf.Sin(a) * d); }, 1.5f,
                (x, z) => Put(rng.NextDouble() < 0.84 ? Pick(pines) : Pick("DeadTree_A", "DeadTree_C"), x, z, R(0f, 360f), R(0.8f, 1.25f), Solid.Trunk, 1.3f));
            // حزام صنوبر على تلال الحدود يخفي حافة العالم
            Scatter(330, () => { float t = R(-197f, 197f), e = R(181f, 198f) * Pick(-1f, 1f); return rng.Next(2) == 0 ? new Vector2(t, e) : new Vector2(e, t); }, 1.4f,
                (x, z) => { if (GroundMap.Ash(x, z) < 0.3f) Put(Pick(pines), x, z, R(0f, 360f), R(0.85f, 1.4f), Solid.None, 1.2f); });
            // أجمات متفرقة في السهول
            for (int g = 0; g < 26; g++)
            {
                float cx = R(-170f, 170f), cz = R(-170f, 170f);
                if (Mathf.Abs(cx) < 40f && Mathf.Abs(cz) < 56f) continue;
                Scatter(7, () => new Vector2(cx + R(-11f, 11f), cz + R(-11f, 11f)), 1.7f,
                    (x, z) => { if (GroundMap.Ash(x, z) < 0.2f && GroundMap.Mud(x, z) < 0.5f) Put(Pick(pines), x, z, R(0f, 360f), R(0.6f, 1.1f), Solid.Trunk, 1.4f); });
            }
        }

        private void Scatter(int count, System.Func<Vector2> pick, float radius, System.Action<float, float> place)
        {
            for (int made = 0, tries = 0; made < count && tries < count * 6; tries++)
            {
                var p = pick();
                if (Blocked(p.x, p.y, radius) || Crowded(p.x, p.y, radius) || GroundMap.Path(p.x, p.y) > 0.02f || GroundMap.Cobble(p.x, p.y) > 0f) continue;
                if (p.x < -134f && p.x > -178f && p.y > 6f && p.y < 34f) continue;
                place(p.x, p.y); made++;
            }
        }

        private void BuildUndergrowth()
        {
            Vector3 f = GameBootstrap.DarkForestCenter;
            Scatter(260, () => { float a = R(0f, 6.28f), d = Mathf.Sqrt(R(0f, 1f)) * 60f; return new Vector2(f.x + Mathf.Cos(a) * d, f.z + Mathf.Sin(a) * d); }, 0.3f, (x, z) =>
            {
                int k = rng.Next(8);
                if (k == 0) Put("Shrooms", x, z, R(0f, 360f), R(0.7f, 1.5f));
                else if (k < 4) Scan(art.undergrowth, x, z, R(0.7f, 1.6f), 0.05f);
                else if (k == 4) Scan(art.branches, x, z, R(1.2f, 2.4f), 0.15f);
                else if (k == 5) Scan(art.boulders, x, z, R(0.8f, 2.4f), 0.3f);
                else Scan(art.plants, x, z, R(0.5f, 1.1f), 0.03f);
            });
            Scatter(620, () => new Vector2(R(-182f, 182f), R(-182f, 182f)), 0.3f, (x, z) =>
            {
                float ash = GroundMap.Ash(x, z);
                int k = rng.Next(6);
                if (ash > 0.3f || k == 0) Scan(art.boulders, x, z, R(0.5f, 1.9f), 0.3f);
                else if (k == 1) Scan(art.branches, x, z, R(1f, 2f), 0.15f);
                else Scan(art.plants, x, z, R(0.5f, 1.2f), 0.03f);
            });
        }
    }
}
