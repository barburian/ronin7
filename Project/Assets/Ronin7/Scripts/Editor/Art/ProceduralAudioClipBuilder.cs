using System.Collections.Generic;
using System.IO;
using Ronin7.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Ronin7.EditorTools;

namespace Ronin7.Editor.Art
{
    /// <summary>
    /// Editor wrapper around <see cref="ProceduralAudioSynth"/>: bakes its float[] output into real
    /// AudioClip assets under Assets/Ronin7/Audio/Generated/, and wires them onto the
    /// <see cref="AudioDirector"/> in the open scene. Both menu items are idempotent — regenerating overwrites clip data in place (same
    /// asset GUID survives, so existing references don't break) and assigning skips components that
    /// already point at the generated clips.
    /// </summary>
    public static class ProceduralAudioClipBuilder
    {
        private const int SampleRate = 44100;
        private const float AmbienceDuration = 8f;
        private const float FootstepDuration = 0.25f;

        private const string AmbienceFolder = "Assets/Ronin7/Audio/Generated/Ambience";
        private const string FootstepFolder = "Assets/Ronin7/Audio/Generated/Footstep";
        private const string CombatHitFolder = "Assets/Ronin7/Audio/Generated/CombatHits";

        // One bed per theme. Seeds are arbitrary fixed constants -- only their stability across runs matters.
        private static readonly (string name, AmbienceTheme theme, int seed)[] AmbienceJobs =
        {
            ("Ambience_HangarHum", AmbienceTheme.HangarHum, 201),
            ("Ambience_GardenWind", AmbienceTheme.GardenWind, 202),
            ("Ambience_DreadDrone", AmbienceTheme.DreadDrone, 203),
        };

        // Hard/soft footstep variants are generated but no longer auto-assigned to anything.
        private static readonly (string name, int seed)[] FootstepHardJobs =
        {
            ("Footstep_Hard_1", 301),
            ("Footstep_Hard_2", 302),
            ("Footstep_Hard_3", 303),
        };

        private static readonly (string name, int seed)[] FootstepSoftJobs =
        {
            ("Footstep_Soft_1", 311),
            ("Footstep_Soft_2", 312),
            ("Footstep_Soft_3", 313),
        };

        // Placeholder combat-feedback one-shots for the roguelike run arena (AudioDirector's
        // attackWindup/enemyDefeated fields — see the "roguelike audio" pass). Reuses
        // GenerateFootstepThud as a generic short filtered-noise-burst synth (it's a percussive
        // attack/decay shape, not literally a footstep) rather than inventing a second DSP core for
        // what is mechanically the same primitive. Windup is a short, sharp "hard" tick (readable
        // telegraph); enemy-defeated is a longer, darker "soft" thud (a confirming kill cue). Tonal
        // content (music, reward chimes) is deliberately NOT generated this way — see the handoff
        // notes on why placeholder music was left unassigned instead.
        private static readonly (string name, float duration, int seed, FootstepSurface surface)[] CombatHitJobs =
        {
            ("Hit_AttackWindup", 0.15f, 401, FootstepSurface.Hard),
            ("Hit_EnemyDefeated", 0.35f, 402, FootstepSurface.Soft),
            ("Hit_BoonChosen", 0.2f, 403, FootstepSurface.Hard), // placeholder confirm tick (boon pick + Shrine purchase)
            ("Hit_RunLost", 0.6f, 404, FootstepSurface.Soft), // P2-02 placeholder death sting: long dark thud
            ("Hit_RunWon", 0.45f, 405, FootstepSurface.Hard), // P2-02 placeholder victory sting
        };

