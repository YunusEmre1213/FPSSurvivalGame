using UnityEngine;

namespace Project.Gameplay.Player
{
    public class PlayerStamina : MonoBehaviour
    {
        [Header("Stamina")]
        [SerializeField] private float maxStamina = 100f;
        [Tooltip("Kosarken saniyede harcanan. 16 = tam depo yaklasik 6 saniye (40 m).")]
        [SerializeField] private float sprintDrain = 16f;
        [SerializeField] private float regenRate = 15f;
        [Tooltip("Son harcamadan sonra dolmaya baslamadan once beklenen sure (saniye).")]
        [SerializeField] private float regenDelay = 1.2f;
        [Tooltip("Tamamen tukenince bekleme suresi (saniye).")]
        [SerializeField] private float exhaustedRegenDelay = 2f;
        [Tooltip("Ziplamanin bedeli.")]
        [SerializeField] private float jumpCost = 12f;
        [Tooltip("Tukendikten sonra bu degere ulasmadan kosu tekrar baslamaz.")]
        [SerializeField] private float resumeSprintAt = 30f;

        public float CurrentStamina { get; private set; }
        public float MaxStamina => maxStamina;
        public bool IsSprinting { get; private set; }
        /// <summary>Tukendi ve henuz yeterince toparlanmadi.</summary>
        public bool IsExhausted => _exhausted;

        private bool _exhausted;
        private float _regenWait;

        private void Awake()
        {
            CurrentStamina = maxStamina;
        }

        public bool TryDrainForSprint(float deltaTime)
        {
            IsSprinting = false;
            if (_exhausted) return false;

            Spend(sprintDrain * deltaTime);
            IsSprinting = !_exhausted;
            return IsSprinting;
        }

        /// <summary>Ziplama harcamasi. Yorgunken engellemez; false donerse ziplama daha alcak olur.</summary>
        public bool SpendJump()
        {
            bool enough = !_exhausted && CurrentStamina >= jumpCost;
            Spend(jumpCost);
            return enough;
        }

        public void Regenerate(float deltaTime)
        {
            IsSprinting = false;
            if (_regenWait > 0f) { _regenWait -= deltaTime; return; }
            CurrentStamina = Mathf.Min(maxStamina, CurrentStamina + regenRate * deltaTime);
            if (_exhausted && CurrentStamina >= resumeSprintAt) _exhausted = false;
        }

        private void Spend(float amount)
        {
            CurrentStamina = Mathf.Max(0f, CurrentStamina - amount);
            if (CurrentStamina <= 0f) _exhausted = true;
            _regenWait = _exhausted ? exhaustedRegenDelay : regenDelay;
        }
    }
}
