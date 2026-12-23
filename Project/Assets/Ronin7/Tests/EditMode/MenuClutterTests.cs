using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Flow;
using Ronin7.Player;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>An open panel must not share the view with held weapons, the big title or the run summary.</summary>
    public class MenuClutterTests
    {
        [Test]
        public void HeldWeaponsAreHiddenOnlyWhileHeldAtAPanel()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var other = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var a = go.AddComponent<Grabbable>();
                var b = other.AddComponent<Grabbable>();
                HeldWeaponHider.Apply(a, b);
                Assert.IsTrue(go.GetComponent<Renderer>().forceRenderingOff);
                Assert.IsTrue(other.GetComponent<Renderer>().forceRenderingOff);
                HeldWeaponHider.Apply(a, null); // let go of one: it is back on the hip and drawn
                Assert.IsTrue(go.GetComponent<Renderer>().forceRenderingOff);
                Assert.IsFalse(other.GetComponent<Renderer>().forceRenderingOff);
                HeldWeaponHider.Apply(null, null);
                Assert.IsFalse(go.GetComponent<Renderer>().forceRenderingOff);
            }
            finally
            {
                HeldWeaponHider.Apply(null, null);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void TitleAndSummaryHideAndReturnWithTheMenu()
        {
            var menuGo = new GameObject("menu", typeof(Canvas));
            var title = GameObject.Find("Ronin7 Backdrop Title");
            bool own = title == null;
            if (own) title = new GameObject("Ronin7 Backdrop Title");
            var summary = new GameObject("summary", typeof(RunSummaryPanel));
            try
            {
                var menu = menuGo.AddComponent<MainMenuController>();
                menu.ShowMenu(false);
                Assert.IsFalse(menuGo.GetComponent<Canvas>().enabled || title.activeSelf || summary.activeSelf);
                menu.ShowMenu(true);
                Assert.IsTrue(menuGo.GetComponent<Canvas>().enabled && title.activeSelf && summary.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(menuGo);
                Object.DestroyImmediate(summary);
                if (own) Object.DestroyImmediate(title);
            }
        }
    }
}
