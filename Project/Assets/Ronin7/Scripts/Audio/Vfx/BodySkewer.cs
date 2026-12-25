using System.Collections.Generic;
using UnityEngine;

namespace Ronin7.Audio.Vfx
{
    /// <summary>
    /// N4-7: enemies killed by a thrust stay on the shaft, limp, up to <see cref="Limit"/>, until the player shakes them off or the
    /// weapon is let go. Only a likeness hangs there: the enemy itself is dead and hidden, so nothing here has a collider or counts.
    /// </summary>
    public class BodySkewer : MonoBehaviour
    {
        public const int Limit = 3;
        private const float FirstAt = 0.3f, Spacing = 0.26f; // m behind the tip
        private const float TooTall = 2.8f; // m, of the skin's loose bounds (a Trooper has 2.5): the giants
        private const float SlideSpeed = 2.5f, SettleTime = 0.12f;
        private const float FlySpeed = 3.2f, FlyTime = 1.4f;

        private sealed class Body
        {
            public GameObject go;
            public Vector3 pierce;        // in the body
            public Quaternion onShaft;    // body in the frame of the shaft
            public Vector3 up;            // it rolls round the shaft until its weight hangs down
            public float at, age;         // m behind the tip
            public Vector3 startPos; public Quaternion startRot;
            public readonly List<Limb> limbs = new();
            public CutPiece flying; public Vector3 middle; public Quaternion flyRot; // set once it is off the shaft
        }

        /// <summary>Shoulder, elbow, hand or hip, knee, foot: two weights on strings.</summary>
        private sealed class Limb
        {
            private readonly Transform a, b, c;
            private readonly Quaternion restA, restB;
            private readonly float ab, bc, reach;
            private readonly Vector3 down; // of the standing body: how far a limb lifts is measured from there
            private Vector3 p, q, vp, vq; // where they are, m/s

            public Limb(Transform a, Transform b, Transform c, float reach)
            {
                this.a = a; this.b = b; this.c = c; this.reach = reach;
                restA = a.localRotation; restB = b.localRotation;
                down = a.parent.InverseTransformDirection(Vector3.down);
                p = b.position; q = c.position;
                ab = Vector3.Distance(a.position, p); bc = Vector3.Distance(p, q);
            }

            public void Step(float dt, float floor)
            {
                a.localRotation = restA; b.localRotation = restB;
                Vector3 root = a.position, rest = a.parent.TransformDirection(down);
                float keep = Mathf.Exp(-6f * dt);
                Vector3 fall = Vector3.down * (9.81f * dt), lastP = p, lastQ = q;
                p += (vp * keep + fall) * dt; q += (vq * keep + fall) * dt;
                p = OnFloor(p, lastP, floor); q = OnFloor(q, lastQ, floor);
                Vector3 up = Vector3.RotateTowards(rest, (p - root).normalized, reach, 0f);
                p = root + up * ab;
                q = p + Vector3.RotateTowards(up, (q - p).normalized, 1.6f, 0f) * bc;
                vp = (p - lastP) / dt; vq = (q - lastQ) / dt;
            }

            /// <summary>The floor holds a dragging foot back.</summary>
            private static Vector3 OnFloor(Vector3 now, Vector3 last, float floor)
            {
                if (now.y > floor) return now;
                now = Vector3.Lerp(now, last, 0.5f);
                now.y = floor;
                return now;
            }

            public void Pose()
            {
                a.localRotation = restA; b.localRotation = restB;
                a.rotation = Quaternion.FromToRotation(b.position - a.position, p - a.position) * a.rotation;
                b.rotation = Quaternion.FromToRotation(c.position - b.position, q - b.position) * b.rotation;
            }
        }

        private readonly List<Body> stuck = new(), flying = new(); // the last one stuck is nearest the tip
        private readonly ShakeDetector shake = new();
        private Ronin7.Combat.BladeDamager blade;
        private Material dissolve;
        private float floor;
        private Vector3 lastTip;

