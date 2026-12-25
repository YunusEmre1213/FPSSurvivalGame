using UnityEngine;

namespace Project.Gameplay.Enemies
{
    /// <summary>
    /// Sicrama saldirisi: kisa hazirlik (comelir, hirlar) -> oyuncunun o anki yerine dogru firlar -> toparlanir.
    /// Hedef sicrama basinda kilitlenir; oyuncu zamaninda yana kacarsa saldiri bosa gider.
    /// </summary>
    public class EnemyLungeState : IEnemyState
    {
        private enum Phase { Windup, Leap, Recover }

        private const float HitDistance = 1.3f;
        private const float LeapHeight = 0.35f;
        private const float TurnSpeed = 720f;

        private readonly EnemyController _enemy;
        private HitReaction _reaction;
        private Phase _phase;
        private float _timer;
        private Vector3 _leapDir;
        private float _leapSpeed;
        private bool _hitDone;

        public EnemyLungeState(EnemyController enemy)
        {
            _enemy = enemy;
        }

        public void Enter()
        {
            _reaction = _enemy.GetComponent<HitReaction>();
            _enemy.Agent.isStopped = true;
            _enemy.Agent.updateRotation = false;
            _enemy.Agent.velocity = Vector3.zero;
            _enemy.IsLunging = true;
            _enemy.StartLungeCooldown();
            _enemy.GetComponent<EnemyAudioController>()?.PlayGrowl();
            _phase = Phase.Windup;
            _timer = _enemy.LungeWindup;
            _hitDone = false;
        }

        public void Update()
        {
            float dt = Time.deltaTime;
            _timer -= dt;

            switch (_phase)
            {
                case Phase.Windup:
                    Face(_enemy.Player != null ? _enemy.Player.position : _enemy.transform.position + _enemy.transform.forward);
                    // Comelme: hazirlik boyunca model biraz alcalir.
                    _reaction?.SetLift(-0.12f * (1f - Mathf.Clamp01(_timer / _enemy.LungeWindup)));
                    if (_timer <= 0f) BeginLeap();
                    break;

                case Phase.Leap:
                {
                    float total = _enemy.LungeDuration;
                    float k = 1f - Mathf.Clamp01(_timer / total);   // 0 -> 1
                    // Carptiktan sonra oyuncunun icinden gecmesin: ileri gitmeyi kes, sadece yay bitsin.
                    if (!_hitDone && _enemy.Agent.enabled && _enemy.Agent.isOnNavMesh)
                        _enemy.Agent.Move(_leapDir * _leapSpeed * dt);
                    _reaction?.SetLift(Mathf.Sin(k * Mathf.PI) * LeapHeight);

                    if (!_hitDone && _enemy.Player != null)
                    {
                        Vector3 d = _enemy.Player.position - _enemy.transform.position; d.y = 0f;
                        if (d.magnitude <= HitDistance)
                        {
                            _hitDone = true;
                            _enemy.DealDamageToPlayer(LungeDamageMultiplier());
                        }
                    }
                    if (_timer <= 0f)
                    {
                        _reaction?.SetLift(0f);
                        _phase = Phase.Recover;
                        _timer = _enemy.LungeRecover;
                    }
                    break;
                }

                case Phase.Recover:
                    if (_timer <= 0f) _enemy.ChangeState(new EnemyChaseState(_enemy));
                    break;
            }
        }

        public void Exit()
        {
            _reaction?.SetLift(0f);
            _enemy.IsLunging = false;
            _enemy.Agent.isStopped = false;
            _enemy.Agent.updateRotation = true;
            EnemyAttackTokens.Release(_enemy);
        }

        private float LungeDamageMultiplier() => _enemy.LungeDamageMultiplier;

        private void BeginLeap()
        {
            _reaction?.SetLift(0f);
            Vector3 target = _enemy.Player != null ? _enemy.Player.position : _enemy.transform.position + _enemy.transform.forward * 3f;
            Vector3 to = target - _enemy.transform.position; to.y = 0f;
            float dist = Mathf.Min(to.magnitude, _enemy.LungeMaxRange + 1f) + 0.8f;   // biraz ileri: oyuncu yerinde kalirsa kesin carpsin
            _leapDir = to.sqrMagnitude > 0.001f ? to.normalized : _enemy.transform.forward;
            _leapSpeed = dist / Mathf.Max(0.05f, _enemy.LungeDuration);
            _enemy.transform.rotation = Quaternion.LookRotation(_leapDir);
            _enemy.BeginAttackWindup();   // saldiri animasyonu
            _phase = Phase.Leap;
            _timer = _enemy.LungeDuration;
        }

        private void Face(Vector3 point)
        {
            Vector3 to = point - _enemy.transform.position; to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return;
            _enemy.transform.rotation = Quaternion.RotateTowards(_enemy.transform.rotation, Quaternion.LookRotation(to), TurnSpeed * Time.deltaTime);
        }
    }
}
