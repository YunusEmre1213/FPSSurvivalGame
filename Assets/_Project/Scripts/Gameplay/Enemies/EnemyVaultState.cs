using UnityEngine;
using UnityEngine.AI;
using Project.Gameplay.Player;

namespace Project.Gameplay.Enemies
{
    /// <summary>Kovalarken alcak engelin (cit, duvar) ustunden atlama. Yol bulucu engeli bilmez; govde yay cizerek gecer.</summary>
    public class EnemyVaultState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private readonly ObstacleProbe.Result _obstacle;
        private readonly Vector3 _landing;
        private Vector3 _start;
        private float _offset, _duration, _time, _topAt;
        private bool _done;

        public EnemyVaultState(EnemyController enemy, ObstacleProbe.Result obstacle, Vector3 landing)
        {
            _enemy = enemy; _obstacle = obstacle; _landing = landing;
        }

        public void Enter()
        {
            var agent = _enemy.Agent;
            _enemy.IsVaulting = true;
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            agent.updatePosition = false;
            agent.updateRotation = false;
            _offset = _enemy.FeetOffset;
            _start = _enemy.transform.position - Vector3.up * _offset;

            Vector3 flat = _landing - _start; flat.y = 0f;
            Vector3 toTop = _obstacle.top - _start; toTop.y = 0f;
            _topAt = Mathf.Clamp(toTop.magnitude / Mathf.Max(0.1f, flat.magnitude), 0.25f, 0.75f);
            _duration = Mathf.Clamp(flat.magnitude / Mathf.Max(1f, _enemy.ChaseSpeed * 0.8f), 0.45f, 0.9f);
            if (flat.sqrMagnitude > 0.01f) _enemy.transform.rotation = Quaternion.LookRotation(flat);
        }

        public void Update()
        {
            _time += Time.deltaTime;
            float k = Mathf.Clamp01(_time / _duration);
            Vector3 p = Vector3.Lerp(_start, _landing, k);
            float peak = _obstacle.top.y + 0.1f;
            // Engelin ustunde tepe yapan iki parcali yay.
            p.y = k < _topAt
                ? Mathf.Lerp(_start.y, peak, Mathf.Sin(k / _topAt * Mathf.PI * 0.5f))
                : Mathf.Lerp(peak, _landing.y, 1f - Mathf.Cos((k - _topAt) / (1f - _topAt) * Mathf.PI * 0.5f));
            _enemy.transform.position = p + Vector3.up * _offset;
            if (k < 1f) return;
            _done = true;
            _enemy.ChangeState(new EnemyChaseState(_enemy));
        }

        public void Exit()
        {
            // Yarida kesilirse (kacma, geri cekilme) yakin tarafa yerles: citin icinde kalmasin.
            var agent = _enemy.Agent;
            Vector3 target = _done || _time > _duration * 0.5f ? _landing : _start;
            _enemy.IsVaulting = false;
            if (agent.enabled)
            {
                agent.Warp(target);
                agent.updatePosition = true;
                agent.updateRotation = true;
                if (agent.isOnNavMesh) agent.isStopped = false;
            }
        }
    }

    /// <summary>Kovalayan dusmanin onunu kesen citi bulup atlama noktasina goturur.</summary>
    public class EnemyVaultSeeker
    {
        private const float MaxHeight = 1.7f;
        private readonly EnemyController _enemy;
        private readonly NavMeshPath _path = new NavMeshPath();
        private ObstacleProbe.Result _obstacle;
        private Vector3 _near, _landing;
        private float _nextCheck, _seekUntil;

        public EnemyVaultSeeker(EnemyController enemy) { _enemy = enemy; }

        /// <summary>true donerse hareket hedefini bu sinif belirledi (ya da atlama basladi).</summary>
        public bool Tick(Vector3 target)
        {
            if (Time.time < _seekUntil)
            {
                Vector3 to = _near - _enemy.Feet; to.y = 0f;
                if (to.magnitude <= 0.6f)
                {
                    _seekUntil = 0f;
                    _nextCheck = Time.time + 1.5f;
                    _enemy.ChangeState(new EnemyVaultState(_enemy, _obstacle, _landing));
                    return true;
                }
                _enemy.Agent.SetDestination(_near);
                return true;
            }

            if (Time.time < _nextCheck) return false;
            _nextCheck = Time.time + 0.5f + Random.value * 0.2f;

            Vector3 feet = _enemy.Feet;
            Vector3 flat = target - feet; flat.y = 0f;
            float direct = flat.magnitude;
            if (direct < 1.2f || direct > 16f || !DetourIsLong(feet, target, direct)) return false;

            Vector3 dir = flat / direct;
            if (!Physics.SphereCast(feet + Vector3.up * 0.6f, 0.15f, dir, out var hit, direct, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.collider.CompareTag("Player") || hit.collider.GetComponentInParent<IDamageable>() != null) return false;

            // Engele dik yaklas; caprazdan atlayinca citin ustunde uzun kalir.
            Vector3 normal = hit.normal; normal.y = 0f;
            if (normal.sqrMagnitude > 0.1f && Vector3.Dot(-normal.normalized, dir) > 0.3f) dir = -normal.normalized;
            Vector3 before = new Vector3(hit.point.x, feet.y, hit.point.z) - dir * 0.75f;
            if (!NavMesh.SamplePosition(before, out var near, 1f, NavMesh.AllAreas)) return false;
            if (!ObstacleProbe.TryFind(near.position, dir, 1.8f, 0.35f, MaxHeight, 0.45f, 1.7f, _enemy.transform, out _obstacle) || !_obstacle.over) return false;
            if (!NavMesh.SamplePosition(_obstacle.landing, out var land, 1f, NavMesh.AllAreas)) return false;
            // Ornekleme bizi citin ayni tarafina dusurmus olabilir.
            if (Vector3.Dot(land.position - _obstacle.top, dir) < 0.1f) return false;

            _near = near.position; _landing = land.position;
            _seekUntil = Time.time + 4f;
            _enemy.Agent.SetDestination(_near);
            return true;
        }

        /// <summary>Oyuncuya yol yok ya da cok dolambacli mi.</summary>
        private bool DetourIsLong(Vector3 feet, Vector3 target, float direct)
        {
            if (!NavMesh.SamplePosition(target, out var goal, 1.5f, NavMesh.AllAreas)) return false;
            if (!NavMesh.CalculatePath(_enemy.Agent.nextPosition, goal.position, NavMesh.AllAreas, _path)) return true;
            if (_path.status != NavMeshPathStatus.PathComplete) return true;
            float length = 0f;
            var c = _path.corners;
            for (int i = 1; i < c.Length; i++) length += Vector3.Distance(c[i - 1], c[i]);
            return length > direct * 1.8f + 4f;
        }
    }
}
