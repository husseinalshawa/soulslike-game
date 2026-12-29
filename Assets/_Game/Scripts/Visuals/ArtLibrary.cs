using UnityEngine;

namespace SoulsGame.Visuals
{
    // كتالوج الفن الحقيقي (Poly Haven، CC0): نماذج ومواد تلبس العالم المبني
    // برمجياً. يُنشأ ويُملأ من قائمة Tools/SoulsGame/3 ويُحمّل من Resources.
    [CreateAssetMenu(menuName = "SoulsGame/Art Library", fileName = "ArtLibrary")]
    public class ArtLibrary : ScriptableObject
    {
        public const string ResourcePath = "ArtLibrary";

        [Header("Nature")]
        public GameObject[] deadTrees;
        public GameObject[] forestTrees;
        public GameObject[] fallenLogs;  // جذوع ساقطة — تُقاس بطولها لا بارتفاعها
        public GameObject[] rocks;
        public GameObject[] undergrowth; // سرخس، جذور، جذوع مقطوعة

        [Header("Structures")]
        public GameObject firePit;
        public GameObject fortRuin;
        public GameObject castleDoor;
        public GameObject ironGate;

        [Header("Materials")]
        public Material ground;
        public Material forestFloor;
        public Material stone;
        public Material rockFace;
        public Material skybox;

        [Header("World Kit")]
        public GameObject kit;             // قطع البيئة المصنوعة في Blender (كل ابن قطعة باسمها)
        public GameObject[] cliffs;
        public GameObject[] boulders;
        public GameObject[] plants;
        public GameObject[] branches;
        public Texture2D[] groundAlbedo;   // ترتيبها ترتيب طبقات GroundMap
        public Texture2D[] groundNormal;
        public Material groundLayers;
        public Material grass;
        public Material water;
        public Material farSilhouette;
        public Material nightSky;
        public Material kitStone;
        public Material kitMossy;
        public Material kitWood;
        public Material caveRock;

        public static ArtLibrary Load() => Resources.Load<ArtLibrary>(ResourcePath);
    }
}
