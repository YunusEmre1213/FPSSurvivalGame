using Project.Core;

namespace Project.Systems
{
    public class DifficultyAdjustedEvent : IGameEvent
    {
        public float NewMultiplier { get; }
        public string Reasoning { get; }

        public DifficultyAdjustedEvent(float newMultiplier, string reasoning)
        {
            NewMultiplier = newMultiplier;
            Reasoning = reasoning;
        }
    }
}