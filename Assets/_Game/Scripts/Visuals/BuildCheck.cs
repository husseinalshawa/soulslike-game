using System;
using System.Collections;
using System.IO;
using SoulsGame.Core;
using UnityEngine;

namespace SoulsGame.Visuals
{
    // فحص النسخة المبنية: SoulGame.exe -soulsCheck <مجلد> يصوّر عدة مواضع ويكتب
    // معدل الإطارات والأخطاء ثم يخرج. لا يعمل أبداً بلا هذا الخيار.
    public class BuildCheck : MonoBehaviour
    {
        private string folder;
        private StreamWriter log;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-soulsCheck");
            if (i < 0 || i + 1 >= args.Length) return;
            var c = new GameObject("BuildCheck").AddComponent<BuildCheck>();
            DontDestroyOnLoad(c.gameObject);
            c.folder = args[i + 1];
        }

        private void Start()
        {
            Application.runInBackground = true;
            Directory.CreateDirectory(folder);
            log = new StreamWriter(Path.Combine(folder, "check.txt")) { AutoFlush = true };
            Application.logMessageReceived += Note;
            StartCoroutine(Run());
        }

        private void OnDestroy() => Application.logMessageReceived -= Note;

        private void Note(string text, string stack, LogType type)
        {
            if (type != LogType.Log) log.WriteLine($"{type}: {text}");
        }

        private IEnumerator Run()
        {
            var game = FindAnyObjectByType<GameBootstrap>();
            log.WriteLine($"{SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height} quality {QualitySettings.names[QualitySettings.GetQualityLevel()]} start {Time.realtimeSinceStartup:0.0}s");
            yield return Shot("0_title");
            game.Loop.BeginGame();
            yield return Shot("1_start");
            var player = game.Player;
            player.Damageable.IsInvulnerable = true;
            var bosses = game.WorldBosses;
            for (int i = 0; i < bosses.Length; i++)
            {
                Vector3 b = bosses[i].transform.position, off = -b; off.y = 0f;
                Vector3 at = b + off.normalized * 9f;
                at.y = World.WorldHeightmap.GetHeight(at.x, at.z) + 1.3f;
                var body = player.GetComponent<CharacterController>();
                body.enabled = false;
                player.transform.position = at;
                player.transform.rotation = Quaternion.LookRotation(new Vector3(-off.x, 0f, -off.z));
                body.enabled = true;
                SkyDirector.Current?.Snap();
                player.lockOn.Release();
                yield return null;
                yield return null;
                player.cameraRig.transform.rotation = player.transform.rotation;
                player.lockOn.Toggle();
                yield return Shot($"{i + 2}_{bosses[i].profile.Id}");
                player.Damageable.IsInvulnerable = true;
            }
            log.WriteLine("DONE");
            log.Close();
            Application.Quit();
        }

        // بلا نافذة (-batchmode): العالم وحده إلى ملف، فلا تقفز نافذة فوق عمل المستخدم
        private void SaveCamera(string label)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(1600, 900, 24);
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var before = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = before;
            File.WriteAllBytes(Path.Combine(folder, label + ".png"), tex.EncodeToPNG());
            Destroy(rt);
            Destroy(tex);
        }

        private IEnumerator Shot(string label)
        {
            yield return new WaitForSecondsRealtime(3.5f);
            float t = Time.realtimeSinceStartup, worst = 0f;
            int frames = 0;
            while (Time.realtimeSinceStartup - t < 2f) { yield return null; frames++; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
            log.WriteLine($"{label}: {frames / (Time.realtimeSinceStartup - t):0} fps, worst frame {worst * 1000f:0} ms, " +
                $"memory {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB, managed {GC.GetTotalMemory(false) / 1048576} MB");
            if (Application.isBatchMode) SaveCamera(label);
            else ScreenCapture.CaptureScreenshot(Path.Combine(folder, label + ".png"));
            yield return null;
            yield return null;
        }
    }
}
