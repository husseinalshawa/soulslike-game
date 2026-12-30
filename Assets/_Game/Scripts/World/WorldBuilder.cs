using System.Collections.Generic;
using SoulsGame.Core;
using SoulsGame.Data;
using UnityEngine;

namespace SoulsGame.World
{
    // يبني العالم المفتوح برمجياً: قطع التضاريس (Mesh + MeshCollider)،
    // ثيم المرج الذابل، النثر، والكهف. كل المواضع من WorldHeightmap.
    public static class WorldBuilder
    {
        public const float ChunkSize = 50f;
        public const float Resolution = 2f;

        // مركز غرفة الكهف — يستخدمه بناء محتوى الكهف (أعداء، كنز، موقع راحة)
        public static readonly Vector3 CaveRoomCenter = new Vector3(-162f, 0f, 20f);

        public static Vector3 OnGround(float x, float z, float yOffset) =>
            new Vector3(x, WorldHeightmap.GetHeight(x, z) + yOffset, z);

        // يعيد عدد قطع التضاريس المبنية.
        public static int Build(WorldTheme theme,
            IReadOnlyList<Vector3> exclusionCenters, IReadOnlyList<float> exclusionRadii)
        {
            ApplyTheme(theme);
            int chunks = BuildTerrain(theme);
            BuildScatter(theme, exclusionCenters, exclusionRadii);
            BuildCave(theme);
            AshForest.Build(new GameObject("AshForest").transform, theme);
            BellTower.Build(new GameObject("BellTower").transform, theme);
            return chunks;
        }

        public static void ApplyTheme(WorldTheme theme)
        {
            var sunGo = GameObject.Find("Sun");
            if (sunGo == null) sunGo = new GameObject("Sun");
            var sun = sunGo.GetComponent<Light>();
            if (sun == null) sun = sunGo.AddComponent<Light>();
            ApplyThemeTo(theme, sun);
        }

        // نسخة بشمس مُمرَّرة (كاش المستدعي) — تحول اللون يستدعيها كل إطار بلا Find.
        public static void ApplyThemeTo(WorldTheme theme, Light sun)
        {
            if (sun != null)
            {
                sun.type = LightType.Directional;
                sun.intensity = theme.sunIntensity;
                sun.color = theme.sunColor;
                sun.transform.rotation = Quaternion.Euler(theme.sunPitchDegrees, theme.sunYawDegrees, 0f);
            }

            RenderSettings.fog = true;
            RenderSettings.fogColor = theme.fogColor;
            RenderSettings.fogDensity = theme.fogDensity;
            RenderSettings.ambientLight = theme.ambient;
        }

        private static int BuildTerrain(WorldTheme theme)
        {
            int chunksPerSide = (int)(WorldHeightmap.HalfSize * 2f / ChunkSize); // 8
            int count = 0;
            for (int cx = 0; cx < chunksPerSide; cx++)
                for (int cz = 0; cz < chunksPerSide; cz++)
                {
                    float originX = -WorldHeightmap.HalfSize + cx * ChunkSize;
                    float originZ = -WorldHeightmap.HalfSize + cz * ChunkSize;
                    BuildChunk($"Terrain_{cx}_{cz}", originX, originZ, theme);
                    count++;
                }
            return count;
        }

        // فتحة السلم في شبكة التضاريس (لا في دالة الارتفاع). حدودها مضاعفات
        // Resolution كي تُحذف خلايا كاملة بلا حواف مسننة.
        private const float StairMinX = 118f, StairMaxX = 122f;
        private const float StairMouthZ = 94f, StairHutEndZ = 104f;

        public static bool IsCryptStairOpening(float x, float z) =>
            x > StairMinX && x < StairMaxX && z > StairMouthZ && z < StairHutEndZ;

