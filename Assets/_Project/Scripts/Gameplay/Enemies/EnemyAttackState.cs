using UnityEngine;

namespace Project.Gameplay.Enemies
{
    public class EnemyAttackState : IEnemyState
    {
        // Saldiri menzilinin biraz disina cikinca hemen kovalamaya donup gidip gelmesin.
        private const float RangeHysteresis = 1.25f;
        // Gorus bir an kesilince (or. oyuncu yan tarafa gecti) hemen birakmasin.
        private const float LoseSightGrace = 0.5f;
        private const float TurnSpeed = 540f; // derece/sn

        private readonly EnemyController _enemy;
        private float _attackTimer;
        private bool _isWindingUp;
        private float _windupTimer;
        private float _noSightTimer;

        public EnemyAttackState(EnemyController enemy)
        {
            _enemy = enemy;
        }

        public void Enter()
        {
            _enemy.Agent.isStopped = true;
            _enemy.Agent.updateRotation = false; // saldirirken donusu biz yapiyoruz
            _attackTimer = 0f;
            _isWindingUp = false;
            _noSightTimer = 0f;
        }

        public void Update()
        {
            FacePlayer();

            float distance = _enemy.DistanceToPlayer();
            _noSightTimer = _enemy.CanSeePlayer() ? 0f : _noSightTimer + Time.deltaTime;

            if (distance > _enemy.AttackRange * RangeHysteresis || _noSightTimer > LoseSightGrace)
            {
                _enemy.ChangeState(new EnemyChaseState(_enemy));
                return;
            }

            if (_isWindingUp)
            {
                _windupTimer -= Time.deltaTime;
                if (_windupTimer <= 0f)
                {
                    // Hazirlik sirasinda oyuncu menzilden ciktiysa (kacti/yana gecti) vurus bosa gider.
                    if (distance <= _enemy.AttackRange * RangeHysteresis) _enemy.DealDamageToPlayer();
                    _isWindingUp = false;
                    _attackTimer = _enemy.AttackCooldown;
                }
                return;
            }

            _attackTimer -= Time.deltaTime;
            if (_attackTimer <= 0f)
            {
                if (_enemy.AttackWindupTime > 0f)
                {
                    _isWindingUp = true;
                    _windupTimer = _enemy.AttackWindupTime;
                    _enemy.BeginAttackWindup();
                }
                else
                {
                    _enemy.DealDamageToPlayer();
                    _attackTimer = _enemy.AttackCooldown;
                }
            }
        }

        public void Exit()
        {
            EnemyAttackTokens.Release(_enemy);
            _enemy.Agent.isStopped = false;
            _enemy.Agent.updateRotation = true;
        }

        private void FacePlayer()
        {
            if (_enemy.Player == null) return;
            Vector3 to = _enemy.Player.position - _enemy.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return;
            Quaternion want = Quaternion.LookRotation(to);
            _enemy.transform.rotation = Quaternion.RotateTowards(_enemy.transform.rotation, want, TurnSpeed * Time.deltaTime);
        }
    }
}
