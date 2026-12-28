/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using Nini.Config;
using OpenMetaverse;
using Phlox.ScriptEngine;
using Xunit;

namespace InWorldz.Phlox.Tests;

/// <summary>
/// [LL-Functions] CorrectedResults and SecondLifeResults on Phlox. The expected values are what a script on Second Life's
/// main grid was given on 27 December 2026.
/// </summary>
public class ScriptResultsTests
{
    private const string JsonInvalid = "\uFDD0", JsonArray = "\uFDD2";

    private static ApiCallRig Rig(string setting = null, bool value = true) => new(config =>
    {
        if (setting != null)
            (config.Configs["LL-Functions"] ?? config.AddConfig("LL-Functions")).Set(setting, value);
    });

    private static object[] L(params object[] items) => items;

    private static object[] Run(LSLSystemAPI api, string function, params object[] args) =>
        ((InWorldz.Phlox.Types.LSLList)typeof(LSLSystemAPI).GetMethod(function).Invoke(api, Wrap(args))).Data;

    private static object[] Wrap(object[] args) =>
        Array.ConvertAll(args, a => a is object[] list ? ApiCallRig.L(list) : a);

    [Fact]
    public void Lists_ByDefault_AreCorrected()
    {
        using var rig = Rig();
        LSLSystemAPI api = rig.Api;

        Assert.Multiple(
            () => Assert.Equal(L("a", "<1,2,3>", "b"), Run(api, "llCSV2List", "a,<1,2,3>,b")),
            () => Assert.Equal(L("a", "<1,b"), Run(api, "llCSV2List", "a,<1,b")),
            () => Assert.Equal(L(""), Run(api, "llCSV2List", "")),
            () => Assert.Equal(L("a", "b"), Run(api, "llCSV2List", " a ,b ")),
            () => Assert.Equal(L(1, "a", 2, "b", 3), Run(api, "llListSort", L(3, "a", 1, "b", 2), 1, 1)),
            () => Assert.Equal(L(1, 2, 3, 4, 5), Run(api, "llListSort", L(1, 2, 3, 4, 5), 2, 0)),
            () => Assert.Equal(L("a", 1, "b", 2), Run(api, "llListSort", L("b", 2, "a", 1), 2, 1)),
            () => Assert.Equal(L(3.5f, 1f), Run(api, "llListSort", L(1f, 3.5f), 1, 0)),
            () => Assert.Equal(-1, api.llListFindList(ApiCallRig.L(1, 2, 3), ApiCallRig.L("2"))),
            () => Assert.Equal(-1, api.llListFindList(ApiCallRig.L(1, 2, 3), ApiCallRig.L(2f))),
            () => Assert.Equal(1, api.llListFindList(ApiCallRig.L(1, 2, 3), ApiCallRig.L(2, 3))),
            () => Assert.Equal(0, api.llListFindList(ApiCallRig.L(1, 2, 3), ApiCallRig.L())),
            () => Assert.Equal(0, api.llListFindList(ApiCallRig.L(), ApiCallRig.L())),
            () => Assert.Equal(-1, api.llListFindList(ApiCallRig.L(), ApiCallRig.L(1))),
            () => Assert.Equal(1, api.llListFindListNext(ApiCallRig.L(1, 2, 1, 2), ApiCallRig.L(2), 0)),
            () => Assert.Equal(3, api.llListFindListNext(ApiCallRig.L(1, 2, 1, 2), ApiCallRig.L(2), 1)),
            () => Assert.Equal(3, api.llListFindListNext(ApiCallRig.L(1, 2, 1, 2), ApiCallRig.L(2), -1)),
            () => Assert.Equal(1, api.llListFindListNext(ApiCallRig.L(1, 2, 1, 2), ApiCallRig.L(2), -2)),
            () => Assert.Equal(-1, api.llListFindListNext(ApiCallRig.L(1, 2, 1, 2), ApiCallRig.L(2), 2)));
    }

