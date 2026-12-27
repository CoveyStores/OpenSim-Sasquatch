/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using Nini.Config;
using OpenMetaverse;
using OpenSim.Region.Framework.Scenes;
using Xunit;

namespace InWorldz.Phlox.Tests;

/// <summary>
/// The same script on Phlox and on YEngine with [LL-Functions] SecondLifeResults, and the answers Second Life's main grid
/// gave to the same questions on 27 December 2026.
/// </summary>
[Collection("phlox-yengine")]
public class SecondLifeResultsTests
{
    /// <summary>Each line: the expression, as a string, and Second Life's answer.</summary>
    private static readonly (string Ask, string Answer)[] Expressions =
    [
        ("(string)(-2147483648 / _minusOne)", "-2147483648"),
        ("(string)(-2147483648 % _minusOne)", "0"),
        ("(string)((float)\"inf\")", "Infinity"),
        ("(string)((float)\"nan\")", "NaN"),
        ("(string)((float)\"0x10\")", "16.000000"),
        ("(string)((float)\"0x1p3\")", "8.000000"),
        ("(string)((float)\"1.5abc\")", "1.500000"),
        ("(string)((float)\"abc\")", "0.000000"),
        ("(string)((integer)(3000000000.0 * _one))", "-2147483648"),
        ("(string)((integer)((float)\"nan\"))", "-2147483648"),
        ("(string)llPow(10.0, 40.0)", "Infinity"),
        ("(string)<1.0, 2.0, 3.0>", "<1.00000, 2.00000, 3.00000>"),
        ("(string)<-0.000001, 0.0, 0.0>", "<-0.00000, 0.00000, 0.00000>"),
        ("(string)<1.0, 2.0, 3.0, 4.0>", "<1.00000, 2.00000, 3.00000, 4.00000>"),
        ("(string)[1, 2.5, \"x\", <1.0, 2.0, 3.0>]", "12.500000x<1.000000, 2.000000, 3.000000>"),
        ("(string)((vector)\"<1,2,3>x\")", "<1.00000, 2.00000, 3.00000>"),
        ("(string)((vector)\"<1, 2, 3\")", "<1.00000, 2.00000, 3.00000>"),
        ("(string)((vector)\"1,2,3\")", "<0.00000, 0.00000, 0.00000>"),
        ("(string)((vector)\" < 1 , 2 , 3 > \")", "<0.00000, 0.00000, 0.00000>"),
        ("(string)((rotation)\"<1,2,3,4>\")", "<1.00000, 2.00000, 3.00000, 4.00000>"),
        ("(string)((rotation)\"<1,2,3>\")", "<0.00000, 0.00000, 0.00000, 1.00000>"),

        ("(string)llGetInventoryPermMask(\"none\", MASK_OWNER)", "0"),
        ("(string)llGetInventoryPermMask(llGetScriptName(), MASK_BASE)", "2147483647"),
        ("(string)llGetInventoryPermMask(llGetScriptName(), MASK_NEXT)", "581632"),
        ("(string)llGetObjectPermMask(MASK_OWNER)", "2147483647"),
        ("(string)llGetObjectPermMask(MASK_NEXT)", "532480"),
        ("(string)llGetObjectPermMask(MASK_COMBINED | MASK_NEXT)", "532480"),
        ("(string)llGetInventoryCreator(\"none\")", "00000000-0000-0000-0000-000000000000"),
        ("(string)llRequestInventoryData(\"none\")", "00000000-0000-0000-0000-000000000000"),
        ("(string)(llStringLength((string)llRequestAgentData(\"x\", DATA_NAME)))", "36"),
        ("(string)(llRequestUsername(\"x\") != NULL_KEY)", "1"),
        ("(string)(llRequestDisplayName(\"x\") != NULL_KEY)", "1"),
        ("(string)(llGetNotecardLine(\"none\", 0) != NULL_KEY)", "1"),
        ("(string)(llGetNumberOfNotecardLines(\"none\") != NULL_KEY)", "1"),
        ("llEscapeURL(llGetNotecardLineSync(\"none\", 0))", "%0A%15%0A"),
        ("llGetUsername(llGetKey())", ""),
        ("llGetAgentLanguage(llGetKey())", ""),
        ("(string)llSameGroup(\"x\")", "1"),
        ("(string)llGetHealth(NULL_KEY)", "0.000000"),
        ("llGetExperienceErrorMessage(99)", "unknown error id"),

        ("(string)llGetMemoryLimit()", "65536"),
        ("(string)llSetMemoryLimit(65536)", "1"),
        ("(string)llSetMemoryLimit(70000)", "0"),
        ("(string)llSetMemoryLimit(10)", "0"),
        ("llGetEnv(\"dynamic_pathfinding\")", "disabled"),   // what is true here; Second Life's regions say enabled

        ("llList2CSV(llGetObjectDetails(llGetKey(), [OBJECT_HEALTH, OBJECT_DAMAGE, OBJECT_DAMAGE_TYPE]))", "40.000000, 0.000000, 0"),
        ("llList2CSV(llGetObjectDetails(llGetKey(), [OBJECT_PERMS]))", "2147483647, 2147483647, 0, 0, 532480"),
        ("llList2CSV(llGetObjectDetails(llGetKey(), [OBJECT_PERMS_COMBINED]))", "2147483647, 2147483647, 0, 0, 532480"),
        ("(string)llGetListLength(llGetParcelDetails(<-1.0, -1.0, 0.0>, [PARCEL_DETAILS_NAME]))", "1"),
        ("(string)llGetListLength(llGetParcelDetails(llGetPos(), [999]))", "0"),
        ("(string)llGetListLength(llGetParcelDetails(llGetPos(), [7, 9, 10, 11, 12]))", "5"),

        ("llList2CSV(llGetPrimitiveParams([PRIM_HEALTH]))", "40.000000"),
        ("llGetObjectName()", "a?b?c ?????"),
        ("llGetObjectDesc()", "d?e"),
        ("(string)llGetColor(99)", "<1.00000, 1.00000, 1.00000>"),
        ("(string)llGetAlpha(99)", "1.000000"),
        ("llList2CSV(llGetPrimitiveParams([PRIM_POINT_LIGHT]))", "0, <0.000000, 0.000000, 0.000000>, 0.000000, 0.000000, 0.000000"),
        ("llList2CSV(llGetPrimitiveParams([PRIM_CLICK_ACTION, PRIM_SIT_FLAGS]))", "2"),
        ("llList2CSV(llGetPrimitiveParams([PRIM_SIT_FLAGS, PRIM_CLICK_ACTION]))", "2, 3"),
        ("(string)llGetListLength(llGetPrimitiveParams([PRIM_CAST_SHADOWS, PRIM_GLOW, 0]))", "0"),
        ("(string)llGetListLength(llGetBoundingBox(NULL_KEY))", "0"),
        ("(string)llWorldPosToHUD(llGetPos())", "<0.00000, 0.00000, 0.00000>"),
        ("llGetLinkName(1)", "00000000-0000-0000-0000-000000000000"),
        ("(string)llGetLinkNumberOfSides(1)", "0"),
        ("(string)llScaleByFactor(0.0001)", "0"),
        ("(string)llScaleByFactor(1000.0)", "0"),
        ("(string)llGetMaxScaleFactor() + \" \" + (string)llGetMinScaleFactor()", "128.000000 0.020000"),
        ("llList2CSV(llGetPrimitiveParams([PRIM_GLTF_BASE_COLOR, 0]))",
            ", <1.000000, 1.000000, 0.000000>, <0.000000, 0.000000, 0.000000>, 0.000000, , , , , "),
        ("llList2CSV(llGetPrimitiveParams([PRIM_GLTF_NORMAL, 0]))",
            ", <1.000000, 1.000000, 0.000000>, <0.000000, 0.000000, 0.000000>, 0.000000"),
        ("(string)llRot2Fwd(<0.0, 0.0, 0.7071, 0.7071>)", "<0.00000, 1.00000, 0.00000>"),
        ("(string)llRot2Left(<0.0, 0.0, 0.7071, 0.7071>) + (string)llRot2Up(<0.7071, 0.0, 0.0, 0.7071>)",
            "<-1.00000, 0.00000, 0.00000><0.00000, -1.00000, 0.00000>"),
        ("llList2CSV(llListSort([<3.0, 0.0, 0.0>, <1.0, 0.0, 0.0>], 1, TRUE))",
            "<1.000000, 0.000000, 0.000000>, <3.000000, 0.000000, 0.000000>"),

        ("llLinksetDataReadProtected(\"open\", \"pass\")", ""),
        ("llLinksetDataReadProtected(\"_shut\", \"pass\")", "secret"),
        ("llList2CSV(llLinksetDataListKeys(0, 0))", "K, _shut, open"),
        ("llList2CSV(llLinksetDataFindKeys(\"[\", 0, 0))", ""),
        ("(string)llLinksetDataCountFound(\"(\")", "0"),
        ("llList2CSV(llLinksetDataDeleteFound(\"*\", \"\"))", "0, 0"),
        ("(string)llLinksetDataDelete(\"open\")", "0"),
        ("(string)Fill()", "32 3072"),
        ("llDumpList2String(llListSort([3,\"a\",1,\"b\",2], 1, FALSE), \" \")", "2 b 1 a 3"),
        ("llDumpList2String(llListSort([1,\"a\",1,\"b\",2,\"c\",1,\"d\"], 2, FALSE), \" \")", "2 c 1 d 1 b 1 a"),
        ("llDumpList2String(llListSort([2,\"a\",1,\"b\",1,\"c\",2,\"d\",1,\"e\"], 2, TRUE), \" \")", "1 b 1 c 1 e 2 d 2 a"),
        ("llDumpList2String(llListSort([<1,0,0>,<0,1,0>,<0,0,1>], 1, FALSE), \" \")", "<0.000000, 0.000000, 1.000000> <0.000000, 1.000000, 0.000000> <1.000000, 0.000000, 0.000000>"),
        ("llDumpList2String(llListSort([3, 1.5, 2, 0.5, 1], 1, TRUE), \" \")", "1 0.500000 2 1.500000 3"),
        ("llDumpList2String(llListSort([3, 1.5, 2, 0.5, 1], 1, FALSE), \" \")", "1 0.500000 2 1.500000 3"),
        ("llDumpList2String(llListSortStrided([1,\"b\",2,\"a\",3,\"b\",4,\"a\"], 2, 1, TRUE), \" \")", "2 a 4 a 3 b 1 b"),
        ("llDumpList2String(llListSortStrided([1,\"b\",2,\"a\",3,\"b\",4,\"a\"], 2, 1, FALSE), \" \")", "3 b 1 b 4 a 2 a"),
        ("llDumpList2String(llListSortStrided([1,3,2,\"a\",3,1,4,\"b\",5,2], 2, 1, FALSE), \" \")", "5 2 4 b 3 1 2 a 1 3"),
        ("llDumpList2String(llListSort([\"b\",\"A\",\"a\",\"B\",\"_\",\"1\"], 1, FALSE), \" \")", "b a _ B A 1"),
        ("llJsonSetValue(\"{\\\"b\\\":\\\"p/q\\\"}\", [\"a/b\"], \"x/y\")", "{\"a\\/b\":\"x\\/y\",\"b\":\"p/q\"}"),
        ("llEscapeURL(llUnescapeURL(\"a%4zb\"))", "a%40b"),
        ("llEscapeURL(llUnescapeURL(\"a%z4b\"))", "a%04b"),
        ("llUnescapeURL(\"a%zzb\")", "a"),
        ("llUnescapeURL(\"a%4\")", "a"),
        ("llUnescapeURL(\"%E2%82\") + llUnescapeURL(\"%F0%9F%98b\") + llUnescapeURL(\"%80%C3b\")", "?????b??b"),
        ("If((key)\"x\") + If(NULL_KEY) + If(_unset) + If(llGetKey()) + If(llToUpper((string)llGetKey()))", "no no no yes yes "),
        ("IfText(\"x\") + IfText(\"\")", "yes no "),
        ("(string)(_handle2 > _handle1)", "1"),
        ("(string)_unset", ""),
    ];

