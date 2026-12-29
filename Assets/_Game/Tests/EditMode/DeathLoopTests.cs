using System.Reflection;
using NUnit.Framework;
using SoulsGame.Core;
using SoulsGame.UI;
using UnityEngine;

namespace SoulsGame.Tests
{
    // الموت ينتهي بإحياء عبر حلقة الإطار نفسها — لا بمناداة الخطوات يدوياً:
    // GameLoop.Update كان يخرج مبكراً على الميت فلا تظهر شاشة الموت ولا يعود اللاعب.
    public class DeathLoopTests
    {
        private static void RunUpdate(object behaviour) =>
            behaviour.GetType().GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(behaviour, null);

        [Test]
        public void Dying_ShowsTheDeathScreen_ThroughTheRealFrameLoop()
        {
            var bootstrap = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            var loop = bootstrap.Loop;
            loop.fadeOverlay = new GameObject("FadeOverlay").AddComponent<FadeOverlay>();

            bootstrap.Player.Damageable.Health.TakeDamage(99999f);
            RunUpdate(loop);
            Assert.IsFalse(loop.deathScreen.panel.activeSelf, "لا تظهر قبل اكتمال التعتيم");
            loop.fadeOverlay.Fade.Tick(0.6f);
            RunUpdate(loop);

            Assert.IsTrue(loop.deathScreen.panel.activeSelf, "شاشة الموت لم تظهر: سواد دائم");
            var panel = loop.deathScreen.panel.transform;
            Assert.AreEqual(panel.parent.childCount - 1, panel.GetSiblingIndex(),
                "YOU DIED تُرسم تحت غطاء التعتيم");
            loop.deathScreen.OnRespawnRequested();
            Assert.IsFalse(bootstrap.Player.Damageable.Health.IsDead);
        }
    }
}