        public int Count => stuck.Count;

        /// <summary>Leaves the enemy's likeness on the blade that just ran it through. Null when the shaft is full or the body has no bones.</summary>
        public static GameObject TryStick(GameObject enemy, Ronin7.Combat.BladeDamager blade, Material dissolve, Vector3 point)
        {
            if (!blade.TryGetComponent(out BodySkewer s)) { s = blade.gameObject.AddComponent<BodySkewer>(); s.blade = blade; s.lastTip = s.TipFromRig(); }
            s.dissolve = dissolve;
            return s.stuck.Count >= Limit ? null : s.Stick(enemy, point);
        }

        private GameObject Stick(GameObject enemy, Vector3 point)
        {
            var skin = enemy.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin == null || skin.bounds.size.y > TooTall) return null;
            var twin = new Dictionary<Transform, Transform>();
            var go = Copy(enemy.transform, null, twin);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go.gameObject, enemy.scene);
            go.name = "SkeweredBody";
            Transform Bone(string n) { foreach (var t in twin.Values) if (t.name == n) return t; return null; }
            Transform torso = Bone("Rig_Body"), neck = Bone("Rig_Neck");
            if (torso == null || Bone("Rig_LegL") == null) { Destroy(go.gameObject); return null; }

            blade.WorldEndpoints(out Vector3 from, out Vector3 tip);
            Vector3 dir = (tip - from).normalized;
            // The shaft goes through the middle of the trunk, at the height it came in.
            float low = torso.position.y + 0.1f, high = neck != null ? neck.position.y - 0.12f : low + 0.4f;
            Vector3 heart = new(torso.position.x, Mathf.Clamp(point.y, low, high), torso.position.z);
            var b = new Body { go = go.gameObject, pierce = go.InverseTransformPoint(heart), up = Vector3.up, startPos = go.position, startRot = go.rotation };
            b.onShaft = Quaternion.Inverse(Quaternion.LookRotation(dir, Vector3.up)) * go.rotation;
            b.at = Mathf.Max(0f, Vector3.Dot(tip - heart, dir));
            floor = enemy.transform.position.y + 0.06f;

