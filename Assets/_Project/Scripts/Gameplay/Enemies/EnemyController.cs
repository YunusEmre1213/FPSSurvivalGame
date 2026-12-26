using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Project.Core;

namespace Project.Gameplay.Enemies
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class EnemyController : MonoBehaviour, IDamageable, IHealthState
    {
        [Header("Referanslar")]
        [Tooltip("Sahnedeki oyuncu Transform'u. Bos birakilirsa 'Player' tag'i ile bulunur.")]
        [SerializeField] private Transform player;

        [Header("Algilama - Mesafe")]
        [SerializeField] private float detectionRange = 12f;
        [SerializeField] private float attackRange = 2f;
        [Tooltip("Oyuncu bu mesafenin disina cikarsa kovalamayi tamamen birak.")]
        [SerializeField] private float loseTargetRange = 18f;

        [Header("Algilama - Gorus Konisi ve Hatti")]
        [Tooltip("Dusmanin on yonune gore toplam gorus acisi (derece). 110 = insana yakin bir aci.")]
        [SerializeField] private float fieldOfViewAngle = 110f;
        [Tooltip("Raycast'in basladigi goz yuksekligi (yerden).")]
        [SerializeField] private float eyeHeight = 1.5f;
        [Tooltip("Gorus kaybedildikten sonra hedefi 'hatirlama' suresi (saniye) - aninda pes etmesin diye.")]
        [SerializeField] private float sightMemoryDuration = 2f;
        [Tooltip("Gorus tamamen kaybedilince, son bilinen konumda arastirma yapma suresi.")]
        [SerializeField] private float investigateDuration = 5f;

        [Header("Grup uyarisi")]
        [Tooltip("Bir digeri oyuncuyu ilk gordugunde, bu yaricap icindeysem ben de arastirmaya giderim. Suru tipi icin daha genis, oncu icin dar tutulabilir.")]
        [SerializeField] private float alertRadius = 12f;

        [Header("Hareket")]
        [SerializeField] private float patrolRadius = 6f;
        [SerializeField] private float patrolWaitTime = 2f;
        [Tooltip("Dolasma: devriye merkezi zamanla bu yaricap icinde yer degistirir; dusman hep ayni noktada beklemez. 0 = sabit.")]
        [SerializeField] private float roamRadius = 35f;
        [Tooltip("Kac devriye noktasindan sonra merkez yer degistirir.")]
        [SerializeField] private int roamEveryPatrolPoints = 3;

        [Header("Savas")]
        [SerializeField] private float health = 30f;
        [SerializeField] private float damage = 5f;
        [SerializeField] private float attackCooldown = 1.5f;
        [Tooltip("Saldiridan once bekleme suresi (saniye). 0 = aninda vurur (oncu/suru). >0 = 'belirgin saldiri patern' - elit tipte kullanilir, oyuncuya tepki verme sansi tanir.")]
        [SerializeField] private float attackWindupTime = 0f;

        [Header("Kacma (dusuk can)")]
        [Tooltip("Can, maksimumun bu oranin altina dusunce kacmaya baslar. 0 = hic kacmaz.")]
        [Range(0f, 1f)]
        [SerializeField] private float fleeHealthThreshold = 0.25f;
        [Tooltip("Oyuncudan bu mesafeye ulasinca 'kurtuldum' sayip devriyeye doner.")]
        [SerializeField] private float fleeSafeDistance = 20f;
        [Tooltip("Kacarken normal hizin kac kati - panik hizlanmasi.")]
        [SerializeField] private float fleeSpeedMultiplier = 1.4f;

        [Header("Geri cekilme (faz degisimi)")]
        [Tooltip("Faz degisince (or. sabah olunca) cekilen dusman, oyuncudan en az bu kadar uzakta VE gorus disindaysa sessizce kaybolur.")]
        [SerializeField] private float retreatDespawnDistance = 30f;
        [Tooltip("Geri cekilme bu sureyi asarsa, gorus disinda oldugu ilk anda kaybolur.")]
        [SerializeField] private float retreatMaxDuration = 45f;

        [Header("Hareket hizlari")]
        [Tooltip("Oyuncuyu kovalarken hiz (m/s). Devriye hizi NavMeshAgent'taki Speed degeridir.")]
        [SerializeField] private float chaseSpeed = 5.5f;
        [Tooltip("Ses/uyari arastirirken devriye hizinin kac kati.")]
        [SerializeField] private float alertSpeedMultiplier = 1.5f;
        [Tooltip("Can yarinin altina dusunce topallama: can sifira yaklastikca hiz bu orana kadar duser.")]
        [Range(0.3f, 1f)]
        [SerializeField] private float woundedMinSpeedFactor = 0.7f;

        [Header("Sicrama saldirisi")]
        [SerializeField] private bool canLunge = true;
        [SerializeField] private float lungeMinRange = 3f;
        [SerializeField] private float lungeMaxRange = 5.5f;
        [Tooltip("Sicramadan onceki hazirlik (comelme + hirlama). Oyuncunun kacma penceresi.")]
        [SerializeField] private float lungeWindup = 0.4f;
        [SerializeField] private float lungeDuration = 0.35f;
        [Tooltip("Sicramadan sonra toparlanma suresi - bu arada savunmasizdir.")]
        [SerializeField] private float lungeRecover = 0.6f;
        [SerializeField] private float lungeCooldown = 3.5f;
        [SerializeField] private float lungeDamageMultiplier = 1.3f;

        [Header("Vurulma")]
        [Tooltip("Kafa isabetinde hasar carpani.")]
        [SerializeField] private float headshotMultiplier = 2.5f;
        [Tooltip("Kafa isabet alaninin yaricapi (metre, olcekle carpilir).")]
        [SerializeField] private float headRadius = 0.17f;
        [Tooltip("Iki sersemleme (durma + geri itilme) arasindaki en kisa sure. Her kursun durdurmasin diye.")]
        [SerializeField] private float staggerCooldown = 0.7f;
        [Tooltip("Acikken sadece kafa vurusu sersemletir; diger isabetlerde sadece sarsilir (Elit).")]
        [SerializeField] private bool staggerOnlyOnHeadshot = false;

        [Header("Boyut")]
        [Tooltip("Gorsel modelin olcegi. Ayaklar yerde kalir; carpisma kapsulu ve kafa alani da buna gore buyur.")]
        [SerializeField] private float modelScale = 1f;

        [Header("Bolgesel isabet")]
        [Tooltip("Kol/bacak isabetinde hasar carpani.")]
        [SerializeField] private float limbDamageMultiplier = 0.75f;
        [Tooltip("Bacaktan vurulunca topallama suresi ve hiz carpani.")]
        [SerializeField] private float legLimpDuration = 2.5f;
        [Range(0.2f, 1f)]
        [SerializeField] private float legLimpFactor = 0.55f;
        [Tooltip("Olum aninda cesede uygulanan kursun itisi.")]
        [SerializeField] private float ragdollImpulse = 110f;

        [Header("Surü taktigi")]
        [Tooltip("Saldiri sirasi bos degilse oyuncunun etrafinda bu yaricapta dolasip yandan/arkadan firsat kollar.")]
        [SerializeField] private float flankRadius = 4.5f;

        [Header("Olum")]
        [Tooltip("Oldukten sonra yerde ne kadar sure bekleyip (loot toplama, ceset gorme sansi icin) kaybolacagi (saniye).")]
        [SerializeField] private float corpseLingerDuration = 4f;

        public NavMeshAgent Agent { get; private set; }
        public Transform Player => player;
        public float DetectionRange => detectionRange;
        public float AttackRange => attackRange;
        public float LoseTargetRange => loseTargetRange;
        public float FieldOfViewAngle => fieldOfViewAngle;
        public float SightMemoryDuration => sightMemoryDuration;
        public float InvestigateDuration => investigateDuration;
        public float PatrolRadius => patrolRadius;
        public float PatrolWaitTime => patrolWaitTime;
        public float AttackCooldown => attackCooldown;
        public float AttackWindupTime => attackWindupTime;
        public float FleeSafeDistance => fleeSafeDistance;
        public float FleeSpeedMultiplier => fleeSpeedMultiplier;
        public float RetreatDespawnDistance => retreatDespawnDistance;
        public float RetreatMaxDuration => retreatMaxDuration;
        public Vector3 SpawnPosition { get; private set; }
        public float LungeMinRange => lungeMinRange;
        public float LungeMaxRange => lungeMaxRange;
        public float LungeWindup => lungeWindup;
        public float LungeDuration => lungeDuration;
        public float LungeRecover => lungeRecover;
        public float LungeDamageMultiplier => lungeDamageMultiplier;
        public bool CanLungeNow => canLunge && Time.time >= _nextLungeTime;
        public float FlankRadius => flankRadius;
        public float HeadshotMultiplier => headshotMultiplier;
        public bool IsLunging { get; set; }
        /// <summary>Engelin ustunden atliyor (konumu EnemyVaultState verir).</summary>
        public bool IsVaulting { get; set; }
        public float ChaseSpeed => chaseSpeed;
        /// <summary>Kok nesnenin zeminden yuksekligi.</summary>
        public float FeetOffset => Agent.baseOffset * transform.lossyScale.y;
        public Vector3 Feet => transform.position - Vector3.up * FeetOffset;
        private EnemyVaultSeeker _vaultSeeker;
        public EnemyVaultSeeker VaultSeeker => _vaultSeeker ??= new EnemyVaultSeeker(this);
        public float HealthFraction => _maxHealth > 0f ? Mathf.Clamp01(health / _maxHealth) : 1f;
        public float RoamRadius => _leashRadius > 0f ? _leashRadius * 0.6f : roamRadius;
        public int RoamEveryPatrolPoints => roamEveryPatrolPoints;

        // Tasma: yuva bekcileri gibi bir yere bagli dusmanlar dolasirken bu cemberin disina cikmaz.
        private Vector3 _leashCenter;
        private float _leashRadius;

        /// <summary>Dusmani bir merkeze baglar (radius 0 = serbest). Havuza donunce sifirlanir.</summary>
        public void SetLeash(Vector3 center, float radius)
        {
            _leashCenter = center;
            _leashRadius = radius;
        }

        /// <summary>Devriye merkezini tasir (dolasma).</summary>
        public void MovePatrolAnchor(Vector3 newAnchor)
        {
            if (_leashRadius > 0f)
            {
                Vector3 d = newAnchor - _leashCenter; d.y = 0f;
                if (d.magnitude > _leashRadius) newAnchor = _leashCenter + d.normalized * _leashRadius;
            }
            SpawnPosition = newAnchor;
        }

        public bool IsDead => _isDead;
        /// <summary>Oyuncuyla bizzat ugrasiyor (kovalama/saldiri) - spawner bunu kaybettirmez/geri cekmez.</summary>
        public bool IsEngaged => _stateMachine.CurrentState is EnemyChaseState || _stateMachine.CurrentState is EnemyAttackState;
        public bool IsRetreating => _stateMachine.CurrentState is EnemyRetreatState;

        /// <summary>
        /// Spawner'in havuz geri donusu. Atanmissa olum/kaybolma sonrasi Destroy yerine bu cagrilir.
        /// </summary>
        public System.Action<EnemyController> Released;

        public event System.Action OnAttackTriggered;
        /// <summary>Saldiri hazirligi (windup) basladi. Animasyon burada baslar; hasar windup sonunda OnAttackTriggered ile gelir.</summary>
        public event System.Action OnAttackWindupStarted;

        private EnemyStateMachine _stateMachine;
        private EnemyAudioController _audioController;
        private Collider _collider;
        private float _maxHealth;
        private float _baseHealth;
        private float _baseDamage;
        private bool _isDead;
        private bool _needsInitialState = true;
        private bool _navMeshWarningLogged;
        private Coroutine _deathRoutine;
        private HitReaction _hitReaction;
        private Transform _head;
        private float _patrolSpeed;
        private MoveMode _moveMode = MoveMode.Patrol;
        private float _nextLungeTime;
        private bool _alertedOthers;
        private float _bloodTrailDistance;
        private Vector3 _lastTrailPos;
        private EnemyRagdoll _ragdoll;
        private CharacterController _playerBody;
        private float _nextFootstepHear;
        private Project.Gameplay.Player.FirstPersonController _playerLook;
        private const float LeanSpotRange = 6f;   // koseden uzanan kafa bu mesafeden yakinsa gorulur
        private const float WallMuffle = 0.6f;   // arada duvar varsa adim bu oranda mesafeden duyulur
        private Transform[] _regionBones;
        private float _limpUntil;
        private bool _limping;
        private Vector3 _lastHitPoint, _lastHitDir = Vector3.forward;
        private HitRegion _lastHitRegion;

        public enum MoveMode { Patrol, Alert, Chase, Flee }

        private void OnEnable()
        {
            EventBus.Subscribe<EnemyAlertEvent>(OnEnemyAlert);
            EventBus.Subscribe<NoiseEvent>(OnNoiseHeard);
        }

        private void OnDisable()
        {
            EnemyAttackTokens.Release(this);
            EventBus.Unsubscribe<EnemyAlertEvent>(OnEnemyAlert);
            EventBus.Unsubscribe<NoiseEvent>(OnNoiseHeard);
        }

        private void Awake()
        {
            Agent = GetComponent<NavMeshAgent>();
            _audioController = GetComponent<EnemyAudioController>();
            _collider = GetComponent<Collider>();
            ApplyModelScale();   // HitReaction modelin olceklenmis yerini kaydetsin diye once
            _hitReaction = GetComponent<HitReaction>();
            if (_hitReaction == null) _hitReaction = gameObject.AddComponent<HitReaction>();
            _hitReaction.Configure(staggerCooldown, staggerOnlyOnHeadshot);
            _head = FindHead(transform);
            _regionBones = new[] { FindBone("Hips"), FindBone("Neck"), FindBone("LeftUpperArm"), FindBone("LeftHand"),
                                   FindBone("RightUpperArm"), FindBone("RightHand"), FindBone("LeftUpperLeg"), FindBone("LeftFoot"),
                                   FindBone("RightUpperLeg"), FindBone("RightFoot") };
            _ragdoll = GetComponent<EnemyRagdoll>();
            if (_ragdoll == null) _ragdoll = gameObject.AddComponent<EnemyRagdoll>();
            _ragdoll.SetScale(modelScale);
            _patrolSpeed = Agent.speed;
            SpawnPosition = transform.position;
            _stateMachine = new EnemyStateMachine();
            _maxHealth = health;
            _baseHealth = health;
            _baseDamage = damage;
            _isDead = false;

            if (player == null)
            {
                var playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null)
                {
                    player = playerObj.transform;
                }
                else
                {
                    Debug.LogError("[EnemyController] Player bulunamadi - sahnede 'Player' tag'li obje var mi kontrol et.");
                }
            }
        }

        // ------------------------------------------------------------------ uyaranlar

        private bool CanReactToStimulus()
        {
            if (_isDead || _needsInitialState || !IsOnNavMesh) return false;
            var s = _stateMachine.CurrentState;
            return !(s is EnemyChaseState || s is EnemyAttackState || s is EnemyFleeState || s is EnemyRetreatState || s is EnemyLungeState || s is EnemyVaultState);
        }

        private void OnEnemyAlert(EnemyAlertEvent evt)
        {
            if (evt.Source == gameObject || !CanReactToStimulus()) return;

            if (Vector3.Distance(transform.position, evt.AlertPosition) <= alertRadius)
            {
                ChangeState(new EnemyInvestigateState(this, evt.AlertPosition));
            }
        }

        private void OnNoiseHeard(NoiseEvent evt)
        {
            if (!CanReactToStimulus()) return;

            if (evt.IsFootstep)
            {
                HearFootstep(evt);
                return;
            }

            if (Vector3.Distance(transform.position, evt.Position) <= evt.Radius)
            {
                ChangeState(new EnemyInvestigateState(this, evt.Position));
            }
        }

        /// <summary>Adim sesi: duvar arkasindan zor duyulur, uzaktan gelirse yeri tam kestirilemez.</summary>
        private void HearFootstep(NoiseEvent evt)
        {
            if (Time.time < _nextFootstepHear) return;
            Vector3 ear = transform.position + Vector3.up * eyeHeight;
            float distance = Vector3.Distance(transform.position, evt.Position);
            if (distance > evt.Radius) return;
            if (distance > evt.Radius * WallMuffle
                && Physics.Linecast(ear, evt.Position + Vector3.up * 0.3f, out var hit, ~0, QueryTriggerInteraction.Ignore)
                && !hit.collider.CompareTag("Player")
                && !hit.collider.transform.IsChildOf(transform)
                && !(hit.collider is TerrainCollider)) return;

            _nextFootstepHear = Time.time + 1f;
            Vector2 miss = UnityEngine.Random.insideUnitCircle * (distance * 0.2f);
            ChangeState(new EnemyInvestigateState(this, evt.Position + new Vector3(miss.x, 0f, miss.y)));
        }

        // ------------------------------------------------------------------ yasam dongusu

        public void ResetForPool(Vector3 spawnPosition, Quaternion spawnRotation)
        {
            if (_deathRoutine != null) { StopCoroutine(_deathRoutine); _deathRoutine = null; }

            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            gameObject.SetActive(true);
            SpawnPosition = spawnPosition;
            _leashRadius = 0f;
            health = _maxHealth;
            _isDead = false;
            _alertedOthers = false;
            _nextLungeTime = 0f;
            IsLunging = false;
            EnemyAttackTokens.Release(this);

            if (_collider != null) _collider.enabled = true;
            _ragdoll?.Deactivate();
            _limpUntil = 0f; _limping = false;
            _lastHitPoint = Vector3.zero; _lastHitRegion = HitRegion.Torso;

            if (Agent != null)
            {
                Agent.enabled = true;
                Agent.Warp(spawnPosition);
            }

            // Onceki hayattan kalan durumu (saldiri/geri cekilme vb.) temizle; Update'te NavMesh dogrulanip Patrol'a gecilir.
            _stateMachine.Clear();
            IsVaulting = false;
            if (Agent != null) { Agent.updateRotation = true; Agent.updatePosition = true; }
            _needsInitialState = true;
            SetMoveMode(MoveMode.Patrol);
        }

        public void ApplyDifficultyScale(float multiplier)
        {
            health = _baseHealth * multiplier;
            damage = _baseDamage * multiplier;
            _maxHealth = health;
        }

        private bool IsOnNavMesh => Agent != null && Agent.enabled && Agent.isOnNavMesh;

        private bool EnsureOnNavMesh()
        {
            if (IsOnNavMesh) return true;
            if (Agent == null || !Agent.enabled) return false;

            if (NavMesh.SamplePosition(transform.position, out var hit, 5f, NavMesh.AllAreas))
            {
                Agent.Warp(hit.position);
                if (Agent.isOnNavMesh) return true;
            }

            if (!_navMeshWarningLogged)
            {
                _navMeshWarningLogged = true;
                Debug.LogWarning($"[EnemyController] {name} NavMesh uzerinde degil ({transform.position}) - NavMesh bake edilmis mi, dusman zeminin uzerinde mi?", this);
            }
            return false;
        }

        private void Update()
        {
            if (_isDead) return;
            if (!EnsureOnNavMesh()) return;

            if (_needsInitialState)
            {
                _needsInitialState = false;
                Agent.isStopped = false;
                _stateMachine.ChangeState(new EnemyPatrolState(this));
            }

            _stateMachine.Update();
            UpdateBloodTrail();

            if (_limping && Time.time >= _limpUntil) { _limping = false; ApplySpeed(); }
        }

        // ------------------------------------------------------------------ boyut

        private void ApplyModelScale()
        {
            if (Mathf.Approximately(modelScale, 1f)) return;
            var animator = GetComponentInChildren<Animator>();
            if (animator == null || animator.transform == transform) return;
            Transform model = animator.transform;
            float baseOffset = Agent != null ? Agent.baseOffset : 0f;
            // Yerdeki nokta (kokun altinda) etrafinda olcekle: ayaklar zeminde kalir.
            Vector3 ground = new Vector3(0f, -baseOffset, 0f);
            model.localPosition = ground + (model.localPosition - ground) * modelScale;
            model.localScale *= modelScale;

            if (_collider is CapsuleCollider cap)
            {
                float bottom = cap.center.y - cap.height * 0.5f;
                cap.height *= modelScale;
                cap.radius *= Mathf.Min(modelScale, 1.2f);
                cap.center = new Vector3(cap.center.x, bottom + cap.height * 0.5f, cap.center.z);
            }
            if (Agent != null) Agent.height *= modelScale;
            attackRange *= Mathf.Sqrt(modelScale);
            headRadius *= modelScale;
        }

        private Transform FindBone(string name) => FindDeep(transform, name);

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }

        // ------------------------------------------------------------------ bolgesel isabet

        /// <summary>Kursun isini hangi bolgeye denk geliyor: once kafa, sonra en yakin kemik parcasi.</summary>
        public HitRegion GetHitRegion(Vector3 rayOrigin, Vector3 rayDir)
        {
            if (IsHeadshot(rayOrigin, rayDir)) return HitRegion.Head;
            if (_regionBones == null || _regionBones[0] == null || _regionBones[1] == null) return HitRegion.Torso;

            HitRegion best = HitRegion.Torso;
            float bestD = RaySegmentDistance(rayOrigin, rayDir, _regionBones[0].position, _regionBones[1].position) - 0.12f * modelScale;   // govde kalin
            void Check(int a, int b, HitRegion r)
            {
                if (_regionBones[a] == null || _regionBones[b] == null) return;
                float d = RaySegmentDistance(rayOrigin, rayDir, _regionBones[a].position, _regionBones[b].position);
                if (d < bestD) { bestD = d; best = r; }
            }
            Check(2, 3, HitRegion.LeftArm); Check(4, 5, HitRegion.RightArm);
            Check(6, 7, HitRegion.LeftLeg); Check(8, 9, HitRegion.RightLeg);
            return best;
        }

        private static float RaySegmentDistance(Vector3 o, Vector3 d, Vector3 a, Vector3 b)
        {
            // Parca uzerinde ornekleyerek: kisa ve guvenilir.
            float best = float.MaxValue;
            for (int i = 0; i <= 8; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / 8f);
                Vector3 to = p - o;
                float along = Mathf.Max(0f, Vector3.Dot(to, d));
                best = Mathf.Min(best, (to - d * along).magnitude);
            }
            return best;
        }

        public float DamageMultiplier(HitRegion region)
        {
            switch (region)
            {
                case HitRegion.Head: return headshotMultiplier;
                case HitRegion.Torso: return 1f;
                default: return limbDamageMultiplier;
            }
        }

        /// <summary>Silahtan gelen isabet: bolgeyi ve yonu hatirlar (olumde ceset bu yone savrulur), sonra hasar verir.</summary>
        public void TakeHit(float amount, HitRegion region, Vector3 point, Vector3 direction)
        {
            _lastHitPoint = point; _lastHitDir = direction; _lastHitRegion = region;
            if (!_isDead && (region == HitRegion.LeftLeg || region == HitRegion.RightLeg))
            {
                _limpUntil = Time.time + legLimpDuration;
                _limping = true;
            }
            TakeDamage(amount);
        }

        /// <summary>Yerdeki cesede sikilan kursun.</summary>
        public void PushCorpse(Vector3 point, Vector3 direction)
        {
            if (_ragdoll != null && _ragdoll.IsActive) _ragdoll.Push(point, direction, ragdollImpulse * 0.35f);
        }

        public bool HasActiveRagdoll => _ragdoll != null && _ragdoll.IsActive;

        // ------------------------------------------------------------------ hiz

        public void SetMoveMode(MoveMode mode)
        {
            _moveMode = mode;
            ApplySpeed();
        }

        private void ApplySpeed()
        {
            if (Agent == null) return;
            float baseSpeed;
            switch (_moveMode)
            {
                case MoveMode.Chase: baseSpeed = chaseSpeed; break;
                case MoveMode.Alert: baseSpeed = _patrolSpeed * alertSpeedMultiplier; break;
                case MoveMode.Flee: baseSpeed = Mathf.Max(_patrolSpeed * fleeSpeedMultiplier, chaseSpeed * 0.9f); break;
                default: baseSpeed = _patrolSpeed; break;
            }
            Agent.speed = baseSpeed * WoundSpeedFactor();
        }

        private float WoundSpeedFactor()
        {
            float f = HealthFraction;
            float wound = f >= 0.5f ? 1f : Mathf.Lerp(woundedMinSpeedFactor, 1f, f / 0.5f);
            return _limping ? wound * legLimpFactor : wound;
        }

        // ------------------------------------------------------------------ kafa

        private static Transform FindHead(Transform root)
        {
            Transform best = null; int bestDepth = int.MaxValue;
            Search(root, 0, ref best, ref bestDepth);
            return best;
        }

        private static void Search(Transform t, int depth, ref Transform best, ref int bestDepth)
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("head") && !n.Contains("end") && !n.Contains("top") && depth < bestDepth)
            {
                best = t; bestDepth = depth;
            }
            foreach (Transform c in t) Search(c, depth + 1, ref best, ref bestDepth);
        }

        /// <summary>Kursun isini kafa alanindan geciyor mu (isin ile kafa merkezi arasi en kisa mesafe).</summary>
        public bool IsHeadshot(Vector3 rayOrigin, Vector3 rayDir)
        {
            Vector3 center; float radius = headRadius * transform.lossyScale.y;
            if (_head != null) center = _head.position + Vector3.up * radius * 0.35f;
            else
            {
                // Kafa kemigi bulunamadiysa: govde capsulunun ust ucu.
                float h = _collider is CapsuleCollider cap ? cap.height * transform.lossyScale.y : 1.8f;
                center = transform.position + Vector3.up * (h - radius * 1.2f);
            }
            Vector3 toC = center - rayOrigin;
            float along = Vector3.Dot(toC, rayDir);
            if (along < 0f) return false;
            return (toC - rayDir * along).sqrMagnitude <= radius * radius;
        }

        // ------------------------------------------------------------------ kan izi

        private void UpdateBloodTrail()
        {
            if (HealthFraction >= 0.5f) return;
            _bloodTrailDistance += Vector3.Distance(transform.position, _lastTrailPos);
            _lastTrailPos = transform.position;
            if (_bloodTrailDistance < 1.4f) return;
            _bloodTrailDistance = 0f;
            BloodDecals.SpawnDrop(transform.position + Random.insideUnitSphere * 0.25f);
        }

        // ------------------------------------------------------------------ algilama

        public float DistanceToPlayer()
        {
            return player == null ? Mathf.Infinity : Vector3.Distance(transform.position, player.position);
        }

        public bool CanSeePlayer()
        {
            if (player == null) return false;

            Vector3 toPlayer = player.position - transform.position;
            float distance = toPlayer.magnitude;

            if (distance > detectionRange) return false;

            float angle = Vector3.Angle(transform.forward, toPlayer.normalized);
            if (angle > fieldOfViewAngle * 0.5f) return false;

            return HasLineOfSight();
        }

        /// <summary>Gorus konisine bakmadan sadece arada engel var mi. Kovalayan dusman yonunu kaybetmesin diye.</summary>
        /// <summary>Koseden uzanan kafa: govde gizliyken yalnizca yakindan fark edilir.</summary>
        private bool SeesLeaningHead(Vector3 eyePosition)
        {
            if (_playerLook == null) _playerLook = player.GetComponent<Project.Gameplay.Player.FirstPersonController>();
            if (_playerLook == null || Mathf.Abs(_playerLook.Lean) < 0.4f) return false;
            Vector3 head = _playerLook.HeadPosition;
            if (Vector3.Distance(eyePosition, head) > LeanSpotRange) return false;
            return !Physics.Linecast(eyePosition, head, out var hit, ~0, QueryTriggerInteraction.Ignore) || hit.collider.CompareTag("Player");
        }

        public bool HasLineOfSight()
        {
            if (player == null) return false;
            Vector3 eyePosition = transform.position + Vector3.up * eyeHeight;
            // Oyuncunun govde ortasina bak: egilince boyu kisalir, alcak siperin arkasinda gorunmez.
            if (_playerBody == null) _playerBody = player.GetComponent<CharacterController>();
            Vector3 targetPosition = player.position + Vector3.up * (_playerBody != null ? _playerBody.center.y : 0.9f);

            if (Physics.Linecast(eyePosition, targetPosition, out var hit, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.CompareTag("Player"))
                {
                    return SeesLeaningHead(eyePosition);
                }
            }

            return true;
        }

        public void ChangeState(IEnemyState newState)
        {
            _stateMachine.ChangeState(newState);
        }

        // ------------------------------------------------------------------ spawner komutlari

        /// <summary>Faz degisiminde spawner cagirir: oyuncudan uzaklas, gorus disinda kaybol.</summary>
        public void BeginRetreat()
        {
            if (_isDead || IsRetreating || !IsOnNavMesh) return;
            ChangeState(new EnemyRetreatState(this));
        }

        /// <summary>Gece avi: bos duran dusmani verilen noktayi arastirmaya gonderir.</summary>
        public bool Hunt(Vector3 position)
        {
            if (!CanReactToStimulus()) return false;
            ChangeState(new EnemyInvestigateState(this, position));
            return true;
        }

        /// <summary>Sessizce sahneden kaldir: havuza dondur, havuz yoksa yok et.</summary>
        public void Despawn()
        {
            if (Released != null) Released(this);
            else Destroy(gameObject);
        }

        // ------------------------------------------------------------------ savas

        public void BeginAttackWindup()
        {
            OnAttackWindupStarted?.Invoke();
        }

        public void DealDamageToPlayer() => DealDamageToPlayer(1f);

        public void DealDamageToPlayer(float multiplier)
        {
            OnAttackTriggered?.Invoke();
            if (player == null) return;
            var ph = player.GetComponent<Project.Gameplay.Player.PlayerHealth>();
            if (ph != null) { ph.TakeDamageFrom(damage * multiplier, transform.position + Vector3.up); return; }
            player.GetComponent<IDamageable>()?.TakeDamage(damage * multiplier);
        }

        public void StartLungeCooldown() => _nextLungeTime = Time.time + lungeCooldown;

        public void TakeDamage(float amount)
        {
            if (_isDead) return;

            health -= amount;
            ApplySpeed();   // topallama

            if (health > 0f)
            {
                _audioController?.PlayHurtSound();
                if (!_alertedOthers && player != null)
                {
                    // Ilk kursunda uluyup cevredekileri oyuncunun yerine cagirir.
                    _alertedOthers = true;
                    _audioController?.PlayAlertHowl();
                    EventBus.Publish(new EnemyAlertEvent(player.position, gameObject));
                }
            }

            if (health <= 0f)
            {
                Die();
                return;
            }

            bool alreadyFleeing = _stateMachine.CurrentState is EnemyFleeState;
            if (!alreadyFleeing && IsOnNavMesh && fleeHealthThreshold > 0f && health <= _maxHealth * fleeHealthThreshold)
            {
                ChangeState(new EnemyFleeState(this));
            }
            else if (CanReactToStimulus())
            {
                // Vurulan dusman (arkadan bile olsa) atesin geldigi yonu bilir: hemen oyuncuya yonelir.
                ChangeState(new EnemyChaseState(this));
            }
        }

        private void Die()
        {
            if (_isDead) return;
            _isDead = true;
            IsLunging = false;
            EnemyAttackTokens.Release(this);

            EventBus.Publish(new EnemyDiedEvent(transform.position));
            EventBus.Publish(new EnemyKilledEvent(gameObject.name.Replace("(Clone)", "").Trim(), transform.position));

            _audioController?.PlayDeathSound();

            // Insansi iskeletlerde animasyonlu olum yerine fizikli yigilma: kursunun geldigi yone savrulur.
            bool ragdoll = _ragdoll != null && _ragdoll.IsSupported;
            if (ragdoll)
            {
                if (_lastHitPoint == Vector3.zero) _lastHitPoint = transform.position;
                _ragdoll.Activate(_lastHitPoint, _lastHitDir, ragdollImpulse * (_lastHitRegion == HitRegion.Head ? 1.2f : 1f), _lastHitRegion);
            }

            if (Agent != null)
            {
                if (IsOnNavMesh) Agent.isStopped = true;
                Agent.enabled = false;
            }

            if (_collider != null) _collider.enabled = false;

            if (!ragdoll)
            {
                var animator = GetComponentInChildren<Animator>();
                if (animator != null) animator.SetTrigger("Death");
            }

            if (!ragdoll) BloodDecals.SpawnPool(transform.position, 1f);
            _deathRoutine = StartCoroutine(DeathSequence(ragdoll));
        }

        private IEnumerator DeathSequence(bool ragdoll)
        {
            float wait = corpseLingerDuration;
            if (ragdoll)
            {
                // Kan golu ceset yere oturunca govdenin altinda yayilsin.
                yield return new WaitForSeconds(0.9f);
                wait -= 0.9f;
                var chest = FindBone("Chest") ?? FindBone("Hips");
                BloodDecals.SpawnPool(chest != null ? chest.position : transform.position, 1f);
            }
            yield return new WaitForSeconds(Mathf.Max(0f, wait));
            _deathRoutine = null;
            Despawn();
        }
    }
}
