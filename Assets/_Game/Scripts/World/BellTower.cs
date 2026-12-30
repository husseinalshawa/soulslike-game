using SoulsGame.Core;
using SoulsGame.Data;
using UnityEngine;

namespace SoulsGame.World
{
    // برج الجرس من الخارج (المرحلة 9-1): معلم يُرى من الحصن، وباب بقفلين
    // يُفتح في جزء لاحق.
    public static class BellTower
    {
        public static readonly Vector3 Center = new Vector3(15f, 0f, 135f);
        public const float PlateauRadius = 10f;
        public const float ClearRadius = 13f;

        // حيث يقف اللاعب ليجرب الباب (الواجهة الجنوبية)
        public static Vector3 DoorPosition => WorldBuilder.OnGround(Center.x, Center.z - 6.4f, 1.1f);
        // خلف البرج: مكافأة لمن يدور حوله
        public static Vector3 StoneSpot => new Vector3(Center.x + 2f, 0f, Center.z + 7.5f);

        public static void Build(Transform parent, WorldTheme theme)
        {
            float y = WorldHeightmap.GetHeight(Center.x, Center.z);
            Color stone = theme.ruinColor;
            var dark = new Color(stone.r * 0.8f, stone.g * 0.8f, stone.b * 0.82f);

            Box(parent, "TowerBase", new Vector3(0f, y + 2f, 0f), new Vector3(10f, 7f, 10f), dark);
            Box(parent, "TowerShaft", new Vector3(0f, y + 15f, 0f), new Vector3(8f, 20f, 8f), stone);
            Box(parent, "TowerLedge", new Vector3(0f, y + 25.3f, 0f), new Vector3(9.4f, 0.8f, 9.4f), dark);
            // أعمدة الجرس الأربعة، أحدها مكسور، وسقف مائل
            for (int i = 0; i < 4; i++)
            {
                float height = i == 1 ? 2.2f : 5.5f;
                Box(parent, "TowerPillar", new Vector3(i % 2 == 0 ? -3.6f : 3.6f, y + 25.7f + height * 0.5f, i < 2 ? -3.6f : 3.6f),
                    new Vector3(1.3f, height, 1.3f), stone);
            }
            Box(parent, "TowerRoof", new Vector3(-0.6f, y + 31.6f, 0.4f), new Vector3(8.6f, 0.9f, 8.6f), dark)
                .transform.rotation = Quaternion.Euler(4f, 0f, 6f);

            var bell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bell.name = "TowerBell";
            bell.transform.SetParent(parent, false);
            bell.transform.position = Center + Vector3.up * (y + 28.4f);
            bell.transform.localScale = new Vector3(2.8f, 1.5f, 2.8f);
            GameBootstrap.Tint(bell, new Color(0.55f, 0.42f, 0.2f));

            Box(parent, "TowerDoor", new Vector3(0f, y + 2f, -5f), new Vector3(2.8f, 4f, 0.5f), new Color(0.2f, 0.15f, 0.12f));
            foreach (float side in new[] { -0.55f, 0.55f })
                Box(parent, "TowerLock", new Vector3(side, y + 1.9f, -5.3f), new Vector3(0.45f, 0.6f, 0.2f), new Color(0.7f, 0.56f, 0.28f));
        }

        private static GameObject Box(Transform parent, string name, Vector3 offset, Vector3 scale, Color color)
        {
            var go = GameBootstrap.CreateBox(name, Center + offset, scale, color);
            go.transform.SetParent(parent, true);
            return go;
        }
    }
}
