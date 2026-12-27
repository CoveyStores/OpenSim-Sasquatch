/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using OpenMetaverse;
using OpenSim.Framework;
using OpenSim.Region.Framework.Scenes;
using OpenSim.Region.Framework.Scenes.Animation;
using OpenSim.Region.Framework.Scenes.Scripting;

namespace OpenSim.Region.ScriptEngine.Shared.Api;

/// <summary>
/// The animation states of an avatar for both engines: the name a script uses for each, the one the avatar code uses, and
/// Second Life's own animation for it (https://wiki.secondlife.com/wiki/LlSetAnimationOverride).
/// </summary>
public static class ScriptAnimations
{
    private static readonly (string Name, string Movement, string Default)[] s_states =
    [
        ("Crouching", "CROUCH", "crouch"),
        ("CrouchWalking", "CROUCHWALK", "crouchwalk"),
        ("Falling Down", "FALLDOWN", "falldown"),
        ("Flying", "FLY", "fly"),
        ("FlyingSlow", "FLYSLOW", "flyslow"),
        ("Hovering", "HOVER", "hover"),
        ("Hovering Down", "HOVER_DOWN", "hover_down"),
        ("Hovering Up", "HOVER_UP", "hover_up"),
        ("Jumping", "JUMP", "jump"),
        ("Landing", "LAND", "land"),
        ("PreJumping", "PREJUMP", "prejump"),
        ("Running", "RUN", "run"),
        ("Sitting", "SIT", "sit"),
        ("Sitting on Ground", "SITGROUND", "sit_ground_constrained"),
        ("Standing", "STAND", "stand"),
        ("Standing Up", "STANDUP", "standup"),
        ("Striding", "STRIDE", "stride"),
        ("Soft Landing", "SOFT_LAND", "soft_land"),
        ("Taking Off", "HOVER_UP", "hover_up"),   // the avatar code has no state of its own for it
        ("Turning Left", "TURNLEFT", "turnleft"),
        ("Turning Right", "TURNRIGHT", "turnright"),
        ("Walking", "WALK", "walk"),
    ];

    /// <summary>The avatar code's name for a state, or null when there is no such state.</summary>
    public static string MovementOf(string state) =>
        Array.Find(s_states, known => known.Name.Equals(state, StringComparison.OrdinalIgnoreCase)).Movement;

    /// <summary>What llGetAnimation calls the movement the avatar code gives, or an empty string.</summary>
    public static string NameOf(string movement) =>
        Array.Find(s_states, known => known.Movement.Equals(movement, StringComparison.OrdinalIgnoreCase)).Name ?? string.Empty;

    /// <summary>Second Life's own animation for a state, or an empty string when there is no such state.</summary>
    public static string DefaultOf(string state) =>
        Array.Find(s_states, known => known.Name.Equals(state, StringComparison.OrdinalIgnoreCase)).Default ?? string.Empty;

    /// <summary>
    /// The animation that replaces a state's own, by the name a script can use: a built-in one's, in small letters as
    /// Second Life has them, or that of an item in the prim. Empty when it is neither.
    /// </summary>
    public static string NameOf(SceneObjectPart part, UUID animation)
    {
        if (DefaultAvatarAnimations.AnimsNamesbyUUID.TryGetValue(animation, out string name))
            return name.ToLowerInvariant();

        return part.Inventory.GetInventoryItems().Find(item => item.AssetID.Equals(animation))?.Name ?? string.Empty;
    }

    /// <summary>
    /// An animation in the prim, else a built-in one, else, with <paramref name="byKey"/>, the one with that key. In
    /// Second Life a script plays only what it holds, so there a key finds nothing.
    /// </summary>
    public static UUID Find(SceneObjectPart part, string name, bool byKey)
    {
        UUID animation = ScriptUtils.GetAssetIdFromItemName(part, name, (int)AssetType.Animation);
        if (animation.IsNotZero() || DefaultAvatarAnimations.AnimsUUIDbyName.TryGetValue(name.ToUpperInvariant(), out animation))
            return animation;

        return byKey && UUID.TryParse(name, out animation) ? animation : UUID.Zero;
    }
}
