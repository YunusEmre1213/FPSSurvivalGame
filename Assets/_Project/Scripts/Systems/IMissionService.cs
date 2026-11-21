using System.Collections.Generic;
using Project.Core;
using Project.Data;

namespace Project.Systems
{
    public interface IMissionService : IGameService
    {
        MissionData ActiveMission { get; }
        ObjectiveData CurrentObjective { get; }

        IReadOnlyList<MissionData> CompletedMissions { get; }

        int ObjectiveProgress { get; }

        int ObjectiveTarget { get; }

        void StartMission(MissionData mission);
    }
}