        // قرص الماء حول مركز المستنقع، ناقص فتحة السلم: أشعة من وسط الفتحة
        // تصل حافتها بمحيط القرص (وبزواياها الأربع كي تبقى الحافة مستقيمة).
        public static Mesh GenerateMarshWaterMesh()
        {
            var hole = new Vector3((StairMinX + StairMaxX) * 0.5f, 0f,
                (StairMouthZ + StairHutEndZ) * 0.5f) - WorldHeightmap.MarshCenter;
            float halfX = (StairMaxX - StairMinX) * 0.5f;
            float halfZ = (StairHutEndZ - StairMouthZ) * 0.5f;
            float corner = Mathf.Atan2(halfX, halfZ);

            var angles = new List<float> { corner, Mathf.PI - corner, Mathf.PI + corner, 2f * Mathf.PI - corner };
            for (int i = 0; i < 72; i++)
                angles.Add(i * 2f * Mathf.PI / 72f);
            angles.Sort();

            var vertices = new Vector3[angles.Count * 2];
            var triangles = new List<int>();
            for (int i = 0; i < angles.Count; i++)
            {
                var ray = new Vector3(Mathf.Sin(angles[i]), 0f, Mathf.Cos(angles[i]));
                float toEdge = Mathf.Min(halfX / Mathf.Max(Mathf.Abs(ray.x), 1e-5f),
                    halfZ / Mathf.Max(Mathf.Abs(ray.z), 1e-5f));
                float along = hole.x * ray.x + hole.z * ray.z;
                float toRim = -along + Mathf.Sqrt(along * along - hole.x * hole.x - hole.z * hole.z +
                    WorldHeightmap.MarshRadius * WorldHeightmap.MarshRadius);
                vertices[i * 2] = new Vector3(hole.x + ray.x * toEdge, 0f, hole.z + ray.z * toEdge);
                vertices[i * 2 + 1] = new Vector3(hole.x + ray.x * toRim, 0f, hole.z + ray.z * toRim);

                int a = i * 2, b = (i + 1) % angles.Count * 2;
                triangles.Add(a); triangles.Add(a + 1); triangles.Add(b + 1);
                triangles.Add(a); triangles.Add(b + 1); triangles.Add(b);
            }
            var mesh = new Mesh { vertices = vertices, triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static readonly Color AshGround = new Color(0.4f, 0.385f, 0.37f);

        public static Mesh GenerateChunkMesh(float originX, float originZ, WorldTheme theme)
        {
            int quads = (int)(ChunkSize / Resolution); // 25
            int vertsPerSide = quads + 1;

            var vertices = new Vector3[vertsPerSide * vertsPerSide];
            var colors = new Color[vertices.Length];
            for (int vz = 0; vz < vertsPerSide; vz++)
                for (int vx = 0; vx < vertsPerSide; vx++)
                {
                    float worldX = originX + vx * Resolution;
                    float worldZ = originZ + vz * Resolution;
                    float height = WorldHeightmap.GetHeight(worldX, worldZ);
                    int index = vz * vertsPerSide + vx;
                    // إحداثيات محلية نسبة لأصل القطعة
                    vertices[index] = new Vector3(vx * Resolution, height, vz * Resolution);
                    // عشب ذابل في المنخفض، صخر شاحب في المرتفع
                    float t = Mathf.Clamp01(height / WorldHeightmap.MaxHeight);
                    colors[index] = LerpColor(LerpColor(theme.grassColor, theme.highGroundColor, t), AshGround,
                        AshForest.Cover(worldX, worldZ));
                }

            var triangles = new List<int>(quads * quads * 6);
            for (int vz = 0; vz < quads; vz++)
                for (int vx = 0; vx < quads; vx++)
                {
                    if (IsCryptStairOpening(originX + (vx + 0.5f) * Resolution,
                            originZ + (vz + 0.5f) * Resolution))
                        continue;
                    int a = vz * vertsPerSide + vx;
                    int b = a + 1;
                    int c = a + vertsPerSide;
                    int d = c + 1;
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }

            var mesh = new Mesh();
            mesh.vertices = vertices;
            mesh.triangles = triangles.ToArray();
            mesh.colors = colors;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildChunk(string name, float originX, float originZ, WorldTheme theme)
        {
            var mesh = GenerateChunkMesh(originX, originZ, theme);
            var go = new GameObject(name);
            go.transform.position = new Vector3(originX, 0f, originZ);
            var filter = go.AddComponent<MeshFilter>();
            filter.mesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.material = LitMaterial(); // MeshRenderer مبني بالكود يبدأ بلا مادة
            renderer.material.color = theme.grassColor;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
        }

        // خامة شرر: لا تتأثر بالإضاءة فتبدو متوهجة.
        public static Material Unlit(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                return null;
            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            return material;
        }

        // URP Unlit شفاف، أو null حيث لا يتوفر الشيدر (الاختبارات) فيبقى اللون المصمت.
        public static Material TransparentUnlit(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                return null;
            var material = new Material(shader);
            material.SetFloat("_Surface", 1f); // Transparent
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_SrcBlend", 5f);  // SrcAlpha
            material.SetFloat("_DstBlend", 10f); // OneMinusSrcAlpha
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
            material.SetColor("_BaseColor", color);
            return material;
        }

        private static Material LitMaterial() =>
            new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));

        private static Color LerpColor(Color a, Color b, float t) =>
            new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t);

