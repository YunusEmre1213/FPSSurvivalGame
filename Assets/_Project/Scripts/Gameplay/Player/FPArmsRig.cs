using UnityEngine;
using UnityEngine.Rendering;

namespace Project.Gameplay.Player
{
    /// <summary>
    /// Birinci sahis kol modelini (FP_Arms.fbx) kameraya Blender'daki FP_Cam ile birebir ayni sekilde oturtur.
    /// Modelin icindeki FP_CamPoint / FP_CamFwd / FP_CamUp isaretleri kullanilir; Blender-Unity eksen
    /// donusumunden bagimsizdir. Kurulum: "Bozulma > FP Kollari Kur".
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class FPArmsRig : MonoBehaviour
    {
        private void Awake()
        {
            Align();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true; // kameraya cok yakin, yanlis culling olmasin
            }
        }

        // FBX'in kok dugumune animasyon egrisi yazilirsa bile kollar kameradan kaymasin.
        private void LateUpdate()
        {
            if (_p == null) return;
            transform.localRotation = _rot;
            transform.localPosition = _pos;
        }

        private Transform _p;
        private Quaternion _rot;
        private Vector3 _pos;

        [ContextMenu("Kameraya Hizala")]
        public void Align()
        {
            Transform p = FindDeep(transform, "FP_CamPoint");
            Transform f = FindDeep(transform, "FP_CamFwd");
            Transform u = FindDeep(transform, "FP_CamUp");
            if (p == null || f == null || u == null)
            {
                Debug.LogWarning("[FPArmsRig] FP_CamPoint/FP_CamFwd/FP_CamUp isaretleri bulunamadi.", this);
                return;
            }

            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            Vector3 cp = transform.InverseTransformPoint(p.position);
            Vector3 cf = transform.InverseTransformPoint(f.position) - cp;
            Vector3 cu = transform.InverseTransformPoint(u.position) - cp;
            Quaternion markerRot = Quaternion.LookRotation(cf, cu); // isaretlerin modele gore yonu

            // Ebeveyn (kamera) uzayinda: isaret ileri = +Z, yukari = +Y, nokta = orijin.
            Quaternion rot = Quaternion.Inverse(markerRot);
            transform.localRotation = rot;
            transform.localPosition = -(rot * cp);
            _p = p; _rot = transform.localRotation; _pos = transform.localPosition;
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
