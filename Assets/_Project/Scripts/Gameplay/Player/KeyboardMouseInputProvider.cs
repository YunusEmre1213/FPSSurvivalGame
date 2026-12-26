using UnityEngine;
using Project.Core;

namespace Project.Gameplay.Player
{
    public class KeyboardMouseInputProvider : MonoBehaviour, IInputProvider
    {
        [SerializeField] private float mouseSensitivity = 2f;

        public Vector2 MoveInput => UIInputLock.IsLocked
            ? Vector2.zero
            : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

        public Vector2 LookDelta => UIInputLock.IsLocked
            ? Vector2.zero
            : new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * mouseSensitivity;

        public bool FireHeld => !UIInputLock.IsLocked && Input.GetMouseButton(0);

        public bool FirePressedThisFrame => !UIInputLock.IsLocked && Input.GetMouseButtonDown(0);

        public bool AimHeld => !UIInputLock.IsLocked && Input.GetMouseButton(1);

        public bool LeanLeftHeld => !UIInputLock.IsLocked && Input.GetKey(KeyCode.Q);
        public bool LeanRightHeld => !UIInputLock.IsLocked && Input.GetKey(KeyCode.E);

        public bool PickupPressedThisFrame => !UIInputLock.IsLocked && Input.GetKeyDown(KeyCode.F);

        // Yerdeki esya once gelir: dolabin yanindaki mermiyi alirken ayni basista dolap acilmasin.
        public bool InteractPressedThisFrame => !UIInputLock.IsLocked && !Project.Gameplay.Interaction.PickupFocus.Any && Input.GetKeyDown(KeyCode.F);

        public bool PausePressedThisFrame => Input.GetKeyDown(KeyCode.Escape);

        public bool InventoryPressedThisFrame => Input.GetKeyDown(KeyCode.I);

        public bool ReloadPressedThisFrame => !UIInputLock.IsLocked && Input.GetKeyDown(KeyCode.R);

        public bool FlashlightToggledThisFrame => !UIInputLock.IsLocked && Input.GetKeyDown(KeyCode.L);

        public bool SprintHeld => !UIInputLock.IsLocked && Input.GetKey(KeyCode.LeftShift);

        public bool JumpPressedThisFrame => !UIInputLock.IsLocked && Input.GetKeyDown(KeyCode.Space);

        public bool CrouchHeld => !UIInputLock.IsLocked && Input.GetKey(KeyCode.LeftControl);

        public bool CrouchTogglePressedThisFrame => !UIInputLock.IsLocked && Input.GetKeyDown(KeyCode.C);

        public bool EquipWeaponPressedThisFrame => !UIInputLock.IsLocked && Input.GetKeyDown(KeyCode.Alpha1);

        public bool EquipFlashlightPressedThisFrame => !UIInputLock.IsLocked && Input.GetKeyDown(KeyCode.Alpha2);
        public bool EquipAxePressedThisFrame => Input.GetKeyDown(KeyCode.Alpha3);

        public bool EquipBucketPressedThisFrame => Input.GetKeyDown(KeyCode.Alpha4);
        public bool JournalPressedThisFrame => Input.GetKeyDown(KeyCode.J);

        public bool SmokePressedThisFrame => !UIInputLock.IsLocked && Input.GetKeyDown(KeyCode.Y);

        private void Awake()
        {
            ActiveInput.SetProvider(this);
        }

        private void Update()
        {
            if (UIInputLock.IsLocked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}