using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>B6-10: a body whose two forearms are its blades. Owns both arms in every state: carried folded, both raised in the
    /// first windup, then the right cuts and after it the left (<see cref="Strike.offHand"/>). Bodies without it are not touched.</summary>
    public class TwinArms : MonoBehaviour
    {
        /// <summary>Turns of upper arm, forearm and blade (degrees) for the right side; the left is mirrored.</summary>
        [System.Serializable]
        public struct ArmPose { public Vector3 arm, forearm, blade; }

        [Tooltip("Upper arm, forearm, blade.")]
        public Transform[] right, left;
        public ArmPose raised, contact, through, recoil;

        private const float SettleSeconds = 0.35f, RaisedBy = 0.75f, ComboReturn = 0.3f, FlinchShare = 0.35f, RecoilBy = 0.35f;
        private readonly Quaternion[,] from = new Quaternion[2, 3]; // arm (0 right, 1 left), joint
        private readonly Quaternion[,] pose = new Quaternion[2, 3]; // kept here: PoseWeapon has already written its one-arm chop on the right bone
        private readonly Quaternion[] rest = new Quaternion[3];
        private MeleeAttacker.PosePhase phase;
        private bool offCuts, bound;
        private float since;

        private void Awake() => Bind();

        internal void Bind()
        {
            if (bound) return;
            bound = true;
            for (int j = 1; j < 3; j++) rest[j] = right[j].localRotation;
            for (int j = 0; j < 3; j++) { pose[0, j] = right[j].localRotation; pose[1, j] = left[j].localRotation; }
        }

        /// <param name="armRest">The right upper arm's carried turn (NpcWalkAnimator's, arms-down roll included).</param>
        internal void Pose(MeleeAttacker.PosePhase now, float p, bool offHand, bool comboPending, Quaternion armRest, float dt)
        {
            Bind();
            rest[0] = armRest;
            if (now != phase || offHand != offCuts)
            {
                phase = now; offCuts = offHand; since = 0f;
                System.Array.Copy(pose, from, pose.Length);
            }
            since += dt;
            float hit = MeleeAttacker.StrikeFraction;
            for (int i = 0; i < 2; i++)
            {
                bool cuts = i == (offHand ? 1 : 0), waits = i == 1 && !offHand; // the left stays raised while the right cuts
                for (int j = 0; j < 3; j++)
                {
                    Quaternion start = from[i, j], still = Side(rest[j], i), up = Turn(raised, j, i);
                    (i == 0 ? right : left)[j].localRotation = pose[i, j] = now switch
                    {
                        MeleeAttacker.PosePhase.Windup => Quaternion.Slerp(start, cuts || waits ? up : still, Mathf.SmoothStep(0f, 1f, p / RaisedBy)),
                        MeleeAttacker.PosePhase.Strike when cuts => p < hit
                            ? Quaternion.Slerp(start, Turn(contact, j, i), Mathf.SmoothStep(0f, 1f, p / hit))
                            : Quaternion.Slerp(Turn(contact, j, i), Turn(through, j, i), Mathf.Sin(0.5f * Mathf.PI * (p - hit) / (1f - hit))),
                        MeleeAttacker.PosePhase.Strike or MeleeAttacker.PosePhase.Recover when waits => start,
                        MeleeAttacker.PosePhase.Recover => Quaternion.Slerp(start, still, Mathf.SmoothStep(0f, 1f, p) * (comboPending ? ComboReturn : 1f)),
                        MeleeAttacker.PosePhase.Stagger or MeleeAttacker.PosePhase.Flinch => Reel(start, Quaternion.Slerp(still, Turn(recoil, j, i), now == MeleeAttacker.PosePhase.Flinch ? FlinchShare : 1f), still, p),
                        _ => Quaternion.Slerp(start, still, Mathf.SmoothStep(0f, 1f, since / SettleSeconds)),
                    };
                }
            }
        }

        private static Quaternion Reel(Quaternion start, Quaternion back, Quaternion still, float p) => p < RecoilBy
            ? Quaternion.Slerp(start, back, Mathf.SmoothStep(0f, 1f, p / RecoilBy))
            : Quaternion.Slerp(back, still, Mathf.SmoothStep(0f, 1f, (p - RecoilBy) / (1f - RecoilBy)));

        private static Quaternion Turn(in ArmPose pose, int joint, int side) =>
            Side(Quaternion.Euler(joint == 0 ? pose.arm : joint == 1 ? pose.forearm : pose.blade), side);

        /// <summary>Pure: the same turn on the other side of the body (mirrored in x).</summary>
        internal static Quaternion Side(Quaternion q, int side) => side == 0 ? q : new Quaternion(q.x, -q.y, -q.z, q.w);
    }
}
