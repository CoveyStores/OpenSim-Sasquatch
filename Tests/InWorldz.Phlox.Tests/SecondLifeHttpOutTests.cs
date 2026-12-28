/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using OpenMetaverse;
using OpenSim.Region.Framework.Interfaces;
using Xunit;

namespace InWorldz.Phlox.Tests;

/// <summary>
/// llHTTPRequest on Phlox and YEngine with [LL-Functions] SecondLifeHttpOut: the requests Second Life's main grid refused
/// on 27 December 2026, and how it told the script.
/// </summary>
/// <remarks>In "phlox-state", as PhloxMimeTypeYEngineTests.</remarks>
[Collection("phlox-state")]
public class SecondLifeHttpOutTests
{
    private const int DebugChannel = 2147483647;

    /// <summary>Each request, and Second Life's status, or -1 where it gave NULL_KEY.</summary>
    private static readonly (string Options, int Status, string Error)[] Requests =
    [
        ("HTTP_CUSTOM_HEADER, \"X-A\", \"1\", HTTP_CUSTOM_HEADER, \"X-B\", \"2\"", 200, null),
        ("HTTP_CUSTOM_HEADER, \"X-Long\", Long(300)", 200, null),
        ("HTTP_CUSTOM_HEADER, \"Cookie\", \"x\"", 200, null),
        ("HTTP_CUSTOM_HEADER, \"X-Long\", Long(5000)", -1, "HTTP_CUSTOM_HEADER value is an invalid header"),
        ("HTTP_CUSTOM_HEADER, \"Host\", \"x\"", -1, "HTTP_CUSTOM_HEADER value is an invalid header"),
        ("HTTP_CUSTOM_HEADER, \"X-SecondLife-Shard\", \"x\"", -1, "HTTP_CUSTOM_HEADER value is an invalid header"),
        ("HTTP_METHOD, \"PATCHY\"", -1, "HTTP method PATCHY is unsupported"),
        ("HTTP_METHOD, \"post\"", -1, "HTTP method post is unsupported"),
        ("HTTP_METHOD", -1, "HTTP parameter key 1 is missing a value"),
        ("99, 1", -1, "HTTP parameter key 1 is not recognized"),
        ("HTTP_METHOD, \"POST\", HTTP_MIMETYPE, \"bad\"", -1, "HTTP_MIMETYPE bad is invalid"),
        ("HTTP_ACCEPT, \"bad\"", -1, "HTTP_ACCEPT: value 'bad' is invalid."),
        ("HTTP_ACCEPT, \"image/*\"", -1, "HTTP_ACCEPT: Unsupported mime type 'image/*'"),
        ("HTTP_USER_AGENT, \"a b\"", -1, "HTTP_USER_AGENT 'a b' is invalid"),
        ("HTTP_EXTENDED_ERROR, TRUE, HTTP_METHOD, \"PATCHY\"", 405, null),
        ("HTTP_EXTENDED_ERROR, TRUE, HTTP_CUSTOM_HEADER, \"Host\", \"x\"", 473, null),
        ("HTTP_METHOD, \"PATCHY\", HTTP_EXTENDED_ERROR, TRUE", 405, null),
        ("HTTP_METHOD, \"PATCH\"", 200, null),
        ("HTTP_BODY_MAXLENGTH, 0", -1, "HTTP_BODY_MAXLENGTH value is invalid"),
        ("HTTP_BODY_MAXLENGTH, 16384", 200, null),
        ("HTTP_BODY_MAXLENGTH, \"100\"", -1, "HTTP_BODY_MAXLENGTH value is not an integer"),
        ("\"x\", 1", -1, "HTTP parameter key 1 is not an integer"),
        ("HTTP_CUSTOM_HEADER, \"\", \"a\"", 200, null),
        ("HTTP_CUSTOM_HEADER, \"X A\", \"a\"", 400, null),
        ("HTTP_EXTENDED_ERROR, TRUE, HTTP_ACCEPT, \"bad\", HTTP_METHOD, \"PATCHY\"", 472, "HTTP_ACCEPT: value 'bad' is invalid."),
    ];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Requests_AreTakenAndRefusedAsInSecondLife(bool yengine)
    {
        using var r = new PhloxOutboundFilterTests.Rig(except: port => "127.0.0.1:" + port, withYEngine: true);
        r.Http.SecondLifeHttpOut = true;
        string cases = string.Concat(Requests.Select((q, i) =>
            $"        {(i == 0 ? "" : "else ")}if (_n == {i}) _key = llHTTPRequest(_url, [{q.Options}], \"\");\n"));
        string source = $$"""
            string _url = {{PhloxOutboundFilterTests.Lsl(r.Loopback())}};
            integer _n;
            key _key = "";

            string Long(integer length)
            {
                string text = "xxxxxxxxxx";
                while (llStringLength(text) < length) text += text;
                return llGetSubString(text, 0, length - 1);
            }

            default
            {
                state_entry()
                {
                    llSetTimerEvent(1.1);   // the region allows a script about one request a second
                }

                timer()
                {
                    if (_key != "") return;     // still waiting
            {{cases}}
                    if (_n == {{Requests.Length}}) _key = llHTTPRequest("httpx://example.org/", [], "");
                    if (_n == {{Requests.Length + 1}}) _key = llHTTPRequest("httpx://example.org/", [HTTP_EXTENDED_ERROR, TRUE], "");
                    if (_key == NULL_KEY || (string)_key == "")
                    {
                        llSay(7, (string)_n + "|-1|" + (string)_key);
                        _key = "";
                        ++_n;
                    }
                }

                http_response(key id, integer status, list metadata, string body)
                {
                    if (id != _key) return;
                    llSay(7, (string)_n + "|" + (string)status + "|" + body);
                    _key = "";
                    ++_n;
                }
            }
            """;

        if (yengine)
            SchedulerHarnessYEngine.Rez(r.H, r.H.Prim, source);
        else
            r.H.RezScript(source);
        r.PumpUntil(() => r.H.SaidOn.Any(m => m.Message.StartsWith($"{Requests.Length + 1}|")), 60);

        string[][] said = r.H.SaidOn.Where(m => m.Channel == 7).Select(m => m.Message.Split('|', 3)).ToArray();
        Assert.Equal([.. Requests.Select((q, i) => $"{i} {q.Status}"), $"{Requests.Length} -1", $"{Requests.Length + 1} 471"],
            said.Select(m => m[0] + " " + m[1]));
        Assert.All(said.Where(m => m[1] == "-1"), m => Assert.Equal(UUID.Zero.ToString(), m[2]));
        string[] errors = r.H.SaidOn.Where(m => m.Channel == DebugChannel).Select(m => m.Message).ToArray();
        Assert.All(Requests.Where(q => q.Error is not null), q => Assert.Contains(errors, e => e.Replace("Script error: ", "") == q.Error));
        Assert.Contains(errors, e => e.EndsWith("URL passed to llHTTPRequest is not valid"));
        Assert.Equal("""
            {
               "detail" : "Invalid custom header in position 2",
               "status" : 473,
               "title" : "llHTTPRequest parameter error.",
               "type" : "http://wiki.secondlife.com/wiki/llHTTPRequest"
            }

            """, said[15][2]);
        Assert.Equal("""
            {
               "detail" : "HTTP method PATCHY is unsupported at position 2.",
               "status" : 405,
               "title" : "Unrecognized HTTP Method.",
               "type" : "http://wiki.secondlife.com/wiki/llHTTPRequest"
            }

            """, said[14][2]);
        Assert.Equal("""
            {
               "detail" : "URL passed to llHTTPRequest is not valid",
               "status" : 471,
               "title" : "llHTTPRequest URL is invalid.",
               "type" : "http://wiki.secondlife.com/wiki/llHTTPRequest"
            }

            """, said[^1][2]);
    }

