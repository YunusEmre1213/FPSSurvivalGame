using UnityEngine;
using Project.Core;

namespace Project.Gameplay.Enemies
{
    public readonly struct NoiseEvent : IGameEvent
    {
        public readonly Vector3 Position;
        public readonly float Radius;
        /// <summary>Oyuncunun adimi/inisi: kisa menzilli ve surekli. Silah sesi gibi butun bolgeyi ayaga kaldirmaz.</summary>
        public readonly bool IsFootstep;

        public NoiseEvent(Vector3 position, float radius, bool isFootstep = false)
        {
            Position = position;
            Radius = radius;
            IsFootstep = isFootstep;
        }
    }
}