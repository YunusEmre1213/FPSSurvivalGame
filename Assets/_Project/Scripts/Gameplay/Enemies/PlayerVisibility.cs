using UnityEngine;

namespace Project.Gameplay.Enemies
{
    /// <summary>
    /// "Oyuncu su noktayi su an gorebilir mi?" kontrolu. Dusman dogurma ve kaybetme kararlarinda
    /// kullanilir: dusmanlar oyuncunun gozu onunde belirmez veya yok olmaz.
    /// </summary>
    public static class PlayerVisibility
    {
        private static Camera _camera;

        private static Camera Cam
        {
            get
            {
                if (_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
                return _camera;
            }
        }

        /// <param name="groundPosition">Noktanin zemindeki konumu.</param>
        /// <param name="height">Kontrol edilecek yukseklik (or. dusmanin gogus/kafa hizasi).</param>
        public static bool IsVisible(Vector3 groundPosition, float height = 1.5f, float maxDistance = 150f)
        {
            var cam = Cam;
            if (cam == null) return false;

            // Alt, orta ve ust noktadan herhangi biri gorunuyorsa gorunur say.
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = groundPosition + Vector3.up * (height * (0.2f + 0.4f * i));
                Vector3 vp = cam.WorldToViewportPoint(p);
                if (vp.z <= 0f || vp.z > maxDistance) continue;
                // Kenarlardan biraz pay: tam ekran kenarinda dogup bir sonraki karede gorunmesin.
                if (vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f || vp.y > 1.1f) continue;

                if (!Physics.Linecast(cam.transform.position, p, out var hit, ~0, QueryTriggerInteraction.Ignore))
                    return true;
                // Carptigi sey noktanin hemen yaninda ise (dusmanin kendisi vb.) gorunur say.
                if ((hit.point - p).sqrMagnitude < 0.6f * 0.6f) return true;
            }
            return false;
        }
    }
}
