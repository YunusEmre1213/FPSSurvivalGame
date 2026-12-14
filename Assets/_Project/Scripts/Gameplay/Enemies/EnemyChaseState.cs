using UnityEngine;

namespace Project.Gameplay.Enemies
{
    public class EnemyChaseState : IEnemyState
    {
        private const float RepathInterval = 0.2f;

        private readonly EnemyController _enemy;
        private float _timeSinceLastSeen;
        private Vector3 _lastSeenPosition;
        private float _repathTimer;

        public EnemyChaseState(EnemyController enemy)
        {
            _enemy = enemy;
        }

        public void Enter()
        {
            _enemy.Agent.isStopped = false;
            _timeSinceLastSeen = 0f;
            _repathTimer = 0f;
            _lastSeenPosition = _enemy.Player != null ? _enemy.Player.position : _enemy.transform.position;
        }

        public void Update()
        {
            bool canSee = _enemy.CanSeePlayer();
            float distance = _enemy.DistanceToPlayer();

            if (canSee)
            {
                _timeSinceLastSeen = 0f;
                _lastSeenPosition = _enemy.Player.position;
            }
            else
            {
                _timeSinceLastSeen += Time.deltaTime;
            }

            if (distance > _enemy.LoseTargetRange || _timeSinceLastSeen > _enemy.SightMemoryDuration)
            {
                // Oyuncunun SU ANKI konumunu degil, en son GORULDUGU yeri arastir (duvar arkasindan "gormesin").
                _enemy.ChangeState(new EnemyInvestigateState(_enemy, _lastSeenPosition));
                return;
            }

            if (canSee && distance <= _enemy.AttackRange)
            {
                _enemy.ChangeState(new EnemyAttackState(_enemy));
                return;
            }

            // Hafiza suresi icinde son bilinen konuma kos; yolu her karede degil araliklarla guncelle.
            _repathTimer -= Time.deltaTime;
            if (_repathTimer <= 0f)
            {
                _repathTimer = RepathInterval;
                _enemy.Agent.SetDestination(canSee ? _enemy.Player.position : _lastSeenPosition);
            }
        }

        public void Exit()
        {
        }
    }
}
