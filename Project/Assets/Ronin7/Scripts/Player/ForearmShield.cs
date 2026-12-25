using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>
    /// N0-8: the held shield sits on the outside of the forearm, facing where the back of the hand faces, so it covers the player with
    /// the arm held across the body. Before, it faced along the fist (+Z of the hand, where a sword's blade points): only a punch
    /// pointed it at anything. Runs on every grab, so it is right for either hand.
    /// </summary>
    [RequireComponent(typeof(Grabbable))]
    public class ForearmShield : MonoBehaviour
    {
        // Hand space (OpenXR grip pose): +Z little finger to thumb, X through the palm. A relaxed fist holds a stick about 60 degrees
        // off the forearm, so the elbow lies between +Y and -Z.
        private const float AlongForearm = 0.1f;
        private static readonly Vector3 Elbow = new Vector3(0f, 0.87f, -0.5f);
        /// <summary>From the middle of the forearm out to the shield's face.</summary>
        private const float FaceOut = 0.07f;
        /// <summary>The face lies this far along the shield's own +Z.</summary>
        internal const float FaceZ = 0.13f;

        private Grabbable grabbable;

        private void OnEnable()
        {
            grabbable = GetComponent<Grabbable>();
            grabbable.Grabbed += Strap;
        }

        private void OnDisable() => grabbable.Grabbed -= Strap;

        private void Strap(Transform hand)
        {
            var grabber = hand.GetComponentInParent<Grabber>();
            Pose p = InHand(grabber == null || grabber.IsLeftHand);
            transform.SetLocalPositionAndRotation(p.position, p.rotation);
        }

        /// <summary>Pure: the shield's pose in the hand. The back of the left hand is -X, of the right hand +X.</summary>
        internal static Pose InHand(bool left)
        {
            Vector3 outward = left ? Vector3.left : Vector3.right;
            return new Pose(Elbow * AlongForearm + outward * (FaceOut - FaceZ), Quaternion.LookRotation(outward, Vector3.forward));
        }
    }
}
