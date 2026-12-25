using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.Flow;
using Ronin7.Player;
using UnityEngine;
using UnityEngine.Audio;

namespace Ronin7.Audio
{
    /// <summary>
    /// Persistent, event-driven audio. Subscribes to gameplay events on the <see cref="EventBus"/>
    /// and plays assigned clips — so it needs no hard references to the systems that emit them
    /// (Core + Combat + Ship only for the event types). One-shots fire at the world point of the
    /// event via <see cref="AudioSource.PlayClipAtPoint"/>; per-mode ambience and combat/explore
    /// music crossfade on looping sources.
    ///
    /// Assets are user-supplied: drop AudioClips into Assets/Ronin7/Audio and assign them in
    /// the Inspector. Every clip field is optional — unassigned clips simply stay silent, so the
    /// loop is fully playable before audio art lands.
    /// </summary>
    public class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        /// <summary>
        /// Live mix setters used by the settings menu. These only retarget the bed/one-shot
        /// volumes; <see cref="Update"/> eases the looping beds toward the new level on its own,
        /// so changes are click-free and allocation-free.
        /// </summary>
        public void SetSfxVolume(float v) { if (!SetMixerDb("SfxVol", v)) sfxVolume = Mathf.Clamp01(v); }
        public void SetMusicVolume(float v)
        {
            if (mixer == null) { musicVolume = Mathf.Clamp01(v); return; }
            musicSliderDb = SettingsService.VolumeToDb(v);
            ApplyMusicDb();
        }
        public void SetAmbienceVolume(float v) { if (!SetMixerDb("AmbienceVol", v)) ambienceVolume = Mathf.Clamp01(v); }

        // P6-01: with a mixer assigned the sliders drive exposed dB params (SettingsService.VolumeToDb) and the
        // authored bed levels below stay put; without one the old per-source volume scaling still applies.
        private bool SetMixerDb(string param, float v) =>
            mixer != null && mixer.SetFloat(param, SettingsService.VolumeToDb(v));

        private void ApplyMusicDb() => mixer.SetFloat("MusicVol", musicSliderDb + lastDuckDb);

        [Header("Combat one-shots")]
        [SerializeField] private AudioClip swordDeflect;
        [SerializeField] private AudioClip swordImpact;
        [SerializeField] private AudioClip playerHit;
        [Tooltip("P3-03: dull metallic clank when a hit lands on a resisted side.")]
        [SerializeField] private AudioClip hitResisted;
        [Tooltip("P3-03: bright shing + rising tone when a hit exploits a weakness.")]
        [SerializeField] private AudioClip weaknessHit;

        [Header("Space-combat one-shots")]
        [SerializeField] private AudioClip boltImpact;
        [SerializeField] private AudioClip boltFired;
        [SerializeField] private AudioClip postureBroken;
        [SerializeField] private AudioClip uiClick;

        [Header("Flow one-shots")]
        [SerializeField] private AudioClip landing;
        [SerializeField] private AudioClip extraction;

        [Header("Combat feedback one-shots")]
        [Tooltip("Spatialized telegraph cue for an enemy's attack windup (see AttackWindupStarted) — " +
                 "the readable-behind-you parry cue now that art enemies have no visible blade.")]
        [SerializeField] private AudioClip attackWindup;
        [Tooltip("P8-04: low heavy windup for dodge-only (unparryable) strikes; replaces the weapon cue so it reads without colour.")]
        [SerializeField] private AudioClip windupHeavy;
        [SerializeField] private AudioClip enemyDefeated;
        [SerializeField] private AudioClip abilityActivate;
        [Tooltip("Per-skill cast cues; an empty slot (or any other ability id) falls back to abilityActivate.")]
        [SerializeField] private AudioClip skillChargedSlash;
        [SerializeField] private AudioClip skillBladeThrow;
        [SerializeField] private AudioClip skillKiaiPalm;
        [SerializeField] private AudioClip skillSpiritBlade;
        [SerializeField] private AudioClip skillChainHook;
        [SerializeField] private AudioClip skillShieldBash;

        [Header("Roguelike run one-shots")]
        [SerializeField] private AudioClip boonChosen;
        [Tooltip("P2-02 death beat sting (RunEnded, lost).")]
        [SerializeField] private AudioClip runLost;
        [Tooltip("P2-02 victory beat sting (RunEnded, won).")]
        [SerializeField] private AudioClip runWon;
        [Tooltip("P2-06 spawn telegraph cue; falls back to the attack-windup cue when unassigned.")]
        [SerializeField] private AudioClip enemySpawning;

        [Header("P6-01 run cues")]
        [SerializeField] private AudioClip runStarted;
        [SerializeField] private AudioClip roomCleared;
        [SerializeField] private AudioClip boonOffered;
        [SerializeField] private AudioClip bossPhase;