        // P3-03 weakness feedback (GenerateMetalStrike): name, duration, seed, baseHz, riseHz, decayRate.
        private static readonly (string name, float duration, int seed, float baseHz, float riseHz, float decay)[] MetalStrikeJobs =
        {
            ("Hit_HitResisted", 0.3f, 411, 210f, 0f, 14f),      // low, dull clank
            ("Hit_WeaknessHit", 0.45f, 412, 1400f, 1800f, 9f),  // bright shing with a rising tone
            ("Hit_PostureBroken", 0.55f, 413, 620f, -420f, 7f), // guard gives way: a crack that falls
        };

        private const string SkillSfxFolder = "Assets/Ronin7/Audio/Generated/SkillSfx";
        private const string OrphanSfxFolder = "Assets/Ronin7/Art/Generated/Audio";

        /// <summary>Every AudioDirector one-shot slot that was left empty after the campaign purge (clip path -> field).
        /// RunAudioBuilder.Wire assigns these, so a Boot rebuild keeps them filled.</summary>
        public static readonly (string path, string field)[] SkillSfx =
        {
            (OrphanSfxFolder + "/SwordDeflect.wav", "swordDeflect"),
            (OrphanSfxFolder + "/SwordImpact.wav", "swordImpact"),
            (OrphanSfxFolder + "/PlayerHit.wav", "playerHit"),
            (OrphanSfxFolder + "/BoltImpact.wav", "boltImpact"),
            (OrphanSfxFolder + "/ShipGunFire.wav", "boltFired"),
            (OrphanSfxFolder + "/UIClick.wav", "uiClick"),
            (CombatHitFolder + "/Hit_PostureBroken.wav", "postureBroken"),
            (SkillSfxFolder + "/Skill_Generic.wav", "abilityActivate"),
            (SkillSfxFolder + "/Skill_ChargedSlash.wav", "skillChargedSlash"),
            (SkillSfxFolder + "/Skill_BladeThrow.wav", "skillBladeThrow"),
            (SkillSfxFolder + "/Skill_KiaiPalm.wav", "skillKiaiPalm"),
            (SkillSfxFolder + "/Skill_SpiritBlade.wav", "skillSpiritBlade"),
            (SkillSfxFolder + "/Skill_ChainHook.wav", "skillChainHook"),
            (SkillSfxFolder + "/Skill_ShieldBash.wav", "skillShieldBash"),
        };

        /// <summary>Pure: the seven skill-cue buffers by file name, each peak-normalised to 0.9 (the old cues peak 0.92).</summary>
        internal static Dictionary<string, float[]> GenerateSkillBuffers()
        {
            // Chain rattle: a quick burst of short high metallic ticks.
            var rattle = new float[Mathf.RoundToInt(SampleRate * 0.4f)];
            float[] offsets = { 0f, 0.045f, 0.1f, 0.14f, 0.2f, 0.25f };
            for (int k = 0; k < offsets.Length; k++)
            {
                float[] tick = ProceduralAudioSynth.GenerateMetalStrike(SampleRate, 0.1f, 510 + k, 1100f + 90f * k, 0f, 45f);
                int at = Mathf.RoundToInt(SampleRate * offsets[k]);
                for (int i = 0; i < tick.Length && at + i < rattle.Length; i++) rattle[at + i] += tick[i];
            }
            var d = new Dictionary<string, float[]>
            {
                ["Skill_Generic"] = ProceduralAudioSynth.GenerateMetalStrike(SampleRate, 0.25f, 501, 700f, 500f, 12f),
                ["Skill_ChargedSlash"] = ProceduralAudioSynth.GenerateWhoosh(SampleRate, 0.55f, 502, 0.06f, 80f, 300f, 1.2f, 0.18f, 4f, 0f),
                ["Skill_BladeThrow"] = ProceduralAudioSynth.GenerateWhoosh(SampleRate, 0.35f, 503, 0.3f, 600f, 1500f, 0.5f, 0.02f, 6f, 22f),
                ["Skill_KiaiPalm"] = ProceduralAudioSynth.GenerateWhoosh(SampleRate, 0.35f, 504, 0.8f, 0f, 0f, 0f, 0.03f, 8f, 0f),
                ["Skill_SpiritBlade"] = ProceduralAudioSynth.GenerateMetalStrike(SampleRate, 0.6f, 505, 2400f, 3000f, 6f),
                ["Skill_ChainHook"] = rattle,
                ["Skill_ShieldBash"] = ProceduralAudioSynth.GenerateMetalStrike(SampleRate, 0.4f, 506, 55f, 0f, 9f),
            };
            foreach (var samples in d.Values)
            {
                float peak = 0f;
                foreach (float s in samples) peak = Mathf.Max(peak, Mathf.Abs(s));
                if (peak > 0f) for (int i = 0; i < samples.Length; i++) samples[i] *= 0.9f / peak;
            }
            return d;
        }

