using System;
using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.Player;
using Ronin7.World;
using TMPro;
using UnityEngine;

namespace Ronin7.Flow
{
    /// <summary>N2: one tutorial room, played in the Training scene (which saves nothing and cannot kill the player).
    /// Shows the current step on the walls, keeps the enemy that step needs alive, and opens the one gate when the
    /// steps are done. <see cref="TrainingController"/> adds it; <see cref="GameFlowManager.LoadTutorial"/> starts it.</summary>
    public sealed class TutorialController : MonoBehaviour
    {
        /// <summary>The room to play in the Training scene; null = normal Training.</summary>
        public static TutorialRoom? Room;

        internal const float HalfExtent = 8f;
        private const float WalkMetres = 2f, TurnDegrees = 30f, SignHeight = 2.7f;
        private static readonly RoomKind[] OneGate = { RoomKind.Combat };
        private static readonly Color SignColor = new Color(1f, 0.9f, 0.5f), PlateColor = new Color(0.015f, 0.017f, 0.022f);

        /// <summary>The baked shell of a room: Rust, then Program, then Garden (the demo's three sectors).</summary>
        internal static string Shell(TutorialRoom room) =>
            room <= TutorialRoom.Parry ? "Room_Rust_01_8m" : room <= TutorialRoom.WeakSpots ? "Room_Program_01_8m" : "Room_Garden_01_8m";

        private readonly TextMeshPro[] signs = new TextMeshPro[4];
        private readonly Queue<TutorialFoe> foes = new Queue<TutorialFoe>();
        private TutorialRoom room;
        private TutorialSteps steps;
        private TrainingSpawner[] spawners;
        private BoonOfferPanel boonPanel;
        private GameObject gate;
        private Renderer doorway;
        private MeleeAttacker redAttacker; // its red strike is on its way and has not hit yet
        private int gateWall;
        private bool started, leaving;
        private ControllerHint hint;
        private Health lessonFoe, punishable; // whose lesson is over; who staggers right now
        private float clearAt;
        private const float ClearDelay = 3f; // time for the returned bullet or the skill to reach it
        private Vector3 walkFrom, turnFrom;

        private enum TutorialFoe { None, Slow, Shooter, Red, Sides, AfterAttack, Duelist }

        private static TutorialFoe FoeFor(TutorialAct act) => act switch
        {
            TutorialAct.Cut or TutorialAct.Parry or TutorialAct.Punish or TutorialAct.UseSkill => TutorialFoe.Slow,
            TutorialAct.ReturnBullet => TutorialFoe.Shooter,
            TutorialAct.DodgeRed => TutorialFoe.Red,
            TutorialAct.HitOtherSide => TutorialFoe.Sides,
            TutorialAct.HitAfterAttack => TutorialFoe.AfterAttack,
            _ => TutorialFoe.None,
        };

        private void Awake()
        {
            room = Room.Value;
            steps = new TutorialSteps(room);
            var first = FindAnyObjectByType<TrainingSpawner>();
            spawners = room == TutorialRoom.Fight ? new[] { first, first.Second() } : new[] { first };
            foreach (var s in spawners) s.HalfExtent = HalfExtent;
            if (room == TutorialRoom.Fight)
                foreach (var f in new[] { TutorialFoe.Sides, TutorialFoe.Shooter, TutorialFoe.Red, TutorialFoe.Duelist }) foes.Enqueue(f);
            FindAnyObjectByType<TrainingLectern>()?.ShowOnlySkip();
            for (int w = 0; w < 4; w++) signs[w] = BuildSign(w);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ObjectGrabbed>(OnGrabbed);
            EventBus.Subscribe<SwordImpact>(OnImpact);
            EventBus.Subscribe<SwordDeflected>(OnDeflected);
            EventBus.Subscribe<ShotReflected>(OnReflected);
            EventBus.Subscribe<AttackWindupStarted>(OnWindup);
            EventBus.Subscribe<PlayerHit>(OnPlayerHit);
            EventBus.Subscribe<WeaknessExploited>(OnWeakness);
            EventBus.Subscribe<AbilityActivated>(OnAbility);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ObjectGrabbed>(OnGrabbed);
            EventBus.Unsubscribe<SwordImpact>(OnImpact);
            EventBus.Unsubscribe<SwordDeflected>(OnDeflected);
            EventBus.Unsubscribe<ShotReflected>(OnReflected);
            EventBus.Unsubscribe<AttackWindupStarted>(OnWindup);
            EventBus.Unsubscribe<PlayerHit>(OnPlayerHit);
            EventBus.Unsubscribe<WeaknessExploited>(OnWeakness);
            EventBus.Unsubscribe<AbilityActivated>(OnAbility);
        }