    /// <summary>What the script is told with HTTP_EXTENDED_ERROR, as Second Life's main grid answered on 27 December 2026.</summary>
    [Theory]
    [InlineData(415, "llHTTPRequest unsupported mime type", "llHTTPRequest does not support mime type bad in position 3.", "HTTP_METHOD", "POST", "HTTP_MIMETYPE", "bad")]
    [InlineData(472, "llHTTPRequest parameter error.", "llHTTPRequest does not support mime type bad in position 2.", "HTTP_ACCEPT", "bad")]
    [InlineData(415, "llHTTPRequest unsupported mime type", "llHTTPRequest does not support mime type */* in position 2.", "HTTP_ACCEPT", "*/*")]
    [InlineData(472, "llHTTPRequest parameter error.", "Invalid user agent a b in position 2", "HTTP_USER_AGENT", "a b")]
    [InlineData(472, "llHTTPRequest parameter error.", "Missing parameter value for key after index 1.", "HTTP_METHOD")]
    [InlineData(472, "llHTTPRequest parameter error.", "Parameter key in position 2 is not recognized.", "99", "1")]
    [InlineData(472, "llHTTPRequest parameter error.", "Parameter key in position 3 is not recognized.", "HTTP_METHOD", "GET", "99", "1")]
    [InlineData(472, "llHTTPRequest parameter error.", "Maximum body length must be an integer in position 2", "HTTP_BODY_MAXLENGTH", "text")]
    [InlineData(472, "llHTTPRequest parameter error.", "llHTTPRequest does not support mime type text/plain;charset=utf-8 in position 2.", "HTTP_ACCEPT", "text/plain;charset=utf-8")]
    [InlineData(473, "llHTTPRequest parameter error.", "Invalid custom header in position 2", "HTTP_CUSTOM_HEADER", "X:A", "a")]
    [InlineData(405, "Unrecognized HTTP Method.", "HTTP method OPTIONS is unsupported at position 2.", "HTTP_METHOD", "OPTIONS")]
    [InlineData(473, "llHTTPRequest parameter error.", "Invalid custom header in position 2", "HTTP_CUSTOM_HEADER", "X-A", "a\nb")]
    [InlineData(472, "llHTTPRequest parameter error.", "Maximum body length must be in the rage (0, 16384] in position 2", "HTTP_BODY_MAXLENGTH", "20000")]
    public void Refusal_WithExtendedError_SaysWhatSecondLifeSays(int status, string title, string detail, params string[] options)
    {
        string[] read = [((int)HttpRequestConstants.HTTP_EXTENDED_ERROR).ToString(), "1",
            .. options.Select(o => Enum.TryParse(o, out HttpRequestConstants name) ? ((int)name).ToString() : o)];

        SecondLifeHttpRequest request = SecondLifeHttpRequest.Read("http://example.org/", read, i => int.TryParse(read[i], out _));

        Assert.True(request.AnswersRefusal);
        Assert.Equal((status, title, detail), (request.Refused.Status, request.Refused.Title, request.Refused.Detail));
    }

