using System.Linq;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>User 2026-12-25: gear in a hand when the player walks into the next room is in that hand on arrival. Every
    /// room has its own rig, so <see cref="Note"/> remembers which holster's gear each hand held and <see cref="Restore"/>
    /// (once per room, after the loadout is on the new rig) puts it back. Without a Note everything starts on the hip.</summary>
    public static class HeldGearCarry
    {
        private static int left = -1, right = -1; // index into Holsters, -1 = nothing

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => left = right = -1;

        /// <summary>Main holster first, off-hand holster second; either can be null.</summary>
        private static KatanaHolster[] Holsters(Transform rig)
        {
            var off = HipBelt.Find(rig, KatanaHolster.OffhandAnchorName);
            return new[] { rig.GetComponent<KatanaHolster>(), off != null ? off.GetComponent<KatanaHolster>() : null };
        }

        public static void Note(Transform rig)
        {
            Clear();
            if (rig == null) return;
            var holsters = Holsters(rig);
            foreach (var hand in rig.GetComponentsInChildren<Grabber>())
            {
                if (hand.Held == null) continue;
                int i = System.Array.FindIndex(holsters, h => h != null && h.Sword == hand.Held);
                if (hand.IsLeftHand) left = i; else right = i;
            }
        }

        public static void Restore(Transform rig)
        {
            if (left < 0 && right < 0) return;
            var holsters = Holsters(rig);
            foreach (var hand in rig.GetComponentsInChildren<Grabber>())
            {
                int i = hand.IsLeftHand ? left : right;
                var gear = i >= 0 && holsters[i] != null ? holsters[i].Sword : null;
                if (gear != null && gear.gameObject.activeInHierarchy) hand.CarryIn(gear);
            }
            Clear();
        }

        /// <summary>True while either hand holds something.</summary>
        public static bool Holding(Transform rig) => rig.GetComponentsInChildren<Grabber>().Any(h => h.IsHolding);
    }
}
