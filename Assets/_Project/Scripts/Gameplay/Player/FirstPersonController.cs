using UnityEngine;
using Project.Core;
using Project.Gameplay.Tools;
using Project.UI;

namespace Project.Gameplay.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Bagimliliklar")]
        [Tooltip("Kameranin dikey (pitch) dondugu nokta - oyuncunun goz hizasinda bos bir child obje.")]
        [SerializeField] private Transform cameraPivot;

        [Header("Hareket")]
        [SerializeField] private float moveSpeed = 4.5f;
        [Tooltip("Kosu hizi (m/s). Surulerin (7) ve kurdun (7.5) altinda, oncunun (5.5) ustunde.")]
        [SerializeField] private float sprintSpeed = 6.8f;
        [Tooltip("Yana giderken hiz carpani.")]
        [Range(0.3f, 1f)] [SerializeField] private float strafeSpeedFactor = 0.85f;
        [Tooltip("Geri giderken hiz carpani.")]
        [Range(0.3f, 1f)] [SerializeField] private float backwardSpeedFactor = 0.7f;
        [SerializeField] private float gravity = -18f;

        [Header("Hiz egrileri")]
        [Tooltip("Kalkis ivmesi (m/s2). 30 = yuruyus hizina 0.15 sn'de ulasir.")]
        [SerializeField] private float acceleration = 30f;
        [Tooltip("Tus birakilinca yavaslama (m/s2). 22 = yuruyusten 0.2 sn'de durur.")]
        [SerializeField] private float deceleration = 22f;
        [Tooltip("Ters yone donerken ivme carpani. Yana donuste bunun yarisi kadar etki eder.")]
        [SerializeField] private float turnBoost = 2f;
        [Tooltip("Yuruyusten tam kosuya gecis suresi (saniye).")]
        [SerializeField] private float sprintRampTime = 0.4f;
        [Tooltip("Havadayken yon degistirme gucu (1 = yerdeki gibi).")]
        [Range(0f, 1f)] [SerializeField] private float airControl = 0.4f;
        [Tooltip("Dik yokus cikarken en fazla hiz kaybi (0.18 = %18).")]
        [Range(0f, 0.5f)] [SerializeField] private float uphillSlowdown = 0.18f;

        [Header("Ziplama (Space)")]
        [SerializeField] private float jumpHeight = 1.2f;
        [Tooltip("Dayaniklilik yetmezken ziplama yuksekligi carpani.")]
        [Range(0.3f, 1f)] [SerializeField] private float tiredJumpFactor = 0.65f;
        [Tooltip("Yere inmeden bu kadar once basilan ziplama tusu inince calisir (saniye).")]
        [SerializeField] private float jumpBufferTime = 0.12f;
        [Tooltip("Kenardan dustukten sonra bu sure icinde hala ziplanabilir (saniye).")]
        [SerializeField] private float coyoteTime = 0.1f;

        [Header("Kamera hissi (hepsi ayarlardaki Sallanti ile olceklenir)")]
        [Tooltip("Yururken her adimda dikey salinim (metre).")]
        [SerializeField] private float walkBobHeight = 0.02f;
        [SerializeField] private float sprintBobHeight = 0.036f;
        [SerializeField] private float crouchBobHeight = 0.012f;
        [Tooltip("Yana salinimin dikey salinima orani.")]
        [SerializeField] private float bobSideRatio = 0.6f;
        [Tooltip("Yana giderken en fazla yatis (derece).")]
        [SerializeField] private float strafeTiltAngle = 1f;
        [Tooltip("Inis carpma hizinin kamera cokmesine etkisi.")]
        [SerializeField] private float landingDip = 1f;
        [Tooltip("Kosudan aniden durunca kameranin hafif cokmesi.")]
        [SerializeField] private float stopDipStrength = 0.7f;
        [Tooltip("Kosarken gorus acisinin genislemesi (derece).")]
        [SerializeField] private float sprintFovIncrease = 4.5f;

        [Tooltip("Nefes nefeseyken yurume saliniminin en fazla artisi (0.4 = %40).")]
        [Range(0f, 1f)] [SerializeField] private float tiredBobIncrease = 0.4f;
        [Tooltip("Nefes nefeseyken gogus inip kalkmasinin kameraya etkisi (metre).")]
        [SerializeField] private float breathSway = 0.009f;

        [Header("Egilme (Sol Ctrl basili tut / C ac-kapa)")]
        [Tooltip("Egilince karakterin boyu (metre). Ayaktaki boy CharacterController'dan okunur.")]
        [SerializeField] private float crouchHeight = 1.1f;
        [Tooltip("Egilirken hareket hizina uygulanan carpan.")]
        [Range(0.2f, 1f)]
        [SerializeField] private float crouchSpeedMultiplier = 0.5f;
        [Tooltip("Tam egilme / tam kalkma suresi (saniye).")]
        [SerializeField] private float crouchTransitionTime = 0.22f;

        [Header("Kova Tasima")]
        [Tooltip("Dolu bir kova equip edilmisken hareket hizina uygulanan carpan (1 = etkisiz, 0.6 = %40 yavas).")]
        [SerializeField] private float fullBucketSpeedMultiplier = 0.6f;

        [Header("Nisan")]
        [Tooltip("Taban (tasarim-zamani) nisan hizi. Ayarlar panelindeki Fare Hassasiyeti carpani bunun uzerine uygulanir.")]
        [SerializeField] private float lookSpeed = 3f;
        [Tooltip("Fare yumusatma suresi. 0 = dogrudan tepki. Yuksek deger daha yumusak ama gecikmeli.")]
        [SerializeField] private float lookSmoothing = 0f;
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;

        [Header("Adim sesi (zemine gore sesler PlayerFootsteps'te; buradakiler yedek)")]
        [SerializeField] private AudioSource footstepAudioSource;
        [SerializeField] private AudioClip[] footstepClips;
        [SerializeField] private AudioClip jumpSound;
        [SerializeField] private AudioClip landSound;
        [Tooltip("Bir adimda alinan yol (metre). Ses ve kamera salinimi ayni adimdan beslenir.")]
        [SerializeField] private float walkStride = 2.1f;
        [SerializeField] private float sprintStride = 2.35f;
        [SerializeField] private float crouchStride = 1.6f;
        [SerializeField] private float minAirborneTimeForLandSound = 0.15f;

        [Header("Nisan alma")]
        [Tooltip("Nisanda gorus acisi carpani (0.78 = %22 yakinlasma).")]
        [Range(0.4f, 1f)] [SerializeField] private float aimZoom = 0.78f;
        [Range(0.2f, 1f)] [SerializeField] private float aimSpeedFactor = 0.55f;
        [Tooltip("Nisana gecis suresi (saniye).")]
        [SerializeField] private float aimTime = 0.18f;
        [Tooltip("Dincken nisan titremesi (derece).")]
        [SerializeField] private float aimDriftRested = 0.3f;
        [Tooltip("Nefes nefeseyken nisan titremesi (derece).")]
        [SerializeField] private float aimDriftTired = 2.2f;

        [Header("Cevrenin etkisi")]
        [Tooltip("Bel hizasindaki suda hiz carpani.")]
        [Range(0.2f, 1f)] [SerializeField] private float waterSpeedFactor = 0.5f;
        [Tooltip("Bu yukseklige kadar dusmek zarar vermez (metre).")]
        [SerializeField] private float safeFallHeight = 3f;
        [Tooltip("Guvenli dusus hizini asan her m/s icin hasar.")]
        [SerializeField] private float fallDamagePerSpeed = 9f;
        [Tooltip("Sert dususten sonra topallama suresi (saniye).")]
        [SerializeField] private float limpDuration = 3.5f;
        [Tooltip("Can bitmek uzereyken hiz carpani.")]
        [Range(0.5f, 1f)] [SerializeField] private float injuredSpeedFactor = 0.85f;

        [Header("Koseden bakma (Q / E)")]
        [SerializeField] private float leanDistance = 0.42f;
        [SerializeField] private float leanAngle = 9f;
        [SerializeField] private float leanTime = 0.2f;

        [Header("Engelden atlama (ileri + Bosluk)")]
        [Tooltip("Bundan alcak engelde normal ziplanir (metre).")]
        [SerializeField] private float vaultMinHeight = 0.55f;
        [Tooltip("Bundan yuksek engel asilamaz (metre).")]
        [SerializeField] private float vaultMaxHeight = 1.6f;
        [SerializeField] private float vaultReach = 0.95f;

        [Header("Animasyon")]
        [Tooltip("Govdeyi gosteren karakter modelinin (Survivalist child objesi) Animator component'i.")]
        [SerializeField] private Animator animator;

        [Tooltip("Birinci sahis goruntusunde gizlenecek kafa kemigi - kendi kafanin icine girmeyi engeller. Sadece bu (local/sahip) oyuncunun kendi karakterinde calisir.")]
        [SerializeField] private Transform headBone;

        private static readonly int SpeedParam = Animator.StringToHash("Speed");
        private static readonly int JumpTrigger = Animator.StringToHash("Jump");

        private IInputProvider _input;
        private CharacterController _characterController;
        private PlayerStamina _stamina;
        private PlayerFootsteps _footsteps;
        private PlayerBreath _breath;
        private float _breathPhase;

        private float _verticalVelocity;
        private float _pitch;
        private bool _isSprinting;
        private bool _wasGrounded = true;
        private float _airborneTimer;

        // Hiz egrileri
        private Vector3 _currentMoveVelocity;   // istenen yatay hiz
        private float _speedLimit;              // yuruyus-kosu arasinda yumusak gecen ust sinir
        private float _slopeFactor = 1f;
        private Vector3 _groundNormal = Vector3.up;
        private float _jumpBufferTimer;
        private float _coyoteTimer;
        private bool _hadMoveInput;

        // Kamera hissi
        private Camera _camera;
        private float _baseFov;
        private float _sprintFov;
        private float _fovPunch;
        private float _fovPunchRecover = 14f;
        private Vector3 _pivotBase;
        private float _crouchDrop;               // egilmeyle inen mesafe (metre)
        /// <summary>Adim dongusu 0..2: 0 ve 1 = ayak yere basti (sol, sag). Kollar buna gore salinir.</summary>
        public float StepPhase => _stepPhase;
        public bool IsGrounded => _characterController.isGrounded;
        private float _stepPhase = 0.5f;         // tam sayi = ayak yere basti
        private float _bobAmount;
        private float _tilt;
        private float _dip, _dipVelocity;
        private const float DipStiffness = 180f;
        private const float DipDamping = 20f;
        private const float MaxExtraPitch = 8f;  // geri tepme + sarsinti + cokme toplami bunu asamaz
        // Kol animasyonunun yuru/kos karisimi bu hizlara gore kurulu.
        private const float AnimWalkSpeed = 4.5f;
        private const float AnimRunSpeed = 8.1f;

        private Vector2 _smoothedLookDelta;
        private Vector2 _lookDeltaSmoothRef;

        // Gorsel geri tepme: atista kamera yukari/yana tekmelenir, sonra yay gibi geri doner.
        // Nisan (_pitch) bozulmaz; tekme sadece ustune eklenen gecici bir ofsettir.
        private Vector2 _recoilOffset;   // x = pitch (derece, negatif = yukari), y = yaw
        private Vector2 _recoilVelocity;
        private const float RecoilStiffness = 260f;
        private const float RecoilDamping = 24f;

        // Sarsinti: azalan rastgele titreme (vurulma, yakin patlama).
        private float _shakeAmplitude;
        private float _shakeTimer;
        private float _shakeDuration;
        private float _shakeSeed;

        // Vurulunca kisa sendeleme: hareket hizi bir an duser.
        private float _hitSlowTimer;
        private float _hitSlowFactor = 1f;
        private const float HitSlowDuration = 0.45f;

        // Nisan ve cevre
        private float _aim;
        private float _aimSwayTime;
        private float _limpTimer;
        private float _healthFraction = 1f;
        private PlayerHealth _health;

        /// <summary>WeaponController her karede yazar.</summary>
        public bool Aiming { get; set; }
        /// <summary>0 = normal, 1 = tam nisanda.</summary>
        public float AimBlend => _aim;
        public bool IsSprinting => _isSprinting;
        /// <summary>Fareyle donus hizi (derece/sn): x sag, y yukari.</summary>
        public Vector2 LookVelocity { get; private set; }
        public Vector3 PlanarVelocity => _currentMoveVelocity;
        /// <summary>Dikey hiz; yerdeyken sifir.</summary>
        public float VerticalVelocity => _vaulting || _characterController.isGrounded ? 0f : _verticalVelocity;
        public float CameraDip => _dip;
        public bool IsLimping => _limpTimer > 0f;

        // Koseden bakma
        private float _lean;          // -1 sol, 1 sag
        private readonly RaycastHit[] _leanHits = new RaycastHit[8];

        /// <summary>-1 = tam sola, 1 = tam saga egilmis.</summary>
        public float Lean => _lean;
        /// <summary>Kameranin (kafanin) dunyadaki yeri; egilince govdeden ayrilir.</summary>
        public Vector3 HeadPosition => cameraPivot.position;

        // Engelden atlama
        private bool _vaulting;
        private ObstacleProbe.Result _vault;
        private Vector3 _vaultStart, _vaultDir;
        private float _vaultTime, _vaultDuration, _vaultTopAt, _vaultDrop, _vaultEntrySpeed, _vaultSide = 1f;

        public bool IsVaulting => _vaulting;
        /// <summary>Atlamanin ortasinda 1, basinda ve sonunda 0.</summary>
        public float VaultBlend => _vaulting ? Mathf.Sin(Mathf.Clamp01(_vaultTime / _vaultDuration) * Mathf.PI) : 0f;

        // Egilme
        private bool _crouched;
        private bool _crouchToggled;
        private float _crouchBlend;          // 0 = ayakta, 1 = tam egik
        private float _standHeight;
        private float _bodyScaleY = 1f;
        private readonly Collider[] _ceilingHits = new Collider[16];

        /// <summary>Oyuncu egik mi (ya da ustunde engel oldugu icin kalkamiyor mu).</summary>
        public bool IsCrouching => _crouched;

        /// <summary>C tusuyla ayni: egil ya da kalk. Ustte yer yoksa yer acilinca kalkar.</summary>
        public void ToggleCrouch() => _crouchToggled = !_crouchToggled;

        /// <summary>Kamera sarsintisi (derece cinsinden genlik).</summary>
        public void AddShake(float amplitude, float duration)
        {
            if (amplitude >= _shakeAmplitude * Mathf.Clamp01(_shakeTimer / Mathf.Max(0.01f, _shakeDuration)))
            {
                _shakeAmplitude = amplitude;
                _shakeDuration = duration;
                _shakeTimer = duration;
                _shakeSeed = Random.value * 100f;
            }
        }

        /// <summary>Vurulma sendelemesi: hiz bu carpanla baslayip normale doner.</summary>
        public void ApplyHitSlow(float factor)
        {
            _hitSlowFactor = Mathf.Min(_hitSlowFactor, factor);
            _hitSlowTimer = HitSlowDuration;
        }

        /// <summary>Atis aninda kameraya tekme ver. pitchUp derece cinsinden (pozitif = yukari).</summary>
        public void AddRecoil(float pitchUp, float yaw)
        {
            // Konuma degil hiza eklemek, tekmeyi tek karelik sicrama yerine kisa ve sert bir hareket yapar.
            _recoilVelocity += new Vector2(-pitchUp, yaw) * 38f;
        }

        /// <summary>Atista gorus acisini bir an daraltir. Gorus acisini tek yerden bu sinif yonetir.</summary>
        public void PunchFov(float degrees, float recoverSpeed)
        {
            _fovPunch = -degrees;
            _fovPunchRecover = recoverSpeed;
        }

        /// <summary>Yatay gercek hiz (duvara yaslaninca sifira iner).</summary>
        public float HorizontalSpeed { get; private set; }

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _stamina = GetComponent<PlayerStamina>();
            _footsteps = GetComponent<PlayerFootsteps>();
            if (_footsteps == null) _footsteps = gameObject.AddComponent<PlayerFootsteps>();
            _footsteps.Setup(footstepAudioSource, footstepClips, jumpSound, landSound);
            _breath = GetComponent<PlayerBreath>();
            if (_breath == null) _breath = gameObject.AddComponent<PlayerBreath>();

            _health = GetComponent<PlayerHealth>();
            _standHeight = _characterController.height;
            _pivotBase = cameraPivot.localPosition;
            _speedLimit = moveSpeed;
            _camera = cameraPivot.GetComponentInChildren<Camera>();
            if (_camera != null) _baseFov = _camera.fieldOfView;
            if (animator != null) _bodyScaleY = animator.transform.localScale.y;

            if (headBone != null)
            {
                headBone.localScale = Vector3.zero;
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerHealthChangedEvent>(OnHealthChanged);
            EventBus.Subscribe<PlayerRespawnedEvent>(OnRespawned);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerHealthChangedEvent>(OnHealthChanged);
            EventBus.Unsubscribe<PlayerRespawnedEvent>(OnRespawned);
        }

        private void OnHealthChanged(PlayerHealthChangedEvent evt) => _healthFraction = evt.MaxHealth > 0f ? evt.CurrentHealth / evt.MaxHealth : 1f;

        private void OnRespawned(PlayerRespawnedEvent evt)
        {
            _limpTimer = 0f;
            _verticalVelocity = 0f;   // isinlanma dusus sayilmasin
            _vaulting = false;
        }

        private void Start()
        {
            _input = ActiveInput.Provider;
            if (_input == null)
            {
                Debug.LogError("[FirstPersonController] ActiveInput.Provider hala null - sahnede InputSourceSelector var mi kontrol et.");
            }
        }

        private void Update()
        {
            if (_input == null || Time.deltaTime <= 0f) return;   // oyun duraklatilmis

            _aim = Mathf.MoveTowards(_aim, Aiming ? 1f : 0f, Time.deltaTime / Mathf.Max(0.02f, aimTime));
            HandleLook();
            if (_vaulting)
            {
                TickVault();
            }
            else
            {
                HandleCrouch();
                HandleMove();
            }
            UpdateLean();
            UpdateCamera();
        }

        // ------------------------------------------------------------------ koseden bakma

        private void UpdateLean()
        {
            float target = (_input.LeanRightHeld ? 1f : 0f) - (_input.LeanLeftHeld ? 1f : 0f);
            if (_isSprinting || _vaulting || !_characterController.isGrounded) target = 0f;

            if (target != 0f)
            {
                // Kafa duvara girmesin: yanda ne kadar yer varsa o kadar egil.
                Vector3 head = transform.TransformPoint(_pivotBase + Vector3.down * _crouchDrop);
                int n = Physics.SphereCastNonAlloc(head, 0.18f, transform.right * target, _leanHits, leanDistance, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (_leanHits[i].collider.transform.IsChildOf(transform)) continue;
                    target = Mathf.Sign(target) * Mathf.Min(Mathf.Abs(target), Mathf.Max(0f, _leanHits[i].distance - 0.02f) / leanDistance);
                }
            }
            _lean = Mathf.MoveTowards(_lean, target, Time.deltaTime / Mathf.Max(0.02f, leanTime));
        }

        // ------------------------------------------------------------------ engelden atlama

        /// <summary>Onde asilabilir bir engel varsa atlamayi baslatir; yoksa normal ziplama yapilir.</summary>
        private bool TryStartVault()
        {
            if (!_characterController.isGrounded || _input.MoveInput.y < 0.1f || BucketController.IsCarryingFullBucket) return false;
            float reach = vaultReach + HorizontalSpeed * 0.09f;   // kosarken biraz daha uzaktan
            Vector3 feet = transform.position;
            if (!ObstacleProbe.TryFind(feet, transform.forward, reach, vaultMinHeight, vaultMaxHeight,
                    _characterController.radius, _standHeight, transform, out _vault)) return false;

            bool fresh = _stamina == null || _stamina.SpendJump();
            _vaulting = true;
            _vaultStart = feet;
            _vaultDir = transform.forward;
            _vaultEntrySpeed = _currentMoveVelocity.magnitude;
            _vaultTime = 0f;
            _vaultDuration = (_vault.over ? 0.38f + 0.16f * _vault.height : 0.45f + 0.25f * _vault.height) * (fresh ? 1f : 1.35f);
            if (_vaultEntrySpeed > moveSpeed * 1.2f) _vaultDuration *= 0.85f;
            Vector3 flat = _vault.landing - feet; flat.y = 0f;
            Vector3 toTop = _vault.top - feet; toTop.y = 0f;
            _vaultTopAt = Mathf.Clamp(toTop.magnitude / Mathf.Max(0.1f, flat.magnitude), 0.35f, 0.65f);
            // Bas pencere pervazina carpmasin: bosluk azsa kamera o kadar cok alcalir.
            _vaultDrop = Mathf.Max(0.45f, _pivotBase.y + 0.2f - _vault.clearance);
            _vaultSide = -_vaultSide;
            _characterController.enabled = false;   // egri boyunca konumu biz veririz
            _isSprinting = false;
            HorizontalSpeed = 0f;
            _jumpBufferTimer = _coyoteTimer = 0f;
            _footsteps.Jump();
            return true;
        }

        private void TickVault()
        {
            _vaultTime += Time.deltaTime;
            float k = Mathf.Clamp01(_vaultTime / _vaultDuration);
            Vector3 p;
            if (_vault.over)
            {
                p = Vector3.Lerp(_vaultStart, _vault.landing, k);
                p.y = k < _vaultTopAt
                    ? Mathf.Lerp(_vaultStart.y, _vault.top.y + 0.05f, Mathf.Sin(k / _vaultTopAt * Mathf.PI * 0.5f))
                    : Mathf.Lerp(_vault.top.y + 0.05f, _vault.landing.y, 1f - Mathf.Cos((k - _vaultTopAt) / (1f - _vaultTopAt) * Mathf.PI * 0.5f));
            }
            else
            {
                // Tirmanma: once yuksel, sonra ustune gec.
                p = Vector3.Lerp(_vaultStart, _vault.landing, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, k)));
                p.y = Mathf.Lerp(_vaultStart.y, _vault.landing.y, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.75f, k)));
            }
            transform.position = p;
            if (k < 1f) return;

            _vaulting = false;
            transform.position = p + Vector3.up * _characterController.skinWidth;
            _characterController.enabled = true;
            _verticalVelocity = -1f;
            _wasGrounded = true;
            _airborneTimer = 0f;
            _currentMoveVelocity = _vaultDir * (_vaultEntrySpeed * (_vault.over ? 0.85f : 0.4f));
            _dipVelocity -= _vault.over ? 2.2f : 1.2f;
            _stepPhase = 0f;
            _footsteps.Land(_vault.over ? 4f : 3f);
        }

        private void HandleCrouch()
        {
            if (_input.CrouchTogglePressedThisFrame) ToggleCrouch();

            // Kosmaya basinca egilme kendiliginden biter.
            if (_crouchToggled && _input.SprintHeld && _input.MoveInput.sqrMagnitude > 0.01f) _crouchToggled = false;

            bool wants = _input.CrouchHeld || _crouchToggled;
            if (wants && !_crouched) _crouched = _characterController.isGrounded;   // havada egilmeye baslanmaz
            else if (!wants && _crouched) _crouched = !HasRoomToStand();

            float target = _crouched ? 1f : 0f;
            if (Mathf.Approximately(_crouchBlend, target)) return;

            _crouchBlend = Mathf.MoveTowards(_crouchBlend, target, Time.deltaTime / Mathf.Max(0.01f, crouchTransitionTime));
            float height = Mathf.Lerp(_standHeight, crouchHeight, Mathf.SmoothStep(0f, 1f, _crouchBlend));

            // Kapsul tepeden kisalir, ayaklar yerinde kalir; kamera ayni miktarda iner.
            _characterController.height = height;
            _characterController.center = new Vector3(_characterController.center.x, height * 0.5f, _characterController.center.z);
            _crouchDrop = _standHeight - height;

            // Govde modeli birinci sahista sadece golge veriyor: golge de kisalsin.
            if (animator != null)
            {
                Vector3 s = animator.transform.localScale;
                s.y = _bodyScaleY * height / _standHeight;
                animator.transform.localScale = s;
            }
        }

        /// <summary>Ayaga kalkinca basin carpacagi bir engel (tavan, masa) var mi.</summary>
        private bool HasRoomToStand()
        {
            float radius = _characterController.radius * 0.9f;
            Vector3 feet = transform.position;
            Vector3 low = feet + Vector3.up * (_characterController.height - radius);
            Vector3 high = feet + Vector3.up * (_standHeight - radius);
            int count = Physics.OverlapCapsuleNonAlloc(low, high, radius, _ceilingHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var col = _ceilingHits[i];
                if (col.transform.IsChildOf(transform)) continue;
                if (col.GetComponentInParent<IDamageable>() != null) continue;   // dibe girmis dusman kalkmayi engellemesin
                return false;
            }
            return true;
        }

        private void HandleLook()
        {
            var rawDelta = _input.LookDelta;

            _smoothedLookDelta = lookSmoothing > 0f
                ? Vector2.SmoothDamp(_smoothedLookDelta, rawDelta, ref _lookDeltaSmoothRef, lookSmoothing)
                : rawDelta;

            // Yakinlasinca fare de ayni oranda yavaslar, el aliskanligi bozulmaz.
            float effectiveLookSpeed = lookSpeed * SettingsPanelController.MouseSensitivity * Mathf.Lerp(1f, aimZoom, _aim);
            LookVelocity = _smoothedLookDelta * (effectiveLookSpeed / Time.deltaTime);

            transform.Rotate(Vector3.up, _smoothedLookDelta.x * effectiveLookSpeed);

            _pitch = Mathf.Clamp(_pitch - _smoothedLookDelta.y * effectiveLookSpeed, minPitch, maxPitch);
        }

        private void HandleMove()
        {
            float dt = Time.deltaTime;
            var moveInput = Vector2.ClampMagnitude(_input.MoveInput, 1f);
            bool isMoving = moveInput.sqrMagnitude > 0.01f;
            Vector3 direction = transform.right * moveInput.x + transform.forward * moveInput.y;

            bool wasSprinting = _isSprinting;
            float topSpeed = ResolveTopSpeed(moveInput, isMoving, dt);

            // Yuruyusten kosuya hizlanma yayilir; sinir duserken (kosuyu birakma) daha cabuk iner.
            float rampUp = (sprintSpeed - moveSpeed) / Mathf.Max(0.05f, sprintRampTime);
            float limitTarget = _isSprinting ? sprintSpeed : moveSpeed;
            _speedLimit = Mathf.MoveTowards(_speedLimit, limitTarget, (limitTarget > _speedLimit ? rampUp : deceleration * 0.5f) * dt);

            Vector3 targetVelocity = direction * (topSpeed * _speedLimit);
            float rate = deceleration;
            if (isMoving)
            {
                rate = acceleration;
                if (_currentMoveVelocity.sqrMagnitude > 0.25f)
                {
                    // Ters yone gecis: hareket yonuyle istenen yon ne kadar zitsa ivme o kadar artar.
                    float opposite = (1f - Vector3.Dot(_currentMoveVelocity.normalized, direction.normalized)) * 0.5f;
                    rate *= Mathf.Lerp(1f, turnBoost, opposite);
                }
            }

            bool isGrounded = _characterController.isGrounded;
            if (!isGrounded) rate *= airControl;
            _currentMoveVelocity = Vector3.MoveTowards(_currentMoveVelocity, targetVelocity, rate * dt);

            if (isGrounded && _hadMoveInput && !isMoving && wasSprinting && HorizontalSpeed > moveSpeed * 1.15f)
                _dipVelocity -= stopDipStrength;   // kosudan ani durus
            _hadMoveInput = isMoving;

            UpdateVertical(isGrounded, dt);
            if (_vaulting) return;   // bu karede atlama basladi

            var finalVelocity = _currentMoveVelocity;
            finalVelocity.y = _verticalVelocity;
            // Yuruyen karakter her karede yokus kadar asagi bastirilir: inerken yerden kopmaz.
            if (isGrounded && _verticalVelocity <= 0f)
                finalVelocity.y -= _currentMoveVelocity.magnitude * Mathf.Tan(_characterController.slopeLimit * Mathf.Deg2Rad);

            _groundNormal = Vector3.up;
            Vector3 before = transform.position;
            var flags = _characterController.Move(finalVelocity * dt);
            if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f) _verticalVelocity = 0f;   // tavana carpti, hemen dus

            Vector3 moved = transform.position - before; moved.y = 0f;
            HorizontalSpeed = moved.magnitude / dt;

            HandleFootsteps(isMoving);
            UpdateAnimator();
        }

        /// <summary>Yone, egilmeye, yokusa ve duruma gore hiz carpani; kosuya da burada karar verilir.</summary>
        private float ResolveTopSpeed(Vector2 moveInput, bool isMoving, float dt)
        {
            // Sadece ileri (ya da ileri-capraz) kosulur.
            bool wantsToSprint = _input.SprintHeld && isMoving && moveInput.y > 0.1f && !_crouched
                && !Aiming && WaterAudioZone.WaterDepth < 0.5f;
            _isSprinting = false;
            if (wantsToSprint && _stamina != null && _stamina.TryDrainForSprint(dt)) _isSprinting = true;
            else if (_stamina != null) _stamina.Regenerate(dt);

            float forward = isMoving ? moveInput.normalized.y : 1f;
            float factor = forward >= 0f
                ? Mathf.Lerp(strafeSpeedFactor, 1f, forward)
                : Mathf.Lerp(strafeSpeedFactor, backwardSpeedFactor, -forward);
            factor *= Mathf.Lerp(1f, crouchSpeedMultiplier, _crouchBlend);

            // Yokus yukari: egim arttikca biraz yavasla (35 derecede en fazla).
            float slope = 1f;
            if (isMoving && _characterController.isGrounded)
            {
                Vector3 dir = (transform.right * moveInput.x + transform.forward * moveInput.y).normalized;
                float climb = Mathf.Asin(Mathf.Clamp(-Vector3.Dot(_groundNormal, dir), 0f, 1f)) * Mathf.Rad2Deg;
                slope = 1f - uphillSlowdown * Mathf.Clamp01(climb / 35f);
            }
            _slopeFactor = Mathf.Lerp(_slopeFactor, slope, 1f - Mathf.Exp(-8f * dt));
            factor *= _slopeFactor;

            factor *= Mathf.Lerp(1f, aimSpeedFactor, _aim) * Mathf.Lerp(1f, 0.6f, Mathf.Abs(_lean));
            factor *= Mathf.Lerp(1f, waterSpeedFactor, Mathf.InverseLerp(0.15f, 1f, WaterAudioZone.WaterDepth));
            factor *= Mathf.Lerp(1f, injuredSpeedFactor, Mathf.InverseLerp(0.35f, 0.1f, _healthFraction));
            if (_limpTimer > 0f)
            {
                _limpTimer -= dt;
                // Bir adim saglam, bir adim aksak: hiz adimla birlikte dalgalanir, sonda normale doner.
                float limp = Mathf.Clamp01(_limpTimer / (limpDuration * 0.4f));
                float step = 0.5f + 0.5f * Mathf.Sin(_stepPhase * Mathf.PI);
                factor *= 1f - limp * Mathf.Lerp(0.5f, 0.2f, step);
            }

            if (BucketController.IsCarryingFullBucket) factor *= fullBucketSpeedMultiplier;

            if (_hitSlowTimer > 0f)
            {
                _hitSlowTimer -= dt;
                float k = 1f - Mathf.Clamp01(_hitSlowTimer / HitSlowDuration);
                factor *= Mathf.Lerp(_hitSlowFactor, 1f, k * k);
                if (_hitSlowTimer <= 0f) _hitSlowFactor = 1f;
            }
            return factor;
        }

        /// <summary>Yercekimi, inis ve ziplama (erken basma ve kenar toleransiyla).</summary>
        private void UpdateVertical(bool isGrounded, float dt)
        {
            if (isGrounded)
            {
                if (!_wasGrounded && _airborneTimer >= minAirborneTimeForLandSound)
                {
                    _footsteps.Land(-_verticalVelocity);
                    _dipVelocity -= Mathf.Min(8f, -_verticalVelocity * landingDip);
                    _stepPhase = 0f;
                    ApplyFallDamage(-_verticalVelocity);
                }
                _airborneTimer = 0f;
                _coyoteTimer = coyoteTime;
                if (_verticalVelocity < 0f) _verticalVelocity = -1f;
            }
            else
            {
                _airborneTimer += dt;
                _coyoteTimer -= dt;
            }
            _wasGrounded = isGrounded;

            _jumpBufferTimer -= dt;
            if (_input.JumpPressedThisFrame)
            {
                if (_crouched) _crouchToggled = false;   // egikken ziplama tusu once ayaga kaldirir
                else _jumpBufferTimer = jumpBufferTime;
            }

            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && !_crouched)
            {
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
                if (TryStartVault()) return;
                float height = jumpHeight * (_stamina == null || _stamina.SpendJump() ? 1f : tiredJumpFactor);
                _verticalVelocity = Mathf.Sqrt(height * -2f * gravity);
                _footsteps.Jump();
                TriggerJumpAnimation();
            }
            _verticalVelocity += gravity * dt;
        }

        private void ApplyFallDamage(float impact)
        {
            float safe = Mathf.Sqrt(2f * -gravity * safeFallHeight);
            if (impact <= safe || WaterAudioZone.WaterDepth > 0.5f) return;   // su dususu yumusatir

            _limpTimer = limpDuration;
            AddShake(Mathf.Min(4f, (impact - safe) * 0.6f), 0.35f);
            if (_health != null) _health.TakeDamage(Mathf.Round((impact - safe) * fallDamagePerSpeed));
        }

        // Uzerinde yurunen zeminin egimi (dik duvarlar sayilmaz).
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y > 0.5f) _groundNormal = hit.normal;
        }

        /// <summary>Kameraya binen her seyin toplandigi tek yer: salinim, yatis, cokme, geri tepme, sarsinti, gorus acisi.</summary>
        private void UpdateCamera()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            float motion = SettingsPanelController.CameraMotion;
            bool grounded = _characterController.isGrounded;

            // Adim salinimi: faz adimla ayni, yani kamera en alttayken adim sesi cikar.
            float bobHeight = _crouched ? crouchBobHeight
                : Mathf.Lerp(walkBobHeight, sprintBobHeight, Mathf.InverseLerp(moveSpeed, sprintSpeed, HorizontalSpeed));
            float bobTarget = grounded ? bobHeight * Mathf.Clamp01(HorizontalSpeed / (moveSpeed * (_crouched ? crouchSpeedMultiplier : 1f))) : 0f;
            float strain = _breath.Strain;
            bobTarget *= (1f + tiredBobIncrease * strain) * Mathf.Lerp(1f, 0.4f, _aim);
            _breathPhase += dt * Mathf.Lerp(3f, 5.5f, strain);
            float breathY = Mathf.Sin(_breathPhase) * breathSway * strain;
            _bobAmount = Mathf.Lerp(_bobAmount, bobTarget, 1f - Mathf.Exp(-9f * dt));
            float bobY = -Mathf.Cos(_stepPhase * Mathf.PI * 2f) * _bobAmount;
            float bobX = Mathf.Sin(_stepPhase * Mathf.PI) * _bobAmount * bobSideRatio;

            // Yana gidince o yone hafif yatis.
            float side = Vector3.Dot(_currentMoveVelocity, transform.right) / Mathf.Max(0.1f, moveSpeed);
            _tilt = Mathf.Lerp(_tilt, -Mathf.Clamp(side, -1f, 1f) * strafeTiltAngle, 1f - Mathf.Exp(-8f * dt));

            // Inis ve ani durus: asagi cokup yaylanarak donus.
            _dipVelocity += (-_dip * DipStiffness - _dipVelocity * DipDamping) * dt;
            _dip = Mathf.Clamp(_dip + _dipVelocity * dt, -0.25f, 0.06f);

            // Geri tepme yayi: ofset hizla tepe noktasina cikar, sonra sifira yerlesir.
            _recoilVelocity += (-_recoilOffset * RecoilStiffness - _recoilVelocity * RecoilDamping) * dt;
            _recoilOffset += _recoilVelocity * dt;

            Vector3 shake = Vector3.zero;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                float a = _shakeAmplitude * Mathf.Clamp01(_shakeTimer / _shakeDuration);
                float t = Time.time * 28f + _shakeSeed;
                shake = new Vector3((Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f, (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f, (Mathf.PerlinNoise(t, t * 0.5f) - 0.5f) * 1.2f) * a;
            }

            // Nisan titremesi: yorulunca buyur ve hizlanir. Kursun kameranin baktigi yere gittigi icin isabeti gercekten etkiler.
            _aimSwayTime += dt * Mathf.Lerp(0.6f, 1.4f, strain);
            float sway = _aim * Mathf.Lerp(aimDriftRested, aimDriftTired, strain) * (_crouched ? 0.6f : 1f);
            float swayX = (Mathf.PerlinNoise(_aimSwayTime, 3.1f) - 0.5f) * 2f * sway;
            float swayY = (Mathf.PerlinNoise(7.7f, _aimSwayTime) - 0.5f) * 2f * sway;

            float leanEase = Mathf.Sign(_lean) * Mathf.SmoothStep(0f, 1f, Mathf.Abs(_lean));
            float extraPitch = Mathf.Clamp(_recoilOffset.x + shake.x - _dip * 12f * motion, -MaxExtraPitch, MaxExtraPitch);
            float pitch = Mathf.Clamp(_pitch + extraPitch, minPitch, maxPitch);
            cameraPivot.localRotation = Quaternion.Euler(pitch + swayY, _recoilOffset.y + shake.y + swayX, shake.z + (_tilt + VaultBlend * 5f * _vaultSide) * motion - leanEase * leanAngle);
            cameraPivot.localPosition = _pivotBase + new Vector3(bobX * motion + leanEase * leanDistance,
                (bobY + breathY + _dip) * motion - _crouchDrop - Mathf.Abs(leanEase) * 0.05f - VaultBlend * _vaultDrop, 0f);

            if (_camera == null) return;
            float run = _isSprinting ? Mathf.InverseLerp(moveSpeed, sprintSpeed, HorizontalSpeed) : 0f;
            _sprintFov = Mathf.Lerp(_sprintFov, run * sprintFovIncrease, 1f - Mathf.Exp(-6f * dt));
            _fovPunch = Mathf.Lerp(_fovPunch, 0f, 1f - Mathf.Exp(-_fovPunchRecover * dt));
            _camera.fieldOfView = (_baseFov + _sprintFov * motion) * Mathf.Lerp(1f, aimZoom, Mathf.SmoothStep(0f, 1f, _aim)) + _fovPunch;
        }

        private void UpdateAnimator()
        {
            if (animator == null) return;

            // Tam kosu hizi, animasyondaki tam kosu karisimina denk gelsin.
            float speed = HorizontalSpeed <= moveSpeed
                ? HorizontalSpeed / moveSpeed * AnimWalkSpeed
                : Mathf.Lerp(AnimWalkSpeed, AnimRunSpeed, Mathf.InverseLerp(moveSpeed, sprintSpeed, HorizontalSpeed));
            animator.SetFloat(SpeedParam, speed);
        }

        private void TriggerJumpAnimation()
        {
            if (animator == null) return;
            animator.SetTrigger(JumpTrigger);
        }

        private void HandleFootsteps(bool isMoving)
        {
            if (!_characterController.isGrounded) return;
            if (HorizontalSpeed < 0.3f)
            {
                if (!isMoving) _stepPhase = 0.5f;   // durdu: ilk adim yarim adim sonra gelsin
                return;
            }

            // Zamana degil alinan yola gore: yavaslayinca adimlar da seyrelir.
            float stride = _crouched ? crouchStride : Mathf.Lerp(walkStride, sprintStride, Mathf.InverseLerp(moveSpeed, sprintSpeed, HorizontalSpeed));
            float next = _stepPhase + HorizontalSpeed * Time.deltaTime / Mathf.Max(0.2f, stride);
            if (Mathf.Floor(next) > Mathf.Floor(_stepPhase)) _footsteps.Step(_crouched ? StepKind.Crouch : _isSprinting ? StepKind.Sprint : StepKind.Walk);
            _stepPhase = next >= 2f ? next - 2f : next;   // 2 adim = tam sag-sol dongusu
        }
    }
}