    /// <summary>Second Life sends a header whose name has a space, and its proxy answers with this page.</summary>
    [Fact]
    public void Header_WithASpaceInItsName_IsAnsweredByTheProxysPage()
    {
        SecondLifeHttpRequest request = SecondLifeHttpRequest.Read("http://example.org/",
            [((int)HttpRequestConstants.HTTP_CUSTOM_HEADER).ToString(), "X A", "a"], i => i == 0);

        Assert.True(request.AnswersRefusal);
        Assert.Equal(400, request.Refused.Status);
        Assert.Equal(219, request.Refused.Body.Length);
        Assert.Contains("<TITLE>Bad Request</TITLE>", request.Refused.Body);
    }

    /// <summary>An option without its value stopped the whole script.</summary>
    [Fact]
    public void YEngine_AnOptionWithoutItsValue_DoesNotStopTheScript()
    {
        using var r = new PhloxOutboundFilterTests.Rig(except: port => "127.0.0.1:" + port, withYEngine: true);

        SchedulerHarnessYEngine.Rez(r.H, r.H.Prim, $$"""
            default
            {
                state_entry()
                {
                    key id = llHTTPRequest({{PhloxOutboundFilterTests.Lsl(r.Loopback())}}, [HTTP_METHOD], "");
                    llSay(7, "after " + (string)id);
                }
            }
            """);

        r.PumpUntil(() => r.H.SaidOn.Any(m => m.Channel == 7), 10);
        Assert.Contains((7, "after "), r.H.SaidOn);
    }
}
