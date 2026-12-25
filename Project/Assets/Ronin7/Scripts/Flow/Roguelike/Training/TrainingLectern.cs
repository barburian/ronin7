using UnityEngine;
using UnityEngine.UI;

namespace Ronin7.Flow
{
    /// <summary>P11-03 (A17.6): the Training lectern's button state. Button clicks and the spawner's alive event are wired
    /// by the scene builder (Flow and World can't see each other). SPAWN and WEAPON are only usable while no enemy is alive.
    /// B6-11: it turns to the player when they walk round it, so its text is never seen from behind.</summary>
    public class TrainingLectern : MonoBehaviour
    {
        [SerializeField] private Button spawn, weapon;

        private const float TurnSpeed = 240f;   // degrees per second
        private const float TooClose = 0.5f;    // standing in the stand: every small step would swing it
        private bool turning;

        private void OnEnable()
        {
            if (Camera.main != null && Facing(Camera.main.transform.position, transform.position, out var want)) transform.rotation = want;
        }

        private void Update()
        {
            if (Camera.main == null || !Facing(Camera.main.transform.position, transform.position, out var want)) return;
            if (!turning && !LazyFollow.ShouldRecenter(want * Vector3.forward, transform.forward)) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, TurnSpeed * Time.deltaTime);
            turning = Quaternion.Angle(transform.rotation, want) > 0.5f;
        }

        /// <summary>Pure: the upright rotation that shows the sign's front to the head; false when the head is over the stand.</summary>
        internal static bool Facing(Vector3 head, Vector3 sign, out Quaternion rotation)
        {
            Vector3 away = Vector3.ProjectOnPlane(sign - head, Vector3.up);
            rotation = away.sqrMagnitude > 0f ? Quaternion.LookRotation(away) : Quaternion.identity;
            return away.magnitude >= TooClose;
        }

        /// <summary>N2: in the tutorial the lectern only offers the way out.</summary>
        public void ShowOnlySkip()
        {
            spawn.gameObject.SetActive(false);
            weapon.gameObject.SetActive(false);
            foreach (var b in GetComponentsInChildren<Button>()) b.GetComponentInChildren<TMPro.TMP_Text>().text = "SKIP";
            foreach (var t in GetComponentsInChildren<TMPro.TMP_Text>()) if (t.text.StartsWith("TRAINING")) t.text = "TUTORIAL";
        }

        public void SetEnemyAlive(bool alive)
        {
            if (spawn != null) spawn.interactable = !alive;
            if (weapon != null) weapon.interactable = !alive;
        }
    }
}
