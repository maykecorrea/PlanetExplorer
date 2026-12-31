using System;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Active target-order mode ordinals mirroring SquadBattleController.TargetKind
    /// (Move, AttackMove, Patrol, Cast, Gather, Rally, OrbitalStrike, Repair).
    /// </summary>
    public enum RtsTargetCursorKind
    {
        Move = 0,
        AttackMove = 1,
        Patrol = 2,
        Cast = 3,
        Gather = 4,
        Rally = 5,
        OrbitalStrike = 6,
        Repair = 7
    }

    /// <summary>
    /// High-level semantic cursor state for RTS / Planetary Conquest battles.
    /// </summary>
    public enum RtsCursorContext
    {
        Default = 0,
        HoverAlly = 1,
        HoverEnemy = 2,
        AttackMove = 3,
        OrbitalStrike = 4,
        CastAbility = 5,
        MoveOrder = 6,
        Patrol = 7,
        Rally = 8,
        Gather = 9,
        Repair = 10,
        BuildValid = 11,
        BuildInvalid = 12,
        CameraPan = 13
    }

    /// <summary>
    /// Immutable snapshot of RTS cursor query flags for deterministic context resolution.
    /// </summary>
    public readonly struct RtsCursorQuery
    {
        public readonly bool IsModalOpen;
        public readonly bool IsMiddleDragging;
        public readonly bool IsTargetMode;
        public readonly RtsTargetCursorKind TargetKind;
        public readonly bool IsPlaceMode;
        public readonly bool CanPlace;
        public readonly bool IsHoveringEnemy;
        public readonly bool IsHoveringAlly;
        public readonly bool IsHoveringResource;
        public readonly bool IsHoveringDamagedAllyBuilding;

        public RtsCursorQuery(
            bool isModalOpen = false,
            bool isMiddleDragging = false,
            bool isTargetMode = false,
            RtsTargetCursorKind targetKind = RtsTargetCursorKind.Move,
            bool isPlaceMode = false,
            bool canPlace = false,
            bool isHoveringEnemy = false,
            bool isHoveringAlly = false,
            bool isHoveringResource = false,
            bool isHoveringDamagedAllyBuilding = false)
        {
            IsModalOpen = isModalOpen;
            IsMiddleDragging = isMiddleDragging;
            IsTargetMode = isTargetMode;
            TargetKind = targetKind;
            IsPlaceMode = isPlaceMode;
            CanPlace = canPlace;
            IsHoveringEnemy = isHoveringEnemy;
            IsHoveringAlly = isHoveringAlly;
            IsHoveringResource = isHoveringResource;
            IsHoveringDamagedAllyBuilding = isHoveringDamagedAllyBuilding;
        }
    }

    /// <summary>
    /// Resolved input-device ownership and hardware cursor visibility policy inside RTS mode.
    /// Supports both direct field access and tuple deconstruction.
    /// </summary>
    public readonly struct RtsCursorDeviceState : IEquatable<RtsCursorDeviceState>
    {
        public readonly bool UseGamepadVirtualCursor;
        public readonly bool HardwareCursorVisible;
        public readonly bool CursorUnlocked;

        public RtsCursorDeviceState(
            bool useGamepadVirtualCursor,
            bool hardwareCursorVisible,
            bool cursorUnlocked)
        {
            UseGamepadVirtualCursor = useGamepadVirtualCursor;
            HardwareCursorVisible = hardwareCursorVisible;
            CursorUnlocked = cursorUnlocked;
        }

        public void Deconstruct(
            out bool useGamepadVirtualCursor,
            out bool hardwareCursorVisible,
            out bool cursorUnlocked)
        {
            useGamepadVirtualCursor = UseGamepadVirtualCursor;
            hardwareCursorVisible = HardwareCursorVisible;
            cursorUnlocked = CursorUnlocked;
        }

        public bool Equals(RtsCursorDeviceState other)
        {
            return UseGamepadVirtualCursor == other.UseGamepadVirtualCursor
                && HardwareCursorVisible == other.HardwareCursorVisible
                && CursorUnlocked == other.CursorUnlocked;
        }

        public override bool Equals(object obj)
        {
            return obj is RtsCursorDeviceState other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (UseGamepadVirtualCursor ? 4 : 0)
                | (HardwareCursorVisible ? 2 : 0)
                | (CursorUnlocked ? 1 : 0);
        }

        public override string ToString()
        {
            return "RtsCursorDeviceState(Gamepad=" + UseGamepadVirtualCursor
                + ", Visible=" + HardwareCursorVisible
                + ", Unlocked=" + CursorUnlocked + ")";
        }

        public static bool operator ==(RtsCursorDeviceState left, RtsCursorDeviceState right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(RtsCursorDeviceState left, RtsCursorDeviceState right)
        {
            return !left.Equals(right);
        }
    }

    /// <summary>
    /// Pure-Core deterministic RTS cursor context, texture path, hotspot (128x128),
    /// and mouse/gamepad cursor handoff rules for Planetary Conquest battles.
    /// </summary>
    public static class RtsCursorStateRules
    {
        public const string ResourceFolder = "Textures/UI/ConquestHud/Cursors/";
        public const string PathDefault = ResourceFolder + "cursor_rts_default";
        public const string PathAttack = ResourceFolder + "cursor_rts_attack";
        public const string PathAttackMove = ResourceFolder + "cursor_rts_attack_move";
        public const string PathMoveOrder = ResourceFolder + "cursor_rts_move_order";
        public const string PathPatrol = ResourceFolder + "cursor_rts_patrol";
        public const string PathRally = ResourceFolder + "cursor_rts_rally";
        public const string PathBuildValid = ResourceFolder + "cursor_rts_build_valid";
        public const string PathBuildInvalid = ResourceFolder + "cursor_rts_build_invalid";
        public const string PathRepair = ResourceFolder + "cursor_rts_repair";
        public const string PathGather = ResourceFolder + "cursor_rts_gather";

        public const float CursorTextureSizePx = 128f;
        public const float ArrowTipHotspotPx = 10f;
        public const float CrosshairHotspotPx = 64f;

        /// <summary>
        /// Radial deadzone threshold for analog stick magnitude before gamepad can claim cursor ownership.
        /// </summary>
        public const float GamepadStickRadialDeadzone = 0.28f;

        /// <summary>
        /// Grace window (seconds) after the last mouse activity during which stick motion cannot steal the cursor.
        /// </summary>
        public const float PostMouseGraceSeconds = 0.45f;

        /// <summary>
        /// Resolves the semantic cursor context from raw flags and a SquadBattleController.TargetKind ordinal.
        /// </summary>
        public static RtsCursorContext ResolveContext(
            bool isAnyModalOpen,
            bool isMiddleDragging,
            bool isTargetMode,
            int targetKindOrdinal,
            bool isPlaceMode,
            bool canPlace,
            bool isHoveringEnemy,
            bool isHoveringAlly)
        {
            var query = new RtsCursorQuery(
                isModalOpen: isAnyModalOpen,
                isMiddleDragging: isMiddleDragging,
                isTargetMode: isTargetMode,
                targetKind: (RtsTargetCursorKind)targetKindOrdinal,
                isPlaceMode: isPlaceMode,
                canPlace: canPlace,
                isHoveringEnemy: isHoveringEnemy,
                isHoveringAlly: isHoveringAlly);

            return ResolveContext(query);
        }

        /// <summary>
        /// Resolves the semantic cursor context from a strongly typed query snapshot.
        /// Precedence: Modal -> CameraPan -> TargetMode -> PlaceMode -> Enemy -> Repair -> Gather -> Ally -> Default.
        /// </summary>
        public static RtsCursorContext ResolveContext(RtsCursorQuery query)
        {
            if (query.IsModalOpen)
            {
                return RtsCursorContext.Default;
            }

            if (query.IsMiddleDragging)
            {
                return RtsCursorContext.CameraPan;
            }

            if (query.IsTargetMode)
            {
                switch (query.TargetKind)
                {
                    case RtsTargetCursorKind.Move:
                        return RtsCursorContext.MoveOrder;
                    case RtsTargetCursorKind.AttackMove:
                        return RtsCursorContext.AttackMove;
                    case RtsTargetCursorKind.Patrol:
                        return RtsCursorContext.Patrol;
                    case RtsTargetCursorKind.Cast:
                        return RtsCursorContext.CastAbility;
                    case RtsTargetCursorKind.Gather:
                        return RtsCursorContext.Gather;
                    case RtsTargetCursorKind.Rally:
                        return RtsCursorContext.Rally;
                    case RtsTargetCursorKind.OrbitalStrike:
                        return RtsCursorContext.OrbitalStrike;
                    case RtsTargetCursorKind.Repair:
                        return RtsCursorContext.Repair;
                    default:
                        return RtsCursorContext.Default;
                }
            }

            if (query.IsPlaceMode)
            {
                return query.CanPlace ? RtsCursorContext.BuildValid : RtsCursorContext.BuildInvalid;
            }

            if (query.IsHoveringEnemy)
            {
                return RtsCursorContext.HoverEnemy;
            }

            if (query.IsHoveringDamagedAllyBuilding)
            {
                return RtsCursorContext.Repair;
            }

            if (query.IsHoveringResource)
            {
                return RtsCursorContext.Gather;
            }

            if (query.IsHoveringAlly)
            {
                return RtsCursorContext.HoverAlly;
            }

            return RtsCursorContext.Default;
        }

        /// <summary>
        /// Returns the Unity Resources path (without extension) for the 128x128 cursor texture.
        /// </summary>
        public static string GetResourcePath(RtsCursorContext ctx)
        {
            switch (ctx)
            {
                case RtsCursorContext.HoverEnemy:
                    return PathAttack;
                case RtsCursorContext.AttackMove:
                case RtsCursorContext.OrbitalStrike:
                case RtsCursorContext.CastAbility:
                    return PathAttackMove;
                case RtsCursorContext.MoveOrder:
                    return PathMoveOrder;
                case RtsCursorContext.Patrol:
                    return PathPatrol;
                case RtsCursorContext.Rally:
                    return PathRally;
                case RtsCursorContext.Gather:
                    return PathGather;
                case RtsCursorContext.Repair:
                    return PathRepair;
                case RtsCursorContext.BuildValid:
                    return PathBuildValid;
                case RtsCursorContext.BuildInvalid:
                    return PathBuildInvalid;
                case RtsCursorContext.Default:
                case RtsCursorContext.HoverAlly:
                case RtsCursorContext.CameraPan:
                default:
                    return PathDefault;
            }
        }

        /// <summary>
        /// Returns the click hotspot in pixels for 128x128 cursor textures (top-left origin, matching Cursor.SetCursor).
        /// Centered reticle textures use (64, 64); arrow/blade/tool tip textures use (10, 10).
        /// </summary>
        public static (float x, float y) GetHotspotPx(RtsCursorContext ctx)
        {
            switch (ctx)
            {
                case RtsCursorContext.AttackMove:
                case RtsCursorContext.OrbitalStrike:
                case RtsCursorContext.CastAbility:
                case RtsCursorContext.MoveOrder:
                case RtsCursorContext.Patrol:
                case RtsCursorContext.Rally:
                    return (CrosshairHotspotPx, CrosshairHotspotPx);
                case RtsCursorContext.Default:
                case RtsCursorContext.HoverAlly:
                case RtsCursorContext.HoverEnemy:
                case RtsCursorContext.Gather:
                case RtsCursorContext.Repair:
                case RtsCursorContext.BuildValid:
                case RtsCursorContext.BuildInvalid:
                case RtsCursorContext.CameraPan:
                default:
                    return (ArrowTipHotspotPx, ArrowTipHotspotPx);
            }
        }

        /// <summary>
        /// Resolves mouse vs. gamepad virtual cursor ownership and hardware cursor visibility inside RTS mode.
        /// Guarantees:
        /// 1. Mouse movement/click/scroll immediately reclaims hardware cursor (false, true, true).
        /// 2. Any open modal always keeps hardware cursor visible and unlocked.
        /// 3. Gamepad stick drift is blocked by radial deadzone (0.28) and post-mouse grace (0.45s).
        /// 4. CursorUnlocked is always true inside RTS mode.
        /// 5. Active gamepad virtual cursor with no open modal hides the hardware cursor (prevents dual cursors).
        /// </summary>
        public static RtsCursorDeviceState ResolveDeviceAndVisibility(
            bool mouseMovedOrClickedOrScrolled,
            bool gamepadStickMovedPastDeadzone,
            float stickMagnitude,
            float timeSinceMouseInputSeconds,
            bool isAnyModalOpen,
            bool currentUsingGamepad)
        {
            if (mouseMovedOrClickedOrScrolled)
            {
                return new RtsCursorDeviceState(
                    useGamepadVirtualCursor: false,
                    hardwareCursorVisible: true,
                    cursorUnlocked: true);
            }

            bool useGamepad = currentUsingGamepad;
            if (!useGamepad && !isAnyModalOpen)
            {
                bool stickPastDeadzone =
                    gamepadStickMovedPastDeadzone
                    && !float.IsNaN(stickMagnitude)
                    && !float.IsInfinity(stickMagnitude)
                    && stickMagnitude > GamepadStickRadialDeadzone;

                bool pastMouseGrace =
                    !float.IsNaN(timeSinceMouseInputSeconds)
                    && timeSinceMouseInputSeconds >= PostMouseGraceSeconds;

                if (stickPastDeadzone && pastMouseGrace)
                {
                    useGamepad = true;
                }
            }

            bool hardwareCursorVisible = isAnyModalOpen || !useGamepad;
            return new RtsCursorDeviceState(
                useGamepadVirtualCursor: useGamepad,
                hardwareCursorVisible: hardwareCursorVisible,
                cursorUnlocked: true);
        }
    }
}
