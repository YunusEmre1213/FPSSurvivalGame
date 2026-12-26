using UnityEngine;
using Project.Core;
using Project.Data;
using Project.Systems;
using Project.Gameplay.Player;
using Project.Gameplay.Enemies;

namespace Project.Gameplay.Weapons
{
    public enum FireMode
    {
        SemiAuto,
        Automatic
    }
    public class WeaponController : MonoBehaviour
    {
        [Header("Bagimliliklar")]
        [SerializeField] private Camera fireCamera;
        [Tooltip("Kameraya bagli, silah modelinin yerlestirilecegi bos transform.")]
        [SerializeField] private Transform weaponSocket;
        [Tooltip("Silah takiliyken kol/el pozunu yoneten controller.")]
        [SerializeField] private HeldWeaponArmPose handPoseController;

        [Header("Silah verisi")]
        [SerializeField] private WeaponBaseData baseWeapon;
        [SerializeField] private WeaponPartData barrel;
        [SerializeField] private WeaponPartData magazine;
        [SerializeField] private WeaponPartData stock;

        [Header("Mermi")]
        [Tooltip("Envanterde tutulan mermi esyasi - dolum bu ItemData'dan cekilir.")]
        [SerializeField] private ResourceData ammoItem;

        [Header("Ates modu")]
        [SerializeField] private FireMode fireMode = FireMode.SemiAuto;
        [SerializeField] private float maxRange = 100f;
        [Tooltip("Her atisin yaydigi gurultu yaricapi - bu mesafedeki dusmanlar seni gormeseler bile duyup arastirmaya gelir.")]
        [SerializeField] private float gunshotNoiseRadius = 25f;

        [Header("Ses")]
        [SerializeField] private AudioSource weaponAudioSource;
        [SerializeField] private AudioClip fireSound;
        [Tooltip("Sarjor bosken tetige basinca calinan 'tik' sesi.")]
        [SerializeField] private AudioClip emptySound;
        [SerializeField] private AudioClip reloadSound;

        [Header("Geri tepme (recoil) animasyonu")]
        [Tooltip("Her atista modelin ani olarak kaydigi yerel konum (genelde geriye, -Z).")]
        [SerializeField] private Vector3 recoilKickPosition = new Vector3(0f, 0f, -0.06f);
        [Tooltip("Her atista modelin ani olarak dondugu aci (genelde yukari, negatif X = namlu yukari kalkar).")]
        [SerializeField] private Vector3 recoilKickRotation = new Vector3(-6f, 0f, 0f);
        [Tooltip("Tekme sonrasi normale donme hizi - buyuk deger = hizli toparlanma.")]
        [SerializeField] private float recoilRecoverySpeed = 10f;

        [Header("Hareket sallanmasi (weapon bob)")]
        [SerializeField] private float walkBobSpeed = 8f;
        [SerializeField] private float walkBobAmplitude = 0.015f;
        [SerializeField] private float sprintBobSpeed = 13f;
        [SerializeField] private float sprintBobAmplitude = 0.03f;
        [Tooltip("Baslama/durma gecisinin yumusakligi - buyuk deger = daha ani gecis.")]
        [SerializeField] private float bobBlendSpeed = 6f;

        [Header("Gorsel efektler")]
        [Tooltip("Silah modelinin Animator Controller'indaki tetikleyici (Trigger) parametre adi.")]
        [SerializeField] private string fireAnimationTrigger = "Fire";
        [Tooltip("Doldurma animasyonunu tetikleyen Trigger parametre adi - yoksa bos birak.")]
        [SerializeField] private string reloadAnimationTrigger = "Reload";
        [SerializeField] private GameObject muzzleFlashPrefab;
        [Tooltip("Silah modelinin ICINDE, namlu ucuna yakin bos objenin ADI - her yeni model kopyasinda bu isimle aranir, sabit referans TUTULMAZ.")]
        [SerializeField] private string muzzlePointName = "MuzzlePoint";

        [Header("Sarjor dusurme efekti")]
        [Tooltip("Doldururken yere dusen, fizige tabi eski sarjor prefabi (paketteki 'Magazine' prefabi).")]
        [SerializeField] private GameObject magazineDropPrefab;
        [Tooltip("Sarjorun dusecegi baslangic noktasinin ADI - silah modeli icinde, sarjor yuvasina yakin bos bir obje olmali.")]
        [SerializeField] private string magazinePointName = "MagazinePoint";
        [SerializeField] private float magazineDropForce = 1.5f;
        [SerializeField] private float magazineDespawnDelay = 3f;