        private static void BuildScatter(WorldTheme theme,
            IReadOnlyList<Vector3> exclusionCenters, IReadOnlyList<float> exclusionRadii)
        {
            var parent = new GameObject("Scatter");
            foreach (var item in WorldScatter.Generate(exclusionCenters, exclusionRadii))
            {
                switch (item.Kind)
                {
                    case ScatterKind.DeadTree: BuildDeadTree(item, theme, parent.transform); break;
                    case ScatterKind.Rock: BuildRock(item, theme, parent.transform); break;
                    default: BuildRuin(item, theme, parent.transform); break;
                }
            }
        }

        private static void BuildDeadTree(ScatterItem item, WorldTheme theme, Transform parent)
        {
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "DeadTree";
            trunk.transform.SetParent(parent, false);
            float height = 3.5f * item.Scale;
            trunk.transform.position = item.Position + Vector3.up * (height * 0.5f);
            trunk.transform.localScale = new Vector3(0.3f * item.Scale, height * 0.5f, 0.3f * item.Scale);
            trunk.transform.rotation = Quaternion.Euler(0f, item.Rotation, 0f);
            GameBootstrap.Tint(trunk, theme.deadTreeColor);

            for (int i = 0; i < 2; i++)
            {
                var branch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                branch.name = "Branch";
                branch.transform.SetParent(trunk.transform, false);
                branch.transform.localPosition = new Vector3(0f, 0.5f + i * 0.3f, 0f);
                branch.transform.localRotation = Quaternion.Euler(50f + i * 30f, item.Rotation + i * 140f, 0f);
                branch.transform.localScale = new Vector3(0.4f, 1.2f, 0.4f);
                GameBootstrap.Tint(branch, theme.deadTreeColor);
                var branchCollider = branch.GetComponent<Collider>();
                if (branchCollider != null) branchCollider.enabled = false;
            }
        }

        private static void BuildRock(ScatterItem item, WorldTheme theme, Transform parent)
        {
            var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock.name = "Rock";
            rock.transform.SetParent(parent, false);
            float size = 1.2f * item.Scale;
            rock.transform.position = item.Position + Vector3.up * (size * 0.35f);
            rock.transform.localScale = new Vector3(size, size * 0.7f, size * 0.9f);
            rock.transform.rotation = Quaternion.Euler(item.Rotation * 0.1f, item.Rotation, item.Rotation * 0.08f);
            GameBootstrap.Tint(rock, theme.rockColor);
        }

