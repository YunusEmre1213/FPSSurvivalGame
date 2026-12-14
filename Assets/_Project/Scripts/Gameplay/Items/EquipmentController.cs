using Project.Core;
using Project.Data;
using Project.Gameplay.Player;
using Project.Gameplay.Tools;
using Project.Gameplay.Weapons;
using Project.Systems;
using UnityEngine;

namespace Project.Gameplay.Items
{
    public class EquipmentController : MonoBehaviour
    {
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private FlashlightController flashlightController;
        [Header("Balta")]
        [Tooltip("Envanterde bu esyadan en az 1 tane olmadan balta equip edilemez.")]
        [SerializeField] private AxeData axeItem;
        [SerializeField] private AxeController axeController;
        [Header("Kova")]
        [Tooltip("Envanterde bu esyadan en az 1 tane olmadan kova equip edilemez.")]
        [SerializeField] private BucketData bucketItem;
        [SerializeField] private BucketController bucketController;

        [Header("Animasyon - Esyaya Ozel Durus")]
        [Tooltip("Govdeyi gosteren karakter modelinin Animator component'i.")]
        [SerializeField] private Animator animator;
        [Tooltip("Varsayilan Animator Controller - Fener ve Kova icin kullanilir.")]
        [SerializeField] private RuntimeAnimatorController defaultAnimatorController;
        [Tooltip("Tabanca elde oldugunda kullanilacak Override Controller.")]
        [SerializeField] private AnimatorOverrideController pistolAnimatorController;
        [Tooltip("Balta elde oldugunda kullanilacak Override Controller.")]
        [SerializeField] private AnimatorOverrideController axeAnimatorController;

        private enum EquippedItem { Weapon, Flashlight, Axe, Bucket }
        private EquippedItem _current = EquippedItem.Weapon;
        private IInputProvider _input;

        private void Start()
        {
            _input = ActiveInput.Provider;
            ApplyEquipped();
        }

        private void Update()
        {
            if (_input == null) return;

            // Eller baska bir eylemle (or. sigara) mesgulken esya tuslari o eylemi bitirmeyi ister.
            if (_handsBusy)
            {
                if (_input.EquipWeaponPressedThisFrame || _input.EquipFlashlightPressedThisFrame ||
                    _input.EquipAxePressedThisFrame || _input.EquipBucketPressedThisFrame)
                {
                    HandsActionInterrupted?.Invoke();
                }
                return;
            }

            if (_input.EquipWeaponPressedThisFrame && _current != EquippedItem.Weapon)
            {
                RequestEquip(EquippedItem.Weapon);
            }
            else if (_input.EquipFlashlightPressedThisFrame && _current != EquippedItem.Flashlight)
            {
                RequestEquip(EquippedItem.Flashlight);
            }
            else if (_input.EquipAxePressedThisFrame && _current != EquippedItem.Axe)
            {
                TryEquipAxe();
            }
            else if (_input.EquipBucketPressedThisFrame && _current != EquippedItem.Bucket)
            {
                TryEquipBucket();
            }
        }

        private Coroutine _switchRoutine;
        private bool _handsBusy;

        /// <summary>Eller mesgulken bir esya tusuna basilirsa tetiklenir (eylem kendini bitirmeli).</summary>
        public event System.Action HandsActionInterrupted;
        public bool HandsBusy => _handsBusy;

        /// <summary>
        /// Eldeki esyayi indirip gizler; eller baska bir eylem (sigara vb.) icin serbest kalir.
        /// Doner deger: indirme animasyonunun suresi (bu kadar bekledikten sonra eylem baslamali). -1 = baslatilamaz.
        /// </summary>
        public float BeginHandsAction()
        {
            if (_handsBusy || _switchRoutine != null) return -1f;
            _handsBusy = true;
            var held = HeldItemAnimator.Active;
            float delay = 0f;
            if (held != null)
            {
                held.Unequip();
                delay = held.UnequipDuration;
            }
            StartCoroutine(HideAfter(delay));
            return delay;
        }

        private System.Collections.IEnumerator HideAfter(float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            weaponController.SetEquipped(false);
            flashlightController.SetEquipped(false);
            axeController.SetEquipped(false);
            bucketController.SetEquipped(false);
            HeldItemAnimator.Active?.SetItem(HeldItemAnimator.Item.None);
        }

