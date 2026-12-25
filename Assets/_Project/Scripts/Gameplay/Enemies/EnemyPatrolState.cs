using UnityEngine;
using UnityEngine.AI;
using Project.Core;

namespace Project.Gameplay.Enemies
{
    public class EnemyPatrolState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _waitTimer;
        private bool _isWaiting;
        private int _pointsVisited;

        public EnemyPatrolState(EnemyController enemy)
        {
            _enemy = enemy;
        }

        public void Enter()
        {
            _isWaiting = false;
            _enemy.Agent.isStopped = false;
            _enemy.SetMoveMode(EnemyController.MoveMode.Patrol);
            PickNewDestination();
        }

        public void Update()
        {
            if (_enemy.CanSeePlayer())
            {
                EventBus.Publish(new EnemyAlertEvent(_enemy.Player.position, _enemy.gameObject));
                _enemy.ChangeState(new EnemyChaseState(_enemy));
                return;
            }

            if (!_enemy.Agent.pathPending && _enemy.Agent.remainingDistance <= _enemy.Agent.stoppingDistance)
            {
                if (!_isWaiting)
                {
                    _isWaiting = true;
                    _waitTimer = _enemy.PatrolWaitTime * Random.Range(0.6f, 1.6f);
                }
                else
                {
                    _waitTimer -= Time.deltaTime;
                    if (_waitTimer <= 0f)
                    {
                        _isWaiting = false;
                        PickNewDestination();
                    }
                }
            }
        }

        public void Exit()
        {
        }

        private void PickNewDestination()
        {
            // Dolasma: birkac noktadan sonra devriye merkezini biraz ilerlet; harita boyunca yavasca gezinsin.
            _pointsVisited++;
            if (_enemy.RoamRadius > 0f && _enemy.RoamEveryPatrolPoints > 0 && _pointsVisited % _enemy.RoamEveryPatrolPoints == 0)
            {
                Vector2 o = Random.insideUnitCircle * _enemy.RoamRadius;
                Vector3 candidate = _enemy.SpawnPosition + new Vector3(o.x, 0f, o.y);
                if (NavMesh.SamplePosition(candidate, out var anchorHit, 6f, NavMesh.AllAreas))
                    _enemy.MovePatrolAnchor(anchorHit.position);
            }

            var randomOffset = Random.insideUnitSphere * _enemy.PatrolRadius;
            randomOffset.y = 0f;
            var destination = _enemy.SpawnPosition + randomOffset;

            if (NavMesh.SamplePosition(destination, out var hit, Mathf.Max(2f, _enemy.PatrolRadius), NavMesh.AllAreas))
            {
                _enemy.Agent.SetDestination(hit.position);
            }
        }
    }
}