        private void OnGrabbed(ObjectGrabbed _) => Report(TutorialAct.Draw);
        private void OnDeflected(SwordDeflected _) => Report(TutorialAct.Parry);
        private void OnReflected(ShotReflected _) => Report(TutorialAct.ReturnBullet);
        private void OnPlayerHit(PlayerHit _) => redAttacker = null;
        private void OnAbility(AbilityActivated e)
        {
            if (e.Id == SkillTable.ChargedSlash || e.Id == SkillTable.BladeThrow) Report(TutorialAct.UseSkill);
        }

        private void OnImpact(SwordImpact e)
        {
            if (e.FeedbackOnly || e.Victim == null || !e.Victim.TryGetComponent<MeleeAttacker>(out var foe)) return;
            Report(TutorialAct.Cut);
            if (foe.IsStaggered || (punishable != null && punishable.gameObject == e.Victim)) Report(TutorialAct.Punish); // the hit that killed it ended the stagger
        }

        private void OnWindup(AttackWindupStarted e)
        {
            if (e.Heavy && e.Attacker != null) e.Attacker.TryGetComponent(out redAttacker);
        }

        private void OnWeakness(WeaknessExploited e)
        {
            if (e.Kind == (int)WeaknessKind.Alternating) Report(TutorialAct.HitOtherSide);
            else if (e.Kind == (int)WeaknessKind.Recovery) Report(TutorialAct.HitAfterAttack);
        }

        private void Report(TutorialAct act)
        {
            if (!started) return;
            TutorialFoe was = steps.Done ? TutorialFoe.None : FoeFor(steps.Current);
            if (!steps.Report(act)) return;
            if ((steps.Done || FoeFor(steps.Current) != was) && spawners[0].Live is var foe && foe != null && foe.IsAlive)
            {
                lessonFoe = foe;
                clearAt = Time.time + ClearDelay;
                foe.SetCurrent(1f); // the next hit, or the one landing right now, kills it: it does not just vanish
            }
            if (steps.Done) { hint.Show(Array.Empty<TutorialSteps.Press>(), false); OpenGate(); }
            else BeginStep();
        }

        private void BeginStep()
        {
            Transform rig = VRRig.Instance.transform;
            walkFrom = rig.position;
            turnFrom = rig.forward;
            redAttacker = null;
            GameSettings g = GameSettings.Active;
            bool teleport = g.Locomotion == LocomotionMode.Teleport;
            SetSigns(TutorialSteps.Text(steps.Current, g.LeftHanded, teleport));
            if (hint == null) hint = ControllerHint.Create(rig);
            hint.Show(TutorialSteps.Presses(steps.Current, g.LeftHanded, teleport), FoeFor(steps.Current) != TutorialFoe.None || steps.Current is TutorialAct.PickBoon or TutorialAct.Win);
            foreach (var s in signs) s.transform.parent.gameObject.SetActive(steps.Current != TutorialAct.PickBoon); // the boon panel stands in front of it
        }