    private const string Setup = @"
integer _minusOne = -1;
float _one = 1.0;
integer _handle1;
integer _handle2;
key _unset;

string If(key value)
{
    if (value) return ""yes "";
    return ""no "";
}

string IfText(string value)
{
    if (value) return ""yes "";
    return ""no "";
}

// 32 values of 4000 fit in 131072, and the next does not
string Fill()
{
    llLinksetDataReset();
    string text = ""0123456789"";
    while (llStringLength(text) < 4000) text += text;
    text = llGetSubString(text, 0, 3998);
    integer wrote;
    while (llLinksetDataWrite(llChar(65 + wrote), text) == 0) ++wrote;
    return (string)wrote + "" "" + (string)llLinksetDataAvailable();
}

default
{
    state_entry()
    {
        llSetObjectName(""a|b\nc \u00e9\u20ac"");
        llSetObjectDesc(""d|e"");
        llSetClickAction(CLICK_ACTION_PAY);
        llSetPrimitiveParams([PRIM_HEALTH, 40.0, PRIM_SIZE, <0.5, 0.5, 0.5>]);
        llLinksetDataWrite(""open"", ""o"");
        llLinksetDataWrite(""K"", ""k"");
        llLinksetDataWriteProtected(""_shut"", ""secret"", ""pass"");
        _handle1 = llListen(5, """", """", """");
        llListenRemove(_handle1);
        _handle2 = llListen(6, """", """", """");
";

    private static void Rez(SchedulerHarness h, bool yengine, string source)
    {
        if (yengine)
            SchedulerHarnessYEngine.Rez(h, h.Prim, source);
        else
            h.RezScript(source);
    }

    private static SchedulerHarness Harness(bool secondLife) => new(config =>
    {
        IConfig section = config.AddConfig("LL-Functions");
        section.Set("SecondLifeResults", secondLife);
        section.Set("max_listens_per_script", 65);
    }, withYEngine: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Answers_WithSecondLifeResults_AreSecondLifes(bool yengine)
    {
        using SchedulerHarness h = Harness(secondLife: true);
        string source = Setup.Replace("\\u00e9\\u20ac", "é€")
            + string.Concat(Expressions.Select((e, i) => $"        llSay(7, \"{i}|\" + {e.Ask});\n"))
            + "        llSay(7, \"end\");\n    }\n}\n";
        h.Prim.NextOwnerMask = (uint)(PermissionMask.Move | PermissionMask.Transfer);

        Rez(h, yengine, source);

        Assert.True(h.PumpUntil(() => h.SaidOn.Any(m => m == (7, "end")), TimeSpan.FromSeconds(20)),
            "the script stopped: " + string.Join("\n", h.SaidOn.TakeLast(3)));
        Dictionary<int, string> said = h.SaidOn.Where(m => m.Channel == 7 && m.Message.Contains('|'))
            .Select(m => m.Message.Split('|', 2)).ToDictionary(m => int.Parse(m[0]), m => m[1]);
        IEnumerable<string> wrong = Expressions
            .Select((e, i) => (e.Ask, e.Answer, Said: said.GetValueOrDefault(i, "(nothing said)")))
            .Where(e => e.Said != e.Answer)
            .Select(e => $"{e.Ask}: {e.Said}, in Second Life {e.Answer}");
        string report = string.Join("\n", wrong);
        Assert.True(report.Length == 0, report);
    }

    /// <summary>Off, as it is by default, content written for the older answers keeps them.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Answers_WithoutSecondLifeResults_AreTheOlderOnes(bool yengine)
    {
        using SchedulerHarness h = Harness(secondLife: false);

        Rez(h, yengine, """
            default
            {
                state_entry()
                {
                    llSay(7, (string)llGetInventoryPermMask("none", MASK_OWNER) + " " + (string)llGetListLength(llGetBoundingBox(NULL_KEY))
                        + " " + (string)((float)"0x10"));
                }
            }
            """);

        Assert.True(h.PumpUntil(() => h.SaidOn.Any(m => m.Channel == 7), TimeSpan.FromSeconds(20)));
        Assert.Equal("-1 2 0.000000", h.SaidOn.Single(m => m.Channel == 7).Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Listen_PastTheLimitWithSecondLifeResults_StopsTheScript(bool yengine)
    {
        using SchedulerHarness h = Harness(secondLife: true);

        Rez(h, yengine, """
            default
            {
                state_entry()
                {
                    integer i;
                    for (i = 1; i <= 70; ++i)
                    {
                        llListen(i, "", "", "");
                        llSay(7, (string)i);
                    }
                }
            }
            """);

        Assert.True(h.PumpUntil(() => h.SaidOn.Any(m => m.Message.Contains("Too Many Listens")), TimeSpan.FromSeconds(20)),
            string.Join("\n", h.SaidOn.TakeLast(3)));
        Assert.Equal("65", h.SaidOn.Last(m => m.Channel == 7).Message);
    }

    /// <summary>Which changes a script makes raise the changed event: in Second Life not a texture, nor a move, nor the size it has.</summary>
    [Theory]
    [InlineData(false, true, "2 2 - - 2 8 - 4 -")]
    [InlineData(true, true, "2 2 - - 2 8 - 4 -")]
    [InlineData(true, false, "2 - 16 16 16+2 8 - 4 32768")]
    public void Changed_ByTheScriptItself_IsToldAsInSecondLife(bool yengine, bool secondLife, string heard)
    {
        using SchedulerHarness h = Harness(secondLife);
        Rez(h, yengine, """
            integer _step = -1;
            string _changes;
            default
            {
                state_entry()
                {
                    llSetTimerEvent(0.3);
                }

                timer()
                {
                    if (_step >= 0)
                    {
                        if (_changes == "") _changes = "-";
                        llSay(7, _changes);
                    }
                    _changes = "";
                    ++_step;
                    if (_step == 0) llSetColor(<1.0, 0.0, 0.0>, ALL_SIDES);
                    if (_step == 1) llSetColor(<1.0, 0.0, 0.0>, ALL_SIDES);
                    if (_step == 2) llSetTexture(TEXTURE_BLANK, ALL_SIDES);
                    if (_step == 3) llSetPrimitiveParams([PRIM_GLOW, ALL_SIDES, 0.2]);
                    if (_step == 4) llSetPrimitiveParams([PRIM_TEXTURE, 0, TEXTURE_PLYWOOD, <1.0, 1.0, 0.0>, ZERO_VECTOR, 0.0, PRIM_COLOR, 0, <0.0, 1.0, 0.0>, 1.0]);
                    if (_step == 5) llSetScale(<0.6, 0.5, 0.5>);
                    if (_step == 6) llSetScale(<0.6, 0.5, 0.5>);
                    if (_step == 7) llSetPrimitiveParams([PRIM_TYPE, PRIM_TYPE_SPHERE, PRIM_HOLE_DEFAULT, <0.0, 1.0, 0.0>, 0.0, ZERO_VECTOR, <0.0, 1.0, 0.0>]);
                    if (_step == 8) llSetPos(llGetPos() + <0.0, 0.0, 0.1>);
                }

                changed(integer change)
                {
                    if (_changes != "") _changes += "+";
                    _changes += (string)change;
                }
            }
            """);

        Assert.True(h.PumpUntil(() => h.SaidOn.Count(m => m.Channel == 7) >= 9, TimeSpan.FromSeconds(30)));
        Assert.Equal(heard, string.Join(' ', h.SaidOn.Where(m => m.Channel == 7).Take(9).Select(m => m.Message)));
    }

    /// <summary>Second Life adds a change to the changed event that waits last, when others wait before it.</summary>
    [Theory]
    [InlineData(false, true, "1, 34")]
    [InlineData(true, true, "1, 34")]
    [InlineData(false, false, "1, 2, 32")]
    [InlineData(true, false, "1, 2, 32")]
    public void Changed_WhileOneWaits_IsAddedToIt(bool yengine, bool secondLife, string heard)
    {
        using SchedulerHarness h = Harness(secondLife);
        Rez(h, yengine, """
            default
            {
                state_entry()
                {
                    llSetTimerEvent(0.5);   // after the changed event some engines start a script with
                }

                timer()
                {
                    llSetTimerEvent(0.0);
                    llSay(7, "busy");
                    llSleep(1.0);
                }

                changed(integer change)
                {
                    if (change != CHANGED_REGION_START) llSay(7, "changed " + (string)change);
                }
            }
            """);
        Assert.True(h.PumpUntil(() => h.SaidOn.Contains((7, "busy")), TimeSpan.FromSeconds(20)));

        h.Prim.TriggerScriptChangedEvent(Changed.INVENTORY);
        h.Prim.TriggerScriptChangedEvent(Changed.COLOR);
        h.Prim.TriggerScriptChangedEvent(Changed.LINK);

        h.PumpUntil(() => false, TimeSpan.FromSeconds(3));
        Assert.Equal(heard, string.Join(", ", h.SaidOn.Where(m => m.Message.StartsWith("changed ")).Select(m => m.Message[8..])));
    }
}
