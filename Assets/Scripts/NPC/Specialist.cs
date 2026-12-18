using UnityEngine;

namespace ResortEmpire.NPC
{
    /// <summary>Kind of specialist a VIP request can ask for.</summary>
    public enum SpecialistRole
    {
        Butler,
        Captain
    }

    /// <summary>
    /// Base of every specialist (FPM-13): Butler and Captain are prefab variants that differ in their
    /// data. A specialist is assigned to a building and does nothing during waves; VIP requests only
    /// require one to be hired.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class Specialist : MonoBehaviour
    {
        [SerializeField] private SpecialistRole role;
        [Tooltip("Head shown in the staff UI.")]
        [SerializeField] private Sprite avatar;
        [Tooltip("Coins to hire the specialist (TUNING).")]
        [SerializeField, Min(0)] private int hirePrice = 800;

        /// <summary>What VIP requests recognise the specialist by.</summary>
        public SpecialistRole Role => role;

        /// <summary>Name shown to the player, e.g. "Butler".</summary>
        public string DisplayName => role.ToString();

        /// <summary>Head shown in the staff UI.</summary>
        public Sprite Avatar => avatar;

        /// <summary>Coins to hire the specialist.</summary>
        public int HirePrice => hirePrice;
    }
}
