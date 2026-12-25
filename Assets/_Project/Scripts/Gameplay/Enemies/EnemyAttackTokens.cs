using System.Collections.Generic;

namespace Project.Gameplay.Enemies
{
    /// <summary>
    /// Ayni anda oyuncuya saldirabilecek dusman sayisini sinirlar. Sirasi gelmeyen dusmanlar
    /// oyuncunun etrafinda dolasip yandan/arkadan firsat kollar - sira sira ayni yerden gelmezler.
    /// </summary>
    public static class EnemyAttackTokens
    {
        public const int MaxAttackers = 2;
        private static readonly HashSet<EnemyController> Holders = new HashSet<EnemyController>();

        public static bool TryAcquire(EnemyController enemy)
        {
            if (Holders.Contains(enemy)) return true;
            Holders.RemoveWhere(e => e == null || e.IsDead || !e.isActiveAndEnabled);
            if (Holders.Count >= MaxAttackers) return false;
            Holders.Add(enemy);
            return true;
        }

        public static bool Holds(EnemyController enemy) => Holders.Contains(enemy);

        public static void Release(EnemyController enemy)
        {
            Holders.Remove(enemy);
        }
    }
}