        private void Update()
        {
            Camera cam = Camera.main;
            if (leaving || cam == null || VRRig.Instance == null || GameFlowManager.Instance == null || GameFlowManager.Instance.Transitioning) return;
            if (!started) { started = true; BeginStep(); }
            if (lessonFoe != null && Time.time >= clearAt)
            {
                if (!steps.Done && spawners[0].Live == lessonFoe) spawners[0].Clear(); // the next lesson needs its own enemy
                lessonFoe = null;
            }
            if (steps.Done) { PollGate(cam.transform.position); return; }

            Weaken();
            Transform rig = VRRig.Instance.transform;
            if (Vector3.ProjectOnPlane(rig.position - walkFrom, Vector3.up).magnitude >= WalkMetres) Report(TutorialAct.Walk);
            if (Vector3.Angle(rig.forward, turnFrom) >= TurnDegrees) Report(TutorialAct.Turn);
            ContinuousLocomotion legs = ContinuousLocomotion.Instance;
            if (legs != null)
            {
                if (legs.IsRunning) Report(TutorialAct.Run);
                if (legs.IsCrouching) Report(TutorialAct.Crouch);
                if (legs.IsDashing) Report(TutorialAct.Dash);
            }
            if (redAttacker != null && !redAttacker.AttackOpen)
            {
                bool dodged = !redAttacker.IsStaggered && redAttacker.TryGetComponent<Health>(out var h) && h.IsAlive;
                redAttacker = null;
                if (dodged) Report(TutorialAct.DodgeRed);
            }
            if (steps.Done) return;
            if (steps.Current == TutorialAct.Draw && HeldGearCarry.Holding(rig)) Report(TutorialAct.Draw); // came in with it drawn
            else if (steps.Current == TutorialAct.PickBoon) { if (boonPanel == null) OfferBoons(cam); }
            else if (room == TutorialRoom.Fight) KeepFighting();
            else if (FoeFor(steps.Current) is var foe && foe != TutorialFoe.None && !spawners[0].IsAlive) Spawn(spawners[0], foe);
        }

        /// <summary>The blow that ends a lesson must kill, so that it cuts: the last of the cuts, and any hit on a staggered enemy.</summary>
        private void Weaken()
        {
            punishable = null;
            Health foe = spawners[0].Live;
            if (steps.Done || foe == null || !foe.IsAlive) return;
            float hp = foe.Current;
            if (steps.Current == TutorialAct.Cut && steps.OneLeft) hp = 1f;
            else if (steps.Current == TutorialAct.Punish)
            {
                bool open = foe.TryGetComponent<MeleeAttacker>(out var m) && m.IsStaggered;
                hp = open ? 1f : foe.Max;
                if (open) punishable = foe;
            }
            if (hp != foe.Current) foe.SetCurrent(hp);
        }

        private void KeepFighting()
        {
            bool alive = false;
            foreach (var s in spawners)
            {
                if (!s.IsAlive && foes.Count > 0) Spawn(s, foes.Dequeue());
                alive |= s.IsAlive;
            }
            if (!alive) Report(TutorialAct.Win);
        }

        /// <summary>Lesson enemies are tough and slow, so one lives through its lesson; the last fight's are normal.</summary>
        private void Spawn(TrainingSpawner spawner, TutorialFoe foe)
        {
            var (body, weapon) = foe switch
            {
                TutorialFoe.Shooter => ("RL_DominionTrooper", "Blaster"),
                TutorialFoe.Red => ("RL_DominionTrooper", "HeavyAxe"),
                TutorialFoe.Sides => ("RL_ChainMarshal", "Baton"),
                TutorialFoe.AfterAttack or TutorialFoe.Duelist => ("RL_Duelist", "Sword"),
                _ => ("RL_DominionTrooper", "Baton"),
            };
            bool lesson = room != TutorialRoom.Fight;
            spawner.TrySpawn(body, "EW_" + weapon, (def, w) =>
            {
                if (lesson)
                {
                    def.maxHealth = 400f;
                    def.telegraphTime *= 1.6f;
                    def.staggerTime = 2.5f;
                }
                if (foe != TutorialFoe.Red) return;
                def.styles.RemoveAll(s => s.weapon == w);
                def.styles.Add(new WeaponStyle { weapon = w, patterns = w.patterns.FindAll(p => p.strikes.TrueForAll(s => s.unparryable)) });
            });
        }

