/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System.Reflection;
using Nini.Config;
using OpenMetaverse;
using OpenSim.Framework;
using OpenSim.Region.Framework.Interfaces;
using OpenSim.Region.Framework.Scenes;
using OpenSim.Tests.Common;
using PermissionMask = OpenSim.Framework.PermissionMask;
using Xunit;

namespace InWorldz.Phlox.Tests;

/// <summary>
/// What functions that act do and say on Phlox and on YEngine with [LL-Functions] SecondLifeResults, against what Second
/// Life's main grid did with the same calls on 27 December 2026.
/// </summary>
[Collection("phlox-yengine")]
public class SecondLifeBehaviourTests
{
    private const int DebugChannel = 0x7FFFFFFF;
    private const int Animate = 0x10, Override = 0x8000;

    /// <summary>Each step: what runs, what it leaves in _said, and the errors heard on the way.</summary>
    private static readonly (string Run, string Said, string Error)[] WithoutPermission =
    [
        ("llStartAnimation(\"dance1\");", "", "Script trying to trigger animations but PERMISSION_TRIGGER_ANIMATION permission not set"),
        ("llStopAnimation(\"dance1\");", "", "Script trying to stop animations but PERMISSION_TRIGGER_ANIMATION permission not set"),
        ("llSetAnimationOverride(\"Standing\", \"dance1\");", "", "llSetAnimationOverride error: PERMISSION_OVERRIDE_ANIMATIONS permission not set"),
        ("_said = llGetAnimationOverride(\"Standing\");", "", ""),
        ("llTakeControls(CONTROL_FWD, TRUE, FALSE);", "", "Script trying to take controls from owner but PERMISSION_TAKE_CONTROLS permission not set!"),
        ("llSetCameraParams([CAMERA_ACTIVE, 1]);", "", "Script trying to set camera parameters but PERMISSION_CONTROL_CAMERA permission not set!"),
        ("llAttachToAvatar(ATTACH_CHEST);", "", "Cannot find the agent to attach to."),
        ("llDetachFromAvatar();", "", "Script trying to detach from agent but PERMISSION_ATTACH permission not set!"),
        ("llTeleportAgent(llGetOwner(), \"\", <10.0, 10.0, 30.0>, ZERO_VECTOR);", "", "Script trying to teleport agent without current permission!"),
        ("llGiveMoney(llGetOwner(), 1);", "", "Script trying to debit L$ from owner but PERMISSION_DEBIT permission not set!"),
        ("llCreateLink(llGetOwner(), TRUE);", "", "Script trying to link but PERMISSION_CHANGE_LINKS permission not set!"),
        ("llBreakLink(2);", "", "Script trying to break links but PERMISSION_CHANGE_LINKS permission not set!"),
        ("llRequestPermissions(NULL_KEY, PERMISSION_TRIGGER_ANIMATION);", "", "Unable to find specified agent to request permissions."),
        ("llRequestPermissions(llGetOwner(), PERMISSION_TRACK_CAMERA | PERMISSION_CONTROL_CAMERA);", "",
            "Camera control currently only supported for attachments and objects on which you are sitting."),
        ("llRequestPermissions(llGetOwner(), 0);", "", ""),

        ("llRegionSay(0, \"x\");", "", "Cannot use llRegionSay() on channel 0."),
        ("llLoadURL(llGetOwner(), \"x\", \"gopher://example.com\");", "", "llLoadURL - invalid or unsupported scheme."),
        ("llTextBox(llGetOwner(), \"\", 1);", "", "llTextBox: must supply a message"),
        ("llDialog(llGetOwner(), \"\", [], 1);", "", "llDialog: must supply a message"),
        ("llDialog(llGetOwner(), \"x\", [1, 2], 1);", "", "llDialog: button list must contain only strings"),
        ("llDialog(llGetOwner(), \"x\", [\"\"], 1);", "", "llDialog: all buttons must have label strings"),
        ("llDialog(llGetOwner(), \"x\", [\"abcdefghijklmnopqrstuvwxyz\"], 1);", "", "llDialog: button labels must be 24 or fewer characters long"),
        ("llDialog(llGetOwner(), \"x\", [\"1\",\"2\",\"3\",\"4\",\"5\",\"6\",\"7\",\"8\",\"9\",\"10\",\"11\",\"12\",\"13\"], 1);", "",
            "llDialog: button list too long, must be 12 or fewer entries"),

        ("_said = llGetExperienceErrorMessage(17);", "not allowed to run in current location", ""),
        ("_said = (string)llSitOnLink(llGetOwner(), LINK_THIS);", "-1", ""),
        ("_said = (string)llReplaceAgentEnvironment(NULL_KEY, 0.0, \"\");", "-4", "Could not find agent."),
        ("_said = (string)llReplaceAgentEnvironment(llGetOwner(), 0.0, \"\");", "-1", ""),
        ("llNavigateTo(llGetPos(), []);", "", "You must call llCreateCharacter before llNavigateTo."),

        ("llSetStatus(STATUS_CAST_SHADOWS, TRUE); _said = (string)llGetStatus(STATUS_CAST_SHADOWS);", "0", ""),
        ("_said = (string)llGetStatus(STATUS_ROTATE_X | STATUS_ROTATE_Y); llSetStatus(STATUS_ROTATE_X, FALSE); _said += (string)llGetStatus(STATUS_ROTATE_X | STATUS_ROTATE_Y);", "10", ""),
        ("llSetForce(<1.0, 2.0, 3.0>, FALSE); _said = (string)llGetForce();", "<1.00000, 2.00000, 3.00000>", ""),
        ("llSetTorque(<1.0, 2.0, 3.0>, FALSE); _said = (string)llGetTorque();", "<1.00000, 2.00000, 3.00000>", ""),
        ("llSetVehicleFloatParam(9999, 1.0);", "", "Unknown vehicle float parameter 9999"),
        ("llSetVehicleVectorParam(9999, <1.0, 1.0, 1.0>);", "", "Unknown vehicle vector parameter 9999"),
        ("llSetVehicleFloatParam(VEHICLE_BUOYANCY, 1.0);", "", ""),
        ("_said = (string)llTarget(llGetPos(), 1.0); _said += (string)llTarget(ZERO_VECTOR, 1.0); _said += (string)llRotTarget(ZERO_ROTATION, 1.0);", "123", ""),
        ("llSetPayPrice(-5, [1, \"x\", 3]);", "", ""),
        ("llSetPrimitiveParams([PRIM_COLOR, 0, <1.0, 1.0, 1.0>]);", "", "llSetPrimitiveParams error running rule #1 (PRIM_COLOR): arg #3 (alpha) is missing."),
        ("llSetPrimitiveParams([PRIM_COLOR, \"x\", 1, 1.0]);", "",
            "llSetPrimitiveParams error running rule #1 (PRIM_COLOR): arg #1 (face number) integer expected but string given."),
        ("llSetPrimitiveParams([PRIM_PHYSICS_SHAPE_TYPE, PRIM_PHYSICS_SHAPE_NONE]);", "", "ERROR: Root prim may not be set to shape type none."),
        ("llSetVehicleType(77);", "", ""),
        ("llSetKeyframedMotion([<0.0, 0.0, 0.5>, ZERO_ROTATION, 0.05], []);", "", "Delta times must be >0.1s"),
        ("llSetKeyframedMotion([<0.0, 0.0, 0.5>, ZERO_ROTATION], []);", "", "Expected delta time in keyframe list."),
        ("llSetKeyframedMotion([<0.0, 0.0, 0.5>, 1.0], [KFM_DATA, 0]);", "",
            "LSL_KFM_DATA parameter, if present, must include either LSL_KFM_ROTATION or LSL_KFM_TRANSLATION"),
        ("llSetPrimitiveParams([PRIM_SIZE, 1]);", "", "llSetPrimitiveParams error running rule #1 (PRIM_SIZE): arg #1 vector expected but integer given."),
        ("llSetPrimitiveParams([PRIM_TEXT, \"x\", <1.0, 1.0, 1.0>]);", "", "llSetPrimitiveParams error running rule #1 (PRIM_TEXT): arg #3 (alpha) is missing."),
        ("llSetPrimitiveParams([PRIM_COLOR, 0, <0.0, 1.0, 0.0>, 1]); _said = (string)llGetColor(0);", "<0.00000, 1.00000, 0.00000>", ""),
        ("_said = llList2CSV(llGetPrimitiveParams([9999]));", "", "llGetPrimitiveParams error: Param 0 error, unknown parameter"),
        ("_said = llList2CSV(llGetPrimitiveParams([PRIM_COLOR]));", "", "llGetPrimitiveParams error: Param 0 error, missing or bad face number."),

        ("_said = (string)llRezObjectWithParams(\"thing\", [9999, 1]);", "00000000-0000-0000-0000-000000000000",
            "llRezObjectWithParams Error running rule #1: unknown rule id 9999."),
        ("_said = (string)llRezObjectWithParams(\"no such item\", [REZ_PARAM, 5]);", "", "Could not find object 'no such item'."),
        ("llRezObject(\"thing\", llGetPos() + <0.0, 0.0, 11.0>, ZERO_VECTOR, ZERO_ROTATION, 3);", "", ""),
        ("llGiveInventory(llGetOwner(), \"no such item\");", "", "Unable to give inventory: 'No item named 'no such item'.'."),
        ("llGiveInventoryList(llGetOwner(), \"folder\", [\"no such item\"]);", "", "Unable to give inventory list: No items passed filter"),
        ("llRemoveInventory(\"no such item\");", "", "Missing inventory item 'no such item'."),
        ("llSetTexture(\"no such texture\", 0);", "", "Could not find texture 'no such texture'."),
        ("llSetScriptState(\"no such script\", FALSE);", "", "Could not find script 'no such script'."),
        ("llResetOtherScript(\"no such script\");", "", "Could not find script 'no such script'"),
        ("llGetScriptState(\"no such script\");", "", "Could not find script 'no such script'."),
        ("llGetNotecardLine(\"no such card\", 0);", "", "Could not find notecard 'no such card'."),
        ("llGetNumberOfNotecardLines(\"no such card\");", "", "Could not find notecard 'no such card'."),
        ("llSetRenderMaterial(\"\", 0);", "", "Could not find render material ''."),
        ("llLoadURL(NULL_KEY, \"x\", \"http://example.com\");", "", "llLoadURL - cannot find avatar"),
        ("llInstantMessage(NULL_KEY, \"x\");", "", "Invalid Key passed to instant message."),
        ("llDialog(NULL_KEY, \"x\", [], 1);", "", ""),
        ("llMakeSmoke(1, 1.0, 1.0, 1.0, 1.0, \"\", ZERO_VECTOR);", "", ""),
        ("llSetPrimitiveParams([9999, 1]);", "", "llSetPrimitiveParams error running rule #1: unknown rule."),
        ("_said = (string)llGetInventoryNumber(INVENTORY_ALL); llGiveInventory(llGetKey(), \"thing\"); _said += (string)llGetInventoryNumber(INVENTORY_ALL);", "22", ""),

        ("_said = (string)llDetectedKey(0) + llDetectedName(0) + (string)llDetectedOwner(0);",
            "00000000-0000-0000-0000-00000000000000000000-0000-0000-0000-00000000000000000000-0000-0000-0000-000000000000", ""),
        ("_said = (string)llDetectedTouchFace(0) + (string)llDetectedTouchST(0) + (string)llDetectedTouchUV(0);",
            "0<0.00000, 0.00000, 0.00000><0.00000, 0.00000, 0.00000>", ""),
        ("_said = (string)llGetListLength(llCastRay(llGetPos() + <0.0, 0.0, 1.0>, llGetPos() + <0.0, 0.0, 2.0>, [RC_MAX_HITS, 999]));", "0",
            "Error. No more than 256 hits can be return by llCastRay."),
        ("_said = (string)llGetListLength(llCastRay(llGetPos() + <0.0, 0.0, 1.0>, llGetPos() + <0.0, 0.0, 2.0>, [RC_REJECT_TYPES, 15]));", "0",
            "Invalid filter settings for llCastRay."),
        ("_said = (string)llGetListLength(llGetLinkPrimitiveParams(LINK_SET, [PRIM_NAME]));", "0", ""),
    ];

