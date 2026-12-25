using UnityEngine;
using UnityEngine.AI;

namespace Project.Gameplay.Enemies
{
    public class EnemyInvestigateState : IEnemyState
    {
        // Hedefe bu kadar surede varamazsa (yol yok / kapali alan) oldugu yerde arastirmaya baslar.
        private const float MaxTravelTime = 20f;

        private readonly EnemyController _enemy;
        private readonly Vector3 _lastKnownPosition;
        private float _investigateTimer;
        private float _travelTimer;
        private bool _hasArrived;

        public EnemyInvestigateState(EnemyController enemy, Vector3 lastKnownPosition)
        {
            _enemy = enemy;
            _lastKnownPosition = lastKnownPosition;
        }

        public void Enter()
        {
            _enemy.Agent.isStopped = false;
            _enemy.SetMoveMode(EnemyController.MoveMode.Alert);
            _investigateTimer = _enemy.InvestigateDuration;
            _travelTimer = MaxTravelTime;
            _hasArrived = false;

            Vector3 target = _lastKnownPosition;
            if (NavMesh.SamplePosition(_lastKnownPosition, out var hit, 4f, NavMesh.AllAreas))
                target = hit.position;

            // Ulasilamayan noktaya gitmeye calisip sonsuza kadar takilmasin.
            if (!_enemy.Agent.SetDestination(target)) _hasArrived = true;
        }

        public void Update()
        {
            if (_enemy.CanSeePlayer())
            {
                _enemy.ChangeState(new EnemyChaseState(_enemy));
                return;
            }

            if (!_hasArrived)
            {
                _travelTimer -= Time.deltaTime;
                bool reached = !_enemy.Agent.pathPending && _enemy.Agent.remainingDistance <= _enemy.Agent.stoppingDistance + 0.1f;
                bool blocked = !_enemy.Agent.pathPending && _enemy.Agent.pathStatus == NavMeshPathStatus.PathInvalid;
                bool stuck = !_enemy.Agent.pathPending && _enemy.Agent.pathStatus == NavMeshPathStatus.PathPartial
                             && _enemy.Agent.remainingDistance <= _enemy.Agent.stoppingDistance + 0.1f;
                if (reached || blocked || stuck || _travelTimer <= 0f)
                {
                    _hasArrived = true;
                    _enemy.Agent.ResetPath();
                }
                return;
            }

            _investigateTimer -= Time.deltaTime;
            if (_investigateTimer <= 0f)
            {
                _enemy.ChangeState(new EnemyPatrolState(_enemy));
            }
        }

        public void Exit()
        {
        }
    }
}
