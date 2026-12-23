using System.Collections.Generic;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>Sits on a panel: while any such panel is open, weapons in the hands are not drawn, so they never cover the
    /// text. Only drawing stops; the weapon stays held. Shared state, because one panel can replace another in one frame.</summary>
    public class HeldWeaponHider : MonoBehaviour
    {
        private static int open;
        private static readonly List<Renderer> hidden = new List<Renderer>();
        private static readonly List<Renderer> found = new List<Renderer>();
        private static Grabbable left, right;

        /// <summary>True while a panel hides the held weapons (the UI laser then shows even with full hands).</summary>
        public static bool Active => open > 0;

        private Grabber[] grabbers;

        private void OnEnable()
        {
            open++;
            grabbers = FindObjectsByType<Grabber>(FindObjectsSortMode.None);
        }

        private void OnDisable()
        {
            if (--open > 0) return;
            Show();
            left = right = null;
        }

        private void LateUpdate()
        {
            Grabbable l = null, r = null;
            foreach (var g in grabbers)
            {
                if (g == null) continue;
                if (g.IsLeftHand) l = g.Held; else r = g.Held;
            }
            Apply(l, r);
        }

        internal static void Apply(Grabbable l, Grabbable r)
        {
            if (l == left && r == right) return;
            Show(); // a weapon let go at the panel is back on the hip: draw it again
            left = l;
            right = r;
            Hide(l);
            Hide(r);
        }

        private static void Hide(Grabbable weapon)
        {
            if (weapon == null) return;
            weapon.GetComponentsInChildren(true, found);
            foreach (var x in found)
            {
                if (x.forceRenderingOff) continue;
                x.forceRenderingOff = true;
                hidden.Add(x);
            }
        }

        internal static void Show()
        {
            foreach (var x in hidden) if (x != null) x.forceRenderingOff = false;
            hidden.Clear();
        }
    }
}
