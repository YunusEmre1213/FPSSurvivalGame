// Bozulma - Gorev gunlugu (J) panelini acik sahnede temiz bir duzenle yeniden kurar.
// Mevcut yazi objelerini (ActiveMissionTitleText, ObjectiveRowN, CompletedRowN ...) bulup yeniden kullanir,
// eksikleri olusturur, elle konumlandirma yerine Layout Group + kaydirma (ScrollRect) kullanir ve
// QuestLogController referanslarini baglar.
// Menu: Bozulma/Gorev Panelini Duzelt   (sonra sahneyi kaydet: Ctrl+S)
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Project.UI;

public static class QuestLogPanelSetup
{
    const float PanelW = 760f, PanelH = 560f;
    const int ObjectiveRows = 6;
    const int CompletedRows = 8;

    static readonly Color TextMain = new Color(0.847f, 0.871f, 0.831f);
    static readonly Color TextDim = new Color(0.60f, 0.64f, 0.60f);
    static readonly Color Accent = new Color(0.56f, 0.72f, 0.60f);

    [MenuItem("Bozulma/Gorev Panelini Duzelt")]
    public static void Rebuild()
    {
        var controller = Object.FindFirstObjectByType<QuestLogController>(FindObjectsInactive.Include);
        if (controller == null)
        {
            Debug.LogError("[GorevPaneli] Sahnede QuestLogController bulunamadi.");
            return;
        }

        var so = new SerializedObject(controller);
        var panelGo = so.FindProperty("panelRoot").objectReferenceValue as GameObject;
        if (panelGo == null)
        {
            var found = Resources.FindObjectsOfTypeAll<RectTransform>()
                .FirstOrDefault(r => r.name == "QuestLogPanel" && r.gameObject.scene == controller.gameObject.scene);
            panelGo = found != null ? found.gameObject : null;
        }
        if (panelGo == null)
        {
            Debug.LogError("[GorevPaneli] QuestLogPanel bulunamadi.");
            return;
        }
        if (panelGo == controller.gameObject)
        {
            Debug.LogError("[GorevPaneli] QuestLogController panelin kendi objesinde olmamali (kapaninca kendini de kapatir).");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(panelGo, "Gorev Paneli Duzelt");
        var panel = (RectTransform)panelGo.transform;

        // Var olan yazilari isimle topla (hangi alt objede olursa olsun).
        var texts = new Dictionary<string, TMP_Text>();
        foreach (var t in panelGo.GetComponentsInChildren<TMP_Text>(true))
            if (!texts.ContainsKey(t.name)) texts[t.name] = t;

        TMP_Text styleSource = texts.TryGetValue("ActiveMissionTitleText", out var st) ? st : texts.Values.FirstOrDefault();
        TMP_FontAsset font = styleSource != null ? styleSource.font : TMP_Settings.defaultFontAsset;

        // ---------------------------------------------------------------- panel
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(PanelW, PanelH);
        panel.localScale = Vector3.one;
        panel.localRotation = Quaternion.identity;
        var bg = panelGo.GetComponent<Image>();
        if (bg != null)
        {
            var c = bg.color; c.a = 0.97f; bg.color = c;   // oyun dunyasi yazilarin arkasinda okunmayi bozmasin
            bg.raycastTarget = true;
        }
        foreach (var lg in panelGo.GetComponents<LayoutGroup>()) Object.DestroyImmediate(lg);
        foreach (var f in panelGo.GetComponents<ContentSizeFitter>()) Object.DestroyImmediate(f);

        // ---------------------------------------------------------------- iskelet
        var header = Text(texts, "HeaderText", panel, font, 15, FontStyles.Bold, TextDim);
        header.text = "GÖREV GÜNLÜĞÜ";
        header.characterSpacing = 6f;
        Place(header.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(10, -26), new Vector2(-108, 22));

        var headerLine = Line("HeaderLine", panel);
        Place(headerLine, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(10, -54), new Vector2(-108, 2));

        var scrollGo = Child("Scroll", panel);
        var scrollRt = (RectTransform)scrollGo.transform;
        Place(scrollRt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        scrollRt.offsetMin = new Vector2(54, 92);    // sol, alt (kapat butonu alani)
        scrollRt.offsetMax = new Vector2(-44, -66);  // sag, ust (baslik alani)
        var scroll = Get<ScrollRect>(scrollGo);
        Get<RectMask2D>(scrollGo);
        var scrollImg = Get<Image>(scrollGo);         // fare tekerlegi icin raycast hedefi
        scrollImg.color = new Color(0, 0, 0, 0);

        var content = (RectTransform)Child("Content", scrollRt).transform;
        Place(content, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
        var vlg = Get<VerticalLayoutGroup>(content.gameObject);
        vlg.spacing = 6f;
        vlg.padding = new RectOffset(0, 8, 4, 8);
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        var fit = Get<ContentSizeFitter>(content.gameObject);
        fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.content = content;
        scroll.viewport = scrollRt;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        scroll.inertia = false;   // panel acikken Time.timeScale = 0
        scroll.verticalScrollbar = null;

        // ---------------------------------------------------------------- aktif gorev
        var title = Text(texts, "ActiveMissionTitleText", content, font, 26, FontStyles.Bold, TextMain);
        title.text = "Görev Adı";
        var empty = Text(texts, "EmptyStateText", content, font, 19, FontStyles.Italic, TextDim);
        empty.text = "Şu anda aktif bir görev yok.";

        var objList = (RectTransform)Child("ActiveObjectiveList", content).transform;
        var objVlg = Get<VerticalLayoutGroup>(objList.gameObject);
        objVlg.spacing = 4f;
        objVlg.padding = new RectOffset(14, 0, 2, 2);
        objVlg.childControlWidth = objVlg.childControlHeight = true;
        objVlg.childForceExpandWidth = true;
        objVlg.childForceExpandHeight = false;

        var objectiveRows = new List<TMP_Text>();
        for (int i = 0; i < ObjectiveRows; i++)
        {
            var row = Text(texts, "ObjectiveRow" + i, objList, font, 18, FontStyles.Normal, TextMain);
            row.text = "•  Hedef metni";
            objectiveRows.Add(row);
        }

        var spacer = Child("Spacer", content);
        var spLe = Get<LayoutElement>(spacer);
        spLe.minHeight = spLe.preferredHeight = 14f;

        var divider = Line("SectionLine", content);
        var dvLe = Get<LayoutElement>(divider.gameObject);
        dvLe.minHeight = dvLe.preferredHeight = 2f;

        // ---------------------------------------------------------------- tamamlananlar
        var completedHeader = Text(texts, "CompletedHeaderText", content, font, 16, FontStyles.Bold, Accent);
        completedHeader.text = "TAMAMLANAN GÖREVLER";
        completedHeader.characterSpacing = 4f;
        completedHeader.margin = new Vector4(0, 6, 0, 2);

        var compList = (RectTransform)Child("CompletedList", content).transform;
        var compVlg = Get<VerticalLayoutGroup>(compList.gameObject);
        compVlg.spacing = 2f;
        compVlg.padding = new RectOffset(14, 0, 0, 0);
        compVlg.childControlWidth = compVlg.childControlHeight = true;
        compVlg.childForceExpandWidth = true;
        compVlg.childForceExpandHeight = false;

        var completedRows = new List<TMP_Text>();
        for (int i = 0; i < CompletedRows; i++)
        {
            var row = Text(texts, "CompletedRow" + i, compList, font, 16, FontStyles.Normal, TextDim);
            row.text = "✓  Tamamlanan görev";
            completedRows.Add(row);
        }
        var completedEmpty = Text(texts, "CompletedEmptyText", content, font, 16, FontStyles.Italic, TextDim);
        completedEmpty.text = "Henüz tamamlanan görev yok.";
        completedEmpty.margin = new Vector4(14, 0, 0, 0);

        // Sira: baslik, bos yazi, hedefler, bosluk, cizgi, tamamlananlar
        int idx = 0;
        foreach (var t in new Transform[] { title.transform, empty.transform, objList, spacer.transform, divider, completedHeader.transform, compList, completedEmpty.transform })
            t.SetSiblingIndex(idx++);

        // ---------------------------------------------------------------- alt kisim
        var hint = Text(texts, "HintText", panel, font, 14, FontStyles.Normal, TextDim);
        hint.text = "<b>J</b> / <b>Esc</b>  kapat";
        Place(hint.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(56, 34), new Vector2(260, 24));

        var closeBtn = panelGo.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "CloseButton");
        if (closeBtn != null)
        {
            Place((RectTransform)closeBtn.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-44, 24), new Vector2(170, 50));
            closeBtn.transform.SetAsLastSibling();
            var lbl = closeBtn.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null)
            {
                lbl.text = "Kapat";
                lbl.fontSize = 18;
                lbl.alignment = TextAlignmentOptions.Center;
                lbl.color = TextMain;
            }
        }

        // Ad duzeninin disinda kalan eski / bos objeleri temizle (yeniden kullanilanlar haric).
        var keep = new HashSet<Transform> { header.transform, headerLine, scrollRt, hint.transform };
        if (closeBtn != null) keep.Add(closeBtn.transform);
        foreach (Transform ch in panel.Cast<Transform>().ToList())
        {
            if (keep.Contains(ch)) continue;
            // panelin dogrudan altinda kalan baska her sey eski elle duzenden artiktir
            Undo.DestroyObjectImmediate(ch.gameObject);
        }

        // Fazla eski satirlar (ObjectiveRow6+, CompletedRow8+) hedef listelerin icinde kalmissa sil.
        foreach (var t in objList.GetComponentsInChildren<TMP_Text>(true))
            if (!objectiveRows.Contains(t)) Undo.DestroyObjectImmediate(t.gameObject);
        foreach (var t in compList.GetComponentsInChildren<TMP_Text>(true))
            if (!completedRows.Contains(t)) Undo.DestroyObjectImmediate(t.gameObject);

        // ---------------------------------------------------------------- referanslar
        so.FindProperty("panelRoot").objectReferenceValue = panelGo;
        so.FindProperty("scrollRect").objectReferenceValue = scroll;
        so.FindProperty("activeMissionTitleText").objectReferenceValue = title;
        so.FindProperty("emptyStateText").objectReferenceValue = empty;
        so.FindProperty("completedEmptyText").objectReferenceValue = completedEmpty;
        so.FindProperty("closeButton").objectReferenceValue = closeBtn;
        SetArray(so.FindProperty("objectiveRows"), objectiveRows);
        SetArray(so.FindProperty("completedMissionRows"), completedRows);
        so.ApplyModifiedProperties();

        // Editorde kapali birak; oyun basinda zaten kapatiliyor.
        panelGo.SetActive(false);

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
        Selection.activeGameObject = panelGo;
        Debug.Log("[GorevPaneli] Panel yeniden kuruldu. Sahneyi kaydetmeyi unutma (Ctrl+S).");
    }

