using Project.Core;
using Project.Data;

namespace Project.Systems
{

    public class MissionStartedEvent : IGameEvent
    {
        public MissionData Mission { get; }

        public MissionStartedEvent(MissionData mission)
        {
            Mission = mission;
        }
    }
}