        /// <summary>Eylem bitti: onceki esyayi yeniden cek.</summary>
        public void EndHandsAction()
        {
            if (!_handsBusy) return;
            _handsBusy = false;
            ApplyEquipped();
        }

        /// <summary>
        /// Esya degistirir. FP kol animasyonlari kuruluysa once eldeki esya indirilir (Unequip),
        /// indirme bitince model degisir ve yeni esya cekilir (Equip). Esya hicbir zaman aniden kaybolmaz.
        /// </summary>
        private void RequestEquip(EquippedItem next)
        {
            if (_switchRoutine != null || next == _current) return;
            var held = HeldItemAnimator.Active;
            if (held == null)
            {
                _current = next;
                ApplyEquipped();
                return;
            }
            _switchRoutine = StartCoroutine(SwitchRoutine(held, next));
        }

        private System.Collections.IEnumerator SwitchRoutine(HeldItemAnimator held, EquippedItem next)
        {
            held.Unequip();
            yield return new WaitForSeconds(held.UnequipDuration);
            _current = next;
            ApplyEquipped();
            _switchRoutine = null;
        }

        private void TryEquipAxe()
        {
            if (axeItem == null)
            {
                Debug.LogWarning("[EquipmentController] axeItem atanmamis - Inspector'dan AxeData surukle.");
                return;
            }

            var inventory = ServiceLocator.Instance.Get<IItemInventoryService>();
            if (inventory.GetItemCount(axeItem) <= 0)
            {
                Debug.Log("[EquipmentController] Balta yok - once bir balta bulman gerekiyor.");
                return;
            }

            RequestEquip(EquippedItem.Axe);
        }

        private void TryEquipBucket()
        {
            if (bucketItem == null)
            {
                Debug.LogWarning("[EquipmentController] bucketItem atanmamis - Inspector'dan BucketData surukle.");
                return;
            }

            var inventory = ServiceLocator.Instance.Get<IItemInventoryService>();
            if (inventory.GetItemCount(bucketItem) <= 0)
            {
                Debug.Log("[EquipmentController] Kova yok - once bir kova bulman gerekiyor.");
                return;
            }

            RequestEquip(EquippedItem.Bucket);
        }

        public bool TryFillEquippedBucket()
        {
            if (_current != EquippedItem.Bucket || bucketController == null) return false;
            return bucketController.TryFill();
        }

        public bool HasFullBucketEquipped()
        {
            return _current == EquippedItem.Bucket && bucketController != null && bucketController.IsFull;
        }

        public bool IsBucketEquipped()
        {
            return _current == EquippedItem.Bucket;
        }

        public void HideEquippedBucketForBoiling()
        {
            if (bucketController != null) bucketController.HideForBoiling();
        }

        public void ShowEquippedBucketAfterBoiling()
        {
            if (bucketController != null) bucketController.ShowAfterBoiling();
        }

        public void EmptyEquippedBucket()
        {
            if (bucketController != null) bucketController.Empty();
        }

        private void ApplyEquipped()
        {
            weaponController.SetEquipped(_current == EquippedItem.Weapon);
            flashlightController.SetEquipped(_current == EquippedItem.Flashlight);
            axeController.SetEquipped(_current == EquippedItem.Axe);
            bucketController.SetEquipped(_current == EquippedItem.Bucket);
            UpdateAnimatorController();
            Debug.Log($"[EquipmentController] Elde: {_current}");
        }

        private void UpdateAnimatorController()
        {
            // Blender kol animasyonlari kuruluysa controller degistirmeden sadece eldeki esyayi bildir.
            var held = HeldItemAnimator.Active;
            if (held != null)
            {
                switch (_current)
                {
                    case EquippedItem.Weapon: held.SetItem(HeldItemAnimator.Item.Pistol); break;
                    case EquippedItem.Axe: held.SetItem(HeldItemAnimator.Item.Axe); break;
                    case EquippedItem.Flashlight: held.SetItem(HeldItemAnimator.Item.Flashlight); break;
                    case EquippedItem.Bucket: held.SetItem(HeldItemAnimator.Item.Bucket); break;
                }
                return;
            }

            if (animator == null) return;

            switch (_current)
            {
                case EquippedItem.Axe:
                    animator.runtimeAnimatorController = axeAnimatorController != null ? axeAnimatorController : defaultAnimatorController;
                    break;
                default:
                    animator.runtimeAnimatorController = defaultAnimatorController;
                    break;
            }
        }
    }
}