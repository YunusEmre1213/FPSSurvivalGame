using UnityEngine;

namespace Project.Gameplay.Player
{
    public interface IInputProvider
    {
        Vector2 MoveInput { get; }
        Vector2 LookDelta { get; }
        bool FireHeld { get; }
        bool FirePressedThisFrame { get; }
        bool PickupPressedThisFrame { get; }
        bool InteractPressedThisFrame { get; }
        bool PausePressedThisFrame { get; }
        bool InventoryPressedThisFrame { get; }
        bool ReloadPressedThisFrame { get; }
        bool FlashlightToggledThisFrame { get; }
        bool SprintHeld { get; }
        bool JumpPressedThisFrame { get; }
        bool EquipWeaponPressedThisFrame { get; }
        bool EquipFlashlightPressedThisFrame { get; }
        bool EquipAxePressedThisFrame { get; }
        bool EquipBucketPressedThisFrame { get; }
        bool JournalPressedThisFrame { get; }
        /// <summary>Sigara yak / sondur (Y).</summary>
        bool SmokePressedThisFrame { get; }
    }
}