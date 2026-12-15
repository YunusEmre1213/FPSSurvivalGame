using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Project.Core;

namespace Project.Gameplay.Enemies
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class EnemyController : MonoBehaviour, IDamageable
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

        private void OnEnable()
        {
            EventBus.Subscribe<EnemyAlertEvent>(OnEnemyAlert);
            EventBus.Subscribe<NoiseEvent>(OnNoiseHeard);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<EnemyAlertEvent>(OnEnemyAlert);
            EventBus.Unsubscribe<NoiseEvent>(OnNoiseHeard);
        }

        private void Awake()
        {
            Agent = GetComponent<NavMeshAgent>();
            _audioController = GetComponent<EnemyAudioController>();
            _collider = GetComponent<Collider>();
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
            return !(s is EnemyChaseState || s is EnemyAttackState || s is EnemyFleeState || s is EnemyRetreatState);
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

            if (Vector3.Distance(transform.position, evt.Position) <= evt.Radius)
            {
                ChangeState(new EnemyInvestigateState(this, evt.Position));
            }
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

            if (_collider != null) _collider.enabled = true;

            if (Agent != null)
            {
                Agent.enabled = true;
                Agent.Warp(spawnPosition);
            }

            // Onceki hayattan kalan durumu (saldiri/geri cekilme vb.) temizle; Update'te NavMesh dogrulanip Patrol'a gecilir.
            _stateMachine.Clear();
            if (Agent != null) Agent.updateRotation = true;
            _needsInitialState = true;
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

            Vector3 eyePosition = transform.position + Vector3.up * eyeHeight;
            Vector3 targetPosition = player.position + Vector3.up * 0.9f;

            if (Physics.Linecast(eyePosition, targetPosition, out var hit, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.CompareTag("Player"))
                {
                    return false;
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

        public void DealDamageToPlayer()
        {
            OnAttackTriggered?.Invoke();
            var damageable = player != null ? player.GetComponent<IDamageable>() : null;
            damageable?.TakeDamage(damage);
        }

        public void TakeDamage(float amount)
        {
            if (_isDead) return;

            health -= amount;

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
        }

        private void Die()
        {
            if (_isDead) return;
            _isDead = true;

            EventBus.Publish(new EnemyDiedEvent(transform.position));
            EventBus.Publish(new EnemyKilledEvent(gameObject.name.Replace("(Clone)", "").Trim(), transform.position));

            _audioController?.PlayDeathSound();

            if (Agent != null)
            {
                if (IsOnNavMesh) Agent.isStopped = true;
                Agent.enabled = false;
            }

            if (_collider != null) _collider.enabled = false;

            var animator = GetComponentInChildren<Animator>();
            if (animator != null) animator.SetTrigger("Death");

            _deathRoutine = StartCoroutine(DeathSequence());
        }

        private IEnumerator DeathSequence()
        {
            yield return new WaitForSeconds(corpseLingerDuration);
            _deathRoutine = null;
            Despawn();
        }
    }
}
