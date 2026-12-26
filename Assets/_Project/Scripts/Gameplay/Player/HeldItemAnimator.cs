using UnityEngine;

namespace Project.Gameplay.Player
{
    /// <summary>
    /// Birinci sahis kol modelinin (FP_Arms) Animator'ini surer: hangi esya elde, ates/sarjor/vurus,
    /// cekme/kaldirma (Equip/Unequip) ve yurume/kosma hizi.
    /// FP_Arms objesinde durur; kurulum: Unity menusu "Bozulma > FP Kollari Kur".
    /// </summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(Animator))]
    public class HeldItemAnimator : MonoBehaviour
    {
        public enum Item { None = 0, Pistol = 1, Axe = 2, Flashlight = 3, Bucket = 4 }

        public static HeldItemAnimator Active { get; private set; }

        [Tooltip("Yurume/kosma hizinin okunacagi govde Animator'i ('Speed' parametresi).")]
        [SerializeField] private Animator speedSource;
        [SerializeField] private float speedDamping = 0.12f;
        [Tooltip("Esyayi indirme (Unequip) klibinin suresi; esya degisimi bu kadar bekler.")]
        [SerializeField] private float unequipDuration = 0.33f;

        private static readonly int HeldItemParam = Animator.StringToHash("HeldItem");
        private static readonly int FireParam = Animator.StringToHash("ItemFire");
        private static readonly int ReloadParam = Animator.StringToHash("ItemReload");
        private static readonly int SwingParam = Animator.StringToHash("ItemSwing");
        private static readonly int UnequipParam = Animator.StringToHash("ItemUnequip");
        private static readonly int AimParam = Animator.StringToHash("Aim");
        private static readonly int SpeedParam = Animator.StringToHash("Speed");

        private static readonly int CycleParam = Animator.StringToHash("Cycle");

        private FirstPersonController _player;
        private SmokingController _smoking;
        private float _cycle, _lastPhase;
        private Animator _animator;
        private Item _current = Item.None;
        private bool _paramsChecked;
        private bool _hasParams;

        public Item Current => _current;
        /// <summary>Kol dongusu 0..1; tabancayla kosarken 0 = sag kol onde, 0.5 = sol kol onde.</summary>
        public float Cycle => _cycle;
        public float UnequipDuration => unequipDuration;
        public Animator Animator => _animator;

        /// <summary>Kol Animator'inda bir durumu dogrudan oynatir (sigara gibi esyadan bagimsiz eylemler icin).</summary>
        public bool PlayState(string stateName, float fadeSeconds = 0.12f)
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return false;
            int hash = Animator.StringToHash(stateName);
            if (!_animator.HasState(0, hash))
            {
                Debug.LogWarning($"[HeldItemAnimator] Animator'da '{stateName}' durumu yok. 'Bozulma > FP Kollari Kur' menusunu yeniden calistir.", this);
                return false;
            }
            _animator.CrossFadeInFixedTime(hash, fadeSeconds, 0);
            return true;
        }

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _player = GetComponentInParent<FirstPersonController>();
            _smoking = GetComponent<SmokingController>();
            Active = this;
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        private bool HasParams()
        {
            if (_paramsChecked) return _hasParams;
            if (_animator.runtimeAnimatorController == null) return false;
            _paramsChecked = true;
            foreach (var p in _animator.parameters)
            {
                if (p.nameHash == HeldItemParam) { _hasParams = true; break; }
            }
            if (!_hasParams)
                Debug.LogWarning("[HeldItemAnimator] Animator Controller'da 'HeldItem' parametresi yok. Menuden 'Bozulma > FP Kollari Kur' calistir.", this);
            return _hasParams;
        }

        private void Update()
        {
            if (speedSource != null && HasParams())
            {
                _animator.SetFloat(SpeedParam, speedSource.GetFloat(SpeedParam), speedDamping, Time.deltaTime);
                UpdateCycle(Time.deltaTime);
            }
        }

        /// <summary>
        /// Dur/yuru/kos kliplerinin zamani adimlardan gelir: ayak yere bastigi an kol salinimin ucundadir.
        /// Dururken klip kendi hizinda (nefes) akar.
        /// </summary>
        private void UpdateCycle(float dt)
        {
            if (_player == null) return;
            float phase = _player.StepPhase;
            if (_player.IsGrounded && _player.HorizontalSpeed > 0.3f)
            {
                _cycle += Mathf.Repeat(phase - _lastPhase, 2f) * 0.5f;
                // Yuruyuse baslarken aradaki farki ziplamadan, kisa yoldan kapat.
                float error = Mathf.Repeat(phase * 0.5f - _cycle + 0.5f, 1f) - 0.5f;
                _cycle += error * (1f - Mathf.Exp(-7f * dt));
            }
            else _cycle += dt / (_smoking != null && _smoking.IsSmoking ? 3f : 2f);   // durma klibi 2 sn, sigarali olan 3 sn
            _lastPhase = phase;
            _cycle = Mathf.Repeat(_cycle, 1f);
            _animator.SetFloat(CycleParam, _cycle);
        }

        public void SetItem(Item item)
        {
            _current = item;
            if (HasParams()) _animator.SetInteger(HeldItemParam, (int)item);
        }

        public void Unequip()
        {
            if (HasParams()) _animator.SetTrigger(UnequipParam);
        }

        private bool _aiming;

        /// <summary>Tabanca nisan pozu.</summary>
        public void SetAim(bool aiming)
        {
            if (aiming == _aiming || !HasParams()) return;
            _aiming = aiming;
            _animator.SetBool(AimParam, aiming);
        }

        public void Fire()
        {
            // Nisan pozunda ates klibi yok: tetik beklemede kalip nisandan cikinca oynardi. Tepmeyi ViewmodelMotion verir.
            if (HasParams() && !_aiming) _animator.SetTrigger(FireParam);
        }

        public void Reload()
        {
            if (HasParams()) _animator.SetTrigger(ReloadParam);
        }

        public void Swing()
        {
            if (HasParams()) _animator.SetTrigger(SwingParam);
        }
    }
}
