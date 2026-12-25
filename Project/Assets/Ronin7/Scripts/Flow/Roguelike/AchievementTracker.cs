using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.Player;
using UnityEngine;

namespace Ronin7.Flow
{
    /// <summary>B5: the one listener that turns the run's events into <see cref="Achievements"/>, and shows the notice once the fight is over.</summary>
    public static class AchievementTracker
    {
        private static int hitsAtEntry;
        private static bool fighting, runOver;

        /// <summary>Fights in the editor are scripted ones: they count only when a test asks.</summary>
        internal static bool CountInEditor;

        private static bool Counting => RunState.InRun && !TrainingMode.Active && (!Application.isEditor || CountInEditor);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] // before RunDirector, whose RoomCleared handler can end the run
        internal static void Init()
        {
            CountInEditor = false;
            fighting = runOver = false;
            EventBus.Subscribe<RunStarted>(OnRunStarted);
            EventBus.Subscribe<RunNodeEntered>(OnNodeEntered);
            EventBus.Subscribe<RoomCleared>(OnRoomCleared);
            EventBus.Subscribe<RunEnded>(OnRunEnded);
            EventBus.Subscribe<EntityDied>(OnEntityDied);
            EventBus.Subscribe<PerfectParry>(OnPerfectParry);
            EventBus.Subscribe<ShotReflected>(OnShotReflected);
            EventBus.Subscribe<AbilityActivated>(OnAbility);
            EventBus.Subscribe<TreasureOpened>(OnTreasure);
            EventBus.Subscribe<EnemyActivated>(OnEnemyActivated);
            EventBus.Subscribe<AttackWindupStarted>(OnWindup);
            EventBus.Subscribe<ObjectGrabbed>(OnGrabbed);
        }

        // ---- N8: what the encyclopedia knows ----

        /// <summary>The tutorial counts too; free Training does not (A17.8).</summary>
        private static bool Meeting => Counting || (TutorialController.Room != null && (!Application.isEditor || CountInEditor));

        private static void OnEnemyActivated(EnemyActivated e) => Meet(e.Enemy);

        private static Enemy Meet(GameObject go)
        {
            if (!Meeting || go == null || !go.TryGetComponent(out Enemy enemy) || enemy.DefinitionName == null) return null;
            Achievements.Mark(Achievements.MetEnemyMark(enemy.DefinitionName));
            return enemy;
        }

        private static void OnWindup(AttackWindupStarted e)
        {
            Enemy enemy = Meet(e.Attacker);
            if (enemy == null || enemy.WeaponKit == null) return;
            Achievements.Mark(Achievements.MetKitMark(enemy.WeaponKit.name));
            if (enemy.HasShield) Achievements.Mark(Achievements.MetKitMark(EncyclopediaText.Shield));
        }

        private static void OnGrabbed(ObjectGrabbed _)
        {
            if (Meeting) Achievements.Mark(Achievements.MetWeaponMark(WeaponId.Effective(RunState.LoadoutId)));
        }

        private static void OnRunStarted(RunStarted _)
        {
            runOver = false;
            Achievements.ClearFresh(); // the menu button already named these
        }

        private static void OnNodeEntered(RunNodeEntered e)
        {
            if (!Counting) return;
            fighting = true;
            hitsAtEntry = RunState.HitsTaken;
            Achievements.Mark(Achievements.SectorMark(e.Sector));
        }

        private static void OnRoomCleared(RoomCleared e)
        {
            if (!Counting || e.NodeIndex != RunState.NodeIndex) return;
            if (!RunState.AtCheckpoint) NoteRoom(RunState.CurrentNode); // resumed after the boss: there was no fight
            fighting = false;
            Announce();
        }

        private static void NoteRoom(RunNode node)
        {
            if (node.Kind != RoomKind.Combat && node.Kind != RoomKind.Elite && node.Kind != RoomKind.Boss) return;
            bool clean = RunState.HitsTaken == hitsAtEntry;
            Achievements.Mark(Achievements.Room);
            if (clean) Achievements.Mark(Achievements.CleanRoom);
            if (node.Kind == RoomKind.Boss)
            {
                Achievements.Mark(Achievements.BossMark(RunState.CurrentSector));
                if (clean) Achievements.Mark(Achievements.CleanBoss);
            }
            else if (node.Kind == RoomKind.Elite)
                foreach (string affix in RunTally.RoomAffixes) Achievements.Mark(Achievements.EliteMark(affix));
        }