    [Fact]
    public void TextAndNumbers_ByDefault_AreCorrected()
    {
        using var rig = Rig();
        LSLSystemAPI api = rig.Api;

        Assert.Multiple(
            () => Assert.Equal("éaİ", api.llToLower("ÉAİ")),
            () => Assert.Equal("", api.llChar(0)),
            () => Assert.Equal("\ufffd", api.llChar(-1)),
            () => Assert.Equal("\ufffd", api.llChar(0xD800)),
            () => Assert.Equal("\ufffd", api.llChar(1114112)),
            () => Assert.Equal("😀", api.llChar(0x1F600)),
            () => Assert.Equal("azCk7L44tqkNfdCsPvF6powKqL1cedKyGfTm9g==", api.llHMAC("hello", "key", "sha224")),
            () => Assert.Equal(0f, api.llLog(0f)),
            () => Assert.Equal(0f, api.llLog(-1f)),
            () => Assert.Equal(0f, api.llLog10(-1f)),
            () => Assert.Equal(0, api.llRound(-0.5f)),
            () => Assert.Equal(-1, api.llRound(-1.5f)),
            () => Assert.Equal(3, api.llRound(2.5f)),
            () => Assert.Equal(9, api.llModPow(7, 100, 13)),
            () => Assert.Equal(8, api.llModPow(-7, 3, 13)),
            () => Assert.Equal(1f, Math.Abs(api.llRotBetween(Vector3.UnitX, -Vector3.UnitX).Z), 5),
            () => Assert.Equal("5", api.llJsonSetValue("{}", ApiCallRig.L(), "5")));
    }

    [Fact]
    public void WithoutCorrectedResults_ScriptsGetTheOldAnswers()
    {
        using var rig = Rig("CorrectedResults", false);
        LSLSystemAPI api = rig.Api;

        Assert.Multiple(
            () => Assert.Equal(L("a", "<1", "2", "3>", "b"), Run(api, "llCSV2List", "a,<1,2,3>,b")),
            () => Assert.Equal(L(1, 2, 3, "a", "b"), Run(api, "llListSort", L(3, "a", 1, "b", 2), 1, 1)),
            () => Assert.Equal(1, api.llListFindList(ApiCallRig.L(1, 2, 3), ApiCallRig.L("2"))),
            () => Assert.Equal(1, api.llListFindListNext(ApiCallRig.L(1, 2, 1, 2), ApiCallRig.L(2), 1)),
            () => Assert.Equal("\0", api.llChar(0)),
            () => Assert.Equal(-2, api.llRound(-1.5f)),
            () => Assert.Equal(-5, api.llModPow(-7, 3, 13)),
            () => Assert.Equal(JsonInvalid, api.llJsonSetValue("{}", ApiCallRig.L(), "5")));
    }

    [Fact]
    public void Text_WithSecondLifeResults_IsSecondLifes()
    {
        using var rig = Rig("SecondLifeResults");
        LSLSystemAPI api = rig.Api;

        Assert.Multiple(
            () => Assert.Equal(3, api.llStringLength("é€😀")),
            () => Assert.Equal("😀", api.llGetSubString("a😀b", 1, 1)),
            () => Assert.Equal("b", api.llGetSubString("a😀b", -1, -1)),
            () => Assert.Equal("ab", api.llDeleteSubString("a😀b", 1, 1)),
            () => Assert.Equal("a😀!b", api.llInsertString("a😀b", 2, "!")),
            () => Assert.Equal("XXhello", api.llInsertString("hello", -1, "XX")),
            () => Assert.Equal(2, api.llSubStringIndex("a😀b", "b")),
            () => Assert.Equal(-1, api.llSubStringIndex("a😀b", "c")),
            () => Assert.Equal(0x1F600, api.llOrd("a😀b", 1)),
            () => Assert.Equal('b', api.llOrd("a😀b", 2)),
            () => Assert.Equal("", api.llUnescapeURL("%zz%4")),
            () => Assert.Equal("?", api.llUnescapeURL("%C3")),
            () => Assert.Equal("a", api.llUnescapeURL("a%00b")),
            () => Assert.Equal("a €+", api.llUnescapeURL("a%20%E2%82%AC+")),
            () => Assert.Equal("a%20b%26c%3D%C3%A9%2F%3F%2B%2D%5F%2E%7E%21%2A%28%29%27", api.llEscapeURL("a b&c=é/?+-_.~!*()'")),
            () => Assert.Equal("hello", api.llBase64ToString("aGVsbG8")),
            () => Assert.Equal("hel", api.llBase64ToString("aGVs bG8=")),
            () => Assert.Equal("?", api.llBase64ToString("/w==")),
            () => Assert.Equal("", api.llBase64ToString("AA==")));
    }

