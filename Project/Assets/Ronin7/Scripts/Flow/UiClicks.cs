using Ronin7.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Ronin7.Flow
{
    /// <summary>A button or toggle that works has just been clicked, on any panel.</summary>
    public readonly struct UiClicked { }

    /// <summary>Publishes <see cref="UiClicked"/> from the scene's one UI input module, so no panel has to do it itself.</summary>
    internal static class UiClicks
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Hook();
        }

        private static void OnSceneLoaded(Scene _, LoadSceneMode __) => Hook();

        private static void Hook() // every scene brings its own module; an additive room load finds the same one again
        {
            if (EventSystem.current == null || !EventSystem.current.TryGetComponent(out UIInputModule module)) return;
            module.pointerClick -= OnClick;
            module.pointerClick += OnClick;
        }

        internal static void OnClick(GameObject target, PointerEventData _)
        {
            if (target != null && target.TryGetComponent(out Selectable s) && s.IsInteractable()) EventBus.Publish(new UiClicked());
        }
    }
}