        [Header("P6-01 per-archetype windups (attackWindup stays the plain melee cue; unset falls back to it)")]
        [SerializeField] private AudioClip windupCharger;
        [SerializeField] private AudioClip windupBlink;
        [SerializeField] private AudioClip windupDrone;
        [SerializeField] private AudioClip windupRanged;

        [Header("P6-01 low health / menu")]
        [Tooltip("Looping heartbeat; fades in below 25% HP while a run is active.")]
        [SerializeField] private AudioClip lowHealthLoop;
        [SerializeField] private AudioClip menuAmbience;

        [Header("P6-01 run music, indexed by MusicSlot (27 loops: sector x explore/combat/boss)")]
        [SerializeField] private AudioClip[] runMusic = new AudioClip[27];
        [Tooltip("N0-13: beats in each loop, so a change lands on the beat (0 = change at once).")]
        [SerializeField] private int[] runMusicBeats = new int[27];
        [Tooltip("N0-13: evens out the loudness of the loops; the calm ones sit under the fights.")]
        [SerializeField] private float[] runMusicGain = new float[27];

        [Header("P6-01 mixer (Audio/Ronin7.mixer; exposed params MasterVol/MusicVol/SfxVol/AmbienceVol/UiVol)")]
        [SerializeField] private AudioMixer mixer;
        [SerializeField] private AudioMixerGroup musicGroup;
        [SerializeField] private AudioMixerGroup sfxGroup;
        [SerializeField] private AudioMixerGroup ambienceGroup;
        [SerializeField] private AudioMixerGroup uiGroup;

        [Header("Ambience (looping, per mode)")]
        [SerializeField] private AudioClip onFootAmbience;
        [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.5f;
        [SerializeField] private float ambienceFade = 1.5f;

        [Header("Roguelike arena ambience (looping, per sector — see RunMapGenerator.SectorCount)")]
        [Tooltip("Sector 0 (\"rust\") — see ArenaRoomLibrary's biome ids.")]
        [SerializeField] private AudioClip sectorAmbienceRust;
        [Tooltip("Sector 1 (\"program\").")]
        [SerializeField] private AudioClip sectorAmbienceProgram;
        [Tooltip("Sector 2 (\"garden\").")]
        [SerializeField] private AudioClip sectorAmbienceGarden;

        [Header("Music (looping, by combat state)")]
        [SerializeField] private AudioClip exploreMusic;
        [SerializeField] private AudioClip combatMusic;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.45f;
        [SerializeField] private float musicFade = 1.5f;

        [Header("Mix")]
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;

        private AudioSource ambience;
        private AudioClip ambienceTarget;
        private float ambienceLevel; // smoothed current volume

        // P6-01: two music sources so explore <-> combat truly crossfades (index musicCur is the live one).
        private readonly AudioSource[] music = new AudioSource[2];
        private readonly float[] musicLevel = new float[2];
        private int musicCur;
        private AudioClip musicTarget;
        private readonly float[] musicGain = { 1f, 1f };
        private int musicBeats, lastBeat;
        private const float FightFade = 0.4f;
        // N0-13: enemies left in this room (-1 = not told yet), whether its fight has begun, and which fight track it plays.
        private int foesLeft = -1;
        private bool fighting, partnerTrack;

        private AudioSource lowHealth;
        private float lowHealthLevel, nextHealthSearch;
        private Health playerHealth;
        private const float LowHealthFraction = 0.25f;
        private const float LowHealthVolume = 0.8f;

        private MusicDuck duck;
        private float musicSliderDb, lastDuckDb;
        private bool inRunNode, trainingBed;
        private int runSector;
        private RoomKind runKind;
        private static readonly HashSet<string> missingLogged = new();

        private OneShotPool oneShots;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Destroy is deferred to end of frame, but Update would still run on this
                // duplicate THIS frame with ambience/music/engine never created (we return
                // before building them) — a guaranteed NRE on every boot-scene reload
                // (Return to Menu / Game Over). Disabling first suppresses that.
                enabled = false;
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            ambience = NewLoopSource(ambienceGroup);
            music[0] = NewLoopSource(musicGroup);
            music[1] = NewLoopSource(musicGroup);
            lowHealth = NewLoopSource(sfxGroup);
            ambienceTarget = menuAmbience; // P6-01: the menu bed until a run node / game mode sets another

            // 3D one-shot pool replaces AudioSource.PlayClipAtPoint, which allocates a
            // temporary GameObject + AudioSource per call. Lives as a child so it shares
            // our DontDestroyOnLoad lifetime.
            var poolGo = new GameObject("OneShotPool");
            poolGo.transform.SetParent(transform, false);
            oneShots = poolGo.AddComponent<OneShotPool>();
            oneShots.SetOutput(sfxGroup);
        }