        [Header("Doldurma - prosedurel egilme animasyonu")]
        [Tooltip("Hazir bir Animator state'i olmasa bile calisir - silah bu sure boyunca asagi/yana egilip geri kalkar.")]
        [SerializeField] private float reloadTiltDuration = 0.9f;
        [SerializeField] private Vector3 reloadTiltPosition = new Vector3(-0.08f, -0.15f, 0f);
        [SerializeField] private Vector3 reloadTiltRotation = new Vector3(25f, 0f, -18f);

        [Header("Vurus hissi")]
        [Tooltip("Her atista kameranin yukari tekmelenmesi (derece). Kamera kendiliginden geri doner, nisan kaymaz.")]
        [SerializeField] private float cameraKickPitch = 1.8f;
        [Tooltip("Her atista rastgele yana tekme (derece, +/-).")]
        [SerializeField] private float cameraKickYaw = 0.45f;
        [Tooltip("Kursunun vurdugu canliyi geri iten kuvvet (fizikli nesneler icin).")]
        [SerializeField] private float impactForce = 4f;

        private IInputProvider _input;
        private WeaponAssembly _assembly;
        private IFireStrategy _fireStrategy;
        private WeaponStats _stats;
        private int _currentMagazineAmmo;
        private GameObject _weaponModelInstance;
        private bool _animationDriven;
        private Vector3 _recoilPosOffset;
        private Vector3 _recoilRotOffset;
        private Animator _weaponAnimator;
        private Transform _muzzlePoint;
        private Transform _magazinePoint;
        private float _bobTimer;
        private float _bobAmplitude;
        private Vector3 _bobOffset;
        private float _reloadTimer;
        private Vector3 _reloadPosOffset;
        private Vector3 _reloadRotOffset;
        private bool _isEquipped = true;
        private HitFeedback _feedback;
        private FirstPersonController _look;
        private ViewmodelMotion _viewmodel;
        private float _reloadBusy;
        private const float ReloadBusyTime = 1.8f;   // Pistol_Reload klibinin suresi

        /// <summary>Nisan aliniyor mu (silah elde, sag tik basili, sarjor degismiyor).</summary>
        public bool IsAiming { get; private set; }

        private void Awake()
        {
            _assembly = new WeaponAssembly(baseWeapon);
            _assembly.EquipPart(barrel);
            _assembly.EquipPart(magazine);
            _assembly.EquipPart(stock);
            _stats = _assembly.CalculateStats();

            _fireStrategy = fireMode == FireMode.SemiAuto
                ? new SemiAutoFireStrategy()
                : new AutoFireStrategy();

            _currentMagazineAmmo = 0;

            SpawnWeaponModel();

            _feedback = GetComponent<HitFeedback>();
            if (_feedback == null) _feedback = gameObject.AddComponent<HitFeedback>();
            _look = GetComponentInParent<FirstPersonController>();
            if (_look == null && fireCamera != null) _look = fireCamera.GetComponentInParent<FirstPersonController>();

            Debug.Log($"[WeaponController] {baseWeapon.weaponName} hazir ({fireMode}) -> {_stats}");
        }

        private void Start()
        {
            _input = ActiveInput.Provider;
            if (_input == null)
            {
                Debug.LogError("[WeaponController] ActiveInput.Provider hala null - sahnede InputSourceSelector var mi kontrol et.");
            }

            EventBus.Publish(new AmmoChangedEvent(_currentMagazineAmmo, _stats.AmmoCapacity));
        }

        private void Update()
        {
            if (_input == null) return;

            UpdateAim();
            if (_isEquipped && !HandsOnObstacle)
            {
                if (_input.ReloadPressedThisFrame)
                {
                    TryReload();
                }

                bool shouldFire = _fireStrategy.TryFire(_input.FireHeld, _input.FirePressedThisFrame, _stats.FireRate);
                if (shouldFire)
                {
                    AttemptFire();
                }
            }

            UpdateRecoilRecovery();
            UpdateWeaponBob();
            UpdateReloadTilt();
            ApplyWeaponTransform();
        }
        /// <summary>Engelden atlarken eller mesgul: ates, sarjor ve nisan yok.</summary>
        private bool HandsOnObstacle => _look != null && _look.IsVaulting;

        private void UpdateAim()
        {
            _reloadBusy -= Time.deltaTime;
            IsAiming = _isEquipped && _input.AimHeld && _reloadBusy <= 0f && !HandsOnObstacle;
            if (_look != null) _look.Aiming = IsAiming;
            HeldItemAnimator.Active?.SetAim(IsAiming);
        }

