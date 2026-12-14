namespace Project.Gameplay.Enemies
{
    public class EnemyStateMachine
    {
        public IEnemyState CurrentState { get; private set; }

        public void ChangeState(IEnemyState newState)
        {
            CurrentState?.Exit();
            CurrentState = newState;
            CurrentState?.Enter();
        }

        /// <summary>Exit cagirmadan durumu temizler (havuzdan yeniden kullanimda; agent henuz hazir olmayabilir).</summary>
        public void Clear()
        {
            CurrentState = null;
        }

        public void Update()
        {
            CurrentState?.Update();
        }
    }
}
