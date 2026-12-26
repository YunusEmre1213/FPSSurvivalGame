using UnityEngine;

namespace Project.Gameplay.Player
{
    public interface IInputProvider
    {
        Vector2 MoveInput { get; }
        Vector2 LookDelta { get; }
        bool FireHeld { get; }
        bool FirePressedThisFrame { get; }
        /// <summary>Nisan al: basili tut (sag tik).</summary>
        bool AimHeld { get; }
        /// <summary>Sola egilip bakma (Q).</summary>
        bool LeanLeftHeld { get; }
        /// <summary>Saga egilip bakma (E).</summary>
        bool LeanRightHeld { get; }
        /// <summary>Yerden esya alma (F). Menzilde esya varken InteractPressedThisFrame susar.</summary>
        bool PickupPressedThisFrame { get; }
        bool InteractPressedThisFrame { get; }
        bool PausePressedThisFrame { get; }
        bool InventoryPressedThisFrame { get; }
        bool ReloadPressedThisFrame { get; }
        bool FlashlightToggledThisFrame { get; }
        bool SprintHeld { get; }
        bool JumpPressedThisFrame { get; }
        /// <summary>Basili tutunca egil (Sol Ctrl).</summary>
        bool CrouchHeld { get; }
        /// <summary>Bas-birak: egil / kalk (C).</summary>
        bool CrouchTogglePressedThisFrame { get; }
        bool EquipWeaponPressedThisFrame { get; }
        bool EquipFlashlightPressedThisFrame { get; }
        bool EquipAxePressedThisFrame { get; }
        bool EquipBucketPressedThisFrame { get; }
        bool JournalPressedThisFrame { get; }
        /// <summary>Sigara yak / sondur (Y).</summary>
        bool SmokePressedThisFrame { get; }
    }
}