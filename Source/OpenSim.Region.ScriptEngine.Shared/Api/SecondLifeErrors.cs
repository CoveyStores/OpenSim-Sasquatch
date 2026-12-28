/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System.Text;

namespace OpenSim.Region.ScriptEngine.Shared.Api;

/// <summary>What Second Life's script errors say, where both engines had words of their own or none.</summary>
public static class SecondLifeErrors
{
    public const string NoAgentToAsk = "Unable to find specified agent to request permissions.";
    public const string CameraControl = "Camera control currently only supported for attachments and objects on which you are sitting.";
    public const string NoAnimatePermission = "Script trying to trigger animations but PERMISSION_TRIGGER_ANIMATION permission not set";
    public const string NoStopAnimationPermission = "Script trying to stop animations but PERMISSION_TRIGGER_ANIMATION permission not set";
    public const string NoControlsPermission = "Script trying to take controls from owner but PERMISSION_TAKE_CONTROLS permission not set!";
    public const string NoControls = "Script trying to take no controls.";
    public const string NoCameraPermission = "Script trying to set camera parameters but PERMISSION_CONTROL_CAMERA permission not set!";
    public const string NoAgentToAttachTo = "Cannot find the agent to attach to.";
    public const string NoDetachPermission = "Script trying to detach from agent but PERMISSION_ATTACH permission not set!";
    public const string NoTeleportPermission = "Script trying to teleport agent without current permission!";
    public const string NoDebitPermission = "Script trying to debit L$ from owner but PERMISSION_DEBIT permission not set!";
    public const string NoLinkPermission = "Script trying to link but PERMISSION_CHANGE_LINKS permission not set!";
    public const string NoBreakLinkPermission = "Script trying to break links but PERMISSION_CHANGE_LINKS permission not set!";
    public const string OverridePermission = "PERMISSION_OVERRIDE_ANIMATIONS permission not set";
    public const string RegionSayChannel = "Cannot use llRegionSay() on channel 0.";
    public const string LoadUrlScheme = "llLoadURL - invalid or unsupported scheme.";
    public const string RayHits = "Error. No more than 256 hits can be return by llCastRay.";
    public const string RayFilter = "Invalid filter settings for llCastRay.";

    public const string NoAgent = "Could not find agent.";
    public const string NoCharacter = "You must call llCreateCharacter before llNavigateTo.";

    public const string NothingToGive = "Unable to give inventory list: No items passed filter";
    public const string RootShapeNone = "ERROR: Root prim may not be set to shape type none.";
    public const string KeyframeTimeMissing = "Expected delta time in keyframe list.";
    public const string KeyframeTimeShort = "Delta times must be >0.1s";
    public const string KeyframeData = "LSL_KFM_DATA parameter, if present, must include either LSL_KFM_ROTATION or LSL_KFM_TRANSLATION";
    public const string LoadUrlNobody = "llLoadURL - cannot find avatar";
    public const string MessageNobody = "Invalid Key passed to instant message.";

    public static string NothingToGiveNamed(string name) => $"Unable to give inventory: 'No item named '{name}'.'.";
    public static string NoItem(string name) => $"Missing inventory item '{name}'.";
    public static string NoSound(string name) => $"Could not find sound '{name}'.";
    public static string NoTexture(string name) => $"Could not find texture '{name}'.";
    public static string NoScript(string name) => $"Could not find script '{name}'.";
    public static string NoScriptToReset(string name) => $"Could not find script '{name}'";
    public static string NoNotecard(string name) => $"Could not find notecard '{name}'.";
    public static string NoMaterial(string name) => $"Could not find render material '{name}'.";
    public static string NoAnimationToStop(string name) => $"Could not find animation '{name}'.";
    public static string LoadIntoItself(string name) => $"Task '{name}' trying to illegally load script onto task '{name}'!";
    public static string UnknownPrimRule(string function, uint number) => $"{function} error running rule #{number}: unknown rule.";
    public static string NoObject(string name) => $"Could not find object '{name}'.";
    public static string RezRule(int number, int rule) =>
        $"llRezObjectWithParams Error running rule #{number}: unknown rule id {rule}.";
    public static string VehicleParameter(string kind, int parameter) => $"Unknown vehicle {kind} parameter {parameter}";
    public static string NoAnimation(string name) => $"Could not find animation '{name}'";

    /// <summary>What Second Life finds wrong with a dialog, or null.</summary>
    public static string InDialog(string message, IReadOnlyList<object> buttons, Func<object, bool> isText)
    {
        if (message.Length == 0)
            return "llDialog: must supply a message";
        if (Encoding.UTF8.GetByteCount(message) >= 512)
            return "llDialog: message too long, must be less than 512 characters";
        if (buttons.Count > 12)
            return "llDialog: button list too long, must be 12 or fewer entries";
        foreach (object button in buttons)
        {
            if (!isText(button))
                return "llDialog: button list must contain only strings";
            string label = button.ToString();
            if (label.Length == 0)
                return "llDialog: all buttons must have label strings";
            if (Encoding.UTF8.GetByteCount(label) > 24)
                return "llDialog: button labels must be 24 or fewer characters long";
        }

        return null;
    }
}