        private static void OnRunEnded(RunEnded e)
        {
            if (!Counting) return;
            if (e.Won && !MetaProgression.DevUnlockAllWeapons)
            {
                Achievements.Mark(Achievements.WeaponMark(WeaponId.Effective(RunState.LoadoutId)));
                if (RunState.Difficulty != DifficultyMode.Easy) Achievements.Mark(Achievements.NormalWin);
                if (RunState.Difficulty == DifficultyMode.Hard) Achievements.Mark(Achievements.HardWin);
                if (RunState.HitsTaken <= Achievements.FewHits) Achievements.Mark(Achievements.FewHitsWin);
            }
            runOver = true;
            if (Achievements.Dirty) MetaProgression.Save();
            if (e.Won) Announce(); // a lost run tells it on the menu button
        }

        /// <summary>Kills by the player, their skills and their ghosts. A Volatile blast or a sector hazard has no killer: not the player's.</summary>
        private static void OnEntityDied(EntityDied e)
        {
            Meet(e.Entity); // cut down before its first attack
            if (!Counting || e.Entity == null || e.Killer == null || e.Entity.GetComponent<Enemy>() == null) return;
            if (CampaignStatsTracker.KilledByCombatant(e)) return;
            Achievements.Add(Achievements.Kills);
            if (Projectile.ReturnedTo == e.Entity) Achievements.Mark(Achievements.OwnShot);
            // The last enemy's EntityDied comes after the RoomCleared (and RunEnded) it causes.
            if (runOver && Achievements.Dirty) MetaProgression.Save();
            if (!fighting) Announce();
        }

        private static void OnPerfectParry(PerfectParry _)
        {
            if (!Counting) return;
            RunState.NotePerfectParry();
            Achievements.Raise(Achievements.BestParries, RunState.PerfectParries);
        }

        private static void OnShotReflected(ShotReflected _) { if (Counting) Achievements.Add(Achievements.ShotsReturned); }

        private static void OnAbility(AbilityActivated e)
        {
            if (!Counting) return;
            Achievements.Mark(Achievements.SkillMark(e.Id));
            if (!fighting) Announce();
        }

        private static void OnTreasure(TreasureOpened _)
        {
            if (!Counting) return;
            Achievements.Add(Achievements.Treasures);
            Announce();
        }

        // ---- the notice ----

        internal const float NoticeSeconds = 5f;
        internal const float NoticeDrop = 0.5f; // m below the 0.76 m high reward panels' centre: never on them, nor on the first run's tips above
        private static readonly Color Gold = new Color(1f, 0.85f, 0.4f);
        private static GameObject card;
        private static readonly List<string> names = new();

        /// <summary>One small card under the reward panel for everything new: a second unlock joins the card that is still up.</summary>
        private static void Announce()
        {
            if (Achievements.Fresh.Count == 0 || !Application.isPlaying || Camera.main == null) return;
            if (card == null) names.Clear();
            else Object.Destroy(card);
            foreach (var a in Achievements.Fresh) names.Add(a.Name);
            Achievements.ClearFresh();
            card = Show(Camera.main, NoticeText(names));
            Object.Destroy(card, NoticeSeconds);
        }

        internal static string NoticeText(IReadOnlyList<string> unlocked) =>
            unlocked.Count == 1 ? "ACHIEVEMENT\n" + unlocked[0] : unlocked.Count + " ACHIEVEMENTS\n" + (unlocked.Count == 2 ? unlocked[0] + " + " + unlocked[1] : "SEE THE MENU");

        internal static GameObject Show(Camera cam, string text)
        {
            var go = RunTitleCard.Show(cam, text, Gold, NoticeSeconds);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(760f, 130f);
            float scale = AccessibilityOptions.ClampUiScale(GameSettings.Active.UiScale);
            rt.localScale *= scale;
            rt.position += Vector3.down * (NoticeDrop * scale); // the panel above grows with the same option
            return go;
        }
    }
}
