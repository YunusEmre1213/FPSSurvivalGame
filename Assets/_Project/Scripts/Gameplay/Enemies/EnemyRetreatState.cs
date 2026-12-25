using UnityEngine;
using UnityEngine.AI;

namespace Project.Gameplay.Enemies
{
    /// <summary>
    /// Faz degisiminde (or. sabah olunca gece yaratiklari) dusman oyuncudan uzaklasir ve
    /// gorus alaninin disina ciktigi anda sessizce kaybolur. Oyuncunun gozu onunde yok olmaz.
    /// </summary>
    public class EnemyRetreatState : IEnemyState
    {
        private const float RetreatStepDistance = 35f;
        private const float CheckInterval = 0.5f;

        private readonly EnemyController _enemy;
        private float _timer;
        private float _checkTimer;

        public EnemyRetreatState(EnemyController enemy)
        {
            _enemy = enemy;
        }

        public void Enter()
        {
            _enemy.Agent.isStopped = false;
            _enemy.SetMoveMode(EnemyController.MoveMode.Patrol);
            _timer = 0f;
            _checkTimer = 0f;
            PickRetreatDestination();
        }

        public void Update()
        {
            _timer += Time.deltaTime;
            _checkTimer -= Time.deltaTime;
            if (_checkTimer > 0f) return;
            _checkTimer = CheckInterval;

            bool hidden = !PlayerVisibility.IsVisible(_enemy.transform.position, 1.6f);
            float distance = _enemy.DistanceToPlayer();

            if (hidden && (distance >= _enemy.RetreatDespawnDistance || _timer >= _enemy.RetreatMaxDuration))
            {
                _enemy.Despawn();
                return;
            }

            if (!_enemy.Agent.pathPending && _enemy.Agent.remainingDistance <= _enemy.Agent.stoppingDistance + 0.5f)
            {
                PickRetreatDestination();
            }
        }

        public void Exit()
        {
        }

        private void PickRetreatDestination()
        {
            Vector3 away = _enemy.Player != null
                ? (_enemy.transform.position - _enemy.Player.position)
                : _enemy.transform.forward;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere;
            away.y = 0f;
            away.Normalize();

            // Tam ters yon kapaliysa biraz saga/sola sapmayi dene.
            for (int i = 0; i < 5; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * away;
                Vector3 target = _enemy.transform.position + dir * RetreatStepDistance;
                if (NavMesh.SamplePosition(target, out var hit, 8f, NavMesh.AllAreas))
                {
                    _enemy.Agent.SetDestination(hit.position);
                    return;
                }
            }
        }
    }
}
