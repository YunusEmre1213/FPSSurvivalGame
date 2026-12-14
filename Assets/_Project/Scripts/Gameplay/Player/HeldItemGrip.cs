using UnityEngine;

namespace Project.Gameplay.Player
{
    /// <summary>
    /// Elde tutulan modeli (balta, tabanca, kova, fener) karakterin sag eline otomatik oturtur.
    ///
    /// Model icinde su bos objeler olmalidir (Blender'da eklendi):
    ///   GripPoint   - yumrugun ortasina gelecek nokta
    ///   GripAxis    - GripPoint'ten bas parmak tarafina dogru (sap ekseni)
    ///   GripForward - GripPoint'ten parmak eklemlerinin baktigi yone dogru
    ///
    /// El cercevesi Humanoid kemiklerinden hesaplanir (isaret/serce parmak kokleri ve orta parmak),
    /// bu yuzden Blender/Unity eksen donusumlerinden bagimsizdir. Isaretleri olmayan eski modellere
    /// dokunulmaz (false doner).
    /// </summary>
    public static class HeldItemGrip
    {
        public const string GripPointName = "GripPoint";
        public const string GripAxisName = "GripAxis";
        public const string GripForwardName = "GripForward";
        public const string PivotName = "GripAlign";

        // El uzunluguna (bilek -> orta parmak koku) oranla yumruk merkezi.
        // Blender'daki animasyonlar da ayni degerlerle hazirlandi; degistirirsen ikisini birlikte degistir.
        private const float BackFromKnuckles = 0.36f;
        private const float TowardPalm = 0.26f;

        public static bool Apply(GameObject instance, Transform socket)
        {
            if (instance == null || socket == null) return false;
            Transform root = instance.transform;

            Transform gp = FindDeep(root, GripPointName);
            Transform ga = FindDeep(root, GripAxisName);
            Transform gf = FindDeep(root, GripForwardName);
            if (gp == null || ga == null || gf == null) return false;

            // 1) Tercih edilen yol: FP kol modelinde (FP_Arms.fbx) Blender'da elin icine yerlestirilmis
            //    HoldPoint_X / HoldAxis_X / HoldFwd_X isaretleri. Esya bunlara birebir oturtulur.
            string itemKey = instance.name.Replace("(Clone)", "").Trim();
            if (itemKey.StartsWith("Held_")) itemKey = itemKey.Substring(5);
            Transform searchRoot = socket.root;
            Transform hp = FindDeep(searchRoot, "HoldPoint_" + itemKey);
            Transform ha = FindDeep(searchRoot, "HoldAxis_" + itemKey);
            Transform hf = FindDeep(searchRoot, "HoldFwd_" + itemKey);
            if (hp != null && ha != null && hf != null)
            {
                root.localPosition = Vector3.zero;
                root.localRotation = Quaternion.identity;
                Vector3 h0 = root.InverseTransformPoint(hp.position);
                Vector3 hAxis = root.InverseTransformPoint(ha.position) - h0;
                Vector3 hFwd = Vector3.ProjectOnPlane(root.InverseTransformPoint(hf.position) - h0, hAxis);
                AlignUnderPivot(root, gp, ga, gf, Quaternion.LookRotation(hFwd, hAxis), h0);

                // Birinci sahis modeli: golge dusurmesin, kendi isigini kesmesin.
                foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return true;
            }

            Animator animator = socket.GetComponentInParent<Animator>();
            if (animator == null || !animator.isHuman)
            {
                Debug.LogWarning($"[HeldItemGrip] '{socket.name}' ustunde Humanoid Animator yok - '{instance.name}' hizalanamadi.", socket);
                return false;
            }

            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform index = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            Transform little = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            Transform middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            if (hand == null || index == null || little == null || middle == null)
            {
                Debug.LogWarning("[HeldItemGrip] Sag el / parmak kemikleri Humanoid avatarda bulunamadi.", animator);
                return false;
            }

            if (!socket.IsChildOf(hand))
            {
                Debug.LogWarning($"[HeldItemGrip] '{socket.name}' sag elin (RightHand) altinda degil - model eli takip etmez, hizalama atlandi.", socket);
                return false;
            }

            // Kok objeyi sokete gore sifirla; kontrolculer offsetleri sonra uygular.
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;

            // --- El cercevesi (kok uzayinda) ---
            Vector3 h = root.InverseTransformPoint(hand.position);
            Vector3 i = root.InverseTransformPoint(index.position);
            Vector3 p = root.InverseTransformPoint(little.position);
            Vector3 m = root.InverseTransformPoint(middle.position);

            Vector3 across = (i - p).normalized;                              // serce -> isaret (bas parmak tarafi)
            Vector3 along = Vector3.ProjectOnPlane(m - h, across).normalized; // bilek -> parmaklar
            Vector3 palm = Vector3.Cross(along, across);                      // avuc ici yonu (Unity sol el koordinati)
            float handLength = (m - h).magnitude;
            Vector3 fist = (i + p) * 0.5f - along * (BackFromKnuckles * handLength) + palm * (TowardPalm * handLength);

            AlignUnderPivot(root, gp, ga, gf, Quaternion.LookRotation(along, across), fist);
            return true;
        }

        /// <summary>Esyanin GripPoint/Axis/Forward cercevesini, kok uzayinda verilen hedef cerceveye oturtur.</summary>
        private static void AlignUnderPivot(Transform root, Transform gp, Transform ga, Transform gf, Quaternion targetRot, Vector3 targetPoint)
        {
            Vector3 g0 = root.InverseTransformPoint(gp.position);
            Vector3 itemUp = root.InverseTransformPoint(ga.position) - g0;
            Vector3 itemFwd = Vector3.ProjectOnPlane(root.InverseTransformPoint(gf.position) - g0, itemUp);
            Quaternion rel = targetRot * Quaternion.Inverse(Quaternion.LookRotation(itemFwd, itemUp));

            // Tum cocuklari bir pivotun altina al; kok transform kontrolcu offsetleri icin serbest kalir.
            var pivot = new GameObject(PivotName).transform;
            pivot.SetParent(root, false);
            for (int c = root.childCount - 1; c >= 0; c--)
            {
                Transform child = root.GetChild(c);
                if (child != pivot) child.SetParent(pivot, false);
            }
            pivot.localRotation = rel;
            pivot.localPosition = targetPoint - rel * g0;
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
