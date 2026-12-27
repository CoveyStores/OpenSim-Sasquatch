/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System;
using System.Linq;
using Nini.Config;
using OpenSim.Region.Framework.Scenes;
using OpenSim.Region.ScriptEngine.Shared.Api;
using OpenSim.Tests.Common;
using Xunit;

using LSL_Float = OpenSim.Region.ScriptEngine.Shared.LSL_Types.LSLFloat;
using LSL_Integer = OpenSim.Region.ScriptEngine.Shared.LSL_Types.LSLInteger;
using LSL_List = OpenSim.Region.ScriptEngine.Shared.LSL_Types.list;
using LSL_Rotation = OpenSim.Region.ScriptEngine.Shared.LSL_Types.Quaternion;
using LSL_String = OpenSim.Region.ScriptEngine.Shared.LSL_Types.LSLString;
using LSL_Vector = OpenSim.Region.ScriptEngine.Shared.LSL_Types.Vector3;

namespace OpenSim.Region.ScriptEngine.Shared.Tests;

/// <summary>
/// [LL-Functions] CorrectedResults and SecondLifeResults on YEngine. The expected values are what a script on Second
/// Life's main grid was given on 27 December 2026.
/// </summary>
public class LSL_ApiResultsTests : OpenSimTestCase
{
    private const string JsonInvalid = "\uFDD0", JsonArray = "\uFDD2";

    private static LSL_Api Api(string setting = null, bool value = true)
    {
        IConfigSource config = new IniConfigSource();
        config.AddConfig("XEngine").Set("Enabled", "true");
        if (setting != null)
            config.AddConfig("LL-Functions").Set(setting, value);

        Scene scene = new SceneHelpers().SetupScene();
        MockScriptEngine engine = new();
        engine.Initialise(config);
        engine.AddRegion(scene);

        LSL_Api api = new();
        api.Initialize(engine, SceneHelpers.AddSceneObject(scene).RootPart, null);
        return api;
    }

    private static LSL_List L(params object[] items) => new(items.Select(item => item switch
    {
        int i => new LSL_Integer(i),
        double d => new LSL_Float(d),
        string s => new LSL_String(s),
        _ => item,
    }).ToArray());

    private static object[] Items(LSL_List list) => list.Data.Select(item => item switch
    {
        LSL_Integer i => (object)i.value,
        LSL_Float f => f.value,
        LSL_String s => s.m_string,
        _ => item,
    }).ToArray();

    [Fact]
    public void Lists_ByDefault_AreCorrected()
    {
        LSL_Api api = Api();

        Assert.Multiple(
            () => Assert.Equal(["a", "<1,2,3>", "b"], Items(api.llCSV2List("a,<1,2,3>,b"))),
            () => Assert.Equal(["a", "<1,b"], Items(api.llCSV2List("a,<1,b"))),
            () => Assert.Equal([""], Items(api.llCSV2List(""))),
            () => Assert.Equal([1, "a", 2, "b", 3], Items(api.llListSort(L(3, "a", 1, "b", 2), 1, 1))),
            () => Assert.Equal([1, 2, 3, 4, 5], Items(api.llListSort(L(1, 2, 3, 4, 5), 2, 0))),
            () => Assert.Equal(-1, api.llListFindList(L(1, 2, 3), L("2")).value),
            () => Assert.Equal(-1, api.llListFindList(L(1, 2, 3), L(2.0)).value),
            () => Assert.Equal(1, api.llListFindList(L(1, 2, 3), L(2, 3)).value),
            () => Assert.Equal(0, api.llListFindList(L(1, 2, 3), L()).value),
            () => Assert.Equal(0, api.llListFindList(L(), L()).value),
            () => Assert.Equal(3, api.llListFindListNext(L(1, 2, 1, 2), L(2), 1).value),
            () => Assert.Equal(3, api.llListFindListNext(L(1, 2, 1, 2), L(2), -1).value),
            () => Assert.Equal(-1, api.llListFindListNext(L(1, 2, 1, 2), L(2), 2).value));
    }

    [Fact]
    public void TextAndNumbers_ByDefault_AreCorrected()
    {
        LSL_Api api = Api();

        Assert.Multiple(
            () => Assert.Equal("éaİ", api.llToLower("ÉAİ").m_string),
            () => Assert.Equal("", api.llChar(0).m_string),
            () => Assert.Equal("\ufffd", api.llChar(-1).m_string),
            () => Assert.Equal(0.0, api.llLog(0).value),
            () => Assert.Equal(0.0, api.llLog(-1).value),
            () => Assert.Equal(0, api.llRound(-0.5).value),
            () => Assert.Equal(-1, api.llRound(-1.5).value),
            () => Assert.Equal(9, api.llModPow(7, 100, 13).value),
            () => Assert.Equal(8, api.llModPow(-7, 3, 13).value));
    }

