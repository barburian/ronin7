using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>Beta B3: the pure aim, spread and timing rules of a ranged <see cref="Strike"/>.</summary>
    public static class ShotRules
    {
        /// <summary>A lead never assumes more than this (m/s): a dash or a teleport is not a walk.</summary>
        public const float MaxLeadSpeed = 3f;

        /// <summary>Degrees shot <paramref name="i"/> is turned off the aim: spread evenly over <paramref name="spread"/>, left to right.</summary>
        public static float Yaw(int i, int shots, float spread) => shots <= 1 ? 0f : spread * ((float)i / (shots - 1) - 0.5f);

        /// <summary>Seconds into Active at which shot <paramref name="i"/> leaves; the last one always leaves at its end. No gap = all at once.</summary>
        public static float FireAt(int i, int shots, float gap, float active) => Mathf.Max(0f, active - gap * (shots - 1 - i));

        /// <summary>Where someone at <paramref name="p"/> will be after <paramref name="seconds"/> at this flat velocity.</summary>
        public static Vector3 Lead(Vector3 p, Vector3 velocity, float seconds)
        {
            velocity.y = 0f;
            return p + Vector3.ClampMagnitude(velocity, MaxLeadSpeed) * seconds;
        }

        /// <summary>Seconds until a lob launched along <paramref name="dir"/> has dropped <paramref name="height"/> m below its muzzle.</summary>
        public static float FlightTime(Vector3 dir, float speed, float gravity, float height)
        {
            float up = dir.y * speed;
            return (up + Mathf.Sqrt(Mathf.Max(0f, up * up + 2f * gravity * height))) / gravity;
        }

        /// <summary>Exactly the ring: flat distance from its centre.</summary>
        public static bool InBlast(Vector3 centre, Vector3 p, float radius)
        {
            float x = p.x - centre.x, z = p.z - centre.z;
            return x * x + z * z <= radius * radius;
        }
    }
}