    private static readonly (string Run, string Said, string Error)[] WithPermission =
    [
        ("_said = llGetAnimationOverride(\"Standing\") + \" \" + llGetAnimationOverride(\"Sitting on Ground\") + \" \" + llGetAnimationOverride(\"Taking Off\");",
            "stand sit_ground_constrained hover_up", ""),
        ("llSetAnimationOverride(\"Standing\", \"DANCE1\"); _said = llGetAnimationOverride(\"Standing\");", "dance1", ""),
        ("llSetAnimationOverride(\"Walking\", \"own\"); _said = llGetAnimationOverride(\"walking\");", "own", ""),
        ("_said = llGetAnimationOverride(\"No such state\");", "", ""),
        ("llResetAnimationOverride(\"Standing\"); _said = llGetAnimationOverride(\"Standing\") + llGetAnimationOverride(\"Walking\");", "standown", ""),
        ("llResetAnimationOverride(\"ALL\"); _said = llGetAnimationOverride(\"Walking\");", "walk", ""),
        ("llStartAnimation(\"no such animation\");", "", "Could not find animation 'no such animation'"),
        ("llStopAnimation(\"no such animation\");", "", "Could not find animation 'no such animation'."),
        ("llSetAnimationOverride(\"No such state\", \"dance1\");", "", ""),
        ("llStartAnimation(\"dance1\");", "", ""),
    ];