        /// <summary>A 2D, silent, looping source used for the ambience/music/engine beds.</summary>
        private AudioSource NewLoopSource(AudioMixerGroup group)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.outputAudioMixerGroup = group;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f; // 2D bed
            src.volume = 0f;
            return src;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<SwordDeflected>(OnDeflect);
            EventBus.Subscribe<SwordImpact>(OnImpact);
            EventBus.Subscribe<PlayerHit>(OnPlayerHit);
            EventBus.Subscribe<GameModeChanged>(OnModeChanged);
            EventBus.Subscribe<ProjectileImpact>(OnBoltImpact);
            EventBus.Subscribe<BoltFired>(OnBoltFired);
            EventBus.Subscribe<AttackWindupStarted>(OnAttackWindup);
            EventBus.Subscribe<EntityDied>(OnEntityDied);
            EventBus.Subscribe<AbilityActivated>(OnAbilityActivated);
            EventBus.Subscribe<PassiveProc>(OnPassiveProc);
            EventBus.Subscribe<BoonChosen>(OnBoonChosen);
            EventBus.Subscribe<UiClicked>(OnUiClicked);
            EventBus.Subscribe<EnemySpawning>(OnEnemySpawning);
            EventBus.Subscribe<RunNodeEntered>(OnRunNodeEntered);
            EventBus.Subscribe<RunEnded>(OnRunEnded);
            EventBus.Subscribe<HitResisted>(OnHitResisted);
            EventBus.Subscribe<WeaknessExploited>(OnWeaknessExploited);
            EventBus.Subscribe<RunStarted>(OnRunStarted);
            EventBus.Subscribe<RoomCleared>(OnRoomCleared);
            EventBus.Subscribe<RoomProgress>(OnRoomProgress);
            EventBus.Subscribe<BoonOffered>(OnBoonOffered);
            EventBus.Subscribe<PostureBroken>(OnPostureBroken);
            EventBus.Subscribe<PerfectParry>(OnPerfectParry);
            EventBus.Subscribe<BossPhaseChanged>(OnBossPhase);
            EventBus.Subscribe<EntityDamaged>(OnEntityDamaged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<SwordDeflected>(OnDeflect);
            EventBus.Unsubscribe<SwordImpact>(OnImpact);
            EventBus.Unsubscribe<PlayerHit>(OnPlayerHit);
            EventBus.Unsubscribe<GameModeChanged>(OnModeChanged);
            EventBus.Unsubscribe<ProjectileImpact>(OnBoltImpact);
            EventBus.Unsubscribe<BoltFired>(OnBoltFired);
            EventBus.Unsubscribe<AttackWindupStarted>(OnAttackWindup);
            EventBus.Unsubscribe<EntityDied>(OnEntityDied);
            EventBus.Unsubscribe<AbilityActivated>(OnAbilityActivated);
            EventBus.Unsubscribe<PassiveProc>(OnPassiveProc);
            EventBus.Unsubscribe<BoonChosen>(OnBoonChosen);
            EventBus.Unsubscribe<UiClicked>(OnUiClicked);
            EventBus.Unsubscribe<EnemySpawning>(OnEnemySpawning);
            EventBus.Unsubscribe<RunNodeEntered>(OnRunNodeEntered);
            EventBus.Unsubscribe<RunEnded>(OnRunEnded);
            EventBus.Unsubscribe<HitResisted>(OnHitResisted);
            EventBus.Unsubscribe<WeaknessExploited>(OnWeaknessExploited);
            EventBus.Unsubscribe<RunStarted>(OnRunStarted);
            EventBus.Unsubscribe<RoomCleared>(OnRoomCleared);
            EventBus.Unsubscribe<RoomProgress>(OnRoomProgress);
            EventBus.Unsubscribe<BoonOffered>(OnBoonOffered);
            EventBus.Unsubscribe<PostureBroken>(OnPostureBroken);
            EventBus.Unsubscribe<PerfectParry>(OnPerfectParry);
            EventBus.Unsubscribe<BossPhaseChanged>(OnBossPhase);
            EventBus.Unsubscribe<EntityDamaged>(OnEntityDamaged);
        }

        private void Update()
        {
            UpdateRunMusic();
            ambienceLevel = StepCrossfade(ambience, ambienceTarget, ambienceVolume, ambienceFade, ambienceLevel);
            StepMusic();
            UpdateDuck();
            UpdateLowHealth();
        }

