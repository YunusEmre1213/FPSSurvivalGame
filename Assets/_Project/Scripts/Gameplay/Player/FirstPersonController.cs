using UnityEngine;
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
        [Tooltip("Hedef hiza ulasma suresi (saniye). Kucuk deger = ani baslama/durma, buyuk deger = kaygan/gecikmeli his.")]
        [SerializeField] private float moveSmoothTime = 0.08f;
        [SerializeField] private float gravity = -18f;

        [Header("Kosma (Shift)")]
        [SerializeField] private float sprintSpeedMultiplier = 1.8f;

        [Header("Ziplama (Space)")]
        [SerializeField] private float jumpHeight = 1.2f;

        [Header("Kova Tasima")]
        [Tooltip("Dolu bir kova equip edilmisken hareket hizina uygulanan carpan (1 = etkisiz, 0.6 = %40 yavas).")]
        [SerializeField] private float fullBucketSpeedMultiplier = 0.6f;

        [Header("Nisan")]
        [Tooltip("Taban (tasarim-zamani) nisan hizi. Ayarlar panelindeki Fare Hassasiyeti carpani bunun uzerine uygulanir.")]
        [SerializeField] private float lookSpeed = 3f;
        [Tooltip("Dokunmatik girdideki titremeyi azaltir. 0 = hic yumusatma (en hizli tepki, en titrek). Yuksek deger = daha yumusak ama gecikmeli.")]
        [SerializeField] private float lookSmoothTime = 0.03f;
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;

        [Header("Adim sesi")]
        [SerializeField] private AudioSource footstepAudioSource;
        [SerializeField] private AudioClip[] footstepClips;
        [SerializeField] private AudioClip jumpSound;
        [SerializeField] private AudioClip landSound;
        [SerializeField] private float walkStepInterval = 0.5f;
        [SerializeField] private float sprintStepInterval = 0.32f;
        [SerializeField] private float minAirborneTimeForLandSound = 0.15f;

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

        private float _verticalVelocity;
        private float _pitch;
        private bool _isSprinting;
        private bool _wasGrounded = true;
        private float _footstepTimer;
        private float _airborneTimer;

        private Vector3 _currentMoveVelocity;
        private Vector3 _moveVelocitySmoothRef;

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

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _stamina = GetComponent<PlayerStamina>();

            if (headBone != null)
            {
                headBone.localScale = Vector3.zero;
            }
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
            if (_input == null) return;

            HandleLook();
            HandleMove();
        }

        private void HandleLook()
        {
            var rawDelta = _input.LookDelta;

            _smoothedLookDelta = Vector2.SmoothDamp(_smoothedLookDelta, rawDelta, ref _lookDeltaSmoothRef, lookSmoothTime);

            float effectiveLookSpeed = lookSpeed * SettingsPanelController.MouseSensitivity;

            transform.Rotate(Vector3.up, _smoothedLookDelta.x * effectiveLookSpeed);

            _pitch = Mathf.Clamp(_pitch - _smoothedLookDelta.y * effectiveLookSpeed, minPitch, maxPitch);

            // Yay-sonumleyici: ofset hizla tepe noktasina cikar, sonra sifira yerlesir.
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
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

            float pitch = Mathf.Clamp(_pitch + _recoilOffset.x + shake.x, minPitch, maxPitch);
            cameraPivot.localRotation = Quaternion.Euler(pitch, _recoilOffset.y + shake.y, shake.z);
        }

        private void HandleMove()
        {
            var moveInput = _input.MoveInput;
            var targetDirection = transform.right * moveInput.x + transform.forward * moveInput.y;
            targetDirection = Vector3.ClampMagnitude(targetDirection, 1f);

            bool isMoving = moveInput.sqrMagnitude > 0.01f;
            bool wantsToSprint = _input.SprintHeld && isMoving;

            float currentSpeed = moveSpeed;
            _isSprinting = false;

            if (wantsToSprint && _stamina != null && _stamina.TryDrainForSprint(Time.deltaTime))
            {
                currentSpeed = moveSpeed * sprintSpeedMultiplier;
                _isSprinting = true;
            }
            else if (_stamina != null)
            {
                _stamina.Regenerate(Time.deltaTime);
            }

            if (BucketController.IsCarryingFullBucket)
            {
                currentSpeed *= fullBucketSpeedMultiplier;
            }

            if (_hitSlowTimer > 0f)
            {
                _hitSlowTimer -= Time.deltaTime;
                float k = 1f - Mathf.Clamp01(_hitSlowTimer / HitSlowDuration);
                currentSpeed *= Mathf.Lerp(_hitSlowFactor, 1f, k * k);
                if (_hitSlowTimer <= 0f) _hitSlowFactor = 1f;
            }

            var targetVelocity = targetDirection * currentSpeed;
            _currentMoveVelocity = Vector3.SmoothDamp(_currentMoveVelocity, targetVelocity, ref _moveVelocitySmoothRef, moveSmoothTime);

            bool isGrounded = _characterController.isGrounded;

            if (!isGrounded)
            {
                _airborneTimer += Time.deltaTime;
            }

            if (isGrounded && !_wasGrounded && _airborneTimer >= minAirborneTimeForLandSound)
            {
                PlayLandSound();
            }

            if (isGrounded)
            {
                _airborneTimer = 0f;
            }

            _wasGrounded = isGrounded;

            if (isGrounded)
            {
                if (_verticalVelocity < 0f)
                {
                    _verticalVelocity = -1f;
                }

                if (_input.JumpPressedThisFrame)
                {
                    _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                    PlayJumpSound();
                    TriggerJumpAnimation();
                }
            }
            _verticalVelocity += gravity * Time.deltaTime;

            var finalVelocity = _currentMoveVelocity;
            finalVelocity.y = _verticalVelocity;

            _characterController.Move(finalVelocity * Time.deltaTime);

            HandleFootsteps(isMoving);
            UpdateAnimator();
        }

        private void UpdateAnimator()
        {
            if (animator == null) return;

            float horizontalSpeed = _currentMoveVelocity.magnitude;
            animator.SetFloat(SpeedParam, horizontalSpeed);
        }

        private void TriggerJumpAnimation()
        {
            if (animator == null) return;
            animator.SetTrigger(JumpTrigger);
        }

        private void HandleFootsteps(bool isMoving)
        {
            if (!_characterController.isGrounded || !isMoving)
            {
                _footstepTimer = 0f;
                return;
            }

            _footstepTimer += Time.deltaTime;
            float interval = _isSprinting ? sprintStepInterval : walkStepInterval;

            if (_footstepTimer >= interval)
            {
                _footstepTimer = 0f;
                PlayFootstep();
            }
        }

        private void PlayFootstep()
        {
            if (WaterAudioZone.IsPlayerInWater) return;
            if (footstepAudioSource == null || footstepClips == null || footstepClips.Length == 0) return;

            var clip = footstepClips[Random.Range(0, footstepClips.Length)];
            footstepAudioSource.PlayOneShot(clip);
        }

        private void PlayJumpSound()
        {
            if (footstepAudioSource != null && jumpSound != null)
            {
                footstepAudioSource.PlayOneShot(jumpSound);
            }
        }

        private void PlayLandSound()
        {
            if (footstepAudioSource != null && landSound != null)
            {
                footstepAudioSource.PlayOneShot(landSound);
            }
        }
    }
}