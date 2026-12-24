using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>
    /// Static, in-session state for the run currently in progress (static class).
    /// Session-scoped: <see cref="End"/> clears it when a run finishes (win or
    /// permadeath), so it never leaks into the next run or back into the hub.
    /// </summary>
    public static class RunState
    {
        private static RunMap graph;
        private static ReadOnlyCollection<RunNode> mapView;
        private static int nodeIndex;
        private static readonly List<int> path = new();
        private static float maxHealthBonus;
        private static uint seed;
        private static int shards;
        private static int rerollTokens;
        private static int revivesSpent;
        private static int hitsTaken;
        private static bool unbrokenUsed;
        private static float playerHealth = -1f;
        private static readonly Dictionary<string, int> boonCounts = new();
        private static readonly Dictionary<string, int> shrineCounts = new(); // P7-04: stacks of boonCounts granted by the Shrine
        private static readonly HashSet<string> grantedAbilities = new();
        private static readonly List<string> temperLevels = new();
        private static readonly List<string> ownedActives = new();
        private static readonly List<SectorId> sectorOrder = new();
        private static readonly List<string> relics = new(); // P12-01
        private static string loadoutId = WeaponId.Katana;
        private static readonly int[] heatRanks = new int[Heat.Count];
        private static DifficultyMode difficultyMode = DifficultyMode.Normal;
        private static int heatTotal;

        public static bool InRun { get; private set; }
        public static uint Seed => seed;
        /// <summary>P2-04: the current node's id in <see cref="Graph"/> (not its depth — see <see cref="Depth"/>).</summary>
        public static int NodeIndex => nodeIndex;

        /// <summary>P2-04: rows cleared before this node, 0..14 (sector x 5 + row). Scaling, summary,
        /// meta best-depth and the HUD read this, never the id.</summary>
        public static int Depth => CurrentNode.Depth;

        /// <summary>The node at <see cref="NodeIndex"/>. Returns <c>default</c> (a plausible-looking
        /// <c>{0, 0, 0, Combat}</c> node) when called outside a run — callers must check
        /// <see cref="InRun"/> first rather than trusting this value on its own.</summary>
        public static RunNode CurrentNode => graph != null && nodeIndex < graph.Nodes.Length ? graph.Nodes[nodeIndex] : default;

        /// <summary>A18.3: which sector the current node is in (<see cref="RunNode.Sector"/> is only its position). Rust outside a run.</summary>
        public static SectorId CurrentSector => CurrentNode.Sector < sectorOrder.Count ? sectorOrder[CurrentNode.Sector] : default;

        /// <summary>A18.9: the sectors on offer after the current one (1 or 2), stable across a resume. A sector that is
        /// already decided (picked, or a migrated v3 run) is the only offer.</summary>
        public static SectorId[] SectorOffers => sectorOrder.Count > CurrentNode.Sector + 1
            ? new[] { sectorOrder[CurrentNode.Sector + 1] } : SectorDraw.Offers(seed, sectorOrder);

        /// <summary>The sectors decided so far, in run order.</summary>
        public static IReadOnlyList<SectorId> SectorOrder => sectorOrder;

        /// <summary>Decides the next sector. False (no change) unless it is one of <see cref="SectorOffers"/>.</summary>
        public static bool ChooseSector(SectorId id)
        {
            if (!InRun || System.Array.IndexOf(SectorOffers, id) < 0) return false;
            if (sectorOrder.Count == CurrentNode.Sector + 1) sectorOrder.Add(id);
            return true;
        }

        /// <summary>A18.10: this sector's Boss is beaten and rewarded, the next sector not entered yet. Cleared by <see cref="Advance"/>.</summary>
        public static bool AtCheckpoint { get; private set; }
        public static void MarkCheckpoint() => AtCheckpoint = InRun && CurrentNode.Kind == RoomKind.Boss;

        /// <summary>A2.6: wrapped with <see cref="System.Array.AsReadOnly{T}"/> on <see cref="Begin"/>
        /// so a caller can't downcast this back to the live <c>RunNode[]</c> and rewrite the run.
        /// Indexed by node id.</summary>
        public static IReadOnlyList<RunNode> Map => mapView;

        /// <summary>P2-04: the branching graph (null outside a run). Treat as read-only.</summary>
        public static RunMap Graph => graph;

        /// <summary>P2-04: ids reachable from the current node (empty on the final Boss / outside a run).</summary>
        public static IReadOnlyList<int> NextChoices => graph != null ? graph.Next[nodeIndex] : System.Array.Empty<int>();

        /// <summary>P2-04: node ids visited this run, start first, current last.</summary>
        public static IReadOnlyList<int> Path => path;

        /// <summary>P2-04 events (Blood Pact): flat max-HP change for the rest of the run, applied on
        /// top of boons at every node load.</summary>
        public static float MaxHealthBonus => maxHealthBonus;
        public static void AddMaxHealthBonus(float amount) => maxHealthBonus += amount;
        /// <summary>P4-11 (D-11): this run's Shards: earned per room, spent at the Shop and events, lost at run end
        /// (never banked or converted; Echoes come only from the end-of-run result).</summary>
        public static int Shards => shards;
        public static int RerollTokens => rerollTokens;
        public static int RevivesSpent => revivesSpent;

        /// <summary>P9-03: PlayerHits taken this run (A15.12). Survives Save &amp; Quit via the snapshot.</summary>
        public static int HitsTaken => hitsTaken;
        public static void NoteHitTaken() { if (InRun) hitsTaken++; }

        /// <summary>B5: perfect parries this run. Survives Save &amp; Quit via the snapshot.</summary>
        public static int PerfectParries { get; private set; }
        public static void NotePerfectParry() { if (InRun) PerfectParries++; }

        /// <summary>P1-07: Unbroken is once per run in the roguelike; durable across node reloads.</summary>
        /// <summary>P10-00b: resist call-outs already shown this run, one bit per WeaknessKind (resets at Begin and ClearRun).</summary>
        public static int ResistHintsShown;

        public static bool UnbrokenUsed => unbrokenUsed;
        public static void NoteUnbrokenUsed() => unbrokenUsed = true;

        /// <summary>Durable player HP, carried across the fresh scene load every node performs
        /// (A4.2). Negative means "unset" — spawn at full HP, which is also the state at run start
        /// and after <see cref="ClearPlayerHealth"/>.</summary>
        public static float PlayerHealth => playerHealth;

        public static IReadOnlyCollection<string> Boons => boonCounts.Keys;

        /// <summary>P4-07 Forge Tempering: one entry (a boon id) per temper level applied this run. Persisted
        /// in RunSnapshot v3 (P4-11). Cleared with the run.</summary>
        public static IReadOnlyList<string> TemperLevels => temperLevels;
        public static void AddTemper(string boonId) { if (!string.IsNullOrEmpty(boonId)) temperLevels.Add(boonId); }
        public static int TemperLevel(string boonId)
        {
            int n = 0;
            foreach (string id in temperLevels) if (id == boonId) n++;
            return n;
        }


        /// <summary>P10-01b (A16.7): the run-scoped active skills (Art ids) the player owns, in pick order. Starts empty,
        /// wiped at run end, snapshotted in RunSnapshot.ownedActives.</summary>
        public static IReadOnlyList<string> OwnedActives => ownedActives;
        public static bool HasActive(string id) => !string.IsNullOrEmpty(id) && ownedActives.Contains(id);
        /// <summary>P11-01: the Training area's in-memory loadout (A17.3/A17.4): sets <see cref="LoadoutId"/> and grants both of the
        /// weapon's actives. Touches no save; <see cref="Reset"/> clears it.</summary>
        public static void SetTrainingLoadout(string id)
        {
            loadoutId = WeaponId.Effective(id);
            ownedActives.Clear();
            foreach (string s in SkillTable.ForWeapon(loadoutId)) ownedActives.Add(s);
        }
        public static void GrantActive(string id) { if (!string.IsNullOrEmpty(id) && !ownedActives.Contains(id)) ownedActives.Add(id); }

        /// <summary>P4-08: the run's weapon (<see cref="WeaponId"/>), taken from the boot-menu LOADOUT rack
        /// (<see cref="MetaProgression.SelectedLoadout"/>) at <see cref="Begin"/>.
        /// Persisted in RunSnapshot v3 (P4-11), so a resumed run keeps its own weapon.</summary>
        public static string LoadoutId => loadoutId;

        // ---- P12 relics ----

        /// <summary>The relics this run carries (at most <see cref="RelicTable.MaxEquipped"/>).</summary>
        public static IReadOnlyList<string> Relics => relics;
        public static bool HasRelic(string id) => relics.Contains(id);

        /// <summary>The relic's first effect number (<see cref="Relic.A"/>), 0 while it is not carried.</summary>
        public static float RelicValue(string id) => relics.Contains(id) ? RelicTable.Find(id).A : 0f;

        /// <summary>Sets the run's relics: unknown and repeated ids are dropped, and so are parry relics on a weapon without a parry.</summary>
        public static void SetRelics(IEnumerable<string> ids)
        {
            RelicTable.CopyValid(ids, relics, RelicTable.MaxEquipped);
            relics.RemoveAll(id => !RelicTable.AllowedOn(RelicTable.Find(id), loadoutId));
        }

        /// <summary>P12-02: the grants a NEW run gets once. A resumed run must not call it: the snapshot already holds them.</summary>
        public static void GrantRelicStart()
        {
            maxHealthBonus += RelicValue(RelicId.RustHeart);
            AddRerollToken((int)RelicValue(RelicId.LoadedDice));
            for (int i = 0; i < RelicValue(RelicId.StormNail); i++) AddShrineBoon(BoonId.StaticEdge);
            for (int i = 0; i < RelicValue(RelicId.LeechFang); i++) AddShrineBoon(BoonId.SerratedEdge);
        }

        /// <summary>P4-09: this run's Fracture Pressure ranks, copied at <see cref="Begin"/>: the Daily Fracture set for a
        /// daily seed (<see cref="Heat.IsDailySeed"/>), else the boot-menu pick. Persisted in
        /// RunSnapshot v3 (P4-11); <see cref="Restore"/> overrides the meta-read ranks with the snapshot's.</summary>
        public static int HeatRankOf(HeatRank r) => (uint)r < Heat.Count ? heatRanks[(int)r] : 0;

        /// <summary>R13: this run's difficulty, locked at <see cref="Begin"/> (Daily Fracture is always Normal);
        /// <see cref="Restore"/> takes the snapshot's, not the current select-screen pick.</summary>
        public static DifficultyMode Difficulty => difficultyMode;

        /// <summary>P4-09: sum of this run's ranks (drives the Echo multiplier).</summary>
        public static int HeatTotal => heatTotal;

        /// <summary>Records that a run-picked Epic boon grants this ability for the run only (A7.7:
        /// there is no permanent ability unlock). Cleared with the run. Read via
        /// <see cref="Ronin7.Core.AbilityAccess.Has"/>.</summary>
        public static void GrantAbility(string abilityId)
        {
            if (!string.IsNullOrEmpty(abilityId) && grantedAbilities.Add(abilityId)) AbilityGranted?.Invoke(abilityId);
        }

        /// <summary>P7-02 (BUG-49): a new run-scoped grant, so an already-awake gated controller can turn on
        /// mid-room (see <see cref="Ronin7.Core.AbilityAccess.EnableWhenGranted"/>).</summary>
        public static event System.Action<string> AbilityGranted;

        public static bool HasGrantedAbility(string abilityId) =>
            !string.IsNullOrEmpty(abilityId) && grantedAbilities.Contains(abilityId);

        /// <summary>Starts a new run: generates the map from the seed and resets all run-scoped counters.</summary>
        public static void Begin(uint runSeed)
        {
            seed = runSeed;
            graph = RunMapGenerator.GenerateGraph(runSeed);
            mapView = System.Array.AsReadOnly(graph.Nodes);
            nodeIndex = graph.StartId;
            path.Clear();
            path.Add(nodeIndex);
            sectorOrder.Clear();
            sectorOrder.Add(SectorDraw.Start(runSeed));
            AtCheckpoint = false;
            maxHealthBonus = 0f;
            InRun = true;
            shards = 0;
            rerollTokens = 0;
            revivesSpent = 0;
            hitsTaken = 0;
            PerfectParries = 0;
            unbrokenUsed = false;
            ResistHintsShown = 0;
            playerHealth = -1f;
            boonCounts.Clear();
            shrineCounts.Clear();
            grantedAbilities.Clear();
            temperLevels.Clear();
            ownedActives.Clear();
            loadoutId = MetaProgression.SelectedLoadout;
            SetRelics(MetaProgression.EquippedRelics); // P12-01: locked for the whole run
            bool daily = Heat.IsDailySeed(runSeed);
            difficultyMode = daily ? DifficultyMode.Normal : MetaProgression.SelectedDifficulty;
            heatTotal = 0;
            for (int i = 0; i < Heat.Count; i++)
            {
                heatRanks[i] = daily ? Heat.DailyRank((HeatRank)i) : MetaProgression.HeatRankOf((HeatRank)i);
                heatTotal += heatRanks[i];
            }
        }

        /// <summary>P2-04: moves along the edge to <paramref name="nextId"/>. Returns false (and does not
        /// move) outside a run or when <paramref name="nextId"/> is not a successor of the current node.</summary>
        public static bool Advance(int nextId)
        {
            if (!InRun || graph == null || !graph.HasEdge(nodeIndex, nextId)) return false;
            // Entering a sector nobody picked (dev jump, panel fallback): take the first offer rather than run without one.
            if (sectorOrder.Count <= graph.Nodes[nextId].Sector) sectorOrder.Add(SectorOffers[0]);
            AtCheckpoint = false;
            if (graph.Nodes[nextId].Sector > CurrentNode.Sector) AddRerollToken((int)RelicValue(RelicId.LoadedDice)); // P12-02 (a resume overwrites the count after its replay)
            nodeIndex = nextId;
            path.Add(nextId);
            return true;
        }

        /// <summary>Boons may stack — repeated ids increment their count rather than being deduped.</summary>
        public static void AddBoon(string boonId)
        {
            if (string.IsNullOrEmpty(boonId)) return;
            boonCounts.TryGetValue(boonId, out int count);
            boonCounts[boonId] = count + 1;
        }

        /// <summary>P7-04 (BUG-51): a Shrine starting boon (meta upgrade / Keepsake). Tagged at grant time so the HUD
        /// can label it instead of passing as a leftover from a previous run.</summary>
        public static void AddShrineBoon(string boonId)
        {
            if (string.IsNullOrEmpty(boonId)) return;
            AddBoon(boonId);
            shrineCounts.TryGetValue(boonId, out int c);
            shrineCounts[boonId] = c + 1;
        }

        public static int ShrineBoonCount(string boonId) =>
            !string.IsNullOrEmpty(boonId) && shrineCounts.TryGetValue(boonId, out int c) ? c : 0;

        /// <summary>Total Shrine-granted stacks this run.</summary>
        public static int ShrineStacks { get { int n = 0; foreach (var c in shrineCounts.Values) n += c; return n; } }

        /// <summary>Distinct boons held beyond what the Shrine gave (picked, bought or found this run).</summary>
        public static int RunBoonCount { get { int n = 0; foreach (var b in boonCounts) if (b.Value > ShrineBoonCount(b.Key)) n++; return n; } }

        public static int BoonCount(string boonId)
        {
            if (string.IsNullOrEmpty(boonId)) return 0;
            return boonCounts.TryGetValue(boonId, out int count) ? count : 0;
        }

        /// <summary>Clamps negatives to 0 rather than letting Shards go below zero.</summary>
        public static void AddShards(int amount)
        {
            shards = Mathf.Max(0, shards + amount);
        }

        /// <summary>Clamps negatives to 0, mirroring AddShards.</summary>
        public static void AddRerollToken(int amount)
        {
            rerollTokens = Mathf.Max(0, rerollTokens + amount);
        }

        /// <summary>P2-04 Shop / events: spend this run's Shards. False (no change) if short.</summary>
        public static bool TrySpendShards(int amount)
        {
            if (amount < 0 || shards < amount) return false;
            shards -= amount;
            return true;
        }

        public static bool TrySpendRerollToken()
        {
            if (rerollTokens <= 0) return false;
            rerollTokens--;
            return true;
        }

        /// <summary>Records that a revive was consumed. Durable across the arena scene reload that
        /// rebuilds <c>BoonInventory</c> every node — without this, a transient spent-revive counter
        /// would resurrect a used Second Wind on the next node (infinite revives).</summary>
        public static void NoteReviveSpent() => revivesSpent++;

        /// <summary>Records the player's current HP immediately before leaving a node (before the
        /// fade/load starts, while the rig still exists) — see Roguelike-Design.md A4.2. Without this
        /// the rig rebuilds at full HP on every node's fresh scene load, which guts attrition and
        /// makes permadeath nearly unreachable.</summary>
        public static void NotePlayerHealth(float current) => playerHealth = current;

        /// <summary>Back to "unset" (spawn at full HP).</summary>
        public static void ClearPlayerHealth() => playerHealth = -1f;

        /// <summary>Captures everything needed to rebuild this run exactly (the map comes back from
        /// the seed). <see cref="RunSnapshot.runKills"/> is left for the caller, which owns that count.</summary>
        public static RunSnapshot ToSnapshot()
        {
            var snapshot = new RunSnapshot
            {
                version = RunSnapshot.CurrentVersion,
                seed = seed,
                nodeIndex = nodeIndex,
                depth = Depth,
                maxHealthBonus = maxHealthBonus,
                shards = shards,
                loadoutId = loadoutId,
                rerollTokens = rerollTokens,
                revivesSpent = revivesSpent,
                hitsTaken = hitsTaken,
                perfectParries = PerfectParries,
                unbrokenUsed = unbrokenUsed,
                playerHealth = playerHealth,
                difficulty = (int)difficultyMode,
            };
            foreach (KeyValuePair<string, int> boon in boonCounts)
                for (int i = 0; i < boon.Value; i++) snapshot.boons.Add(boon.Key);
            foreach (KeyValuePair<string, int> sh in shrineCounts)
                for (int i = 0; i < sh.Value; i++) snapshot.shrineBoons.Add(sh.Key);
            snapshot.ownedActives.AddRange(ownedActives);
            snapshot.relics.AddRange(relics);
            snapshot.grantedAbilities.AddRange(grantedAbilities);
            snapshot.path.AddRange(path);
            foreach (SectorId s in sectorOrder) snapshot.sectorOrder.Add((int)s);
            snapshot.checkpoint = AtCheckpoint;
            snapshot.temperLevels.AddRange(temperLevels);
            snapshot.heatRanks.AddRange(heatRanks);
            return snapshot;
        }

        /// <summary>Rebuilds the run from <paramref name="snapshot"/>. False (and no run) if it is
        /// null, from another <see cref="RunSnapshot.CurrentVersion"/>, or its path is not a walk along
        /// the seed's map ending at <see cref="RunSnapshot.nodeIndex"/>.</summary>
        public static bool Restore(RunSnapshot snapshot)
        {
            if (snapshot == null) return false;
            RunSnapshot.Migrate(snapshot);
            if (snapshot.version != RunSnapshot.CurrentVersion) return false;

            Begin(snapshot.seed);
            RestoreSectors(snapshot.sectorOrder); // before the replay: Advance fills any sector still missing
            if (!ReplayPath(snapshot.path) || nodeIndex != snapshot.nodeIndex)
            {
                Reset();
                return false;
            }
            if (snapshot.checkpoint) MarkCheckpoint();
            maxHealthBonus = snapshot.maxHealthBonus;
            shards = snapshot.shards;
            rerollTokens = snapshot.rerollTokens;
            revivesSpent = snapshot.revivesSpent;
            hitsTaken = snapshot.hitsTaken;
            PerfectParries = snapshot.perfectParries;
            unbrokenUsed = snapshot.unbrokenUsed;
            playerHealth = snapshot.playerHealth;
            foreach (string boonId in snapshot.boons) AddBoon(boonId);
            if (snapshot.shrineBoons != null)
                foreach (string boonId in snapshot.shrineBoons)
                {
                    shrineCounts.TryGetValue(boonId, out int c);
                    shrineCounts[boonId] = c + 1;
                }
            foreach (string abilityId in snapshot.grantedAbilities) GrantAbility(abilityId);
            // v3 (P4-11): restore the run's own picks, not today's meta (Begin read loadout/heat from meta as defaults).
            temperLevels.AddRange(snapshot.temperLevels);
            // A weapon the player no longer owns (a dev-build Whip run resumed in a release build) plays as the Katana.
            // Off-roster ids (Tanto) stay verbatim: ApplyLoadout / Effective already fall them back to the Katana.
            if (!string.IsNullOrEmpty(snapshot.loadoutId))
                loadoutId = WeaponId.OnRoster(snapshot.loadoutId) && !MetaProgression.IsWeaponUnlocked(snapshot.loadoutId) ? WeaponId.Katana : snapshot.loadoutId;
            SetRelics(snapshot.relics); // the run's own loadout, not today's Shrine pick
            // Only this weapon's own: a Whip run resumed as the Katana must not keep the Whip's skills.
            if (snapshot.ownedActives != null)
                foreach (string id in snapshot.ownedActives) if (SkillTable.BelongsTo(loadoutId, id)) GrantActive(id);
            // P10-01b (A16 default b): a pre-P10 snapshot has only the old equipped Arts. Keep those that belong to this weapon
            // as owned actives (equipped ids are always owned in P10), drop the rest; the guaranteed pick then comes at the next offer.
            foreach (string art in new[] { snapshot.weaponArtId, snapshot.offhandArtId })
                if (SkillTable.BelongsTo(loadoutId, art)) GrantActive(art);
            difficultyMode = Core.Difficulty.From(snapshot.difficulty);
            heatTotal = 0;
            for (int i = 0; i < Heat.Count; i++)
            {
                heatRanks[i] = i < snapshot.heatRanks.Count ? snapshot.heatRanks[i] : 0;
                heatTotal += heatRanks[i];
            }
            return true;
        }

        /// <summary>Clears run-scoped state at the end of a run (win or permadeath). Callers bank
        /// the Echo result (<c>RunScaling.EchoResult</c>) into <see cref="MetaProgression"/> before calling this; Shards are dropped.</summary>
        public static void End() => ClearRun();

        /// <summary>Hard reset for tests/menu. Same effect as End(); kept as a separate entry point.</summary>
        public static void Reset() => ClearRun();

        /// <summary>Stops at the first unknown or repeated id (damaged save), so the run keeps a valid order.</summary>
        private static void RestoreSectors(List<int> saved)
        {
            var order = new List<SectorId>();
            if (saved != null)
                foreach (int id in saved)
                {
                    if ((uint)id >= SectorDraw.Count || order.Contains((SectorId)id) || order.Count == RunMapGenerator.SectorCount) break;
                    order.Add((SectorId)id);
                }
            if (order.Count == 0) return;
            sectorOrder.Clear();
            sectorOrder.AddRange(order);
        }

        private static bool ReplayPath(List<int> saved)
        {
            if (saved == null || saved.Count == 0 || saved[0] != graph.StartId) return false;
            for (int i = 1; i < saved.Count; i++)
                if (!Advance(saved[i])) return false;
            return true;
        }

        private static void ClearRun()
        {
            InRun = false;
            seed = 0;
            graph = null;
            mapView = null;
            nodeIndex = 0;
            path.Clear();
            sectorOrder.Clear();
            AtCheckpoint = false;
            maxHealthBonus = 0f;
            shards = 0;
            rerollTokens = 0;
            revivesSpent = 0;
            hitsTaken = 0;
            PerfectParries = 0;
            unbrokenUsed = false;
            ResistHintsShown = 0;
            playerHealth = -1f;
            boonCounts.Clear();
            shrineCounts.Clear();
            grantedAbilities.Clear();
            temperLevels.Clear();
            ownedActives.Clear();
            loadoutId = WeaponId.Katana;
            relics.Clear();
            System.Array.Clear(heatRanks, 0, Heat.Count);
            heatTotal = 0;
            difficultyMode = DifficultyMode.Normal;
        }

        /// <summary>Pure arithmetic for the Forge reward (§1: "heal 60% of missing HP"; 30% under P4-09 Rusted Forge).
        /// A4.3 test seam — testable without a rig.</summary>
        public static float HealAmountForForge(float current, float max) =>
            Mathf.Max(0f, max - current) * Heat.ForgeMendFraction(HeatRankOf(HeatRank.RustedForge));

        /// <summary>P2-02: the sector checkpoint heals 20% of missing HP. Pure.</summary>
        public static float HealAmountForSector(float current, float max) => Mathf.Max(0f, max - current) * 0.2f;

        /// <summary>Pure arithmetic for carrying stored HP across a node hop when max HP changes
        /// (e.g. an Ironskin pickup raises max mid-run). Callers only pass a <paramref name="stored"/>
        /// that already passed the <c>PlayerHealth &gt;= 0</c> "is it set" check, so this only needs
        /// to guard the upper bound. A4.3 test seam.</summary>
        public static float CarryOverHealth(float stored, float newMax) => Mathf.Min(stored, newMax);

        // Editor sessions with "Enter Play Mode (no domain reload)" keep static state across Play
        // cycles, which would leak a stale run into the next Play session (mirrors EventBus/Health's
        // reset).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainReload() => Reset();
    }
}