        /// <summary>
        /// P6-01 crossfade between two music sources; N0-13: a change waits for the next beat of the running loop, then a fight
        /// comes in fast and the calm music slowly. The new loop starts on its first bar. No allocation.
        /// </summary>
        private void StepMusic()
        {
            var cur = music[musicCur];
            int beat = musicBeats > 0 && cur.clip != null ? (int)(cur.time / cur.clip.length * musicBeats) : 0;
            bool onBeat = musicBeats <= 0 || !cur.isPlaying || beat != lastBeat;
            lastBeat = beat;
            if (cur.clip != musicTarget && (musicTarget == null || (IsLoaded(musicTarget) && onBeat)))
            {
                int next = 1 - musicCur;
                var nxt = music[next];
                nxt.Stop();
                nxt.clip = musicTarget;
                musicLevel[next] = 0f;
                int slot = runMusic != null && musicTarget != null ? System.Array.IndexOf(runMusic, musicTarget) : -1;
                musicBeats = slot >= 0 && slot < runMusicBeats.Length ? runMusicBeats[slot] : 0;
                musicGain[next] = slot >= 0 && slot < runMusicGain.Length && runMusicGain[slot] > 0f ? runMusicGain[slot] : 1f;
                lastBeat = 0;
                if (musicTarget != null) nxt.Play();
                musicCur = next;
            }
            float fade = fighting ? FightFade : musicFade;
            float rate = fade > 0f ? musicVolume / fade : musicVolume;
            float step = rate * Time.unscaledDeltaTime;
            for (int i = 0; i < 2; i++)
            {
                var src = music[i];
                bool live = i == musicCur && src.clip != null;
                musicLevel[i] = Mathf.MoveTowards(musicLevel[i], live ? musicVolume : 0f, step);
                src.volume = musicLevel[i] * musicGain[i];
                if (!live && musicLevel[i] <= 0.001f && src.clip != null) { src.Stop(); src.clip = null; }
            }
        }

        /// <summary>The fight and boss loops load in the background, so a room never stalls a frame on them.</summary>
        private static bool IsLoaded(AudioClip clip)
        {
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            return clip.loadState != AudioDataLoadState.Loading;
        }

        private void UpdateDuck()
        {
            if (mixer == null) return;
            float db = duck.DbAt(Time.unscaledTime);
            if (Mathf.Approximately(db, lastDuckDb)) return;
            lastDuckDb = db;
            ApplyMusicDb();
        }

        /// <summary>P6-01: heartbeat loop under 25% HP, tied to the player Health HeartbeatHaptics reads
        /// (found lazily at most once a second; no per-frame Find).</summary>
        private void UpdateLowHealth()
        {
            float target = 0f;
            if (RunState.InRun && lowHealthLoop != null)
            {
                if (playerHealth == null && Time.unscaledTime >= nextHealthSearch)
                {
                    nextHealthSearch = Time.unscaledTime + 1f;
                    var hb = FindAnyObjectByType<HeartbeatHaptics>();
                    if (hb != null) hb.TryGetComponent(out playerHealth);
                }
                if (playerHealth != null && playerHealth.Max > 0f)
                    target = LowHealthTarget(playerHealth.Current / playerHealth.Max);
            }
            lowHealthLevel = Mathf.MoveTowards(lowHealthLevel, target, 2f * Time.unscaledDeltaTime);
            if (lowHealthLevel > 0.001f)
            {
                if (lowHealth.clip != lowHealthLoop) lowHealth.clip = lowHealthLoop;
                if (!lowHealth.isPlaying) lowHealth.Play();
                lowHealth.volume = lowHealthLevel * LowHealthVolume;
            }
            else if (lowHealth.isPlaying) lowHealth.Stop();
        }

        /// <summary>Pure: 1 while alive and below 25% HP, else 0 (dead is silent). Test seam.</summary>
        internal static float LowHealthTarget(float fraction) => fraction > 0f && fraction < LowHealthFraction ? 1f : 0f;

        /// <summary>
        /// Roguelike run explore/combat crossfade: calm until the first enemy comes for the player
        /// (<see cref="CombatActivity.OnFootAggro"/>), then the fight until the room is empty (<see cref="IsFighting"/>).
        /// Gated on <see cref="RunState.InRun"/> so campaign chapters (which drive music via
        /// <see cref="OnModeChanged"/>/space-encounter events instead) are untouched. A static bool
        /// read; no allocation.
        /// </summary>
        private void UpdateRunMusic()
        {
            if (!RunState.InRun)
            {
                // SAVE & QUIT (RunDirector.SuspendRun) ends the run without RunEnded: drop the run beds here instead,
                // or the menu keeps the last sector's music and ambience until the next run.
                if (ShouldDropRunBeds(RunState.InRun, inRunNode)) { inRunNode = false; fighting = false; musicTarget = null; ambienceTarget = menuAmbience; }
                // P11-03 (A17.9): Training plays the calm sector-0 explore loop; cleared on exit so the menu isn't left with it.
                if (TrainingController.Active)
                {
                    trainingBed = true;
                    musicTarget = runMusic != null && runMusic.Length > 0 && runMusic[0] != null ? runMusic[0] : exploreMusic;
                }
                else if (trainingBed) { trainingBed = false; musicTarget = null; }
                return;
            }
            AudioClip legacy = CombatOrExploreMusic(CombatActivity.OnFootAggro, exploreMusic, combatMusic);
            if (!inRunNode) { musicTarget = legacy; return; }
            fighting = IsFighting(runKind, foesLeft, fighting, CombatActivity.OnFootAggro);
            int slot = FightSlot(runKind, runSector, fighting, partnerTrack);
            AudioClip clip = runMusic != null && slot < runMusic.Length ? runMusic[slot] : null;
            musicTarget = clip != null ? clip : legacy;
        }

