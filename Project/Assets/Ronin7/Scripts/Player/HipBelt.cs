using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>
    /// N0-6: carries every holster anchor at the player's real hips. The rig stays where the play space is, so anchors fixed to it
    /// were left behind as soon as the player stepped or turned in the room. Follows the neck (not the eyes: looking down to the hip
    /// must not push the weapon away), sinks when the player crouches, and turns with the body, not with a glance.
    /// </summary>
    public class HipBelt : MonoBehaviour
    {
        public const string BeltName = "HipBelt";
        /// <summary>Hip height as a share of the eye height: 0.9 m for eyes at 1.65 m.</summary>
        internal const float HipShare = 0.55f;
        /// <summary>The head may turn this far (degrees) before the belt comes along.</summary>
        internal const float FreeLook = 30f;
        /// <summary>Beyond that, the belt closes this share of the gap per second.</summary>
        internal const float TurnRate = 2f;
        // Eyes to the top of the spine.
        private const float NeckBack = 0.1f, NeckDown = 0.12f;

        private Transform rig, head;
        private float yaw;

        private void OnEnable() => yaw = 0f;

        /// <summary>An anchor of the belt, or of the rig itself where there is no belt.</summary>
        public static Transform Find(Transform rig, string anchor)
        {
            var belt = rig.Find(BeltName);
            var found = belt != null ? belt.Find(anchor) : null;
            return found != null ? found : rig.Find(anchor);
        }

        private void LateUpdate()
        {
            if (rig == null) rig = transform.parent;
            if (head == null) { if (Camera.main == null) return; head = Camera.main.transform; }
            Quaternion look = Quaternion.Inverse(rig.rotation) * head.rotation;
            Vector3 eyes = rig.InverseTransformPoint(head.position);
            yaw = StepYaw(yaw, HeadYaw(look), Time.unscaledDeltaTime);
            transform.localPosition = Hips(eyes, look);
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>Pure: hip centre in rig space.</summary>
        internal static Vector3 Hips(Vector3 eyes, Quaternion look)
        {
            Vector3 neck = eyes + look * new Vector3(0f, -NeckDown, -NeckBack);
            return new Vector3(neck.x, Mathf.Max(0f, eyes.y) * HipShare, neck.z);
        }

        /// <summary>Pure: which way the head faces, also while it looks straight down at the hip or up.</summary>
        internal static float HeadYaw(Quaternion look)
        {
            Vector3 f = look * Vector3.forward;
            if (Mathf.Abs(f.y) > 0.7f) f = look * Vector3.up * -Mathf.Sign(f.y);
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        /// <summary>Pure: belt yaw after <paramref name="dt"/> s.</summary>
        internal static float StepYaw(float belt, float head, float dt)
        {
            float gap = Mathf.DeltaAngle(belt, head), over = Mathf.Abs(gap) - FreeLook;
            return over <= 0f ? belt : belt + Mathf.Sign(gap) * over * (1f - Mathf.Exp(-TurnRate * dt));
        }
    }
}