    // ------------------------------------------------------------------ yardimcilar

    static TMP_Text Text(Dictionary<string, TMP_Text> pool, string name, Transform parent, TMP_FontAsset font, float size, FontStyles style, Color color)
    {
        if (!pool.TryGetValue(name, out var t) || t == null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Gorev Paneli");
            go.layer = parent.gameObject.layer;
            t = go.AddComponent<TextMeshProUGUI>();
            pool[name] = t;
        }
        t.transform.SetParent(parent, false);
        t.gameObject.SetActive(true);
        var rt = t.rectTransform;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(0, 30);
        if (font != null) t.font = font;
        t.fontSize = size;
        t.enableAutoSizing = false;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        t.richText = true;
        t.raycastTarget = false;
        t.margin = Vector4.zero;
        t.characterSpacing = 0f;
        foreach (var le in t.GetComponents<LayoutElement>()) Object.DestroyImmediate(le);
        foreach (var f in t.GetComponents<ContentSizeFitter>()) Object.DestroyImmediate(f);
        return t;
    }

    static GameObject Child(string name, Transform parent)
    {
        var existing = parent.Find(name);
        GameObject go;
        if (existing == null)
        {
            go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Gorev Paneli");
            go.layer = parent.gameObject.layer;
        }
        else go = existing.gameObject;

        // Baska bir yerde (ornegin panelin altinda) ayni isimde eski bir obje varsa onu tasi.
        go.transform.SetParent(parent, false);
        go.SetActive(true);
        var rt = (RectTransform)go.transform;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = Vector2.zero;
        return go;
    }

    static RectTransform Line(string name, Transform parent)
    {
        var go = Child(name, parent);
        var img = Get<Image>(go);
        img.sprite = null;
        img.color = new Color(0.56f, 0.72f, 0.60f, 0.35f);
        img.raycastTarget = false;
        return (RectTransform)go.transform;
    }

    static T Get<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : Undo.AddComponent<T>(go);
    }

    static void Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    static void SetArray(SerializedProperty p, List<TMP_Text> items)
    {
        p.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }
}
