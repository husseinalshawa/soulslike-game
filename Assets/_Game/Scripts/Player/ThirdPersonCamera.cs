using UnityEngine;

namespace SoulsGame.Player
{
    // كاميرا شخص ثالث مكتوبة يدوياً (بديل Cinemachine): مدار حر بالماوس/العصا،
    // وعند القفل تؤطر اللاعب والهدف معاً.
    public class ThirdPersonCamera : MonoBehaviour
    {
        private const float Distance = 5f;
        private const float Height = 2f;
        public const float AimHeight = 1.5f;
        public const float PivotHeight = 0.5f; // داخل كبسولة اللاعب
        public const float NearClip = 0.12f;   // أصغر من كرة الفحص — لا يقص الجدار
        private const float MouseSensitivity = 0.12f;     // درجة لكل بكسل — بلا dt
        private const float StickSensitivityPerSecond = 160f; // درجة/ثانية عند انحراف كامل
        private const float MinPitch = -30f;
        private const float MaxPitch = 60f;
        private const float LockOnPitch = 12f;
        private const float FollowLerp = 12f;

        public Transform followTarget;
        public LockOnSystem lockOn;

        // اهتزاز الإصابات الثقيلة/كسر الحرس/أرضية البوس — حتمي ومختبَر
        public Feel.ShakeLogic Shake { get; } = new Feel.ShakeLogic();

        // مضاعف حساسية النظرة (ماوس وعصا معاً) — من إعداد شاشة العنوان
        public float SensitivityMultiplier { get; set; } = 1f;

        // يغذيهما PlayerAvatar كل إطار من إدخال النظرة.
        public Vector2 MouseLook { get; set; }
        public Vector2 StickLook { get; set; }

        private readonly CameraCollision collision = new CameraCollision();
        private float yaw;
        private float pitch = 15f;

        // لحاق سريع بأقصر دورة: القفل وتبديل الهدف لا يقفزان بالصورة.
        public static float EaseYaw(float current, float target, float dt) =>
            current + Mathf.DeltaAngle(current, target) * (1f - 1f / (1f + 16f * dt));

        private void LateUpdate()
        {
            if (followTarget == null)
                return;

            var lockTarget = lockOn != null ? lockOn.CurrentTarget : null;
            if (lockTarget != null)
            {
                // أثناء القفل: الكاميرا خلف اللاعب على محور اللاعب→الهدف
                Vector3 toTarget = lockTarget.Position - followTarget.position;
                yaw = EaseYaw(yaw, Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg, Time.deltaTime);
                pitch = Mathf.Lerp(pitch, LockOnPitch, Time.deltaTime * FollowLerp);
            }
            else
            {
                // دلتا الماوس لكل-إطار أصلاً — ضربها في dt يجعل الحساسية تتبع الـ FPS
                yaw += (MouseLook.x * MouseSensitivity + StickLook.x * StickSensitivityPerSecond * Time.deltaTime)
                    * SensitivityMultiplier;
                float pitchDelta = (MouseLook.y * MouseSensitivity + StickLook.y * StickSensitivityPerSecond * Time.deltaTime)
                    * SensitivityMultiplier;
                pitch = Mathf.Clamp(pitch - pitchDelta, MinPitch, MaxPitch);
            }

            Quaternion orbit = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 aimPoint = followTarget.position + Vector3.up * AimHeight;
            Vector3 desired = aimPoint - orbit * Vector3.forward * Distance + Vector3.up * (Height - AimHeight)
                + Shake.Tick(Time.deltaTime);
            var view = collision.Resolve(followTarget.position + Vector3.up * PivotHeight,
                aimPoint, desired, Time.deltaTime, CameraCollision.PhysicsProbe);
            transform.position = view.Position;
            // من الموضع المطلوب لا الفعلي: لا يصير صفراً والكاميرا ملتصقة بعائق
            transform.rotation = Quaternion.LookRotation(aimPoint - desired, Vector3.up);
        }
    }
}
