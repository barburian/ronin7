using UnityEngine;

namespace Ronin7.World
{
    /// <summary>
    /// P13-16: the pure timing and leg maths behind <see cref="RigMotion"/>. Progress values are shares of the attack phase the
    /// game logic runs; nothing here can move a telegraph, a hit or a parry window.
    /// </summary>
    internal static class RigMotionCurves
    {
        internal const float ElbowCockDegrees = 42f;

        private static float Smooth(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        /// <summary>Windup coil 0..1. The hips are ahead of the chest, and start to unwind just before the strike.</summary>
        internal static float HipCoil(float windup) => 0.8f * Smooth(0f, 0.5f, windup) + 0.2f * windup - 0.5f * Smooth(0.86f, 1f, windup);
        /// <summary>Never flat: the last part keeps tightening where the game pose is already fully drawn (0.7).</summary>
        internal static float ChestCoil(float windup) => 0.7f * Smooth(0.05f, 0.7f, windup) + 0.3f * windup * windup;
        internal static float ElbowCock(float windup) => ElbowCockDegrees * (0.75f * Smooth(0.12f, 0.75f, windup) + 0.25f * windup * windup);

        /// <summary>1 (as cocked) to 0 (at the game's reach) over the strike; done before the hit lands at <paramref name="contact"/>.</summary>
        internal static float ElbowHold(float strike, float contact) => 1f - Smooth(0.1f, 0.75f, strike / contact);

        /// <summary>How firmly the drawn blade is held on the game's over the windup: fully before the parry window opens at 0.75.</summary>
        internal static float BladeHold(float windup) => Smooth(0.4f, 0.73f, windup);

        /// <summary>Largest share 0..1 of the way from <paramref name="near"/> to <paramref name="far"/> that stays within
        /// <paramref name="limit"/> of zero; the closest point when none does.</summary>
        internal static float ShareWithin(Vector3 near, Vector3 far, float limit)
        {
            if (far.sqrMagnitude <= limit * limit) return 1f;
            Vector3 d = far - near;
            float a = d.sqrMagnitude, b = Vector3.Dot(near, d), c = near.sqrMagnitude - limit * limit;
            if (a < 1e-10f) return 0f;
            return Mathf.Clamp01((-b + Mathf.Sqrt(Mathf.Max(0f, b * b - a * c))) / a);
        }

        /// <summary>Strike swing 0..1 that keeps going past 1 after contact and settles back: the follow-through.</summary>
        internal static float Swing(float strike, float lead, float overshoot)
        {
            float drive = Smooth(0f, lead, strike);
            float after = Mathf.InverseLerp(lead, 1f, strike);
            return drive + overshoot * Mathf.Sin(Mathf.PI * Mathf.Sqrt(after));
        }

        /// <summary>Blade follow-through 0..1 after contact; exactly 0 up to it.</summary>
        internal static float Follow(float strike, float contact)
        {
            float u = Mathf.InverseLerp(contact, 1f, strike);
            return 1f - (1f - u) * (1f - u);
        }

        /// <summary>Bow draw over the windup: the free hand arrives at the string at <see cref="BowGrab"/>, then pulls; both stay 1 while the aim is held.</summary>
        internal const float BowGrab = 0.28f;
        internal static float HandToString(float windup) => Smooth(0.02f, BowGrab, windup);
        internal static float BowDraw(float windup) => Smooth(BowGrab + 0.04f, 0.85f, windup);

        /// <summary>Two-bone reach: where the elbow goes, bent toward <paramref name="pole"/>.</summary>
        internal static Vector3 Elbow(Vector3 shoulder, Vector3 hand, float upper, float lower, Vector3 pole)
        {
            Vector3 to = hand - shoulder;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(upper - lower) + 0.001f, upper + lower - 0.001f);
            to.Normalize();
            float along = (upper * upper - lower * lower + d * d) / (2f * d);
            return shoulder + to * along + Vector3.ProjectOnPlane(pole, to).normalized * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        }

        /// <summary>How far along a line (unit <paramref name="dir"/>) one can go and still be within <paramref name="reach"/> of a point; the nearest place when the line is out of reach.</summary>
        internal static float AlongLine(Vector3 from, Vector3 dir, Vector3 point, float reach)
        {
            float near = Vector3.Dot(point - from, dir);
            return near + Mathf.Sqrt(Mathf.Max(0f, reach * reach - (from + dir * near - point).sqrMagnitude));
        }

        /// <summary>Metres of one step: longer when faster, shorter backwards, shortest sideways and there never longer. <paramref name="ahead"/>: 1 forward, 0 sideways, -1 back.</summary>
        internal static float StepLength(float walking, float speed, float ahead) =>
            walking * (1f + 0.5f * Mathf.Abs(ahead) * Mathf.InverseLerp(0.5f, 2.5f, speed)) * (ahead > 0f ? Mathf.Lerp(0.5f, 1f, ahead) : Mathf.Lerp(0.5f, 0.75f, -ahead));

        /// <summary>Pushes a landing spot out to its own side of the other foot, at least <paramref name="gap"/> away: legs never cross.</summary>
        internal static Vector3 OwnSide(Vector3 land, Vector3 other, Vector3 outward, float gap) =>
            land + outward * Mathf.Max(0f, gap - Vector3.Dot(land - other, outward));

        /// <summary>Knee flex (degrees about +X) that puts the ankle <paramref name="distance"/> from the hip, for the rest
        /// vectors hip-to-knee and knee-to-ankle. Out of reach gives the straightest or most bent leg.</summary>
        internal static float KneeFlex(Vector3 thigh, Vector3 shin, float distance)
        {
            float p = thigh.y * shin.y + thigh.z * shin.z, q = thigh.z * shin.y - thigh.y * shin.z;
            float want = (distance * distance - thigh.sqrMagnitude - shin.sqrMagnitude) * 0.5f - thigh.x * shin.x;
            float flex = (Mathf.Atan2(q, p) + Mathf.Acos(Mathf.Clamp(want / Mathf.Sqrt(p * p + q * q), -1f, 1f))) * Mathf.Rad2Deg;
            return Mathf.Clamp(flex, 0f, 130f);
        }
    }
}
