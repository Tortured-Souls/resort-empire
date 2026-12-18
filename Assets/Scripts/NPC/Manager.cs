using UnityEngine;

namespace ResortEmpire.NPC
{
    /// <summary>
    /// Base of every named manager (FPM-12): Receptionist, Bartender, Chef, Lifeguard and Bellhop are
    /// prefab variants that differ in their data. A manager runs the building that serves
    /// <see cref="ManagedNeed"/> and speeds up its service.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class Manager : MonoBehaviour
    {
        [SerializeField] private string displayName = "Manager";
        [Tooltip("Head shown in the staff UI.")]
        [SerializeField] private Sprite avatar;
        [Tooltip("The manager only works in a building that serves this need.")]
        [SerializeField] private NeedType managedNeed = NeedType.Rooms;
        [Tooltip("Coins to hire the manager (TUNING).")]
        [SerializeField, Min(0)] private int hirePrice = 800;
        [Tooltip("manager_multiplier: how many times faster the building serves its guests (TUNING).")]
        [SerializeField, Min(1f)] private float serviceMultiplier = 1.2f;

        /// <summary>Name shown to the player, e.g. "Chef".</summary>
        public string DisplayName => displayName;

        /// <summary>Head shown in the staff UI.</summary>
        public Sprite Avatar => avatar;

        /// <summary>Need served by the building this manager can run.</summary>
        public NeedType ManagedNeed => managedNeed;

        /// <summary>Coins to hire the manager.</summary>
        public int HirePrice => hirePrice;

        /// <summary>manager_multiplier of the fill rate; never below 1, so a manager cannot slow a building down.</summary>
        public float ServiceMultiplier => Mathf.Max(1f, serviceMultiplier);
    }
}
