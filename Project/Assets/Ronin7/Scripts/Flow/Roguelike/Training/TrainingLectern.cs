using UnityEngine;
using UnityEngine.UI;

namespace Ronin7.Flow
{
    /// <summary>P11-03 (A17.6): the Training lectern's button state. Button clicks and the spawner's alive event are wired
    /// by the scene builder (Flow and World can't see each other). SPAWN and WEAPON are only usable while no enemy is alive.</summary>
    public class TrainingLectern : MonoBehaviour
    {
        [SerializeField] private Button spawn, weapon;

        public void SetEnemyAlive(bool alive)
        {
            if (spawn != null) spawn.interactable = !alive;
            if (weapon != null) weapon.interactable = !alive;
        }
    }
}
