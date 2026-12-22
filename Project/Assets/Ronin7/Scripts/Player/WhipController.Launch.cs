using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>
    /// R11: launch, steer and aim marker. R15: a throw is two steps, no buttons: pull the hand back (or back and up) to cock, push it forward to throw.
    /// The velocity comes from the lasso's <see cref="LassoGesture"/>, in rig space, so walking and snap turns do nothing and a spin, which turns too fast, never cocks. The tip steers to the
    /// marked enemy, the one a cyan ring shows, picked at <see cref="MarkInterval"/>. All numbers are first guesses, tune in the headset. Nothing here runs under a lasso.
    /// </summary>
    public partial class WhipController
    {
        /// <summary>Real seconds before the next launch or steer: once per flick.</summary>
        internal const float LaunchRearmSeconds = 0.45f;
        /// <summary>A pull turning faster than this is a spin, not a wind-up. A 1.5 rev/s lasso spin turns 540; an over-the-shoulder pull about 200.</summary>
        internal const float LaunchMaxTurnDegreesPerSecond = 450f;
        /// <summary>A lasso spin running this long (s) blocks launching, even turning slower than the limit above.</summary>
        internal const float LaunchMaxSpinSeconds = 0.15f;
        /// <summary>The launch never aims lower than this (y of its unit direction): flat flicks stay off the floor.</summary>
        internal const float LaunchMinRise = 0.05f;
        /// <summary>Real seconds between target picks (12 Hz).</summary>
        internal const float MarkInterval = 1f / 12f;
        /// <summary>Flat range from the head: chain reach plus an arm.</summary>
        internal const float MarkRange = VerletChain.TotalLength + 0.5f;
        internal const float MarkHalfAngle = LassoOrbit.AimHalfAngle;
        /// <summary>What keeps the marker from flickering between neighbours and at the edges: the marked enemy ranks this many degrees nearer, and its limits grow by these.</summary>
        internal const float MarkStickDegrees = 8f, MarkStickRange = 0.3f, MarkStickHalfAngle = 5f;
        /// <summary>Share of the body's height the ring sits at: upper body. Without a body renderer: <see cref="MarkFallbackHeight"/> m.</summary>
        internal const float MarkHeightShare = 0.72f, MarkFallbackHeight = 1.4f;
        /// <summary>Metres from the body's centre toward the eye, so the ring is in front of the mesh.</summary>
        internal const float MarkForward = 0.4f;
        internal const float MarkRadius = 0.16f, MarkWidth = 0.03f;
        private const int MarkSegments = 24;
        /// <summary>R12: the ring's scale with no enemy under it: smaller, so a lock reads as a lock.</summary>
        internal const float FreeMarkScale = 0.6f;
        /// <summary>R12: the free ring never sits lower than this above the floor (m).</summary>
        internal const float FreeMarkMinHeight = 0.3f;
        /// <summary>R12: hand speed (m/s) along the aim above which the hand's own direction leads the aim.</summary>
        internal const float AimHandSpeed = 1f;
        /// <summary>R12 wind-up: the hand moving back, or back and up (R15), against the flat head forward at this speed (m/s) cocks the whip. Faster than the max is a tracking jump.</summary>
        internal const float WindupHandSpeed = 1f, WindupMaxHandSpeed = 8f;
        /// <summary>R15: a pull needs at least this much straight-back speed (m/s), so raising the arm alone does not cock.</summary>
        internal const float WindupMinBackSpeed = 0.5f;
        /// <summary>R12: the pull must run this far (m), mostly back or up (within 45 degrees of the back-up plane), before it cocks: a slash across or a twitch does not.</summary>
        internal const float WindupMinDistance = 0.08f;
        /// <summary>R15: a pull survives a slow-down this long (s); the distance only resets after it.</summary>
        internal const float WindupGraceSeconds = 0.12f;
        /// <summary>R15: a forward push this fast (m/s) with no wind-up logs why nothing was thrown.</summary>
        internal const float MissLogHandSpeed = 2f;
        /// <summary>R12: a cocked whip that is neither pulled nor thrown for this long (s) lets go, so a stray cock cannot hold the chain behind.</summary>
        internal const float CockHoldSeconds = 2f;
        /// <summary>R12: metres of pull-back for a full charge.</summary>
        internal const float WindupFullDistance = 0.4f;
        /// <summary>R12: a cocked whip throws on a forward push this fast (m/s). R15: the only throw; the cold flick is gone.</summary>
        internal const float CockedThrowHandSpeed = 1f;
        /// <summary>R12: launch power at full charge. No charge: 1.</summary>
        internal const float CockedMaxPower = 1.6f;
        /// <summary>R12: how far the cocked chain leans to the whip hand's side and up (shares of its backward direction): past the shoulder, not through the face.</summary>
        internal const float CockSide = 0.5f, CockRise = 0.1f;
        private static Mesh markerMesh; // one for the process; the null check in BuildMarker covers an unload

        private GameObject marker;
        private Health marked, steered;
        private float markLeft, markHeight, steerHeight, launchRearmLeft, throwLeft;
        private bool cocked;
        private float charge, pulled, cockLeft, pullGap, longestPull;
        private bool missLogged, throwCracked;
        private Vector3 cockLift, aim = Vector3.forward;

        /// <summary>R12: true from a pull-back until the throw.</summary>
        internal bool Cocked => cocked;
        /// <summary>R12: 0..1, how far the hand has pulled back since it cocked.</summary>
        internal float Charge => charge;
        /// <summary>R12: where a throw goes this frame; the free ring sits along it.</summary>
        internal Vector3 Aim => aim;

        internal Health MarkedTarget => marked;
        internal bool MarkerVisible => marker != null && marker.activeSelf;
        internal Vector3 MarkerPosition => marker.transform.position;

        private void ResetAim()
        {
            marked = steered = null;
            markLeft = launchRearmLeft = charge = pulled = pullGap = longestPull = 0f;
            cocked = false;
            marker.SetActive(false);
        }

        /// <summary>Once per Whip: a child of the handle, so it hides with it and exists on no other weapon. No collider. The chain's material.</summary>
        private void BuildMarker()
        {
            if (markerMesh == null) markerMesh = BuildRing();
            marker = new GameObject("WhipAimMarker", typeof(MeshFilter), typeof(MeshRenderer));
            marker.transform.SetParent(transform, false);
            marker.GetComponent<MeshFilter>().sharedMesh = markerMesh;
            var r = marker.GetComponent<MeshRenderer>();
            r.sharedMaterial = chainLine.sharedMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            marker.SetActive(false);
        }

        // Faces both ways: the handle's mirroring can flip the winding, and the additive material culls back faces.
        private Mesh BuildRing()
        {
            var verts = new Vector3[MarkSegments * 2];
            var colors = new Color[verts.Length];
            var tris = new int[MarkSegments * 12];
            for (int i = 0; i < MarkSegments; i++)
            {
                float a = i * 2f * Mathf.PI / MarkSegments;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                verts[i * 2] = dir * MarkRadius;
                verts[i * 2 + 1] = dir * (MarkRadius + MarkWidth);
                colors[i * 2] = colors[i * 2 + 1] = chainLine.startColor;
                int next = (i + 1) % MarkSegments, t = i * 12;
                int a0 = i * 2, a1 = a0 + 1, b0 = next * 2, b1 = b0 + 1;
                tris[t] = a0; tris[t + 1] = b0; tris[t + 2] = a1;
                tris[t + 3] = a1; tris[t + 4] = b0; tris[t + 5] = b1;
                tris[t + 6] = a0; tris[t + 7] = a1; tris[t + 8] = b0;
                tris[t + 9] = a1; tris[t + 10] = b1; tris[t + 11] = b0;
            }
            var mesh = new Mesh { name = "WhipAimRing", vertices = verts, colors = colors, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>R12: the one direction the ring shows and a throw takes. A slow hand: where the handle and the eyes point. A hand pushing forward: its own
        /// direction leads. Cocked, the handle points behind, so the eyes stand in for it. Never below <see cref="LaunchMinRise"/>.</summary>
        private Vector3 AimDirection(Vector3 hand, Vector3 handle, Vector3 headForward)
        {
            Vector3 point = cocked ? headForward : handle;
            Vector3 axis = point + headForward;
            axis = axis.sqrMagnitude > 1e-3f ? axis.normalized : headForward;
            Vector3 dir = axis;
            if (Vector3.Dot(hand, axis) >= AimHandSpeed)
            {
                dir = hand.normalized + point;
                dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : headForward;
            }
            if (dir.y < LaunchMinRise) dir = new Vector3(dir.x, LaunchMinRise, dir.z).normalized;
            return dir;
        }

        /// <summary>Picks at <see cref="MarkInterval"/>, drops a dead target at once, places the ring every frame: on the marked enemy, or (R12) free at the chain's reach along the aim.</summary>
        private void UpdateMark(float realDt)
        {
            Transform rig = transform.root;
            Transform head = HeadOf(rig);
            if (rigHealth == null) rig.TryGetComponent(out rigHealth);
            bool show = head != null && !LassoBusy && Time.timeScale > 0f && (rigHealth == null || rigHealth.IsAlive);
            if (!show)
            {
                marked = null;
                markLeft = 0f;
            }
            else
            {
                aim = AimDirection(rig.TransformDirection(lassoGesture.Velocity), chainRing.forward, head.forward);
                markLeft -= realDt;
                if (markLeft <= 0f)
                {
                    markLeft = MarkInterval;
                    marked = PickMark(rig, head.position, aim);
                }
                else if (marked != null && !marked.IsAlive) marked = null;
            }

            if (marker.activeSelf != show) marker.SetActive(show);
            if (!show) return;
            Vector3 point;
            if (marked != null) point = MarkPoint(marked, markHeight);
            else
            {
                point = chainRing.position + aim * VerletChain.TotalLength;
                point.y = Mathf.Max(point.y, rig.position.y + FreeMarkMinHeight);
            }
            Vector3 toEye = head.position - point;
            float eye = toEye.magnitude;
            if (eye < 1e-3f) return;
            toEye /= eye;
            marker.transform.SetPositionAndRotation(marked != null ? point + toEye * MarkForward : point, Quaternion.LookRotation(-toEye));
            marker.transform.localScale = marked != null ? Vector3.one : Vector3.one * FreeMarkScale;
        }

        /// <summary>The live enemy nearest <paramref name="aim"/>, in range and cone. The current one keeps some margin: see <see cref="MarkStickDegrees"/>.</summary>
        private Health PickMark(Transform rig, Vector3 origin, Vector3 aim)
        {
            Health best = null;
            float bestAngle = float.MaxValue;
            for (int i = 0; i < Health.Active.Count; i++)
            {
                Health h = Health.Active[i];
                if (h == null || !h.IsAlive || h.transform.root == rig || !h.TryGetComponent(out Enemy _)) continue;
                bool current = h == marked;
                float range = current ? MarkRange + MarkStickRange : MarkRange;
                float half = current ? MarkHalfAngle + MarkStickHalfAngle : MarkHalfAngle;
                if (!LassoOrbit.InAim(origin, aim, h.transform.position, range, half, out float angle)) continue;
                if (current) angle -= MarkStickDegrees;
                if (angle >= bestAngle) continue;
                best = h;
                bestAngle = angle;
            }
            if (best != null && best != marked) markHeight = HeightOf(best);
            return best;
        }

        private static float HeightOf(Health h)
        {
            if (!h.TryGetComponent(out Enemy e) || e.BodyRenderer == null) return MarkFallbackHeight;
            return (e.BodyRenderer.bounds.max.y - h.transform.position.y) * MarkHeightShare;
        }

        private static Vector3 MarkPoint(Health h, float height) => h.transform.position + Vector3.up * height;

        /// <summary>R12/R15: a pull-back cocks the whip behind the player and charges it; the next forward push throws it, harder the more it was charged.
        /// A fast tip without a throw (a hard slash) still steers to the marked enemy. One or the other per <see cref="LaunchRearmSeconds"/>.</summary>
        private void TickLaunch(float realDt)
        {
            launchRearmLeft = Mathf.Max(0f, launchRearmLeft - realDt);
            throwLeft = Mathf.Max(0f, throwLeft - realDt);
            if (chain.Steering)
            {
                if (steered != null && steered.IsAlive) chain.UpdateSteerTarget(MarkPoint(steered, steerHeight));
                else chain.EndSteer();
            }
            if (LassoBusy) cocked = false;
            if (LassoBusy || launchRearmLeft > 0f || Time.timeScale <= 0f) return;
            if (guard != null && !guard.enabled) return; // tracking loss: the hand pose jumps

            Transform rig = transform.root;
            Transform head = HeadOf(rig);
            if (head == null) return;
            Vector3 hand = rig.TransformDirection(lassoGesture.Velocity);
            TickWindup(realDt, hand, head);
            float push = Vector3.Dot(hand, head.forward);
            if (cocked && push >= CockedThrowHandSpeed)
            {
                launchRearmLeft = LaunchRearmSeconds;
                throwLeft = VerletChain.CockedFlightSeconds + LaunchRearmSeconds; // R15: one crack per throw; the tip is still fast after the flight
                throwCracked = false;
                BeginSteerState();
                Vector3 target = marked != null ? MarkPoint(marked, markHeight) : Vector3.zero;
                Vector3 dir = AimDirection(hand, chainRing.forward, head.forward);
                chain.Launch(dir, marked != null, target, Mathf.Lerp(1f, CockedMaxPower, charge), VerletChain.CockedFlightSeconds, true);
                cocked = false;
                charge = longestPull = pulled = pullGap = 0f;
                return;
            }
            // R15: say why a hard push threw nothing (adb logcat -s Unity), once per push.
            if (push >= MissLogHandSpeed)
            {
                if (!missLogged) Debug.Log($"[Whip] push {push:F1} m/s not thrown: not cocked (longest pull {longestPull:F2} of {WindupMinDistance} m)");
                missLogged = true;
            }
            else if (push < CockedThrowHandSpeed) missLogged = false;
            // R15: a pull-back swings the chain fast too; steering then would start the re-arm and swallow the push that follows.
            if (marked == null || chain.Steering || cocked || pulled > 0f || throwLeft > 0f) return;
            if (chain.Velocity(chain.Count - 1).sqrMagnitude < CrackSpeed * CrackSpeed) return;
            launchRearmLeft = LaunchRearmSeconds;
            BeginSteerState();
            chain.SteerTo(MarkPoint(marked, markHeight));
        }

        /// <summary>R12: cocks on a pull-back (R15: or back and up, through short slow-downs), charges by the distance pulled, and keeps the chain's lift
        /// pointing behind, to the whip hand's side.</summary>
        private void TickWindup(float realDt, Vector3 hand, Transform head)
        {
            Vector3 forward = head.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) return; // looking straight up or down: no "behind"
            forward.Normalize();
            if (lassoGesture.Armed || lassoGesture.SpinSeconds > LaunchMaxSpinSeconds) cocked = false; // that is a lasso
            float back = -Vector3.Dot(hand, forward), up = Mathf.Max(0f, hand.y);
            float pull = Mathf.Sqrt(Mathf.Max(0f, back) * Mathf.Max(0f, back) + up * up);
            bool pulling = IsStraight() && back >= WindupMinBackSpeed && pull >= WindupHandSpeed && hand.magnitude <= WindupMaxHandSpeed
                           && pull * pull >= 0.5f * hand.sqrMagnitude;
            if (pulling) { pulled += pull * realDt; pullGap = 0f; }
            else if ((pullGap += realDt) > WindupGraceSeconds) pulled = 0f;
            longestPull = Mathf.Max(longestPull, pulled);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float side = Vector3.Dot(chainRing.position - head.position, right) >= 0f ? CockSide : -CockSide;
            cockLift = -forward + right * side + Vector3.up * CockRise;
            if (!cocked && pulled >= WindupMinDistance)
            {
                cocked = true;
                charge = 0f;
                Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 0.3f, 0.04f);
            }
            if (!cocked) return;
            cockLeft = pulling ? CockHoldSeconds : cockLeft - realDt;
            if (cockLeft <= 0f) cocked = false;
            if (pulling && charge < 1f)
            {
                charge = Mathf.Min(1f, charge + pull * realDt / WindupFullDistance);
                if (charge >= 1f) Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 0.6f, 0.06f);
            }
        }

        private void BeginSteerState()
        {
            steered = marked;
            steerHeight = markHeight;
        }

        /// <summary>A measured hand path that is not a lasso spin: what a pull-back needs. The push does not: only a cocked whip throws.</summary>
        private bool IsStraight()
        {
            if (!lassoGesture.TurnKnown || lassoGesture.Armed || lassoGesture.SpinSeconds > LaunchMaxSpinSeconds) return false;
            float maxTurn = LaunchMaxTurnDegreesPerSecond * Mathf.Deg2Rad;
            return lassoGesture.RotationRate.sqrMagnitude <= maxTurn * maxTurn;
        }
    }
}
