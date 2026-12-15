using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Project.Gameplay.Enemies
{
    /// <summary>EnemySpawner'daki tip sirasiyla ayni (Elit bekci olamaz).</summary>
    public enum EnemyGuardKind { Oncu = 0, Suru = 1, Wolf = 3 }

    /// <summary>Cevresinde surekli birkac dusman tutulan yer (yuva, kontrol noktasi...).</summary>
    public interface IEnemyGuardSite
    {
        EnemyGuardKind GuardKind { get; }
        Vector3 Center { get; }
        float LeashRadius { get; }
        /// <summary>Faz: 0 gunduz, 1 alacakaranlik, 2 gece.</summary>
        int GuardTarget(int phase);
        bool Contains(Vector3 p, float extra);
        bool TryGetSpawnPoint(out Vector3 position);
    }

    public static class EnemyGuardSites
    {
        private static readonly List<IEnemyGuardSite> _all = new List<IEnemyGuardSite>();
        public static IReadOnlyList<IEnemyGuardSite> All => _all;
        public static void Register(IEnemyGuardSite s) { if (!_all.Contains(s)) _all.Add(s); }
        public static void Unregister(IEnemyGuardSite s) => _all.Remove(s);
    }

    /// <summary>
    /// Genel bekci bolgesi: EnemySpawner bu bolgenin cevresinde her fazda belirtilen sayida dusman tutar.
    /// Bekciler tasmaya baglidir; dolasirken leashRadius disina cikmazlar.
    /// </summary>
    public class EnemyGuardZone : MonoBehaviour, IEnemyGuardSite
    {
        [SerializeField] private EnemyGuardKind kind = EnemyGuardKind.Oncu;
        [Tooltip("Gunduz / alacakaranlik / gece bekci sayisi.")]
        [SerializeField] private Vector3Int guards = new Vector3Int(1, 2, 2);
        [SerializeField] private Vector2 spawnRing = new Vector2(5f, 18f);
        [SerializeField] private float leashRadius = 30f;

        public EnemyGuardKind GuardKind => kind;
        public Vector3 Center => transform.position;
        public float LeashRadius => leashRadius;

        public int GuardTarget(int phase) => phase <= 0 ? guards.x : phase == 1 ? guards.y : guards.z;

        public bool Contains(Vector3 p, float extra)
        {
            Vector3 d = p - Center; d.y = 0f;
            return d.magnitude <= leashRadius + extra;
        }

        public bool TryGetSpawnPoint(out Vector3 position)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                Vector3 c = Center + new Vector3(dir.x, 0f, dir.y) * Random.Range(spawnRing.x, spawnRing.y);
                if (NavMesh.SamplePosition(c, out var hit, 4f, NavMesh.AllAreas)) { position = hit.position; return true; }
            }
            position = default;
            return false;
        }

        private void OnEnable() => EnemyGuardSites.Register(this);
        private void OnDisable() => EnemyGuardSites.Unregister(this);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, spawnRing.x);
            Gizmos.DrawWireSphere(transform.position, spawnRing.y);
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, leashRadius);
        }
    }
}
