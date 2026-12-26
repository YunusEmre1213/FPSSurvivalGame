using System.Collections.Generic;

namespace Project.Gameplay.Interaction
{
    /// <summary>
    /// Oyuncunun menzilinde F ile alinacak esya var mi. Varsa F once onu alir, yoksa dolap/not/ates gibi seyleri kullanir.
    /// </summary>
    public static class PickupFocus
    {
        private static readonly HashSet<object> InRange = new HashSet<object>();

        public static bool Any => InRange.Count > 0;
        public static void Enter(object item) => InRange.Add(item);
        public static void Exit(object item) => InRange.Remove(item);

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => InRange.Clear();
    }
}
