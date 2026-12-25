namespace Project.Gameplay
{
    /// <summary>Vurulan seyin bu isabetle olup olmedigini silaha bildirir (oldurme isareti/sesi icin).</summary>
    public interface IHealthState
    {
        bool IsDead { get; }
    }
}