        [MenuItem("Tools/Space Samurai/Art/Generate Skill Sound Clips")]
        public static void GenerateSkillClips()
        {
            EditorUtil.EnsureFolder(SkillSfxFolder);
            foreach (var kv in GenerateSkillBuffers())
            {
                string path = $"{SkillSfxFolder}/{kv.Key}.wav";
                CreateOrUpdateClip(path, kv.Value);
                RunAudioBuilder.ApplyTo(path);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ProceduralAudioClipBuilder] Generated 7 skill cue(s) -> {SkillSfxFolder}/.");
        }

        [MenuItem("Tools/Space Samurai/Art/Generate Ambience & Footstep Clips")]
        public static void GenerateAmbienceAndFootstepClips()
        {
            EditorUtil.EnsureFolder(AmbienceFolder);
            EditorUtil.EnsureFolder(FootstepFolder);

            int ambienceCount = 0, footstepCount = 0;
            foreach (var job in AmbienceJobs)
            {
                float[] samples = ProceduralAudioSynth.GenerateAmbienceBed(SampleRate, AmbienceDuration, job.seed, job.theme);
                CreateOrUpdateClip($"{AmbienceFolder}/{job.name}.wav", samples);
                ambienceCount++;
            }
            foreach (var job in FootstepHardJobs)
            {
                float[] samples = ProceduralAudioSynth.GenerateFootstepThud(SampleRate, FootstepDuration, job.seed, FootstepSurface.Hard);
                CreateOrUpdateClip($"{FootstepFolder}/{job.name}.wav", samples);
                footstepCount++;
            }
            foreach (var job in FootstepSoftJobs)
            {
                float[] samples = ProceduralAudioSynth.GenerateFootstepThud(SampleRate, FootstepDuration, job.seed, FootstepSurface.Soft);
                CreateOrUpdateClip($"{FootstepFolder}/{job.name}.wav", samples);
                footstepCount++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ProceduralAudioClipBuilder] Generated {ambienceCount} ambience bed(s) -> {AmbienceFolder}/ " +
                      $"and {footstepCount} footstep variant(s) -> {FootstepFolder}/.");
        }

        [MenuItem("Tools/Space Samurai/Art/Generate Combat Hit Clips")]
        public static void GenerateCombatHitClips()
        {
            EditorUtil.EnsureFolder(CombatHitFolder);

            int count = 0;
            foreach (var job in CombatHitJobs)
            {
                float[] samples = ProceduralAudioSynth.GenerateFootstepThud(SampleRate, job.duration, job.seed, job.surface);
                CreateOrUpdateClip($"{CombatHitFolder}/{job.name}.wav", samples);
                count++;
            }
            foreach (var job in MetalStrikeJobs)
            {
                float[] samples = ProceduralAudioSynth.GenerateMetalStrike(SampleRate, job.duration, job.seed, job.baseHz, job.riseHz, job.decay);
                CreateOrUpdateClip($"{CombatHitFolder}/{job.name}.wav", samples);
                count++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ProceduralAudioClipBuilder] Generated {count} combat-hit one-shot(s) -> {CombatHitFolder}/.");
        }

