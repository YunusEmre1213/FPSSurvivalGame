using TMPro;
using UnityEngine;
using Project.Gameplay.Player;
using Project.UI;

namespace Project.Gameplay.Interaction
{
    /// <summary>Okunabilir not / kayit. Oyuncu tetikleyici alanindayken F ile NoteReaderUI'da acilir.</summary>
    [RequireComponent(typeof(Collider))]
    public class NoteInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string title = "Not";
        [TextArea(6, 20)] [SerializeField] private string body;
        [SerializeField] private TMP_FontAsset font;
        [Tooltip("Ilk okunusta oynatilacak ses (opsiyonel).")]
        [SerializeField] private AudioSource readSound;

        private IInputProvider _input;
        private bool _playerInRange;
        private bool _hasBeenRead;

        public string InteractionPrompt => _hasBeenRead ? "Notu tekrar oku" : "Notu oku";

        private void Start() => _input = ActiveInput.Provider;

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player")) _playerInRange = true;
        }

        private void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            _playerInRange = false;
            InteractionPromptUI.Instance?.Hide(gameObject);
        }

        private void OnDisable() => InteractionPromptUI.Instance?.Hide(gameObject);

        private void Update()
        {
            if (!_playerInRange) return;
            if (_input == null) _input = ActiveInput.Provider;
            if (NoteReaderUI.IsOpen) { InteractionPromptUI.Instance?.Hide(gameObject); return; }
            InteractionPromptUI.Instance?.Show(gameObject, InteractionPrompt);
            if (_input != null && _input.InteractPressedThisFrame) Interact();
        }

        public void Interact()
        {
            if (!_hasBeenRead && readSound != null) readSound.Play();
            _hasBeenRead = true;
            NoteReaderUI.Open(title, body, font);
            GetComponent<ObjectiveTarget>()?.Trigger();
        }
    }
}
