using UnityEngine;
using UnityEngine.UI;

namespace Ronin7.Flow
{
    /// <summary>P11-03 (A17.6): the Training screen's button state. Button clicks and the spawner's alive event are wired
    /// by the scene builder (Flow and World can't see each other). SPAWN and WEAPON are only usable while no enemy is alive.</summary>
    public class TrainingLectern : MonoBehaviour
    {
        [SerializeField] private Button spawn, weapon;

        /// <summary>User, 0.19.1: the screen hangs in the front right corner, turned to the middle. Signs and gates use the middles of the walls.</summary>
        public void Place(float halfExtent)
        {
            float size = halfExtent * 0.15f, corner = halfExtent - 0.5f - 1.2f * size; // as big to the eye in either room, clear of both walls at the largest UI size
            transform.localScale = Vector3.one * size;
            transform.SetPositionAndRotation(new Vector3(corner, 0f, corner), Quaternion.Euler(0f, 45f, 0f));
        }

        /// <summary>N2: in the tutorial the screen only offers the way out.</summary>
        public void ShowOnlySkip()
        {
            spawn.gameObject.SetActive(false);
            weapon.gameObject.SetActive(false);
            foreach (var b in GetComponentsInChildren<Button>())
            {
                b.GetComponentInChildren<TMPro.TMP_Text>().text = "SKIP";
                var r = (RectTransform)b.transform;
                r.anchoredPosition = new Vector2(0f, r.anchoredPosition.y);
            }
            foreach (var t in GetComponentsInChildren<TMPro.TMP_Text>()) if (t.text.StartsWith("TRAINING")) t.text = "TUTORIAL";
        }

        public void SetEnemyAlive(bool alive)
        {
            if (spawn != null) spawn.interactable = !alive;
            if (weapon != null) weapon.interactable = !alive;
        }
    }
}
