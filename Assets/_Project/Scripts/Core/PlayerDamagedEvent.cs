using UnityEngine;

namespace Project.Core
{
    public readonly struct PlayerDamagedEvent : IGameEvent
    {
        public readonly float Amount;
        public readonly float ResultingHealth;
        /// <summary>Hasarin geldigi yer biliniyorsa true (yon gostergesi icin).</summary>
        public readonly bool HasSource;
        public readonly Vector3 SourcePosition;

        public PlayerDamagedEvent(float amount, float resultingHealth)
        {
            Amount = amount;
            ResultingHealth = resultingHealth;
            HasSource = false;
            SourcePosition = Vector3.zero;
        }

        public PlayerDamagedEvent(float amount, float resultingHealth, Vector3 sourcePosition)
        {
            Amount = amount;
            ResultingHealth = resultingHealth;
            HasSource = true;
            SourcePosition = sourcePosition;
        }
    }
}
