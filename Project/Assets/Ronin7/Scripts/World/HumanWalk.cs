using UnityEngine;

namespace Ronin7.World
{
    /// <summary>N0-9: one stride of a human walk, for the left side; the right side is the same half a stride later. The feet come from the
    /// textbook joint angles of a healthy walk (hip +26 to -14, knee 61 in the swing, ankle -17 at the push-off) laid out on a leg of length 1,
    /// so lengths are in leg lengths; turns in degrees. The pelvis goes with the legs: its side comes forward with the leg that swings, drops
    /// a little on the side that hangs free, and the weight moves over the standing foot (its height: RigMotion.Ride). The chest turns
    /// against it and stays upright: leaning it over the standing leg reads as a limp.</summary>
    internal static class HumanWalk
    {
        /// <summary>Leg lengths travelled in one stride (two steps).</summary>
        internal const float Stride = 1.475f;
        internal const float LiftOff = 0.6f; // share of the stride a foot stands
        private const int Rows = 32, Cols = 4;
        private const float HipTurn = 9f, HipDrop = 3.5f, Sway = 0.022f, ChestTurn = 8f, ArmSwing = 22f; // hips a little over the human 5 to 8, or armour hides it

        internal struct Leg { public float Ahead, Lift, Roll, Knee, Arm, Elbow; }
        internal struct Trunk { public Vector3 Pelvis, Hips, Chest; }

        internal static Leg LegAt(int side, float stride)
        {
            float t = stride + 0.5f * side, back = Wave(t, 0.02f);
            return new Leg { Ahead = At(t, 0), Lift = At(t, 1), Roll = At(t, 2), Knee = At(t, 3), Arm = 5f + ArmSwing * back, Elbow = 26f - 12f * back };
        }

        // t = 0: the left heel lands. 0.3: the body is over the left foot.
        internal static Trunk TrunkAt(float t) => new Trunk
        {
            Pelvis = new Vector3(-Sway * Wave(t, 0.3f), 0f, 0f),
            Hips = new Vector3(0f, HipTurn * Wave(t, 0f), -HipDrop * Wave(t, 0.14f)),
            Chest = new Vector3(1.2f * Wave(2f * t, 0.2f), -ChestTurn * Wave(t, 0.04f), 0f),
        };

        private static float Wave(float t, float peak) => Mathf.Cos(2f * Mathf.PI * (t - peak));

        private static float At(float t, int col)
        {
            t = Mathf.Repeat(t, 1f) * Rows;
            int i = (int)t % Rows;
            return Mathf.Lerp(Table[i * Cols + col], Table[(i + 1) % Rows * Cols + col], t - (int)t);
        }

        // foot ahead of the hip, height, roll (+ heel up), knee bend; four samples a line
        private static readonly float[] Table =
        {
            0.352f, 0.000f, -20.0f, 4f, 0.306f, 0.000f, -11.3f, 8f, 0.260f, 0.000f, -3.6f, 13f, 0.214f, 0.000f, 0.4f, 16f,
            0.168f, 0.000f, 0.0f, 18f, 0.122f, 0.000f, 0.0f, 18f, 0.076f, 0.000f, 0.0f, 18f, 0.029f, 0.000f, 0.0f, 16f,
            -0.017f, 0.000f, 0.0f, 14f, -0.063f, 0.000f, 0.0f, 11f, -0.109f, 0.000f, 0.0f, 9f, -0.155f, 0.000f, 0.0f, 7f,
            -0.201f, 0.000f, 0.0f, 6f, -0.247f, 0.000f, 4.4f, 6f, -0.293f, 0.000f, 7.2f, 6f, -0.339f, 0.000f, 12.4f, 8f,
            -0.385f, 0.000f, 20.0f, 12f, -0.432f, 0.000f, 30.9f, 18f, -0.478f, 0.000f, 44.2f, 25f, -0.524f, 0.000f, 58.9f, 35f,
            -0.550f, 0.023f, 66.3f, 45f, -0.533f, 0.064f, 67.8f, 53f, -0.479f, 0.100f, 63.5f, 60f, -0.406f, 0.106f, 56.7f, 62f,
            -0.312f, 0.084f, 47.5f, 61f, -0.182f, 0.051f, 35.1f, 55f, -0.036f, 0.030f, 21.6f, 46f, 0.114f, 0.032f, 8.0f, 35f,
            0.240f, 0.046f, -4.3f, 24f, 0.323f, 0.047f, -14.1f, 13f, 0.365f, 0.032f, -19.8f, 6f, 0.373f, 0.010f, -21.9f, 4f,
        };
    }
}
