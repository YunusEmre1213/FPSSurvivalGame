using System;
using UnityEngine;

namespace Project.Gameplay.Player
{
    public enum GroundSurface { Grass, Leaves, Mud, Dirt, Gravel, Wood, Metal, Rock }

    /// <summary>
    /// Zemine gore adim, ziplama ve inis sesleri. Resources/FootstepLibrary varligindan yuklenir;
    /// "Bozulma > Ses > Adim Kutuphanesini Kur" menusu ses paketinden doldurur.
    /// </summary>
    public class FootstepLibrary : ScriptableObject
    {
        [Serializable]
        public class Set
        {
            public GroundSurface surface;
            public AudioClip[] walk;
            public AudioClip[] run;
            public AudioClip[] jump;
            public AudioClip[] land;
            [Range(0f, 1.5f)] public float volume = 1f;
            [Tooltip("Dusmanlarin duydugu mesafe carpani: cakil ve metal ele verir, cim ve camur saklar.")]
            [Range(0.3f, 2f)] public float loudness = 1f;
        }

        public Set[] sets = Array.Empty<Set>();

        public Set Get(GroundSurface surface)
        {
            foreach (var s in sets) if (s.surface == surface) return s;
            return null;
        }
    }
}