        /// <summary>The real boon panel. The pick is not granted: nothing from the tutorial may reach a run.</summary>
        private void OfferBoons(Camera cam)
        {
            var rng = new RunRng((uint)System.Environment.TickCount | 1u);
            var picks = BoonOfferPicker.Pick(RunDirector.Instance.Catalog.boons, RunState.BoonCount, RoomKind.Combat, ref rng);
            boonPanel = BoonOfferPanelFactory.Build(cam, picks, false);
            if (boonPanel == null) return;
            boonPanel.SetTitle("<size=42>PICK A BOON\n<size=36>Let go of the sword, point, squeeze GRIP");
            boonPanel.ChoiceSelected += _ => { Destroy(boonPanel.gameObject); Report(TutorialAct.PickBoon); };
        }

        private void OpenGate()
        {
            Transform head = Camera.main.transform;
            gateWall = ArenaGeometryBuilder.PickGateWall(new Vector2(head.position.x, head.position.z), new Vector2(head.forward.x, head.forward.z), HalfExtent,
                w => ArenaGeometryBuilder.GateWallClear(transform, 1, HalfExtent, w));
            gate = ArenaGeometryBuilder.BuildExitGates(transform, OneGate, HalfExtent, Resources.Load<Material>("SectorHazards/BrazierStone"), null, gateWall);
            doorway = gate.transform.GetChild(0).Find("Doorway").GetComponent<Renderer>();
            bool last = room == TutorialRoom.Fight;
            gate.GetComponentInChildren<TextMeshPro>().text = last ? "MENU\n<size=45%>You are ready</size>" : "NEXT\n<size=45%>Walk through</size>";
            SetSigns(last ? "WELL DONE\nWalk through the gate" : "GOOD\nWalk through the gate");
            signs[gateWall].transform.parent.gameObject.SetActive(false); // the gate's own label is there
        }

        private void PollGate(Vector3 head)
        {
            Vector3 door = doorway.transform.position;
            var at = new Vector2(head.x, head.z);
            RendererTint.Apply(doorway, RoomKindText.Color(RoomKind.Combat) * ArenaGeometryBuilder.DoorwayGlow(Vector2.Distance(at, new Vector2(door.x, door.z))));
            if (ArenaGeometryBuilder.GateIndexAt(at, 1, HalfExtent, gateWall) < 0) return;
            leaving = true;
            if (room == TutorialRoom.Fight) GameFlowManager.Instance.ReturnToMainMenu();
            else
            {
                HeldGearCarry.Note(VRRig.Instance.transform);
                GameFlowManager.Instance.LoadTutorial(room + 1);
            }
        }

        private void SetSigns(string text)
        {
            string[] lines = text.Split('\n');
            foreach (var s in signs) s.text = lines[0] + "\n<size=55%>" + lines[1] + "</size>";
        }

        /// <summary>The same sign on every wall, so it is in view whichever way the player looks. Static: no motion.</summary>
        private TextMeshPro BuildSign(int wall)
        {
            var root = new GameObject("TutorialSign" + wall).transform;
            root.SetParent(transform, false);
            root.localRotation = Quaternion.Euler(0f, 90f * wall, 0f);
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(plate.GetComponent<Collider>());
            plate.transform.SetParent(root, false);
            plate.transform.localPosition = new Vector3(0f, SignHeight, HalfExtent - 0.5f);
            plate.transform.localScale = new Vector3(6.6f, 1.7f, 0.02f);
            var r = plate.GetComponent<Renderer>();
            r.sharedMaterial = VrUiMaterials.SharedUnlit;
            RendererTint.Apply(r, PlateColor);
            var label = new GameObject("Label").AddComponent<TextMeshPro>();
            label.transform.SetParent(root, false);
            label.transform.localPosition = new Vector3(0f, SignHeight, HalfExtent - 0.55f);
            label.rectTransform.sizeDelta = new Vector2(6.3f, 1.6f);
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold;
            label.enableAutoSizing = true;
            label.fontSizeMin = 3f;
            label.fontSizeMax = 7f;
            label.color = SignColor;
            return label;
        }
    }
}