        public void SetEquipped(bool equipped)
        {
            _isEquipped = equipped;
            if (_weaponModelInstance != null)
            {
                _weaponModelInstance.SetActive(equipped);
            }
        }
        public void ApplyAssembly(WeaponPartData barrelPart, WeaponPartData magazinePart,
            WeaponPartData stockPart, WeaponPartData sightPart)
        {
            _assembly = new WeaponAssembly(baseWeapon);
            if (barrelPart != null) _assembly.EquipPart(barrelPart);
            if (magazinePart != null) _assembly.EquipPart(magazinePart);
            if (stockPart != null) _assembly.EquipPart(stockPart);
            if (sightPart != null) _assembly.EquipPart(sightPart);

            _stats = _assembly.CalculateStats();
            _currentMagazineAmmo = Mathf.Min(_currentMagazineAmmo, _stats.AmmoCapacity);

            EventBus.Publish(new AmmoChangedEvent(_currentMagazineAmmo, _stats.AmmoCapacity));
            Debug.Log($"[WeaponController] Yeni kurulum uygulandi -> {_stats}");
        }
        public WeaponPartData GetEquippedPart(WeaponPartType slot)
        {
            return _assembly?.GetEquippedPart(slot);
        }
        private void SpawnWeaponModel()
        {
            if (weaponSocket == null || baseWeapon.weaponModelPrefab == null) return;

            if (_weaponModelInstance != null)
            {
                Destroy(_weaponModelInstance);
            }

            _weaponModelInstance = Instantiate(baseWeapon.weaponModelPrefab, weaponSocket);
            bool gripAligned = HeldItemGrip.Apply(_weaponModelInstance, weaponSocket);
            // Model elin icine oturtulduysa butun hareket (geri tepme, sarjor, yurume) kol animasyonundan gelir.
            // Not: Bu Awake'te calisir; HeldItemAnimator.Active burada henuz atanmamis olabilir, ona bakma.
            _animationDriven = gripAligned;
            _weaponModelInstance.transform.localPosition = baseWeapon.modelPositionOffset;
            _weaponModelInstance.transform.localRotation = Quaternion.Euler(baseWeapon.modelRotationOffset);

            _weaponAnimator = _weaponModelInstance.GetComponentInChildren<Animator>();

            _muzzlePoint = FindDeepChild(_weaponModelInstance.transform, muzzlePointName);
            if (_muzzlePoint == null)
            {
                Debug.LogWarning($"[WeaponController] Model icinde '{muzzlePointName}' adinda bir obje bulunamadi - namlu alevi calismayacak.");
            }

            _magazinePoint = FindDeepChild(_weaponModelInstance.transform, magazinePointName);
            if (_magazinePoint == null)
            {
                Debug.LogWarning($"[WeaponController] Model icinde '{magazinePointName}' adinda bir obje bulunamadi - sarjor dusurme efekti calismayacak.");
            }

            // Blender'dan gelen modellerde nokta yonleri eksen donusumune bagli; isaretlerden yeniden kur:
            // namlu noktasi +Z = atis yonu, sarjor noktasi +Y = kabza ekseni (yukari).
            if (gripAligned)
            {
                var barrelRear = FindDeepChild(_weaponModelInstance.transform, "BarrelRear");
                var gripPoint = FindDeepChild(_weaponModelInstance.transform, HeldItemGrip.GripPointName);
                var gripAxis = FindDeepChild(_weaponModelInstance.transform, HeldItemGrip.GripAxisName);
                if (barrelRear != null && gripPoint != null && gripAxis != null)
                {
                    Vector3 up = gripAxis.position - gripPoint.position;
                    if (_muzzlePoint != null)
                        _muzzlePoint.rotation = Quaternion.LookRotation(_muzzlePoint.position - barrelRear.position, up);
                    if (_magazinePoint != null && _muzzlePoint != null)
                        _magazinePoint.rotation = Quaternion.LookRotation(_muzzlePoint.position - barrelRear.position, up);
                }
            }
        }
        private Transform FindDeepChild(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;

                var found = FindDeepChild(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private void TryReload()
        {
            int needed = _stats.AmmoCapacity - _currentMagazineAmmo;
            if (needed <= 0)
            {
                Debug.Log("[WeaponController] Sarjor zaten dolu.");
                return;
            }

            var inventory = ServiceLocator.Instance.Get<IItemInventoryService>();
            int removed = inventory.RemoveItem(ammoItem, needed);

            if (removed <= 0)
            {
                Debug.Log("[WeaponController] Envanterde mermi yok - once mermi bulman gerekiyor.");
                return;
            }

            _currentMagazineAmmo += removed;
            EventBus.Publish(new AmmoChangedEvent(_currentMagazineAmmo, _stats.AmmoCapacity));
            PlaySound(reloadSound);
            PlayReloadAnimation();
            _reloadBusy = ReloadBusyTime;
            UpdateAim();   // sarjor klibi nisan pozundan degil, normal pozdan baslar
            HeldItemAnimator.Active?.Reload();
            DropMagazine();
            _reloadTimer = reloadTiltDuration;
            Debug.Log($"[WeaponController] Doldurma: +{removed} mermi, sarjor: {_currentMagazineAmmo}/{_stats.AmmoCapacity}");
        }

        private void AttemptFire()
        {
            if (_currentMagazineAmmo <= 0)
            {
                Debug.Log("[WeaponController] *tik* - sarjor bos, R ile doldur.");
                PlaySound(emptySound);
                return;
            }

            _currentMagazineAmmo--;
            EventBus.Publish(new AmmoChangedEvent(_currentMagazineAmmo, _stats.AmmoCapacity));
            EventBus.Publish(new NoiseEvent(transform.position, gunshotNoiseRadius));
            PlaySound(fireSound);
            ApplyRecoilKick();
            PlayFireAnimation();
            handPoseController?.TriggerFire();
            HeldItemAnimator.Active?.Fire();
            if (_viewmodel == null && HeldItemAnimator.Active != null) _viewmodel = HeldItemAnimator.Active.GetComponent<ViewmodelMotion>();
            _viewmodel?.OnFire(IsAiming);
            SpawnMuzzleFlash();
            _feedback?.OnFire(_muzzlePoint, fireCamera);
            _look?.AddRecoil(cameraKickPitch * Random.Range(0.85f, 1.15f), Random.Range(-cameraKickYaw, cameraKickYaw));

            if (Random.value < _stats.MalfunctionChance)
            {
                Debug.Log("[WeaponController] ARIZA! Silah sikisti, atis iptal.");
                return;
            }

            var origin = fireCamera.transform.position;
            var direction = fireCamera.transform.forward;

            // Tetikleyici hacimler (bekci bolgeleri, etkilesim alanlari) kursunu yutmasin.
            if (Physics.Raycast(origin, direction, out var hit, maxRange, ~0, QueryTriggerInteraction.Ignore))
            {
                var damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null)
                {
                    var health = damageable as IHealthState;
                    bool wasDead = health != null && health.IsDead;
                    var enemy = damageable as EnemyController;
                    if (enemy != null && wasDead)
                    {
                        // Yerdeki ceset: hasar yok, govde kursunla sarsilir.
                        enemy.PushCorpse(hit.point, direction);
                        _feedback?.OnHit(hit.point, hit.normal, direction, true, false, false);
                        return;
                    }
                    // Bolgesel isabet: kafa 2.5x, kol/bacak daha az; bacak topallatir.
                    HitRegion region = enemy != null ? enemy.GetHitRegion(origin, direction) : HitRegion.Torso;
                    bool headshot = region == HitRegion.Head;
                    float dmg = _stats.Damage * (enemy != null ? enemy.DamageMultiplier(region) : 1f);
                    if (enemy != null) enemy.TakeHit(dmg, region, hit.point, direction);
                    else damageable.TakeDamage(dmg);
                    bool killed = !wasDead && health != null && health.IsDead;
                    bool flesh = !(damageable is TestDummy);

                    var reaction = hit.collider.GetComponentInParent<HitReaction>();
                    reaction?.React(direction, killed, region);
                    _feedback?.OnHit(hit.point, hit.normal, direction, flesh, !wasDead, killed, headshot);
                    Debug.Log($"[WeaponController] Vurdu: {hit.collider.name} - {dmg} hasar{(enemy != null ? $" ({region})" : "")}{(killed ? " (oldu)" : "")}");
                }
                else
                {
                    // Yerdeki konserve/su/mermi kutusu kursunla savrulur.
                    if (hit.rigidbody != null && hit.rigidbody.TryGetComponent<Project.Gameplay.Items.PickupPhysics>(out var loose))
                        loose.Shoot(hit.point, direction, impactForce);
                    else if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                        hit.rigidbody.AddForceAtPosition(direction * impactForce, hit.point, ForceMode.Impulse);
                    _feedback?.OnHit(hit.point, hit.normal, direction, false, false, false);
                    Debug.Log($"[WeaponController] Isabet ama hasar alamaz: {hit.collider.name}");
                }
            }
            else
            {
                Debug.Log("[WeaponController] Iskalandi (hicbir seye isabet etmedi)");
            }
        }

        private void PlaySound(AudioClip clip)
        {
            if (weaponAudioSource != null && clip != null)
            {
                weaponAudioSource.PlayOneShot(clip);
            }
        }
        private void ApplyRecoilKick()
        {
            _recoilPosOffset += recoilKickPosition;
            _recoilRotOffset += recoilKickRotation;
        }

        private void UpdateRecoilRecovery()
        {
            _recoilPosOffset = Vector3.Lerp(_recoilPosOffset, Vector3.zero, recoilRecoverySpeed * Time.deltaTime);
            _recoilRotOffset = Vector3.Lerp(_recoilRotOffset, Vector3.zero, recoilRecoverySpeed * Time.deltaTime);
        }
        private void UpdateWeaponBob()
        {
            bool isMoving = _input.MoveInput.sqrMagnitude > 0.01f;
            bool isSprinting = isMoving && _input.SprintHeld;

            float targetSpeed = isSprinting ? sprintBobSpeed : walkBobSpeed;
            float targetAmplitude = isMoving ? (isSprinting ? sprintBobAmplitude : walkBobAmplitude) : 0f;

            _bobAmplitude = Mathf.Lerp(_bobAmplitude, targetAmplitude, bobBlendSpeed * Time.deltaTime);

            if (isMoving)
            {
                _bobTimer += Time.deltaTime * targetSpeed;
            }

            _bobOffset = new Vector3(
                Mathf.Sin(_bobTimer) * _bobAmplitude,
                Mathf.Sin(_bobTimer * 2f) * _bobAmplitude * 0.5f,
                0f);
        }
        private void ApplyWeaponTransform()
        {
            if (_weaponModelInstance == null) return;

            if (_animationDriven)
            {
                // Silah ele kilitli: geri tepme, sarjor ve yurume/kosma sallanmasi kol animasyonunda.
                // Burada ekstra kaydirma yapilirsa silah elden kopar.
                _weaponModelInstance.transform.localPosition = baseWeapon.modelPositionOffset;
                _weaponModelInstance.transform.localRotation = Quaternion.Euler(baseWeapon.modelRotationOffset);
                return;
            }

            _weaponModelInstance.transform.localPosition = baseWeapon.modelPositionOffset + _recoilPosOffset + _bobOffset + _reloadPosOffset;
            _weaponModelInstance.transform.localRotation = Quaternion.Euler(baseWeapon.modelRotationOffset + _recoilRotOffset + _reloadRotOffset);
        }

        private void PlayFireAnimation()
        {
            if (_weaponAnimator != null)
            {
                _weaponAnimator.SetTrigger(fireAnimationTrigger);
            }
        }

        private void SpawnMuzzleFlash()
        {
            if (muzzleFlashPrefab == null || _muzzlePoint == null) return;

            var flash = Instantiate(muzzleFlashPrefab, _muzzlePoint.position, _muzzlePoint.rotation, _muzzlePoint);
            Destroy(flash, 0.2f);
        }
        private void PlayReloadAnimation()
        {
            if (_weaponAnimator == null || string.IsNullOrEmpty(reloadAnimationTrigger)) return;

            foreach (var param in _weaponAnimator.parameters)
            {
                if (param.type == AnimatorControllerParameterType.Trigger && param.name == reloadAnimationTrigger)
                {
                    _weaponAnimator.SetTrigger(reloadAnimationTrigger);
                    return;
                }
            }
        }
        private void UpdateReloadTilt()
        {
            if (_reloadTimer > 0f)
            {
                _reloadTimer -= Time.deltaTime;
                float t = Mathf.Clamp01(_reloadTimer / reloadTiltDuration); // 1 -> 0
                float curve = Mathf.Sin(t * Mathf.PI); // 0 -> 1 -> 0

                _reloadPosOffset = reloadTiltPosition * curve;
                _reloadRotOffset = reloadTiltRotation * curve;
            }
            else
            {
                _reloadPosOffset = Vector3.zero;
                _reloadRotOffset = Vector3.zero;
            }
        }
        private void DropMagazine()
        {
            if (magazineDropPrefab == null || _magazinePoint == null) return;

            var magazineInstance = Instantiate(magazineDropPrefab, FPArmsRig.TrueScalePoint(_magazinePoint.position), _magazinePoint.rotation);

            var rb = magazineInstance.GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = magazineInstance.AddComponent<Rigidbody>();
            }

            var pushDirection = -_magazinePoint.up + Random.insideUnitSphere * 0.3f;
            rb.AddForce(pushDirection * magazineDropForce, ForceMode.Impulse);
            rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.Impulse);

            Destroy(magazineInstance, magazineDespawnDelay);
        }
    }
}