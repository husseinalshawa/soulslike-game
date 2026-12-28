using System.Collections.Generic;

namespace SoulsGame.Enemies
{
    // هجمة بوس واحدة: توقيت ونوافذ ضرر ومدى وأثر. كل زعيم جدول من هذه.
    public class BossMove
    {
        public BossAttack Attack;
        public float Windup;
        public float ActivePhase;
        public (float open, float close)[] Windows;
        public float Recovery;
        public float MinRange;
        public float MaxRange;
        public float Damage;
        public float Poise;
        public float Radius;      // >0: ضربة دائرية حول البوس بدل السلاح
        public float Dash;        // مسافة الاندفاع أثناء الطور النشط
        public int Projectiles;   // عدد القذائف في المروحة
        public float SpreadDegrees = 14f;
        public float ProjectileSpeed = 13f;
        public bool PhaseTwoOnly;
    }

    // هوية الزعيم: الاسم والأرقام والجدول. null في BossBrain = حارس الساحة الأصلي.
    public class BossProfile
    {
        public string Id;
        public string DisplayName;
        public int Tier = 1;
        public float MaxHealth;
        public float MaxPoise = 120f;
        public float RunSpeed = 3.5f;
        public int Souls;
        public float Scale = 1.8f;
        public float PhaseTwoAt = 0.5f;          // نسبة الصحة التي يبدأ عندها الغضب
        public float PhaseTwoTempo = 0.8f;       // مضاعف الإعلان والاستراحة في الغضب
        public float PhaseTwoDamage = 1.15f;
        public float AggroRange;                 // 0 = يُفعَّل يدوياً (جدار الضباب)
        public float LeashRange = 34f;
        public List<BossMove> Moves = new List<BossMove>();
    }
}