        /// <summary>N0-13, pure: a fight starts when an enemy comes for the player (a boss: at once) and lasts until the last one
        /// is down, so there is no calm gap while the next wave walks in.</summary>
        internal static bool IsFighting(RoomKind kind, int foesLeft, bool fighting, bool aggro) =>
            foesLeft != 0 && (kind == RoomKind.Boss || fighting || aggro);

        /// <summary>N0-13: which other sector's fight track fits this one, picked by tempo and sound. Index = SectorId.</summary>
        private static readonly int[] Partner = { 5, 3, 6, 8, 0, 0, 2, 1, 1 };

        /// <summary>N0-13, pure: calm, the boss's own track, or the sector's fight track; every second fight plays the partner's.</summary>
        internal static int FightSlot(RoomKind kind, int sector, bool fighting, bool partner)
        {
            if (!fighting) return (int)MusicFor(RoomKind.Combat, sector);
            int slot = (int)MusicFor(kind, sector, true);
            return partner && kind != RoomKind.Boss ? Partner[slot / 3] * 3 + 1 : slot;
        }

        /// <summary>P6-01 pure selector: the run-music slot for a node (boss nodes play the sector's boss loop,
        /// everything else its explore loop). Sectors wrap like <see cref="SectorAmbience"/>.</summary>
        public static MusicSlot MusicFor(RoomKind kind, int sector) => MusicFor(kind, sector, false);

        /// <summary>As above, with combat aggro choosing the sector's combat loop on non-boss nodes.</summary>
        public static MusicSlot MusicFor(RoomKind kind, int sector, bool aggro)
        {
            const int SectorCount = ProceduralMusicSynth.SectorCount;
            int index = ((sector % SectorCount) + SectorCount) % SectorCount;
            int offset = kind == RoomKind.Boss ? 2 : (aggro ? 1 : 0);
            return (MusicSlot)(index * 3 + offset);
        }

        /// <summary>Pure decision: which music bed the run should be on right now. A7.10-style test seam.</summary>
        internal static AudioClip CombatOrExploreMusic(bool aggro, AudioClip exploreMusic, AudioClip combatMusic) =>
            aggro ? combatMusic : exploreMusic;

        /// <summary>
        /// Drive a looping bed toward <paramref name="target"/>: if the playing clip isn't the
        /// desired one, fade fully out, swap, then fade in; otherwise hold at <paramref name="volume"/>
        /// (or 0 when there's no clip). Returns the updated smoothed level.
        /// </summary>
        private static float StepCrossfade(AudioSource src, AudioClip target, float volume, float fade, float level)
        {
            bool needSwap = src.clip != target;
            float dest = needSwap ? 0f : (target != null ? volume : 0f);
            float rate = fade > 0f ? (volume / fade) : volume;
            level = Mathf.MoveTowards(level, dest, rate * Time.unscaledDeltaTime);
            src.volume = level;

            if (needSwap && level <= 0.001f)
            {
                src.clip = target;
                if (target != null) src.Play();
                else src.Stop();
            }
            return level;
        }

        private int perfectFrame = -1; // PerfectParry publishes just before the SwordDeflected of the same hit
        private void OnPerfectParry(PerfectParry _) => perfectFrame = Time.frameCount;
        private void OnDeflect(SwordDeflected e) => PlayAt(swordDeflect, e.Point, 1f, DeflectPitch(perfectFrame == Time.frameCount) * Vary());
        // Repeated fight sounds differ a little each time; warnings never do. Own generator: UnityEngine.Random is shared with gameplay.
        private static readonly System.Random pitchRandom = new System.Random();
        internal const float PitchSpread = 0.06f;
        internal static float Vary() => 1f + PitchSpread * (2f * (float)pitchRandom.NextDouble() - 1f);
        internal static float DeflectPitch(bool perfect) => perfect ? 1.3f : 1f;
        private void OnImpact(SwordImpact e)
        {
            if (latch.Suppresses(e.Victim)) return; // BUG-39: the resist/exploit clip is that hit's only sound
            PlayAt(swordImpact, e.Point, 1f, Vary());
        }
        private void OnPlayerHit(PlayerHit e) => PlayAt(playerHit, e.Point);