        private static void BuildRuin(ScatterItem item, WorldTheme theme, Transform parent)
        {
            for (int i = 0; i < 3; i++)
            {
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = "RuinBlock";
                block.transform.SetParent(parent, false);
                float angle = item.Rotation + i * 120f;
                var offset = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad)) * 1.2f;
                block.transform.position = item.Position + offset + Vector3.up * 0.5f;
                block.transform.localScale = new Vector3(1f, 1f + (i % 2) * 0.8f, 1f) * item.Scale;
                block.transform.rotation = Quaternion.Euler(0f, angle, i * 8f);
                GameBootstrap.Tint(block, theme.ruinColor);
            }
        }

        private static void BuildCave(WorldTheme theme)
        {
            Vector3 mouth = WorldHeightmap.CaveMouthCenter;
            float floorY = WorldHeightmap.GetHeight(mouth.x, mouth.z);
            Vector3 room = CaveRoomCenter;

            // أرضية النفق والغرفة (مستوية على ارتفاع الفم)
            // أعلى من التضاريس ومن بعضهما بسنتيمترات: لا تنازع رسم
            Box("CaveFloor", new Vector3((mouth.x + room.x) * 0.5f, floorY - 0.46f, mouth.z), new Vector3(34f, 1f, 8f), theme.caveColor);
            Box("CaveRoomFloor", new Vector3(room.x, floorY - 0.44f, room.z), new Vector3(14f, 1f, 14f), theme.caveColor);
            // جدران وسقف النفق
            Box("CaveWall_N", new Vector3((mouth.x + room.x) * 0.5f, floorY + 2f, mouth.z + 4.5f), new Vector3(34f, 4f, 1f), theme.caveColor);
            Box("CaveWall_S", new Vector3((mouth.x + room.x) * 0.5f, floorY + 2f, mouth.z - 4.5f), new Vector3(34f, 4f, 1f), theme.caveColor);
            Box("CaveCeiling", new Vector3((mouth.x + room.x) * 0.5f, floorY + 4.5f, mouth.z), new Vector3(34f, 1f, 10f), theme.caveColor);
            // غرفة الكهف
            Box("CaveRoom_N", new Vector3(room.x, floorY + 2f, room.z + 7.5f), new Vector3(16f, 4f, 1f), theme.caveColor);
            Box("CaveRoom_S", new Vector3(room.x, floorY + 2f, room.z - 7.5f), new Vector3(16f, 4f, 1f), theme.caveColor);
            Box("CaveRoom_W", new Vector3(room.x - 7.5f, floorY + 2f, room.z), new Vector3(1f, 4f, 16f), theme.caveColor);
            Box("CaveRoomCeiling", new Vector3(room.x, floorY + 4.5f, room.z), new Vector3(16f, 1f, 16f), theme.caveColor);
        }

        private static void Box(string name, Vector3 position, Vector3 scale, Color color) =>
            GameBootstrap.CreateBox(name, position, scale, color);

        public struct ChapelBuildResult
        {
            public Vector3 AltarPosition;
            public GameObject WaterPlane;
        }

        // الكنيسة الغارقة: أرضية حجرية، جدران متهدمة بفتحات، صفا أعمدة،
        // مذبح في الصدر الشمالي، وسطح ماء يغمر حوض المستنقع.
        public static ChapelBuildResult BuildChapel(Transform parent, WorldTheme theme)
        {
            Vector3 c = WorldHeightmap.MarshCenter; // (120, 0, 80)
            float floorY = WorldHeightmap.MarshFloorY;
            Color stone = theme.ruinColor;

            ChapelBox(parent, "ChapelFloor",
                new Vector3(c.x, floorY + 0.15f, c.z + 2f), new Vector3(18f, 0.3f, 24f), stone);
            // آخر 4م شمالاً شريطان جانبيان فقط: بينهما فم سلم السرداب
            ChapelBox(parent, "ChapelFloor_NW",
                new Vector3(c.x - 6f, floorY + 0.15f, c.z + 16f), new Vector3(6f, 0.3f, 4f), stone);
            ChapelBox(parent, "ChapelFloor_NE",
                new Vector3(c.x + 6f, floorY + 0.15f, c.z + 16f), new Vector3(6f, 0.3f, 4f), stone);

            // الجدار الشمالي (خلف المذبح) شبه سليم، ومدخل السرداب يخترقه؛ الشرقي
            // والغربي متهدمان بفتحات؛ الجنوب مفتوح كله — هو المدخل.
            ChapelBox(parent, "ChapelWall_NW",
                new Vector3(c.x - 6f, floorY + 2.5f, c.z + 18f), new Vector3(6f, 5f, 1f), stone);
            ChapelBox(parent, "ChapelWall_NE",
                new Vector3(c.x + 6f, floorY + 2.5f, c.z + 18f), new Vector3(6f, 5f, 1f), stone);
            ChapelBox(parent, "ChapelWall_N_Lintel",
                new Vector3(c.x, floorY + 4.5f, c.z + 18f), new Vector3(6f, 1f, 1f), stone);
            ChapelBox(parent, "ChapelWall_W1",
                new Vector3(c.x - 9f, floorY + 2f, c.z - 4f), new Vector3(1f, 4f, 10f), stone);
            ChapelBox(parent, "ChapelWall_W2",
                new Vector3(c.x - 9f, floorY + 1.2f, c.z + 12f), new Vector3(1f, 2.4f, 8f), stone);
            ChapelBox(parent, "ChapelWall_E1",
                new Vector3(c.x + 9f, floorY + 1.5f, c.z - 2f), new Vector3(1f, 3f, 8f), stone);
            ChapelBox(parent, "ChapelWall_E2",
                new Vector3(c.x + 9f, floorY + 2.2f, c.z + 13f), new Vector3(1f, 4.4f, 6f), stone);

            // صفا أعمدة نحو المذبح
            for (int i = 0; i < 3; i++)
            {
                float z = c.z - 6f + i * 7f;
                ChapelBox(parent, $"ChapelColumn_W{i}",
                    new Vector3(c.x - 4f, floorY + 1.9f, z), new Vector3(0.8f, 3.8f, 0.8f), stone);
                ChapelBox(parent, $"ChapelColumn_E{i}",
                    new Vector3(c.x + 4f, floorY + 1.9f, z), new Vector3(0.8f, 3.8f, 0.8f), stone);
            }

            // المذبح — قلب الخاتمة (الصدر الشمالي: c.z + 10 = 90)
            Vector3 altarPosition = new Vector3(c.x, floorY + 0.9f, c.z + 10f);
            ChapelBox(parent, "ChapelAltar", altarPosition, new Vector3(2.4f, 1.2f, 1.2f),
                new Color(stone.r + 0.08f, stone.g + 0.06f, stone.b + 0.04f));

            // سطح الماء: قرص يطابق دائرة الحوض وينفتح فوق سلم السرداب
            // (بصري — بلا تصادم)
            var water = new GameObject("MarshWater");
            water.AddComponent<MeshFilter>().sharedMesh = GenerateMarshWaterMesh();
            water.AddComponent<MeshRenderer>().material = LitMaterial();
            water.transform.position = new Vector3(c.x, WorldHeightmap.MarshWaterY, c.z);
            GameBootstrap.Tint(water, new Color(0.25f, 0.4f, 0.42f));
            water.transform.SetParent(parent, true);

            // المواصفة: مستوى «شفاف» — إعداد URP Unlit شفاف حيث يتوفر الشيدر
            // (بيئة الاختبار ومشاريع بلا URP تبقى على اللون المصمت بأمان)
            var waterRenderer = water.GetComponent<Renderer>();
            var waterMaterial = TransparentUnlit(new Color(0.25f, 0.4f, 0.42f, 0.55f));
            if (waterRenderer != null && waterMaterial != null)
                waterRenderer.material = waterMaterial;

            return new ChapelBuildResult { AltarPosition = altarPosition, WaterPlane = water };
        }

        private static void ChapelBox(Transform parent, string name,
            Vector3 position, Vector3 scale, Color color)
        {
            var go = GameBootstrap.CreateBox(name, position, scale, color);
            go.transform.SetParent(parent, true);
        }

        // ---- سرداب الأجراس (المرحلة 7) ----

        // أرضية السرداب 10م تحت أرضية حوض المستنقع — كله صناديق، لا تضاريس.
        public static float CryptFloorY => WorldHeightmap.MarshFloorY - 10f;

        public struct CryptBuildResult
        {
            public Vector3 BossSpawn;
            public Vector3 GracePosition;
            public Vector3 SealPosition;
            public GameObject Seal;
            public Vector3 GateCenter;
            public Vector3[] GuardPositions;
        }

        // السرداب: ختم خلف المذبح، سلم هابط 10م، قاعة أجراس 26×34 مغلقة
        // بأربعة أجراس برونزية ساقطة، وفتحة جنوبية للبوابة.
        public static CryptBuildResult BuildCrypt(Transform parent, WorldTheme theme)
        {
            float chapelFloorY = WorldHeightmap.MarshFloorY;
            float floorY = CryptFloorY;
            Color stone = new Color(theme.caveColor.r + 0.04f, theme.caveColor.g + 0.04f,
                theme.caveColor.b + 0.05f);
            Color bronze = new Color(0.45f, 0.35f, 0.2f);

            // الختم: بوابة حجرية تملأ فم السلم من الأرضية للسقف (الغلاف يعطلها عند
            // AshPlaced). سماكتها 1م فقط: أسمك من ذلك يُبقي الواقف أمامها داخل نطاق
            // المذبح، فتحجب رسالته رسالتها.
            float chapelTop = chapelFloorY + 0.3f;
            Vector3 sealPosition = new Vector3(120f, chapelFloorY + 1.65f, StairMouthZ);
            var seal = GameBootstrap.CreateBox("CryptSeal", sealPosition,
                new Vector3(4.2f, 2.7f, 1f), new Color(0.3f, 0.28f, 0.33f));
            seal.transform.SetParent(parent, true);

            // السلم: من أرضية الكنيسة إلى أرضية السرداب بعتبات متساوية ~0.41م —
            // دون stepOffset اللاعب (0.5)، وإلا نزل ولم يستطع الصعود.
            const int stairCount = 24;
            const float stairEndZ = 114f;
            float rise = (chapelTop - floorY) / (stairCount + 1);
            float tread = (stairEndZ - StairMouthZ) / stairCount;
            for (int i = 0; i < stairCount; i++)
                ChapelBox(parent, $"CryptStair_{i}",
                    new Vector3(120f, chapelTop - (i + 1) * rise - 0.5f,
                        StairMouthZ + (i + 0.5f) * tread),
                    new Vector3(4f, 1f, tread), stone);

            // جدران البئر تحت الأرض حتى جدار القاعة الجنوبي (z=116.5)
            float wellTop = chapelFloorY - 0.1f, wellBottom = floorY - 1f;
            float hutTop = chapelFloorY + 4f;
            foreach (var (side, x) in new[] { ("W", 117.5f), ("E", 122.5f) })
            {
                ChapelBox(parent, $"CryptStairWall_{side}",
                    new Vector3(x, (wellTop + wellBottom) * 0.5f, 105.25f),
                    new Vector3(1f, wellTop - wellBottom, 22.5f), stone);
                // المدخل البارز فوق الأرض: يحيط بفتحة التضاريس وحدها
                ChapelBox(parent, $"CryptHutWall_{side}",
                    new Vector3(x, (hutTop + wellTop) * 0.5f, 99.5f),
                    new Vector3(1f, hutTop - wellTop, 11f), stone);
            }
            ChapelBox(parent, "CryptHutRoof",
                new Vector3(120f, hutTop - 0.5f, 99.5f), new Vector3(4f, 1f, 11f), stone);
            float tunnelRoofBottom = chapelFloorY - 1.2f;
            ChapelBox(parent, "CryptHutBack",
                new Vector3(120f, (hutTop - 1f + tunnelRoofBottom) * 0.5f, StairHutEndZ + 0.5f),
                new Vector3(4f, hutTop - 1f - tunnelRoofBottom, 1f), stone);
            ChapelBox(parent, "CryptTunnelRoof",
                new Vector3(120f, tunnelRoofBottom + 0.5f, 110.75f), new Vector3(6f, 1f, 11.5f), stone);

            // ممر الوصل من أسفل السلم (z=114) إلى داخل القاعة
            ChapelBox(parent, "CryptLanding",
                new Vector3(120f, floorY - 0.5f, 118f), new Vector3(6f, 1f, 8f), stone);

            // القاعة 26×34 متمركزة (120, 134): أرضية وجدران كاملة وسقف على 8م
            ChapelBox(parent, "CryptHallFloor",
                new Vector3(120f, floorY - 0.5f, 134f), new Vector3(26f, 1f, 34f), stone);
            ChapelBox(parent, "CryptHallWall_N",
                new Vector3(120f, floorY + 4f, 151.5f), new Vector3(28f, 8f, 1f), stone);
            ChapelBox(parent, "CryptHallWall_W",
                new Vector3(106.5f, floorY + 4f, 134f), new Vector3(1f, 8f, 34f), stone);
            ChapelBox(parent, "CryptHallWall_E",
                new Vector3(133.5f, floorY + 4f, 134f), new Vector3(1f, 8f, 34f), stone);
            // الجدار الجنوبي بفتحة بعرض البئر الخارجي (120±3 عند z=117)
            ChapelBox(parent, "CryptHallWall_S_W",
                new Vector3(111.5f, floorY + 4f, 117f), new Vector3(11f, 8f, 1f), stone);
            ChapelBox(parent, "CryptHallWall_S_E",
                new Vector3(128.5f, floorY + 4f, 117f), new Vector3(11f, 8f, 1f), stone);
            ChapelBox(parent, "CryptHallCeiling",
                new Vector3(120f, floorY + 8.5f, 134f), new Vector3(28f, 1f, 36f), stone);

            // جدار البوابة: يفصل ردهة الحارسين عن ساحة البوس بفتحة 4م يملؤها
            // حاجز الضباب. سماكته 1.6م توصل الفتحة إلى المشغّل بلا فجوة تسلل.
            ChapelBox(parent, "CryptGateWall_W",
                new Vector3(112.5f, floorY + 4f, 121.7f), new Vector3(11f, 8f, 1.6f), stone);
            ChapelBox(parent, "CryptGateWall_E",
                new Vector3(127.5f, floorY + 4f, 121.7f), new Vector3(11f, 8f, 1.6f), stone);
            ChapelBox(parent, "CryptGateLintel",
                new Vector3(120f, floorY + 6f, 121.7f), new Vector3(4f, 4f, 1.6f), stone);

            // صفا أعمدة نحو عرش الأجراس
            for (int i = 0; i < 3; i++)
            {
                float z = 126f + i * 8f;
                ChapelBox(parent, $"CryptColumn_W{i}",
                    new Vector3(113f, floorY + 3f, z), new Vector3(1f, 6f, 1f), stone);
                ChapelBox(parent, $"CryptColumn_E{i}",
                    new Vector3(127f, floorY + 3f, z), new Vector3(1f, 6f, 1f), stone);
            }

            // أربعة أجراس برونزية ساقطة مائلة قرب الجدران
            var bellSpots = new[]
            {
                (new Vector3(110f, floorY + 1.4f, 146f), new Vector3(3.2f, 3.6f, 3.2f), 65f),
                (new Vector3(130f, floorY + 1.2f, 143f), new Vector3(2.8f, 3.2f, 2.8f), -75f),
                (new Vector3(109f, floorY + 1.0f, 126f), new Vector3(2.4f, 2.8f, 2.4f), 80f),
                (new Vector3(131f, floorY + 1.3f, 129f), new Vector3(3.0f, 3.4f, 3.0f), -60f)
            };
            for (int i = 0; i < bellSpots.Length; i++)
            {
                var (position, scale, tilt) = bellSpots[i];
                var bell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bell.name = $"FallenBell_{i}";
                bell.transform.position = position;
                bell.transform.localScale = scale;
                bell.transform.rotation = Quaternion.Euler(tilt, i * 90f, 0f);
                GameBootstrap.Tint(bell, bronze);
                bell.transform.SetParent(parent, true);
            }

            return new CryptBuildResult
            {
                BossSpawn = new Vector3(120f, floorY + 1.8f, 140f),
                GracePosition = new Vector3(120f, floorY + 1.1f, 116f),
                SealPosition = sealPosition,
                Seal = seal,
                GateCenter = new Vector3(120f, floorY + 2f, 121.5f),
                GuardPositions = new[]
                {
                    new Vector3(109f, floorY + 1.1f, 119f),
                    new Vector3(131f, floorY + 1.1f, 119f)
                }
            };
        }
    }
}