    private static void Rez(SchedulerHarness h, bool yengine, string source)
    {
        if (yengine)
            SchedulerHarnessYEngine.Rez(h, h.Prim, source);
        else
            h.RezScript(source);
    }

    private static SchedulerHarness Harness(bool secondLife)
    {
        var h = new SchedulerHarness(config => config.AddConfig("LL-Functions").Set("SecondLifeResults", secondLife), withYEngine: true);
        h.Scene.RegisterModuleInterface(DispatchProxy.Create<IDialogModule, Quiet>());
        // The region fetches this one as it starts, before a test can register it
        typeof(Scene).GetProperty(nameof(Scene.UserManagementModule))!.SetValue(h.Scene, DispatchProxy.Create<IUserManagement, Quiet>());
        h.Scene.RegisterModuleInterface(DispatchProxy.Create<IMessageTransferModule, Quiet>());
        return h;
    }

    /// <summary>A region module that takes every call and does nothing.</summary>
    public class Quiet : DispatchProxy
    {
        protected override object Invoke(MethodInfo method, object[] args) =>
            method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null;
    }

    private static void Hold(SceneObjectPart part, string name, AssetType type, InventoryType kind) =>
        part.Inventory.AddInventoryItem(new TaskInventoryItem
        {
            ItemID = UUID.Random(), AssetID = UUID.Random(), Name = name, OwnerID = part.OwnerID,
            Type = (int)type, InvType = (int)kind, CurrentPermissions = (uint)PermissionMask.All, BasePermissions = (uint)PermissionMask.All,
        }, false);

