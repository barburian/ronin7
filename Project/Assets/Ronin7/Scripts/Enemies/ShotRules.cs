using Ronin7.Core;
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

        /// <summary>As above; <paramref name="wild"/> jumbles the order.</summary>
        public static float Yaw(int i, int shots, float spread, bool wild) =>
            spread >= 360f ? 360f * i / shots // a closed ring, the first one at the aim
            : Yaw(wild ? i * 3 % shots : i, shots, spread);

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

        /// <summary>Launch velocity of a lob that takes <paramref name="time"/> s to <paramref name="to"/> from any distance.</summary>
        public static Vector3 LobVelocity(Vector3 from, Vector3 to, float gravity, float time) => (to - from) / time + Vector3.up * (0.5f * gravity * time);

        /// <summary>Exactly the ring: flat distance from its centre.</summary>
        public static bool InBlast(Vector3 centre, Vector3 p, float radius)
        {
            float x = p.x - centre.x, z = p.z - centre.z;
            return x * x + z * z <= radius * radius;
        }
    }

    /// <summary>Beta B4: where a <see cref="ShotMove"/> leads. Pure but for <see cref="Cover.Active"/>; no allocations.</summary>
    public static class ShotMoves
    {
        public const float RunArc = 2.8f, RetreatStep = 2.4f, BackStep = 1.5f, SideStep = 1.3f, MaxCoverWalk = 4.5f, MinCoverGap = 2.5f;

        /// <summary>The shooter turns to where it goes; otherwise it keeps facing the player.</summary>
        public static bool Turns(ShotMove m) => m == ShotMove.NewSpot || m == ShotMove.Retreat || m == ShotMove.Cover;

        /// <summary>Share of the wait spent on the move; the rest is for walking back into range or out of cover.</summary>
        public static float Share(ShotMove m) => m == ShotMove.Retreat || m == ShotMove.BackOff ? 0.5f : m == ShotMove.Cover ? 0.75f : 1f;

        /// <summary>Metres past its range from which it still attacks once the reload is over: coming all the way back in would cost shots.</summary>
        public static float Slack(ShotMove m) => m == ShotMove.Retreat ? 1f : m == ShotMove.Cover ? RetreatStep : m == ShotMove.BackOff ? BackStep : 0f;

        /// <summary>Goal of <paramref name="move"/> for a shooter at <paramref name="self"/>, always inside the room and clear of cover.
        /// <paramref name="side"/> (+-1) is tried first. Without a usable piece, <paramref name="move"/> becomes BackOff.</summary>
        public static Vector3 Goal(ref ShotMove move, Vector3 self, Vector3 player, float side, float rangeMin, float rangeMax, float halfExtent, float bodyRadius)
        {
            Vector3 away = self - player;
            away.y = 0f;
            float dist = away.magnitude;
            away = dist > 1e-3f ? away / dist : Vector3.forward;
            if (move == ShotMove.Cover)
            {
                if (Hide(self, player, halfExtent, bodyRadius, out Vector3 spot)) return spot;
                move = ShotMove.BackOff;
            }
            Vector3 goal = self;
            if (move == ShotMove.NewSpot)
            {
                float r = Mathf.Clamp(dist, rangeMin + 0.3f, rangeMax - 0.3f), arc = RunArc / r * Mathf.Rad2Deg;
                for (int i = 0; i < 2; i++, side = -side)
                {
                    goal = player + Quaternion.AngleAxis(arc * side, Vector3.up) * away * r;
                    goal.y = self.y;
                    if (Free(goal, halfExtent, bodyRadius) && !Cover.Between(goal, player)) return goal;
                }
            }
            else if (move == ShotMove.Sidestep)
            {
                for (int i = 0; i < 2; i++, side = -side)
                {
                    goal = self + Vector3.Cross(Vector3.up, away) * (SideStep * side);
                    if (Free(goal, halfExtent, bodyRadius)) return goal;
                }
            }
            else
            {
                float step = move == ShotMove.Retreat ? RetreatStep : BackStep;
                for (int i = 0; i < 5; i++, side = -side) // straight back, else more and more along the wall
                {
                    goal = self + Quaternion.AngleAxis((i + 1) / 2 * 40f * side, Vector3.up) * away * step;
                    if (Free(goal, halfExtent, bodyRadius)) return goal;
                }
            }
            return Enemy.ClampToArena(Cover.PushOut(Enemy.ClampToArena(goal, halfExtent), bodyRadius), halfExtent);
        }

        private static bool Free(Vector3 p, float halfExtent, float bodyRadius) => Enemy.ClampToArena(p, halfExtent) == p && Cover.PushOut(p, bodyRadius) == p;

        /// <summary>The nearest spot with a piece between it and the player.</summary>
        private static bool Hide(Vector3 self, Vector3 player, float halfExtent, float bodyRadius, out Vector3 spot)
        {
            float best = MaxCoverWalk;
            spot = self;
            for (int i = 0; i < Cover.Active.Count; i++)
            {
                Vector3 c = Cover.Active[i].transform.position, d = c - player;
                d.y = 0f;
                if (d.magnitude < MinCoverGap) continue;
                Vector3 p = c + d.normalized * (Cover.Active[i].Radius + bodyRadius + 0.1f);
                p.y = self.y;
                float walk = Vector3.Distance(self, p);
                if (walk >= best || !Free(p, halfExtent, bodyRadius)) continue;
                best = walk;
                spot = p;
            }
            return best < MaxCoverWalk;
        }
    }
}