    [Fact]
    public void Text_WithSecondLifeResults_IsSecondLifes()
    {
        LSL_Api api = Api("SecondLifeResults");

        Assert.Multiple(
            () => Assert.Equal(3, api.llStringLength("é€😀").value),
            () => Assert.Equal("😀", api.llGetSubString("a😀b", 1, 1).m_string),
            () => Assert.Equal("ab", api.llDeleteSubString("a😀b", 1, 1).m_string),
            () => Assert.Equal("a😀!b", api.llInsertString("a😀b", 2, "!").m_string),
            () => Assert.Equal("XXhello", api.llInsertString("hello", -1, "XX").m_string),
            () => Assert.Equal(2, api.llSubStringIndex("a😀b", "b").value),
            () => Assert.Equal(0x1F600, api.llOrd("a😀b", 1).value),
            () => Assert.Equal("", api.llUnescapeURL("%zz%4").m_string),
            () => Assert.Equal("?", api.llUnescapeURL("%C3").m_string),
            () => Assert.Equal("a", api.llUnescapeURL("a%00b").m_string),
            () => Assert.Equal("a%20b%26%C3%A9%2D%5F%2E%7E", api.llEscapeURL("a b&é-_.~").m_string),
            () => Assert.Equal("hello", api.llBase64ToString("aGVsbG8").m_string),
            () => Assert.Equal("hel", api.llBase64ToString("aGVs bG8=").m_string),
            () => Assert.Equal("?", api.llBase64ToString("/w==").m_string),
            () => Assert.Equal("", api.llBase64ToString("AA==").m_string),
            () => Assert.Equal(16777216, api.llBase64ToInteger("AQ==").value));
    }

    [Fact]
    public void ListsAndJson_WithSecondLifeResults_AreSecondLifes()
    {
        LSL_Api api = Api("SecondLifeResults");

        Assert.Multiple(
            () => Assert.Equal(["a ", "b "], Items(api.llCSV2List(" a ,b "))),
            () => Assert.Equal(["a1b"], Items(api.llParseString2List("a1b", L(1), L()))),
            () => Assert.Equal([""], Items(api.llParseStringKeepNulls("", L(","), L()))),
            () => Assert.Equal(2.0, api.llListStatistics(8, L(1, "2", 4.0)).value),
            () => Assert.Equal(0.0, api.llListStatistics(100, L(1, 2, 4)).value),
            () => Assert.Equal(0.0, api.llListStatistics(1, L()).value),
            () => Assert.Equal(new LSL_Vector(0, 0, 0), api.llList2Vector(L("<1,2,3>"), 0)),
            () => Assert.Equal(new LSL_Rotation(0, 0, 0, 1), api.llList2Rot(L("<1,2,3,4>"), 0)),
            () => Assert.Equal("{\"a\":2,\"b\":1,\"c\":3}", api.llJsonSetValue("{\"b\":1,\"a\":2}", L("c"), "3").m_string),
            () => Assert.Equal("{\"a\":\"q\"}", api.llJsonSetValue("{}", L("a"), "\"q\"").m_string),
            () => Assert.Equal("{\"a\":5}", api.llJsonSetValue("bad", L("a"), "5").m_string),
            () => Assert.Equal("1", api.llJsonGetValue("[1,2]", L("0")).m_string),
            () => Assert.Equal("5", api.llJsonGetValue("{\"0\":5}", L(0)).m_string),
            () => Assert.Equal("1e5", api.llJsonGetValue("{\"a\":1e5}", L("a")).m_string),
            () => Assert.Equal(["a"], Items(api.llJson2List("\"a\""))),
            () => Assert.Equal(["q", 1, 2.5], Items(api.llJson2List("[\"q\",1,2.5]"))),
            () => Assert.Equal("[\"\\/\",\"q\"]", api.llList2Json(JsonArray, L("/", "\"q\"")).m_string),
            () => Assert.Equal("[10000000000.000000,0.100000,0.000000]",
                api.llList2Json(JsonArray, L(1e10, 0.1, 1e-7)).m_string));
    }

    [Fact]
    public void WithoutTheSettings_ScriptsGetTheOldAnswers()
    {
        LSL_Api old = Api("CorrectedResults", false), usual = Api();

        Assert.Multiple(
            () => Assert.Equal(-2, old.llRound(-1.5).value),
            () => Assert.Equal(double.NegativeInfinity, old.llLog(0).value),
            () => Assert.Empty(Items(old.llParseStringKeepNulls("", L(","), L()))),
            () => Assert.Equal(-1, old.llListFindList(L(), L()).value),
            () => Assert.Equal(4, usual.llStringLength("é€😀").value),
            () => Assert.Equal(JsonInvalid, usual.llJsonGetValue("[1,2]", L("0")).m_string));
    }
}