    private static TaskInventoryItem Script(SchedulerHarness h) =>
        h.Prim.Inventory.GetInventoryItems().Single(item => item.InvType == (int)InventoryType.LSL);

    /// <summary>Runs the steps one by one, and reports each that ends otherwise than in Second Life.</summary>
    private static string Differences(SchedulerHarness h, bool yengine, (string Run, string Said, string Error)[] steps, Action granted = null)
    {
        string source = "string _said;\ndefault\n{\n    state_entry() { llSetTimerEvent(0.1); }\n"
            + "    run_time_permissions(integer perm) { llSay(7, \"heard \" + (string)perm); }\n    timer()\n    {\n"
            + (granted is null ? "" : "        if (llGetPermissions() == 0) return;\n") + "        llSetTimerEvent(0.0);\n"
            + string.Concat(steps.Select((step, i) => $"        _said = \"\"; {step.Run} llSay(7, \"{i}|\" + _said);\n"))
            + "        state done;\n    }\n}\nstate done { state_entry() { llSay(7, \"end\"); } }\n";
        Rez(h, yengine, source);
        granted?.Invoke();

        Assert.True(h.PumpUntil(() => h.SaidOn.Any(m => m == (7, "end")), TimeSpan.FromSeconds(30)),
            "the script stopped: " + string.Join("\n", h.SaidOn.TakeLast(3)));

        List<string> wrong = [];
        List<string> errors = [];
        foreach ((int channel, string message) in h.SaidOn)
        {
            if (channel == DebugChannel)
                errors.Add(message);
            else if (channel == 7 && message.Contains('|'))
            {
                string[] parts = message.Split('|', 2);
                (string run, string said, string error) = steps[int.Parse(parts[0])];
                if (parts[1] != said || string.Join(" + ", errors) != error)
                    wrong.Add($"{run}\n    gave \"{parts[1]}\" and \"{string.Join(" + ", errors)}\"\n    in Second Life \"{said}\" and \"{error}\"");
                errors.Clear();
            }
            else if (channel == 7 && message != "end")
                wrong.Add(message);
        }

        return string.Join("\n", wrong);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Calls_WithoutPermission_AreRefusedAsInSecondLife(bool yengine)
    {
        using SchedulerHarness h = Harness(secondLife: true);
        SceneHelpers.AddScenePresence(h.Scene, h.Prim.OwnerID);
        Hold(h.Prim, "thing", AssetType.Object, InventoryType.Object);

        // YEngine has no llNavigateTo yet
        string report = Differences(h, yengine, yengine ? WithoutPermission.Where(step => !step.Run.Contains("llNavigateTo")).ToArray() : WithoutPermission);

        Assert.True(report.Length == 0, report);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnimationOverrides_ByStateAndName_WorkAsInSecondLife(bool yengine)
    {
        using SchedulerHarness h = Harness(secondLife: true);
        ScenePresence avatar = SceneHelpers.AddScenePresence(h.Scene, h.Prim.OwnerID);
        Hold(h.Prim, "own", AssetType.Animation, InventoryType.Animation);

        string report = Differences(h, yengine, WithPermission, granted: () =>
        {
            TaskInventoryItem script = Script(h);
            script.PermsGranter = avatar.UUID;
            script.PermsMask = Animate | Override;
        });

        Assert.True(report.Length == 0, report);
    }

    /// <summary>An override is kept under the name the avatar's own code looks for, whichever settings are on.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnimationOverride_OfStanding_IsWhatTheAvatarStandsWith(bool yengine)
    {
        using SchedulerHarness h = Harness(secondLife: false);
        ScenePresence avatar = SceneHelpers.AddScenePresence(h.Scene, h.Prim.OwnerID);
        Hold(h.Prim, "own", AssetType.Animation, InventoryType.Animation);
        UUID own = h.Prim.Inventory.GetInventoryItems().Single().AssetID;

        string report = Differences(h, yengine, [("llSetAnimationOverride(\"Standing\", \"own\");", "", "")], granted: () =>
        {
            TaskInventoryItem script = Script(h);
            script.PermsGranter = avatar.UUID;
            script.PermsMask = Animate | Override;
        });

        Assert.True(report.Length == 0, report);
        Assert.Equal(own, avatar.Overrides.GetOverriddenAnimation("STAND"));
    }

    /// <summary>A wrong value in a list is an error, not the end of the script.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Lists_WithWrongValues_LeaveTheScriptRunning(bool yengine)
    {
        using SchedulerHarness h = Harness(secondLife: false);
        Rez(h, yengine, """
            default
            {
                state_entry()
                {
                    llSetKeyframedMotion([<0.0, 0.0, 1.0>, ZERO_ROTATION, "x"], []);
                    llSetKeyframedMotion([<0.0, 0.0, 1.0>, 1.0], [KFM_DATA, 0]);
                    llSetKeyframedMotion([], [KFM_COMMAND]);
                    llSetPayPrice(1, [1, "x"]);
                    llSetPrimitiveParams([PRIM_COLOR, "x", <1.0, 1.0, 1.0>, 1.0]);
                    llSay(7, "on");
                }
            }
            """);

        Assert.True(h.PumpUntil(() => h.SaidOn.Any(m => m == (7, "on")), TimeSpan.FromSeconds(20)),
            string.Join("\n", h.SaidOn.TakeLast(3)));
    }

    /// <summary>How long calls hold the script, in tenths of a second, where the two engines had times of their own.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pauses_WithSecondLifeResults_AreSecondLifes(bool yengine)
    {
        (string Call, int Tenths)[] calls =
        [
            ("llGetLinkMedia(LINK_THIS, 0, [PRIM_MEDIA_CONTROLS]);", 0),
            ("llClearLinkMedia(LINK_THIS, 0);", 0),
            ("llLinkAdjustSoundVolume(LINK_THIS, 1.0);", 0),
            ("llEjectFromLand(NULL_KEY);", 0),
            ("llRegionSay(0, \"x\");", 0),
            ("llTextBox(llGetOwner(), \"x\", 1);", 0),
            ("llSetRenderMaterial(NULL_KEY, 0);", 2),
            ("llSetRenderMaterial(\"\", 0);", 12),
            ("llDialog(NULL_KEY, \"x\", [], 1);", 10),
        ];
        // A busy machine can only make a pause longer, so each call counts with the shortest of three
        const int Rounds = 3;
        using SchedulerHarness h = Harness(secondLife: true);
        Rez(h, yengine, "default\n{\n    state_entry()\n    {\n        float t;\n        integer i;\n"
            + $"        for (i = 0; i < {Rounds}; ++i)\n        {{\n"
            + string.Concat(calls.Select(c => $"        t = llGetTime(); {c.Call} llSay(7, (string)(llGetTime() - t));\n"))
            + "        }\n    }\n}\n");

        Assert.True(h.PumpUntil(() => h.SaidOn.Count(m => m.Channel == 7) == calls.Length * Rounds, TimeSpan.FromSeconds(60)),
            string.Join("\n", h.SaidOn.TakeLast(3)));
        float[] every = h.SaidOn.Where(m => m.Channel == 7)
            .Select(m => float.Parse(m.Message, System.Globalization.CultureInfo.InvariantCulture) * 10f).ToArray();
        float[] took = calls.Select((_, i) => Enumerable.Range(0, Rounds).Min(round => every[round * calls.Length + i])).ToArray();
        string wrong = string.Join("\n", calls.Where((c, i) => took[i] < c.Tenths - 0.5f || took[i] > c.Tenths + 4f)
            .Select(c => $"{c.Call} {string.Join(" ", took)}"));
        Assert.True(wrong.Length == 0, wrong);
    }

    private const string OrderScript = """
        string _order;
        integer _x;
        integer N(integer n) { _order += (string)n; return n; }
        float F(float n) { _order += (string)((integer)n); return n; }
        string S(string s) { _order += s; return s; }
        vector V(integer n) { _order += (string)n; return <n, n, n>; }
        rotation R(integer n) { _order += (string)n; return ZERO_ROTATION; }
        list L(integer n) { _order += (string)n; return [n]; }
        integer Two(integer a, integer b) { return a + b; }
        Is(string what, string expected)
        {
            if (_order != expected) llSay(7, what + ": " + _order + ", not " + expected);
            _order = "";
            _x = 1;
        }
        default
        {
            state_entry()
            {
                integer r; float f; vector v; string s; list l;
                _x = 1;
                r = N(1) + N(2); Is("plus", "21");
                r = N(1) + N(2) * N(3); Is("plus and times", "321");
                r = N(9) - N(3) - N(2); Is("minus", "239"); if (r != 4) llSay(7, "9-3-2=" + (string)r);
                f = N(7) / F(2.0); Is("integer by float", "27"); if (f != 3.5) llSay(7, "7/2.0=" + (string)f);
                f = F(7.0) / N(2); Is("float by integer", "27"); if (f != 3.5) llSay(7, "7.0/2=" + (string)f);
                f = N(7) - F(2.0); Is("integer minus float", "27"); if (f != 5.0) llSay(7, "7-2.0=" + (string)f);
                v = V(1) * R(2); Is("vector by rotation", "21");
                v = V(4) / F(2.0); Is("vector by float", "24"); if (v != <2.0, 2.0, 2.0>) llSay(7, "v/2=" + (string)v);
                v = V(4) - V(1); Is("vectors", "14"); if (v != <3.0, 3.0, 3.0>) llSay(7, "v-v=" + (string)v);
                s = S("a") + S("b") + S("c"); Is("strings", "cba"); if (s != "abc") llSay(7, "s=" + s);
                r = N(1) == N(2); Is("equals", "21");
                r = N(1) < N(2); Is("less", "21"); if (!r) llSay(7, "1<2");
                r = N(5) % N(3); Is("mod", "35"); if (r != 2) llSay(7, "5%3=" + (string)r);
                r = N(0) && N(1); Is("and", "10");
                r = N(1) || N(0); Is("or", "01");
                r = N(1) | N(2) & N(3); Is("bits", "321"); if (r != 3) llSay(7, "1|2&3=" + (string)r);
                r = N(8) >> N(2); Is("shift", "28"); if (r != 2) llSay(7, "8>>2=" + (string)r);
                l = [N(1), N(2), N(3)]; Is("list", "123"); if (llList2CSV(l) != "1, 2, 3") llSay(7, llList2CSV(l));
                l = L(1) + N(2); Is("list plus", "21"); if (llList2CSV(l) != "1, 2") llSay(7, llList2CSV(l));
                l = N(1) + L(2); Is("plus list", "21"); if (llList2CSV(l) != "1, 2") llSay(7, llList2CSV(l));
                v = <N(1), N(2), N(3)>; Is("vector", "123");
                r = Two(N(1), N(2)); Is("arguments", "12");
                r = llAbs(N(1)) + llAbs(N(2)); Is("arguments of built-ins", "21");
                r = _x + (_x = 5); _order = (string)r; Is("x + (x = 5)", "10");
                r = (_x = 5) + _x; _order = (string)r; Is("(x = 5) + x", "6");
                r = _x + ++_x; _order = (string)r; Is("x + ++x", "4");
                r = _x++ + _x; _order = (string)r; Is("x++ + x", "2");
                l = [_x, _x++, _x]; _order = llList2CSV(l); Is("[x, x++, x]", "1, 1, 2");
                _x += _x++; _order = (string)_x; Is("x += x++", "3");
                _x = 8; _x -= (_x = 3); _order = (string)_x; Is("x -= (x = 3)", "0");
                llSay(7, "end");
            }
        }
        """;

    /// <summary>
    /// An operator's right side runs before its left; the parts of a list or a vector and the arguments of a call run left
    /// to right. The answers are Second Life's of 27 December 2026 for the same expressions, or follow from its rule.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Expressions_RunInSecondLifesOrder(bool yengine)
    {
        using SchedulerHarness h = Harness(secondLife: true);
        Rez(h, yengine, OrderScript);

        Assert.True(h.PumpUntil(() => h.SaidOn.Any(m => m == (7, "end")), TimeSpan.FromSeconds(20)),
            string.Join("\n", h.SaidOn.TakeLast(3)));
        Assert.Equal(["end"], h.SaidOn.Where(m => m.Channel == 7).Select(m => m.Message));
    }

    /// <summary>Without the setting each engine keeps the order its scripts were written for.</summary>
    [Theory]
    [InlineData(false, "123 123")]
    [InlineData(true, "321 321")]
    public void Expressions_WithoutSecondLifeResults_KeepTheEnginesOrder(bool yengine, string expected)
    {
        using SchedulerHarness h = Harness(secondLife: false);
        Rez(h, yengine, """
            string _order;
            integer N(integer n) { _order += (string)n; return n; }
            default
            {
                state_entry()
                {
                    integer r = N(1) + N(2) + N(3);
                    _order += " ";
                    list l = [N(1), N(2), N(3)];
                    llSay(7, _order);
                }
            }
            """);

        Assert.True(h.PumpUntil(() => h.SaidOn.Any(m => m == (7, expected)), TimeSpan.FromSeconds(20)),
            string.Join("\n", h.SaidOn.TakeLast(3)));
    }

    /// <summary>A second llSensor takes the place of the first; one for nothing gets no answer.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sensors_WithSecondLifeResults_AnswerTheLastCallOnly(bool yengine)
    {
        using SchedulerHarness h = Harness(secondLife: true);
        SceneHelpers.AddScenePresence(h.Scene, h.Prim.OwnerID).AbsolutePosition = h.Prim.AbsolutePosition;
        Rez(h, yengine, """
            integer _step;
            default
            {
                state_entry()
                {
                    llSensor("", llGetOwner(), AGENT, 96.0, PI);
                    llSensor("no such name", "", AGENT, 96.0, PI);
                    llSetTimerEvent(1.0);
                }
                sensor(integer n) { llSay(7, "sensor"); }
                no_sensor() { llSay(7, "no_sensor"); }
                timer()
                {
                    ++_step;
                    if (_step == 1) llSensor("", "", 0, 10.0, PI);
                    else if (_step == 2) llSensor("", "", AGENT, 0.0, PI);
                    else llSay(7, "end");
                }
            }
            """);

        Assert.True(h.PumpUntil(() => h.SaidOn.Any(m => m == (7, "end")), TimeSpan.FromSeconds(20)),
            string.Join("\n", h.SaidOn.TakeLast(3)));
        Assert.Equal(["no_sensor", "end"], h.SaidOn.Where(m => m.Channel == 7).Select(m => m.Message).Take(2));
    }

    /// <summary>
    /// An arc of 0 or less looks everywhere, a small one does not; an avatar that stands still is AGENT | ACTIVE; a repeat
    /// for nothing is silent, and an llSensor ends a repeat. Without the setting the engines keep their own answers.
    /// </summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void Sensors_ArcTypeAndRepeat_AreSecondLifesOnlyWithTheSetting(bool yengine, bool secondLife)
    {
        using SchedulerHarness h = Harness(secondLife);
        SceneHelpers.AddScenePresence(h.Scene, h.Prim.OwnerID).AbsolutePosition =
            h.Prim.AbsolutePosition - new Vector3(3.0f, 0.0f, 0.0f);   // behind the prim
        Rez(h, yengine, """
            integer _step;
            string _heard;
            Heard(string what)   // how often a repeat comes round is not the question
            {
                if (llSubStringIndex(_heard, what) == -1) _heard += what;
            }
            default
            {
                state_entry() { llSetTimerEvent(2.5); }
                sensor(integer n) { Heard("s" + (string)llDetectedType(0)); }
                no_sensor() { Heard("n"); }
                timer()
                {
                    if (_step) llSay(7, (string)_step + ":" + _heard);
                    _heard = "";
                    ++_step;
                    if (_step == 1) llSensor("", llGetOwner(), AGENT, 20.0, 0.0);
                    else if (_step == 2) llSensor("", llGetOwner(), AGENT, 20.0, -1.0);
                    else if (_step == 3) llSensor("", llGetOwner(), AGENT, 20.0, 0.01);
                    else if (_step == 4) llSensorRepeat("", "", 0, 20.0, PI, 1.0);
                    else if (_step == 5) llSensorRepeat("", "", AGENT, 0.0, PI, 1.0);
                    else if (_step == 6)
                    {
                        llSensorRepeat("", llGetOwner(), AGENT, 20.0, PI, 1.0);
                        llSensor("no such name", "", AGENT, 20.0, PI);
                    }
                    else if (_step == 7) llSensorRepeat("", llGetOwner(), AGENT, 20.0, 0.0, 1.0);
                    else llSetTimerEvent(0.0);
                }
            }
            """);

        Assert.True(h.PumpUntil(() => h.SaidOn.Any(m => m.Channel == 7 && m.Message.StartsWith("7:")), TimeSpan.FromSeconds(60)),
            string.Join("\n", h.SaidOn.TakeLast(3)));
        string[] expected = secondLife
            ? ["1:s3", "2:s3", "3:n", "4:", "5:", "6:n", "7:s3"]
            : ["1:n", "2:n", "3:n", "4:n", "5:n", "6:ns1", "7:n"];
        Assert.Equal(expected, h.SaidOn.Where(m => m.Channel == 7).Select(m => m.Message));
    }

    /// <summary>Two questions open at once each bring their answer, and another script's answer is not this script's.</summary>
    [Fact]
    public void PermissionQuestions_AskedTogetherOnYEngine_AreEachAnswered()
    {
        using SchedulerHarness h = Harness(secondLife: false);
        var owner = (TestClient)SceneHelpers.AddScenePresence(h.Scene, h.Prim.OwnerID).ControllingClient;
        Rez(h, true, """
            default
            {
                state_entry()
                {
                    llRequestPermissions(llGetOwner(), PERMISSION_TRIGGER_ANIMATION);
                    llRequestPermissions(llGetOwner(), PERMISSION_TRACK_CAMERA);
                    llSay(7, "asked");
                }
                run_time_permissions(integer p) { llSay(7, (string)p); }
            }
            """);
        Assert.True(h.PumpUntil(() => h.SaidOn.Any(m => m == (7, "asked")), TimeSpan.FromSeconds(20)));

        owner.FireScriptAnswer(h.Prim.UUID, UUID.Random(), 4);
        owner.FireScriptAnswer(h.Prim.UUID, Script(h).ItemID, 16);
        owner.FireScriptAnswer(h.Prim.UUID, Script(h).ItemID, 1024);

        Assert.True(h.PumpUntil(() => h.SaidOn.Count(m => m.Channel == 7) >= 3, TimeSpan.FromSeconds(10)),
            string.Join("\n", h.SaidOn.TakeLast(3)));
        Assert.Equal(["asked", "16", "1024"], h.SaidOn.Where(m => m.Channel == 7).Select(m => m.Message));
    }
}