        // Hazard hits (vents, pollen, Volatile blasts) reuse the hit clip, quieter and lower, at most every HazardHitGap
        // so a pollen cloud's 1 s ticks don't stack with a vent burst.
        internal const float HazardHitGap = 0.5f;
        private float nextHazardHit;
        internal static bool ShouldPlayHazardHit(bool unattributed, bool isPlayer, float now, float next) =>
            unattributed && isPlayer && now >= next;
        private void OnEntityDamaged(EntityDamaged e)
        {
            if (!e.IsUnattributed || e.Entity == null) return; // cheap reject first: this fires for every hit on anything
            if (!ShouldPlayHazardHit(true, e.Entity.TryGetComponent(out CharacterController _), Time.unscaledTime, nextHazardHit)) return;
            nextHazardHit = Time.unscaledTime + HazardHitGap;
            PlayAt(playerHit, e.Info.Point, 0.6f, 0.85f);
        }
        private void OnRunStarted(RunStarted _) { PlayAt(runStarted, ListenerPoint()); RouteVoice(); }
        private void OnRoomCleared(RoomCleared _) => PlayAt(roomCleared, ListenerPoint());
        private void OnRoomProgress(RoomProgress p)
        {
            if (foesLeft > 0 && p.Remaining == 0 && runKind != RoomKind.Boss) partnerTrack = !partnerTrack; // the next fight sounds different
            foesLeft = p.Remaining;
        }
        private void OnBoonOffered(BoonOffered _) => PlayAt(boonOffered, ListenerPoint());
        private void OnPostureBroken(PostureBroken e)
        {
            duck.Trigger(Time.unscaledTime);
            PlayAt(postureBroken, e.Entity != null ? e.Entity.transform.position + Vector3.up : ListenerPoint());
        }
        private void OnBossPhase(BossPhaseChanged e)
        {
            duck.Trigger(Time.unscaledTime);
            PlayAt(bossPhase, e.Boss != null ? e.Boss.transform.position : ListenerPoint());
        }

        /// <summary>RunVoice lives in Flow (it can't see this assembly), so the director routes its source onto
        /// the SFX group when a run starts and when a node is entered.</summary>
        private void RouteVoice()
        {
            if (sfxGroup == null) return;
            var voice = FindAnyObjectByType<RunVoice>();
            if (voice != null && voice.TryGetComponent(out AudioSource src)) src.outputAudioMixerGroup = sfxGroup;
        }
        private void OnHitResisted(HitResisted e) { latch.Mark(e.Victim); PlayAt(hitResisted, e.Point, 1f, Vary()); }
        private void OnWeaknessExploited(WeaknessExploited e) { duck.Trigger(Time.unscaledTime); latch.Mark(e.Victim); PlayAt(weaknessHit, e.Point, ExploitGain); }

        private void OnAttackWindup(AttackWindupStarted e)
        {
            var (clip, pitch) = e.Ranged ? ShotWarning(e.Shape) : (null, 1f);
            if (clip != null) PlayAt(clip, e.Point, 1f, pitch);
            else PlayAt(PickWindup(e.Heavy, e.Ranged, windupHeavy, windupRanged, WindupFor(e.Attacker)), e.Point, 1f, e.Pitch);
        }

        /// <summary>Beta B3: each ranged weapon warns with its own sound, so you know what is coming before you turn round. Null = the shared cue.</summary>
        internal (AudioClip clip, float pitch) ShotWarning(BulletShape shape) => shape switch
        {
            BulletShape.Arrow => (skillBladeThrow, 0.55f),   // the string pulled back
            BulletShape.Bolt => (skillChainHook, 1.5f),      // the crank
            BulletShape.Energy => (windupRanged, 1.4f),
            BulletShape.Charged => (windupRanged, 0.7f),
            BulletShape.Swirl or BulletShape.Bone => (skillSpiritBlade, 0.7f),
            BulletShape.Grenade => (skillChargedSlash, 1.3f),
            _ => (null, 1f),
        };

        /// <summary>Pure: dodge-only wins, then a shot, then the attacker's own voice; an empty slot falls through.</summary>
        internal static AudioClip PickWindup(bool heavy, bool ranged, AudioClip heavyClip, AudioClip rangedClip, AudioClip own) =>
            heavy && heavyClip != null ? heavyClip : ranged && rangedClip != null ? rangedClip : own;

