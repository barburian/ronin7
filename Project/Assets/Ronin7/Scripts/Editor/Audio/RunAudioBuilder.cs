using System.IO;
using Ronin7.Audio;
using Ronin7.Editor.Art;
using Ronin7.EditorTools;
using UnityEditor;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace Ronin7.Editor
{
    /// <summary>
    /// P6-01 editor tooling, all idempotent and re-runnable: bake the synthesized run music and cue clips
    /// (<see cref="ProceduralMusicSynth"/>), create <c>Audio/Ronin7.mixer</c>, wire both onto the AudioDirector in
    /// Phase6_Boot additively (never a scene rebuild), and apply the Quest import settings.
    /// </summary>
    public static class RunAudioBuilder
    {
        public const string MixerPath = "Assets/Ronin7/Audio/Ronin7.mixer";
        private const string MusicFolder = "Assets/Ronin7/Audio/Generated/Music";
        private const string CueFolder = "Assets/Ronin7/Audio/Generated/Cues";
        private const string HitFolder = "Assets/Ronin7/Audio/Generated/CombatHits";
        private const string GeneratedRoot = "Assets/Ronin7/Audio/Generated";
        private const string RunVoiceFolder = "Assets/Ronin7/Resources/RunVoice";
        private const string BootScenePath = "Assets/Ronin7/Scenes/Phase6_Boot.unity";

        private static readonly string[] SectorNames = { "Rust", "Program", "Garden", "IronDojo", "BoneCanyon", "Ninefold", "Velorum", "Tide", "ObsidianThrone" };
        private const int FirstNewSector = 6; // P13-12: 13C sectors start here; the first six are baked and never re-baked by the 13C menu
        private static readonly string[] IntensityNames = { "Explore", "Combat", "Boss" };

        /// <summary>Cue -> (asset path, AudioDirector field). The first four overwrite the old noise placeholders in
        /// place (same path, so the GUIDs and any scene reference survive).</summary>
        private static readonly (ProceduralMusicSynth.Cue cue, string path, string field)[] Cues =
        {
            (ProceduralMusicSynth.Cue.BoonChosen, HitFolder + "/Hit_BoonChosen.wav", "boonChosen"),
            (ProceduralMusicSynth.Cue.RunLost, HitFolder + "/Hit_RunLost.wav", "runLost"),
            (ProceduralMusicSynth.Cue.RunWon, HitFolder + "/Hit_RunWon.wav", "runWon"),
            (ProceduralMusicSynth.Cue.WindupMelee, HitFolder + "/Hit_AttackWindup.wav", "attackWindup"),
            (ProceduralMusicSynth.Cue.EnemySpawning, CueFolder + "/Cue_EnemySpawning.wav", "enemySpawning"),
            (ProceduralMusicSynth.Cue.RunStarted, CueFolder + "/Cue_RunStarted.wav", "runStarted"),
            (ProceduralMusicSynth.Cue.RoomCleared, CueFolder + "/Cue_RoomCleared.wav", "roomCleared"),
            (ProceduralMusicSynth.Cue.BoonOffered, CueFolder + "/Cue_BoonOffered.wav", "boonOffered"),
            (ProceduralMusicSynth.Cue.BossPhase, CueFolder + "/Cue_BossPhase.wav", "bossPhase"),
            (ProceduralMusicSynth.Cue.HeavyWindup, CueFolder + "/Windup_Heavy.wav", "windupHeavy"),
            (ProceduralMusicSynth.Cue.WindupCharger, CueFolder + "/Windup_Charger.wav", "windupCharger"),
            (ProceduralMusicSynth.Cue.WindupBlink, CueFolder + "/Windup_Blink.wav", "windupBlink"),
            (ProceduralMusicSynth.Cue.WindupDrone, CueFolder + "/Windup_Drone.wav", "windupDrone"),
            (ProceduralMusicSynth.Cue.WindupRanged, CueFolder + "/Windup_Ranged.wav", "windupRanged"),
            (ProceduralMusicSynth.Cue.LowHealthLoop, CueFolder + "/Loop_LowHealth.wav", "lowHealthLoop"),
            (ProceduralMusicSynth.Cue.MenuAmbience, CueFolder + "/Loop_MenuAmbience.wav", "menuAmbience"),
        };

        private static string SynthPath(int sector, int intensity) =>
            $"{MusicFolder}/Music_{SectorNames[sector]}_{IntensityNames[intensity]}.wav";

        /// <summary>N0-13: the calm loops are synthesized; the fight and boss loops are cut from the approved AI tracks.</summary>
        internal static string MusicPath(int sector, int intensity) =>
            intensity == 0 ? SynthPath(sector, 0) : $"{MusicFolder}/{(intensity == 1 ? "Fight" : "Boss")}_{SectorNames[sector]}.ogg";

        /// <summary>Beats per loop, sector x calm/fight/boss.</summary>
        private static readonly int[] MusicBeats =
        {
            64, 160, 128, 64, 160, 160, 64, 160, 128, 64, 128, 192, 64, 128, 128, 64, 160, 160, 64, 128, 160, 64, 128, 192, 64, 128, 160,
        };

        // Measured on the imported clips: the fights play at -14.5 LUFS (the old ones averaged -14.2), the calm loops at -18.5.
        private const float FightGain = 1f;
        private static readonly float[] CalmGain = { 0.59f, 0.91f, 0.48f, 1.1f, 0.77f, 0.54f, 0.67f, 0.63f, 0.66f };

        /// <summary>N0-13 additive path: only the 27 run loops with their beats and loudness, on the Phase6_Boot AudioDirector.</summary>
        [MenuItem("Tools/Space Samurai/Audio/N0-13 Wire Fight And Boss Music (Phase6_Boot)")]
        public static void WireFightMusic()
        {
            for (int s = 0; s < SectorNames.Length; s++) { ApplyTo(MusicPath(s, 1)); ApplyTo(MusicPath(s, 2)); }
            var open = SceneManager.GetSceneByPath(BootScenePath);
            bool opened = !open.isLoaded;
            var scene = opened ? EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Additive) : open;
            foreach (var root in scene.GetRootGameObjects())
            {
                var director = root.GetComponentInChildren<AudioDirector>(true);
                if (director == null) continue;
                var so = new SerializedObject(director);
                WireMusic(so);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[RunAudioBuilder] Wired the fight and boss music onto the Phase6_Boot AudioDirector.");
            }
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        private static int WireMusic(SerializedObject so)
        {
            SerializedProperty music = so.FindProperty("runMusic"), beats = so.FindProperty("runMusicBeats"), gain = so.FindProperty("runMusicGain");
            music.arraySize = beats.arraySize = gain.arraySize = MusicBeats.Length;
            for (int n = 0; n < MusicBeats.Length; n++)
            {
                music.GetArrayElementAtIndex(n).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath(n / 3, n % 3));
                beats.GetArrayElementAtIndex(n).intValue = MusicBeats[n];
                gain.GetArrayElementAtIndex(n).floatValue = n % 3 == 0 ? CalmGain[n / 3] : FightGain;
            }
            return MusicBeats.Length;
        }

        [MenuItem("Tools/Space Samurai/Audio/P6-01 Generate Run Music And Cues")]
        public static void GenerateClips()
        {
            EditorUtil.EnsureFolder(MusicFolder);
            EditorUtil.EnsureFolder(CueFolder);
            for (int s = 0; s < SectorNames.Length; s++)
                for (int i = 0; i < 3; i++)
                    ProceduralAudioClipBuilder.CreateOrUpdateClip(SynthPath(s, i),
                        ProceduralMusicSynth.GenerateTrack(s, (MusicIntensity)i), ProceduralMusicSynth.MusicRate);
            foreach (var c in Cues)
                ProceduralAudioClipBuilder.CreateOrUpdateClip(c.path, ProceduralMusicSynth.GenerateCue(c.cue), ProceduralMusicSynth.CueRate);
            ApplyImportSettings();
            Debug.Log("[RunAudioBuilder] Generated " + SectorNames.Length * 3 + " music loops and " + Cues.Length + " cues, import settings applied.");
        }

        // ------------------------------------------------------------------ mixer
        [MenuItem("Tools/Space Samurai/Audio/P6-01 Create Mixer")]
        public static void CreateMixer()
        {
            if (AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath) != null)
            {
                Debug.Log("[RunAudioBuilder] " + MixerPath + " already exists; left as is.");
                return;
            }
            EditorUtil.EnsureFolder("Assets/Ronin7/Audio");
            // The mixer controller types are internal to UnityEditor, so this goes through reflection.
            var ctrl = Call(TCtrl, null, "CreateMixerControllerAtPath", MixerPath);
            var master = TCtrl.GetProperty("masterGroup", All).GetValue(ctrl);
            Expose(ctrl, master, "MasterVol");
            foreach (var (name, param) in new[] { ("Music", "MusicVol"), ("SFX", "SfxVol"), ("Ambience", "AmbienceVol"), ("UI", "UiVol") })
            {
                var g = Call(TCtrl, ctrl, "CreateNewGroup", name, true);
                Call(TCtrl, ctrl, "AddChildToParent", g, master);
                Expose(ctrl, g, param);
            }
            EditorUtility.SetDirty((Object)ctrl);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(MixerPath, ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[RunAudioBuilder] Created " + MixerPath + " (Master/Music/SFX/Ambience/UI, dB params exposed).");
        }

        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        private static readonly Assembly EditorAsm = typeof(UnityEditor.Editor).Assembly;
        private static readonly System.Type TCtrl = EditorAsm.GetType("UnityEditor.Audio.AudioMixerController");
        private static readonly System.Type TGroup = EditorAsm.GetType("UnityEditor.Audio.AudioMixerGroupController");

        private static object Call(System.Type t, object target, string method, params object[] args) =>
            t.GetMethod(method, All).Invoke(target, args);

        /// <summary>Exposes a group's volume as a named parameter (the editor UI's "Expose to script").</summary>
        private static void Expose(object ctrl, object group, string name)
        {
            object guid = Call(TGroup, group, "GetGUIDForVolume");
            object path = System.Activator.CreateInstance(EditorAsm.GetType("UnityEditor.Audio.AudioGroupParameterPath"), group, guid);
            Call(TCtrl, ctrl, "AddExposedParameter", path);
            var prop = TCtrl.GetProperty("exposedParameters", All);
            var arr = (System.Array)prop.GetValue(ctrl);
            for (int i = 0; i < arr.Length; i++)
            {
                object el = arr.GetValue(i);
                var t = el.GetType();
                var gf = t.GetField("guid", All);
                if (gf != null && gf.GetValue(el).Equals(guid)) { t.GetField("name", All).SetValue(el, name); arr.SetValue(el, i); }
            }
            prop.SetValue(ctrl, arr);
            Call(TCtrl, ctrl, "OnChangedExposedParameter");
        }

        // ------------------------------------------------------------------ wiring
        /// <summary>Assigns the generated clips, mixer and groups onto <paramref name="director"/>. Overwrites the four old
        /// noise placeholders; every other field is only set when found. Used by the menu and the Boot builder.</summary>
        public static int Wire(AudioDirector director)
        {
            var so = new SerializedObject(director);
            int n = 0;
            foreach (var c in Cues) n += Set(so, c.field, AssetDatabase.LoadAssetAtPath<AudioClip>(c.path));
            n += WireSkillSfx(so);
            n += WireMusic(so);
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            n += Set(so, "mixer", mixer);
            if (mixer != null)
            {
                n += Set(so, "musicGroup", mixer.FindMatchingGroups("Master/Music")[0]);
                n += Set(so, "sfxGroup", mixer.FindMatchingGroups("Master/SFX")[0]);
                n += Set(so, "ambienceGroup", mixer.FindMatchingGroups("Master/Ambience")[0]);
                n += Set(so, "uiGroup", mixer.FindMatchingGroups("Master/UI")[0]);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(director);
            return n;
        }

        /// <summary>Assigns only the sword/player-hit/ability and six skill cue slots (the Boot patcher's additive path).</summary>
        public static int WireSkillSfx(SerializedObject so)
        {
            int n = 0;
            foreach (var c in ProceduralAudioClipBuilder.SkillSfx) n += Set(so, c.field, AssetDatabase.LoadAssetAtPath<AudioClip>(c.path));
            return n;
        }

        private static int Set(SerializedObject so, string field, Object value)
        {
            var p = so.FindProperty(field);
            if (p == null || value == null) return 0;
            p.objectReferenceValue = value;
            return 1;
        }

        [MenuItem("Tools/Space Samurai/Audio/P6-01 Wire Run Audio (Phase6_Boot)")]
        public static void WireBootScene()
        {
            var open = SceneManager.GetSceneByPath(BootScenePath);
            bool opened = !open.isLoaded;
            var scene = opened ? EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Additive) : open;
            AudioDirector director = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                director = root.GetComponentInChildren<AudioDirector>(true);
                if (director != null) break;
            }
            if (director == null) { Debug.LogError("[RunAudioBuilder] No AudioDirector in Phase6_Boot."); }
            else
            {
                int n = Wire(director);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[RunAudioBuilder] Wired " + n + " references onto the Phase6_Boot AudioDirector and saved the scene.");
            }
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        /// <summary>P13-12 additive path: bakes only the 13C sector loops (existing clips untouched), then on the Phase6_Boot
        /// AudioDirector grows runMusic and sets only the new slots, leaving every other reference as it is.</summary>
        [MenuItem("Tools/Space Samurai/Audio/P13-12 Generate + Wire 13C Sector Music")]
        public static void GenerateAndWireNewSectorMusic()
        {
            EditorUtil.EnsureFolder(MusicFolder);
            for (int s = FirstNewSector; s < SectorNames.Length; s++)
                for (int i = 0; i < 3; i++)
                {
                    ProceduralAudioClipBuilder.CreateOrUpdateClip(SynthPath(s, i),
                        ProceduralMusicSynth.GenerateTrack(s, (MusicIntensity)i), ProceduralMusicSynth.MusicRate);
                    ApplyTo(SynthPath(s, i));
                }
            var open = SceneManager.GetSceneByPath(BootScenePath);
            bool opened = !open.isLoaded;
            var scene = opened ? EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Additive) : open;
            AudioDirector director = null;
            foreach (var root in scene.GetRootGameObjects())
                if ((director = root.GetComponentInChildren<AudioDirector>(true)) != null) break;
            if (director == null) Debug.LogError("[RunAudioBuilder] No AudioDirector in Phase6_Boot.");
            else
            {
                var so = new SerializedObject(director);
                var music = so.FindProperty("runMusic");
                if (music.arraySize < SectorNames.Length * 3) music.arraySize = SectorNames.Length * 3;
                for (int s = FirstNewSector; s < SectorNames.Length; s++)
                    for (int i = 0; i < 3; i++)
                        music.GetArrayElementAtIndex(s * 3 + i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath(s, i));
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(director);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[RunAudioBuilder] Baked + wired " + (SectorNames.Length - FirstNewSector) * 3 + " 13C music loops onto Phase6_Boot.");
            }
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        // ------------------------------------------------------------------ Quest import settings
        /// <summary>Pure policy. Loops (music / ambience / heartbeat) never preload; music and ambience stay compressed in
        /// memory; everything else under 200 KB decompresses on load, larger stays compressed.</summary>
        public static (AudioClipLoadType load, bool preload) ImportPolicy(long sourceBytes, bool musicOrAmbience, bool loop)
        {
            var load = musicOrAmbience || sourceBytes >= 200 * 1024 ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            return (load, !loop);
        }

        [MenuItem("Tools/Space Samurai/Audio/P6-01 Apply Quest Import Settings")]
        public static void ApplyImportSettings()
        {
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { GeneratedRoot, RunVoiceFolder }))
                if (ApplyTo(AssetDatabase.GUIDToAssetPath(guid))) n++;
            AssetDatabase.SaveAssets();
            Debug.Log("[RunAudioBuilder] Quest import settings applied to " + n + " clip(s) (Vorbis q0.5, mono).");
        }

        internal static bool ApplyTo(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is AudioImporter imp)) return false;
            string lower = path.ToLowerInvariant();
            bool musicOrAmb = lower.Contains("/music/") || lower.Contains("/ambience/") || lower.Contains("menuambience");
            bool loop = musicOrAmb || lower.Contains("loop_");
            long bytes = new FileInfo(Path.Combine(Path.GetDirectoryName(Application.dataPath), path)).Length;
            var (load, preload) = ImportPolicy(bytes, musicOrAmb, loop);
            var s = new AudioImporterSampleSettings
            {
                loadType = load,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = 0.5f,
                sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
                preloadAudioData = preload,
            };
            bool track = path.EndsWith(".ogg"); // N0-13: the real tracks stay stereo and load without stalling a frame
            imp.forceToMono = !track;
            imp.loadInBackground = track;
            imp.defaultSampleSettings = s;
            imp.SetOverrideSampleSettings("Android", s);
            imp.SaveAndReimport();
            return true;
        }
    }
}
