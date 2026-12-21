using Ronin7.Audio;
using Ronin7.Editor;
using UnityEditor;
using UnityEngine;

namespace Ronin7.EditorTools
{
    /// <summary>Additive patch: fills the AudioDirector's sword impact/deflect, player hit, ability and six skill
    /// cue slots in Phase6_Boot (open -> mutate -> save). Never rebuilds the scene; idempotent.</summary>
    public static partial class XRRigBuilder
    {
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Skill And Combat Sounds (additive)", priority = 517)]
        public static void RoguePatchSkillSounds()
        {
            PatchScene(RogueBootScenePath, () =>
            {
                var director = Object.FindFirstObjectByType<AudioDirector>(FindObjectsInactive.Include);
                if (director == null) { Debug.LogError("[SkillSounds] No AudioDirector in Phase6_Boot."); return false; }
                var so = new SerializedObject(director);
                int n = RunAudioBuilder.WireSkillSfx(so);
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[SkillSounds] Assigned " + n + " AudioDirector slot(s) in Phase6_Boot.");
                return n > 0;
            });
        }
    }
}