        /// <summary>P6-01: per-archetype telegraph voice (distinct pitch and timbre, so it reads without colour).
        /// TryGetComponent does not allocate; an unset variant falls back to the plain melee cue.</summary>
        private AudioClip WindupFor(GameObject attacker)
        {
            AudioClip c = null;
            if (attacker != null)
            {
                if (attacker.TryGetComponent<ChargerEnemy>(out _)) c = windupCharger;
                else if (attacker.TryGetComponent<BlinkEnemy>(out _)) c = windupBlink;
                else if (attacker.TryGetComponent<SupportDrone>(out _)) c = windupDrone;
            }
            return c != null ? c : attackWindup;
        }

        // A7.4-style: don't fire a "kill" thud on the player's own death — that has its own game-over
        // flow (RunDirector/GameFlowManager); this is enemy-defeated combat feedback only.
        private void OnEntityDied(EntityDied e)
        {
            var playerObj = VRRig.Instance != null ? VRRig.Instance.gameObject : null;
            if (playerObj != null && e.Entity == playerObj) return;
            if (!ShouldPlaySameClip(Time.unscaledTime, lastDefeatCue, SameClipGap)) return;
            lastDefeatCue = Time.unscaledTime;
            PlayAt(enemyDefeated, e.Entity != null ? e.Entity.transform.position : ListenerPoint(), 1f, Vary());
        }

        // A wave publishes one EnemySpawning per enemy in the same frame, and area skills kill several at once: N copies of
        // one clip starting together sum to a loud phase-aligned burst (4 = ~+12 dB). One per SameClipGap is enough.
        internal const float SameClipGap = 0.05f;
        private float lastDefeatCue = -1f, lastSpawnCue = -1f, lastShotCue = -1f;
        internal static bool ShouldPlaySameClip(float now, float lastStart, float gap) => now - lastStart >= gap;

        private void OnAbilityActivated(AbilityActivated e) =>
            PlayAt(SkillClip(e.Id, abilityActivate, skillChargedSlash, skillBladeThrow, skillKiaiPalm, skillSpiritBlade, skillChainHook, skillShieldBash), ListenerPoint());

        /// <summary>Pure skill id -> cast clip; an unknown id or an empty slot falls back to <paramref name="fallback"/>. Test seam.</summary>
        internal static AudioClip SkillClip(string id, AudioClip fallback, AudioClip charged, AudioClip bladeThrow,
            AudioClip kiai, AudioClip spirit, AudioClip chain, AudioClip bash)
        {
            AudioClip c = id switch
            {
                SkillTable.ChargedSlash => charged,
                SkillTable.BladeThrow => bladeThrow,
                SkillTable.KiaiPalm => kiai,
                SkillTable.SpiritBlade => spirit,
                SkillTable.ChainHook => chain,
                SkillTable.ShieldBashWave => bash,
                _ => null,
            };
            return c != null ? c : fallback;
        }
        // P10-05: soft chime = the ability cue, quieter and higher (no new clip). Mirror/Weakpoint already play the full cue.
        private const float PassiveChimeGain = 0.4f, PassiveChimePitch = 1.4f;
        private void OnPassiveProc(PassiveProc e)
        {
            if (PassiveProcLogic.Chimes(e.Id)) PlayAt(abilityActivate, ListenerPoint(), PassiveChimeGain, PassiveChimePitch);
        }
        private void OnBoonChosen(BoonChosen _) => PlayAt(boonChosen, ListenerPoint());
        private void OnUiClicked(UiClicked _) => PlayAt(uiClick, ListenerPoint(), 0.5f);
        internal static bool ShouldDropRunBeds(bool inRun, bool inRunNode) => !inRun && inRunNode;

        private void OnRunEnded(RunEnded e)
        {
            PlayAt(e.Won ? runWon : runLost, ListenerPoint());
            inRunNode = false; fighting = false;
            ambienceTarget = menuAmbience; // back to the menu bed; the run music fades out
            musicTarget = null;
        }

        private void OnEnemySpawning(EnemySpawning e)
        {
            if (!ShouldPlaySameClip(Time.unscaledTime, lastSpawnCue, SameClipGap)) return;
            lastSpawnCue = Time.unscaledTime;
            PlayAt(enemySpawning != null ? enemySpawning : attackWindup, e.Point);
        }

        /// <summary>Sets the arena's looping ambience bed to the entered node's sector theme (rust /
        /// program / garden — see <see cref="SectorAmbience"/>); Update's StepCrossfade handles the
        /// actual fade-out/swap/fade-in.</summary>
        private void OnRunNodeEntered(RunNodeEntered e)
        {
            ambienceTarget = SectorAmbience((int)e.Sector, sectorAmbienceRust, sectorAmbienceProgram, sectorAmbienceGarden);
            inRunNode = true; runSector = (int)e.Sector; runKind = e.Kind; // UpdateRunMusic picks the loop each frame
            foesLeft = -1; fighting = false;
            int next = FightSlot(runKind, runSector, true, partnerTrack);
            if (runMusic != null && next < runMusic.Length && runMusic[next] != null) IsLoaded(runMusic[next]); // ready before the first enemy
            RouteVoice();
        }