    [Theory]
    [InlineData(0, 1)] [InlineData(1, 0)] [InlineData(3, 1)] [InlineData(4, 9)] [InlineData(-9, -8)]
    [InlineData(-9, 1)] [InlineData(5, -9)] [InlineData(9, 1)] [InlineData(2, 9)] [InlineData(0, -1)]
    public void SubStrings_WithSecondLifeResults_AreTheSameForPlainText(int start, int end)
    {
        using var secondLife = Rig("SecondLifeResults");
        using var plain = Rig();

        Assert.Equal(plain.Api.llGetSubString("hello", start, end), secondLife.Api.llGetSubString("hello", start, end));
        Assert.Equal(plain.Api.llDeleteSubString("hello", start, end), secondLife.Api.llDeleteSubString("hello", start, end));
    }

    [Fact]
    public void ListsAndJson_WithSecondLifeResults_AreSecondLifes()
    {
        using var rig = Rig("SecondLifeResults");
        LSLSystemAPI api = rig.Api;

        Assert.Multiple(
            () => Assert.Equal(L("a ", "b "), Run(api, "llCSV2List", " a ,b ")),
            () => Assert.Equal(L("a1b"), Run(api, "llParseString2List", "a1b", L(1), L())),
            () => Assert.Equal(2f, api.llListStatistics(8, ApiCallRig.L(1, "2", 4f))),
            () => Assert.Equal(0f, api.llListStatistics(100, ApiCallRig.L(1, 2, 4))),
            () => Assert.Equal(3f, api.llListStatistics(0, ApiCallRig.L(1, 2, 4))),
            () => Assert.Equal(Vector3.Zero, api.llList2Vector(ApiCallRig.L("<1,2,3>"), 0)),
            () => Assert.Equal(Quaternion.Identity, api.llList2Rot(ApiCallRig.L("<1,2,3,4>"), 0)),
            () => Assert.Equal("{\"a\":2,\"b\":1,\"c\":3}", api.llJsonSetValue("{\"b\":1,\"a\":2}", ApiCallRig.L("c"), "3")),
            () => Assert.Equal("{\"a\":\"q\"}", api.llJsonSetValue("{}", ApiCallRig.L("a"), "\"q\"")),
            () => Assert.Equal("{\"a\":5}", api.llJsonSetValue("bad", ApiCallRig.L("a"), "5")),
            () => Assert.Equal("1", api.llJsonGetValue("[1,2]", ApiCallRig.L("0"))),
            () => Assert.Equal("5", api.llJsonGetValue("{\"0\":5}", ApiCallRig.L(0))),
            () => Assert.Equal("xu00e9\n", api.llJsonGetValue("{\"a\":\"x\\u00e9\\n\"}", ApiCallRig.L("a"))),
            () => Assert.Equal("[\"\\\\\\/é\"]", api.llList2Json(JsonArray, ApiCallRig.L("\\/é"))),
            () => Assert.Equal("[10000000000.000000,0.100000,0.000000]", api.llList2Json(JsonArray, ApiCallRig.L(1e10f, 0.1f, 1e-7f))));
    }

    [Fact]
    public void ListsAndJson_WithoutSecondLifeResults_StayAsTheyWere()
    {
        using var rig = Rig();
        LSLSystemAPI api = rig.Api;

        Assert.Multiple(
            () => Assert.Equal(4, api.llStringLength("é€😀")),
            () => Assert.Equal(L("a", "b"), Run(api, "llParseString2List", "a1b", L(1), L())),
            () => Assert.Equal(new Vector3(1, 2, 3), api.llList2Vector(ApiCallRig.L("<1,2,3>"), 0)),
            () => Assert.Equal("{\"b\":1,\"a\":2,\"c\":3}", api.llJsonSetValue("{\"b\":1,\"a\":2}", ApiCallRig.L("c"), "3")),
            () => Assert.Equal(JsonInvalid, api.llJsonGetValue("[1,2]", ApiCallRig.L("0"))),
            () => Assert.Equal("[\"\\\\/é\"]", api.llList2Json(JsonArray, ApiCallRig.L("\\/é"))));
    }
}
