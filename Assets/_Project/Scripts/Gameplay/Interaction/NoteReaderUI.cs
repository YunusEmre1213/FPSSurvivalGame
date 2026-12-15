using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Project.Core;

namespace Project.Gameplay.Interaction
{
    /// <summary>
    /// Bulunan not/kayitlari tam ekran okuma paneli. Ilk kullanimda kendi Canvas'ini kodla kurar (sahnede kurulum gerekmez).
    /// Acikken oyun durur ve girdi kilitlenir; F ya da Esc ile kapanir.
    /// </summary>
    public class NoteReaderUI : MonoBehaviour
    {
        private static NoteReaderUI _instance;

        private GameObject _panel;
        private TMP_Text _title, _body;
        private bool _isOpen, _closeRequested;
        private int _openedFrame;

        public static bool IsOpen => _instance != null && _instance._isOpen;

        public static void Open(string title, string body, TMP_FontAsset font)
        {
            if (_instance == null)
            {
                var go = new GameObject("NoteReaderUI");
                _instance = go.AddComponent<NoteReaderUI>();
                _instance.Build(font);
            }
            _instance.Show(title, body);
        }

        private void Build(TMP_FontAsset font)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            _panel = new GameObject("Panel", typeof(RectTransform));
            _panel.transform.SetParent(transform, false);
            Stretch(_panel.GetComponent<RectTransform>());
            _panel.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.78f);

            var paper = new GameObject("Kagit", typeof(RectTransform));
            paper.transform.SetParent(_panel.transform, false);
            var pr = paper.GetComponent<RectTransform>();
            pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0.5f, 0.5f);
            pr.sizeDelta = new Vector2(820f, 920f);
            pr.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            paper.AddComponent<Image>().color = new Color(0.84f, 0.8f, 0.68f, 1f);

            _title = Text(paper.transform, "Baslik", font, 40f, FontStyles.Bold, TextAlignmentOptions.Top, new Vector2(60f, -50f), new Vector2(-60f, -120f), true);
            _body = Text(paper.transform, "Metin", font, 29f, FontStyles.Normal, TextAlignmentOptions.TopLeft, new Vector2(70f, -140f), new Vector2(-70f, 90f), false);
            _body.lineSpacing = 14f;
            var hint = Text(paper.transform, "Ipucu", font, 22f, FontStyles.Italic, TextAlignmentOptions.Bottom, new Vector2(60f, 30f), new Vector2(-60f, 80f), false, true);
            hint.text = "F / Esc  kapat";
            hint.color = new Color(0.25f, 0.2f, 0.15f, 0.7f);

            _panel.SetActive(false);
        }

        private static TMP_Text Text(Transform parent, string name, TMP_FontAsset font, float size, FontStyles style, TextAlignmentOptions align,
                                     Vector2 offTopLeft, Vector2 offBottomRight, bool topBand, bool bottomBand = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            if (topBand) { r.anchorMin = new Vector2(0f, 1f); r.anchorMax = new Vector2(1f, 1f); r.offsetMin = new Vector2(offTopLeft.x, offBottomRight.y); r.offsetMax = new Vector2(offBottomRight.x, offTopLeft.y); }
            else if (bottomBand) { r.anchorMin = new Vector2(0f, 0f); r.anchorMax = new Vector2(1f, 0f); r.offsetMin = new Vector2(offTopLeft.x, offTopLeft.y); r.offsetMax = new Vector2(offBottomRight.x, offBottomRight.y); }
            else { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(offTopLeft.x, offBottomRight.y); r.offsetMax = new Vector2(offBottomRight.x, offTopLeft.y); }
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size; t.fontStyle = style; t.alignment = align;
            t.color = new Color(0.12f, 0.1f, 0.14f, 1f);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Truncate;
            t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        private void Show(string title, string body)
        {
            _title.text = title;
            _body.text = body;
            if (_isOpen) return;
            _isOpen = true;
            _openedFrame = Time.frameCount;
            _panel.SetActive(true);
            Time.timeScale = 0f;
            UIInputLock.Lock();
        }

        private void Update()
        {
            if (!_isOpen || Time.frameCount == _openedFrame) return;
            // Kilitliyken IInputProvider etkilesimi bildirmez; tuslari dogrudan okuyoruz.
            if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Escape)) _closeRequested = true;
        }

        private void LateUpdate()
        {
            // Esc'yi ayni karede duraklatma menusu de gormesin diye kapatma LateUpdate'te.
            if (!_closeRequested) return;
            _closeRequested = false;
            Close();
        }

        private void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _panel.SetActive(false);
            Time.timeScale = 1f;
            UIInputLock.Unlock();
        }

        private void OnDestroy()
        {
            if (_isOpen) { Time.timeScale = 1f; UIInputLock.Unlock(); }
            if (_instance == this) _instance = null;
        }
    }
}