        [MenuItem("Tools/Space Samurai/Art/Assign Generated Clips (Open Scene)")]
        public static void AssignGeneratedClips()
        {
            var ambienceClips = new Dictionary<AmbienceTheme, AudioClip>();
            foreach (var job in AmbienceJobs)
                ambienceClips[job.theme] = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AmbienceFolder}/{job.name}.wav");

            var footstepClips = new List<AudioClip>();
            foreach (var job in FootstepHardJobs)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{FootstepFolder}/{job.name}.wav");
                if (clip != null) footstepClips.Add(clip);
            }

            // Optional: only present once "Generate Combat Hit Clips" has been run. Missing entries
            // just mean AudioDirector's attackWindup/enemyDefeated stay unassigned (silent), same as
            // any other not-yet-authored clip field.
            var hitClips = new Dictionary<string, AudioClip>();
            foreach (var job in CombatHitJobs)
                hitClips[job.name] = AssetDatabase.LoadAssetAtPath<AudioClip>($"{CombatHitFolder}/{job.name}.wav");
            foreach (var job in MetalStrikeJobs)
                hitClips[job.name] = AssetDatabase.LoadAssetAtPath<AudioClip>($"{CombatHitFolder}/{job.name}.wav");

            if (footstepClips.Count == 0 || ambienceClips.Count == 0)
            {
                Debug.LogError("[ProceduralAudioClipBuilder] No generated clips found at " +
                    $"{AmbienceFolder}/ or {FootstepFolder}/ -- run 'Generate Ambience & Footstep Clips' first.");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            GameObject[] roots = scene.GetRootGameObjects();

            Undo.SetCurrentGroupName("Assign Generated Clips");
            int undoGroup = Undo.GetCurrentGroup();
            int directorsAssigned = 0;

            foreach (GameObject root in roots)
            {
                // AudioDirector is a DontDestroyOnLoad singleton (lives in Phase6_Boot) rather than a
                // per-zone component like the two below, but it's still just a component in "the open
                // scene" so it fits the same walk.
                foreach (var director in root.GetComponentsInChildren<AudioDirector>(true))
                    if (AssignAudioDirectorClips(director, ambienceClips, hitClips)) directorsAssigned++;
            }

            if (directorsAssigned > 0)
                EditorSceneManager.MarkSceneDirty(scene);

            Undo.CollapseUndoOperations(undoGroup);
            Debug.Log($"[ProceduralAudioClipBuilder] '{scene.name}': assigned AudioDirector roguelike clips on {directorsAssigned} " +
                      "component(s). Scene marked dirty -- save manually.");
        }

        /// <summary>
        /// Wires an <see cref="AudioDirector"/>'s roguelike-run clip fields (sector ambience +
        /// attackWindup/enemyDefeated one-shots) to the matching generated clips, skipping any field
        /// that already has one assigned (hand-authored or a previous run) — mirrors the
        /// non-clobbering idiom the ambience/footstep loops above use. Fields are private, so this goes
        /// through <see cref="SerializedObject"/> by name rather than a public setter API that would
        /// otherwise only exist for editor tooling. Returns true iff anything changed.
        /// </summary>
        private static bool AssignAudioDirectorClips(AudioDirector director,
            Dictionary<AmbienceTheme, AudioClip> ambienceClips, Dictionary<string, AudioClip> hitClips)
        {
            var so = new SerializedObject(director);
            AudioClip rust = ambienceClips.TryGetValue(AmbienceTheme.HangarHum, out var r) ? r : null;
            AudioClip program = ambienceClips.TryGetValue(AmbienceTheme.DreadDrone, out var p) ? p : null;
            AudioClip garden = ambienceClips.TryGetValue(AmbienceTheme.GardenWind, out var g) ? g : null;
            AudioClip windup = hitClips.TryGetValue("Hit_AttackWindup", out var w) ? w : null;
            AudioClip defeated = hitClips.TryGetValue("Hit_EnemyDefeated", out var d) ? d : null;
            AudioClip boon = hitClips.TryGetValue("Hit_BoonChosen", out var b) ? b : null;
            AudioClip lost = hitClips.TryGetValue("Hit_RunLost", out var l) ? l : null;
            AudioClip won = hitClips.TryGetValue("Hit_RunWon", out var wn) ? wn : null;

            bool changed = false;
            changed |= AssignIfEmpty(so, "sectorAmbienceRust", rust);
            changed |= AssignIfEmpty(so, "sectorAmbienceProgram", program);
            changed |= AssignIfEmpty(so, "sectorAmbienceGarden", garden);
            changed |= AssignIfEmpty(so, "attackWindup", windup);
            changed |= AssignIfEmpty(so, "enemyDefeated", defeated);
            changed |= AssignIfEmpty(so, "boonChosen", boon);
            changed |= AssignIfEmpty(so, "runLost", lost);
            changed |= AssignIfEmpty(so, "runWon", won);
            changed |= AssignIfEmpty(so, "hitResisted", hitClips.TryGetValue("Hit_HitResisted", out var hr) ? hr : null);
            changed |= AssignIfEmpty(so, "weaknessHit", hitClips.TryGetValue("Hit_WeaknessHit", out var wh) ? wh : null);

            if (changed)
            {
                Undo.RecordObject(director, "Assign Generated Clips");
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(director);
            }
            return changed;
        }

        /// <summary>Sets <paramref name="fieldName"/> to <paramref name="clip"/> iff the field exists,
        /// is currently unassigned, and <paramref name="clip"/> is non-null -- never clobbers a
        /// hand-authored clip. Returns true iff it assigned.</summary>
        private static bool AssignIfEmpty(SerializedObject so, string fieldName, AudioClip clip)
        {
            if (clip == null) return false;
            var prop = so.FindProperty(fieldName);
            if (prop == null || prop.objectReferenceValue != null) return false;
            prop.objectReferenceValue = clip;
            return true;
        }

        /// <summary>Keys an ambience theme off a GameObject's own name --
        /// the only naming hook available (the component has no theme/zone field of its own).</summary>
        private static AmbienceTheme InferTheme(string gameObjectName)
        {
            string n = gameObjectName.ToLowerInvariant();
            if (n.Contains("dock") || n.Contains("wind") || n.Contains("garden")) return AmbienceTheme.GardenWind;
            if (n.Contains("throne") || n.Contains("dread") || n.Contains("vault")) return AmbienceTheme.DreadDrone;
            return AmbienceTheme.HangarHum;
        }

        /// <summary>Writes a 16-bit PCM .wav file to disk at <paramref name="path"/> and (re)imports it
        /// through Unity's AudioImporter -- AudioClip.Create + AssetDatabase.CreateAsset does NOT persist
        /// PCM data to disk, which previously produced empty (m_Length: 0) clip stubs. Overwriting the same
        /// path on repeat runs keeps the same asset GUID, so existing scene/prefab references survive.</summary>
        internal static void CreateOrUpdateClip(string path, float[] samples, int sampleRate = SampleRate)
        {
            string fullPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), path);
            using (var stream = new FileStream(fullPath, FileMode.Create))
            using (var writer = new BinaryWriter(stream))
            {
                const int channels = 1, bitsPerSample = 16;
                int byteRate = sampleRate * channels * bitsPerSample / 8;
                short blockAlign = (short)(channels * bitsPerSample / 8);
                int dataSize = samples.Length * channels * bitsPerSample / 8;

                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataSize);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16); // fmt chunk size
                writer.Write((short)1); // PCM
                writer.Write((short)channels);
                writer.Write(sampleRate);
                writer.Write(byteRate);
                writer.Write(blockAlign);
                writer.Write((short)bitsPerSample);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(dataSize);
                foreach (float s in samples)
                    writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * short.MaxValue), short.MinValue, short.MaxValue));
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

    }
}
