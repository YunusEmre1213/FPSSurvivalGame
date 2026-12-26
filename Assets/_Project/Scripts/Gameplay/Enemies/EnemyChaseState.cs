using UnityEngine;

namespace Project.Gameplay.Enemies
{
    public class EnemyChaseState : IEnemyState
    {
        private const float RepathInterval = 0.2f;
        // Kovalayan dusman bu mesafe icinde gorus konisine bakmadan oyuncuyu takip eder (arkasina gecince kaybetmesin).
        private const float CloseAwarenessRange = 9f;

        private readonly EnemyController _enemy;
        private float _timeSinceLastSeen;
        private Vector3 _lastSeenPosition;
        private float _repathTimer;
        private float _flankSide;

        public EnemyChaseState(EnemyController enemy)
        {
            _enemy = enemy;
        }

        public void Enter()
        {
            _enemy.Agent.isStopped = false;
            _enemy.SetMoveMode(EnemyController.MoveMode.Chase);
            _timeSinceLastSeen = 0f;
            _repathTimer = 0f;
            _lastSeenPosition = _enemy.Player != null ? _enemy.Player.position : _enemy.transform.position;
            // Her dusman farkli bir yandan dolansin.
            _flankSide = (_enemy.GetInstanceID() & 1) == 0 ? 1f : -1f;
        }

        public void Update()
        {
            float distance = _enemy.DistanceToPlayer();
            bool canSee = _enemy.CanSeePlayer() || (distance <= CloseAwarenessRange && _enemy.HasLineOfSight());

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
                EnemyAttackTokens.Release(_enemy);
                _enemy.ChangeState(new EnemyInvestigateState(_enemy, _lastSeenPosition));
                return;
            }

            bool inLungeRange = distance >= _enemy.LungeMinRange && distance <= _enemy.LungeMaxRange;
            bool wantsAttack = canSee && (distance <= _enemy.AttackRange || (inLungeRange && _enemy.CanLungeNow));

            if (wantsAttack && EnemyAttackTokens.TryAcquire(_enemy))
            {
                if (distance <= _enemy.AttackRange) _enemy.ChangeState(new EnemyAttackState(_enemy));
                else _enemy.ChangeState(new EnemyLungeState(_enemy));
                return;
            }

            // Arada cit/alcak duvar varsa ve dolasmak uzunsa ustunden atla.
            if (_enemy.VaultSeeker.Tick(canSee ? _enemy.Player.position : _lastSeenPosition)) return;

            _repathTimer -= Time.deltaTime;
            if (_repathTimer > 0f) return;
            _repathTimer = RepathInterval;

            bool waitingTurn = canSee && !EnemyAttackTokens.Holds(_enemy) && distance <= _enemy.FlankRadius + 3f;
            if (waitingTurn)
            {
                // Sira baskasinda: oyuncunun etrafinda yan tarafa dolan, arkasina gecmeye calis.
                Vector3 fromPlayer = _enemy.transform.position - _enemy.Player.position; fromPlayer.y = 0f;
                if (fromPlayer.sqrMagnitude < 0.01f) fromPlayer = -_enemy.Player.forward;
                Vector3 orbit = Quaternion.Euler(0f, 55f * _flankSide, 0f) * fromPlayer.normalized * _enemy.FlankRadius;
                _enemy.Agent.SetDestination(_enemy.Player.position + orbit);
            }
            else
            {
                // Hafiza suresi icinde son bilinen konuma kos.
                _enemy.Agent.SetDestination(canSee ? _enemy.Player.position : _lastSeenPosition);
            }
        }

        public void Exit()
        {
        }
    }
}