            foreach (var side in new[] { "L", "R" })
            {
                AddLimb(b, Bone("Rig_Leg" + side), Bone("Rig_Shin" + side), Bone("Rig_Foot" + side), 1.4f);
                AddLimb(b, Bone("Rig_Arm" + side), Bone("Rig_Forearm" + side), Bone(side == "R" ? "Socket_MainHand" : "Socket_OffHand"), 1.9f);
            }
            if (neck != null) neck.rotation = Quaternion.AngleAxis(38f, go.right) * neck.rotation; // the head drops on the chest
            DropWeapon(twin);
            // The dissolve look from the start, on hold: it thins out close to the player's face.
            DeathDissolve.Begin(b.go, dissolve, false, heart);
            if (b.go.TryGetComponent(out DeathDissolve hold)) hold.enabled = false;
            stuck.Add(b);
            return b.go;
        }

        private static void AddLimb(Body b, Transform x, Transform y, Transform z, float reach) { if (x != null && y != null && z != null) b.limbs.Add(new Limb(x, y, z, reach)); }

        /// <summary>Bones and pictures only: no scripts, no colliders.</summary>
        private static Transform Copy(Transform source, Transform parent, Dictionary<Transform, Transform> twin)
        {
            var t = new GameObject(source.name).transform;
            t.SetParent(parent, false);
            if (parent == null) { t.SetPositionAndRotation(source.position, source.rotation); t.localScale = source.lossyScale; }
            else { t.SetLocalPositionAndRotation(source.localPosition, source.localRotation); t.localScale = source.localScale; }
            twin[source] = t;
            foreach (Transform child in source) if (child.gameObject.activeSelf) Copy(child, t, twin);
            if (source.TryGetComponent(out MeshRenderer r) && r.enabled && source.TryGetComponent(out MeshFilter f))
            {
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
            }
            if (parent == null) // every bone has its twin now
                foreach (var pair in twin)
                    if (pair.Key.TryGetComponent(out SkinnedMeshRenderer s) && s.enabled)
                    {
                        var c = pair.Value.gameObject.AddComponent<SkinnedMeshRenderer>();
                        c.sharedMesh = s.sharedMesh; c.sharedMaterials = s.sharedMaterials;
                        var bones = s.bones;
                        for (int i = 0; i < bones.Length; i++) bones[i] = bones[i] != null && twin.TryGetValue(bones[i], out var own) ? own : null;
                        c.bones = bones;
                        c.rootBone = s.rootBone != null && twin.TryGetValue(s.rootBone, out var top) ? top : null;
                        c.localBounds = s.localBounds;
                        c.updateWhenOffscreen = true; // it hangs far from where its bounds were baked
                    }
            return t;
        }

        /// <summary>Dead hands hold nothing.</summary>
        private void DropWeapon(Dictionary<Transform, Transform> twin)
        {
            foreach (var t in twin.Values)
            {
                if (t.name != "Socket_MainHand" && t.name != "Socket_OffHand") continue;
                var renderers = t.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0) continue;
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                var go = new GameObject("DroppedWeapon");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, t.gameObject.scene);
                go.transform.position = bounds.center;
                foreach (var r in renderers) r.transform.SetParent(go.transform, true);
                var points = new List<Vector3>();
                foreach (var r in renderers)
                {
                    var box = r.localBounds;
                    for (int i = 0; i < 8; i++)
                        points.Add(r.transform.TransformPoint(box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 2) * 2 - 1))) - bounds.center);
                }
                Fly(new Body { go = go }, points, Vector3.zero, t.right * 1.5f);
            }
        }

        private void Fly(Body b, List<Vector3> points, Vector3 velocity, Vector3 spin)
        {
            b.flyRot = b.go.transform.rotation;
            b.flying = new CutPiece(b.go.transform.position + b.middle, points) { floor = floor, velocity = velocity, spin = spin };
            b.age = 0f;
            flying.Add(b);
            if (b.go.TryGetComponent(out DeathDissolve held)) held.enabled = true;
            else DeathDissolve.Begin(b.go, dissolve, false, null);
        }

        private void ShakeOff(Body b, Vector3 way)
        {
            stuck.Remove(b);
            var root = b.go.transform;
            Vector3 heart = root.TransformPoint(b.pierce);
            b.middle = heart - root.position;
            var points = new List<Vector3>();
            foreach (var t in b.go.GetComponentsInChildren<Transform>()) if (t != root) points.Add(t.position - heart);
            Fly(b, points, way, Vector3.Cross(Vector3.up, way) * 0.9f);
        }

        private Vector3 TipFromRig()
        {
            blade.WorldEndpoints(out _, out Vector3 tip);
            return blade.transform.root.InverseTransformPoint(tip); // walking and turning shake nobody off
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            stuck.RemoveAll(Gone); flying.RemoveAll(Gone);
            if (stuck.Count > 0 && !blade.isActiveAndEnabled) DropAll(); // let go or holstered
            if (dt <= 0f) return;

            blade.WorldEndpoints(out Vector3 from, out Vector3 tip);
            Vector3 dir = (tip - from).normalized, tipNow = TipFromRig();
            Vector3 v = blade.transform.root.TransformVector(tipNow - lastTip) / Time.unscaledDeltaTime;
            lastTip = tipNow;
            v = Vector3.ProjectOnPlane(v, dir);
            if (shake.Step(v, Time.unscaledTime) && stuck.Count > 0)
            {
                ShakeOff(stuck[^1], v.normalized * FlySpeed + Vector3.up * 1.2f + dir * 0.6f);
                Ronin7.Player.Haptics.Pulse(Ronin7.Player.HandednessRig.MainHand(Ronin7.Core.GameSettings.Active.LeftHanded), 0.5f, 0.08f);
            }

            for (int i = 0; i < stuck.Count; i++) Hang(stuck[i], stuck.Count - 1 - i, tip, dir, dt);
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var b = flying[i];
                b.age += dt;
                if (b.age > FlyTime) { Destroy(b.go); flying.RemoveAt(i); continue; }
                for (float left = Mathf.Min(dt, 0.05f); left > 0f; left -= CutPiece.MaxStep) b.flying.Step(Mathf.Min(left, CutPiece.MaxStep));
                b.go.transform.SetPositionAndRotation(b.flying.position - b.flying.rotation * b.middle, b.flying.rotation * b.flyRot);
                Dangle(b, dt);
            }
        }

        private static readonly System.Predicate<Body> Gone = b => b.go == null; // its scene was unloaded

        private void Hang(Body b, int place, Vector3 tip, Vector3 dir, float dt)
        {
            b.age += dt;
            float want = FirstAt + Spacing * place;
            if (b.at < want) b.at = Mathf.MoveTowards(b.at, want, SlideSpeed * dt);
            b.up = Vector3.ProjectOnPlane(b.up, dir).normalized + Vector3.ProjectOnPlane(Vector3.up, dir) * Mathf.Min(1f, 10f * dt);
            Quaternion rot = Quaternion.LookRotation(dir, b.up) * b.onShaft;
            float k = Mathf.SmoothStep(0f, 1f, b.age / SettleTime);
            rot = Quaternion.Slerp(b.startRot, rot, k);
            var t = b.go.transform;
            t.rotation = rot;
            Vector3 pos = tip - dir * b.at - t.TransformVector(b.pierce);
            t.position = Vector3.Lerp(b.startPos, pos, k);
            Dangle(b, dt);
        }

        private void Dangle(Body b, float dt)
        {
            foreach (var l in b.limbs)
            {
                for (float left = Mathf.Min(dt, 0.05f); left > 0f; left -= CutPiece.MaxStep) l.Step(Mathf.Min(left, CutPiece.MaxStep), floor);
                l.Pose();
            }
        }

        private void OnEnable()
        {
            Ronin7.Core.EventBus.Subscribe<Ronin7.Core.RunNodeEntered>(OnRoom);
            Ronin7.Core.EventBus.Subscribe<Ronin7.Core.RunEnded>(OnRunEnded);
        }

        private void OnDisable()
        {
            Ronin7.Core.EventBus.Unsubscribe<Ronin7.Core.RunNodeEntered>(OnRoom);
            Ronin7.Core.EventBus.Unsubscribe<Ronin7.Core.RunEnded>(OnRunEnded);
            Clear(); // the weapon itself is gone
        }

        private void OnRoom(Ronin7.Core.RunNodeEntered _) => Clear(); // nobody comes along into the next room
        private void OnRunEnded(Ronin7.Core.RunEnded _) => DropAll();

        private void DropAll() { while (stuck.Count > 0) ShakeOff(stuck[^1], Vector3.zero); }

        private void Clear()
        {
            foreach (var b in stuck) if (b.go != null) Destroy(b.go);
            foreach (var b in flying) if (b.go != null) Destroy(b.go);
            stuck.Clear(); flying.Clear();
        }
    }

    /// <summary>A few quick changes of direction, one after another: a swing, a thrust or a parry has one or two. Pure.</summary>
    public sealed class ShakeDetector
    {
        private const float MinSpeed = 1.2f, LongestStroke = 0.35f;
        private const int Turns = 3;
        private Vector3 way;
        private float since;
        private int turns;

        /// <summary>True on every quick turn once enough of them came in a row.</summary>
        public bool Step(Vector3 velocity, float now)
        {
            if (velocity.magnitude < MinSpeed) return false;
            Vector3 d = velocity.normalized;
            if (way == Vector3.zero || Vector3.Dot(d, way) > -0.3f) { if (way == Vector3.zero) since = now; way = d; return false; }
            turns = now - since <= LongestStroke ? turns + 1 : 0;
            way = d; since = now;
            return turns >= Turns;
        }
    }
}