        /// <summary>Pure sector -> ambience clip mapping (0 = rust, 1 = program, 2 = garden, matching
        /// ArenaRoomLibrary's biome order); wraps like ArenaRoomLibrary.ForSector so an out-of-range
        /// sector never throws. A7.10-style test seam.
        /// shortcut: the 13B/13C sectors reuse the closest existing bed (Iron Dojo = rust hum, Bone Canyon = garden wind,
        /// Ninefold Mines = program dread drone, Velorum = garden, The Tide = rust hum, Obsidian Throne = program drone); give them their own AmbienceTheme beds if they ever need one.</summary>
        internal static AudioClip SectorAmbience(int sector, AudioClip rust, AudioClip program, AudioClip garden)
        {
            const int SectorCount = ProceduralMusicSynth.SectorCount;
            int index = ((sector % SectorCount) + SectorCount) % SectorCount;
            return index switch
            {
                0 or 3 or 7 => rust,
                1 or 5 or 8 => program,
                _ => garden,
            };
        }

        /// <summary>One clip, a voice per bullet: gain and pitch. Quiet: several shooters can hit cover at once.</summary>
        internal static (float gain, float pitch) ImpactVoice(BulletShape shape) => shape switch
        {
            BulletShape.Arrow => (0.35f, 1.35f),
            BulletShape.Bolt => (0.45f, 1.8f),
            BulletShape.Charged => (0.6f, 0.75f),
            BulletShape.Swirl or BulletShape.Bone => (0.4f, 0.65f),
            BulletShape.Grenade => (0.9f, 0.45f),
            _ => (0.4f, 1f),
        };

        internal static (float gain, float pitch) ShotVoice(BulletShape shape) => shape switch
        {
            BulletShape.Arrow => (0.8f, 1.6f),
            BulletShape.Bolt => (0.8f, 2.2f),
            BulletShape.Charged => (0.75f, 0.65f),
            BulletShape.Swirl or BulletShape.Bone => (0.5f, 0.5f),
            BulletShape.Grenade => (0.8f, 1.1f),
            _ => (0.6f, 1f),
        };

        private void OnBoltImpact(ProjectileImpact e)
        {
            var (gain, pitch) = ImpactVoice(e.Shape);
            PlayAt(boltImpact, e.WorldPoint, gain, pitch * Vary());
        }
        private void OnBoltFired(BoltFired e)
        {
            if (!ShouldPlaySameClip(Time.unscaledTime, lastShotCue, SameClipGap)) return; // a volley is one bang
            lastShotCue = Time.unscaledTime;
            var (gain, pitch) = ShotVoice(e.Shape);
            PlayAt(e.Loosed ? skillKiaiPalm : boltFired, e.Point, gain, pitch * Vary()); // loosed: the palm's air blast, pitched up into a short whoosh
        }

        private void OnModeChanged(GameModeChanged e)
        {
            // Set the desired beds; Update() handles the fade-out/swap/fade-in.
            if (e.Current == GameMode.OnFoot)
            {
                ambienceTarget = onFootAmbience;
                musicTarget = exploreMusic;
            }
        }

        private void PlayAt(AudioClip clip, Vector3 point, float gain = 1f, float pitch = 1f, [CallerMemberName] string cue = "")
        {
            if (clip == null)
            {
                if (NoteMissing(cue)) Debug.LogWarning($"[AudioDirector] No clip assigned for {cue}; the cue stays silent.");
                return;
            }
            if (sfxVolume <= 0f) return;
            oneShots.Play(clip, point, Mathf.Min(1f, sfxVolume * gain), pitch); // AudioSource.volume caps at 1
        }

        /// <summary>P6-01 dev aid: true the first time <paramref name="cue"/> played with no clip, so the
        /// warning fires once per cue instead of every event. Test seam.</summary>
        internal static bool NoteMissing(string cue) => missingLogged.Add(cue);

        // BUG-39: +3 dB on the exploit clip (only audible below full SFX volume; at 1.0 it is capped).
        private const float ExploitGain = 1.41f;
        private HitConfirmLatch latch;

        /// <summary>World point near the listener, so non-positional cues (landing/extract) read as present.</summary>
        private static Vector3 ListenerPoint()
        {
            var cam = Camera.main;
            return cam != null ? cam.transform.position : Vector3.zero;
        }
    }
}
