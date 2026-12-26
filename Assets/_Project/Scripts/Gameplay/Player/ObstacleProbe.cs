using UnityEngine;

namespace Project.Gameplay.Player
{
    /// <summary>
    /// Onundeki alcak engeli olcer: ne kadar yuksek, ustunden gecilebilir mi, obur tarafta basacak yer var mi.
    /// Oyuncunun atlamasi/tirmanmasi ve dusmanlarin cit asmasi ayni hesabi kullanir.
    /// </summary>
    public static class ObstacleProbe
    {
        public struct Result
        {
            public Vector3 top;        // engelin on kenarinin ustu
            public Vector3 landing;    // ayaklarin basacagi yer
            public float height;       // ayaktan engelin ustune
            public float clearance;    // engelin ustundeki bosluk (en fazla 1.8 olculur)
            public bool over;          // true = obur tarafa gecer, false = ustune cikar
        }

        private const float MaxThickness = 1.1f;
        private static readonly RaycastHit[] Hits = new RaycastHit[24];
        private static readonly Collider[] Cols = new Collider[24];

        /// <param name="feet">Ayaklarin bastigi nokta.</param>
        /// <param name="dir">Yatay, birim yon.</param>
        public static bool TryFind(Vector3 feet, Vector3 dir, float reach, float minHeight, float maxHeight,
            float bodyRadius, float bodyHeight, Transform self, out Result result)
        {
            result = default;

            // 1) Onde engel var mi: uc yukseklikte, en yakini.
            float front = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                float h = Mathf.Lerp(minHeight * 0.75f, maxHeight * 0.8f, i / 2f);
                if (Cast(feet + Vector3.up * h, dir, 0.1f, reach, self, 0.5f, out var hit))
                    front = Mathf.Min(front, Vector3.Dot(hit.point - feet, dir));
            }
            if (front > reach + 0.1f) return false;

            // 2) Ust kenar: on yuzun hemen arkasindan asagi bak.
            float topY = float.MinValue;
            for (float d = 0.04f; d <= 0.2f; d += 0.08f)
                if (GroundAt(feet + dir * (front + d), feet.y + maxHeight + 0.45f, feet.y + minHeight * 0.5f, self, out float y)) topY = Mathf.Max(topY, y);
            float height = topY - feet.y;
            if (height < minHeight || height > maxHeight) return false;

            // 3) Ustunden gececek bosluk (pencere pervazi, alcak tavan).
            Vector3 top = new Vector3(feet.x, topY, feet.z) + dir * (front + 0.1f);
            float clearance = 1.8f;
            if (Cast(top + Vector3.up * 0.12f, Vector3.up, 0.1f, 1.7f, self, 2f, out var roof)) clearance = roof.point.y - topY;
            if (clearance < 0.85f) return false;

            // 4) Obur taraf: ustu bitip asagi inen ilk nokta.
            float edge = -1f;
            for (float d = 0.1f; d <= MaxThickness; d += 0.1f)
            {
                bool ground = GroundAt(feet + dir * (front + d), topY + 0.3f, topY - 0.3f, self, out _);
                if (!ground) { edge = front + d; break; }
            }

            result.top = top; result.height = height; result.clearance = clearance;
            if (edge > 0f)
            {
                Vector3 land = feet + dir * (edge + bodyRadius + 0.12f);
                bool path = !Cast(new Vector3(feet.x, topY + 0.42f, feet.z), dir, 0.25f, edge + bodyRadius + 0.1f, self, 2f, out _);
                if (path && GroundAt(land, topY + 0.25f, feet.y - 2.5f, self, out float landY))
                {
                    land.y = landY;
                    if (HasRoom(land, bodyRadius, bodyHeight, self)) { result.landing = land; result.over = true; return true; }
                }
                return false;
            }

            // 5) Genis: ustune cik.
            Vector3 stand = feet + dir * (front + bodyRadius + 0.1f);
            if (!GroundAt(stand, topY + 0.6f, topY - 0.4f, self, out float standY)) return false;
            stand.y = standY;
            if (!HasRoom(stand, bodyRadius, bodyHeight, self)) return false;
            result.landing = stand; result.over = false;
            return true;
        }

        private static bool Ignored(Collider c, Transform self) =>
            c.transform.IsChildOf(self) || c.attachedRigidbody != null || c.GetComponentInParent<IDamageable>() != null;

        /// <param name="maxNormalY">Bundan yatay yuzeyler (zemin, yokus) sayilmaz; 2 = hepsi sayilir.</param>
        private static bool Cast(Vector3 from, Vector3 dir, float radius, float distance, Transform self, float maxNormalY, out RaycastHit best)
        {
            best = default; float d = float.MaxValue;
            int n = Physics.SphereCastNonAlloc(from, radius, dir, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = Hits[i];
                if (h.distance <= 0f || h.distance >= d || h.normal.y > maxNormalY || Ignored(h.collider, self)) continue;
                d = h.distance; best = h;
            }
            return d < float.MaxValue;
        }

        private static bool GroundAt(Vector3 at, float fromY, float toY, Transform self, out float y)
        {
            y = float.MinValue;
            int n = Physics.RaycastNonAlloc(new Vector3(at.x, fromY, at.z), Vector3.down, Hits, fromY - toY, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!Ignored(Hits[i].collider, self)) y = Mathf.Max(y, Hits[i].point.y);
            return y > float.MinValue;
        }

        private static bool HasRoom(Vector3 feet, float radius, float height, Transform self)
        {
            float r = radius * 0.9f;
            int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (r + 0.2f), feet + Vector3.up * (height - r), r, Cols, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!Ignored(Cols[i], self)) return false;
            return true;
        }
    }
}
