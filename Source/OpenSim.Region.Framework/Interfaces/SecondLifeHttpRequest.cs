/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace OpenSim.Region.Framework.Interfaces;

/// <summary>
/// The options of an llHTTPRequest call as Second Life reads them, for every script engine ([LL-Functions]
/// SecondLifeHttpOut). Which requests are refused, and what the refusal says, was measured on its main grid on 27 December
/// 2026; what was not seen there follows https://wiki.secondlife.com/wiki/LlHTTPRequest.
/// </summary>
public sealed class SecondLifeHttpRequest
{
    /// <summary>Why a request is not made. The script is told <paramref name="Message"/> as an error, or, when it asked for
    /// HTTP_EXTENDED_ERROR, gets an http_response with <paramref name="Status"/> and <see cref="Body"/>.</summary>
    public sealed record Refusal(int Status, string Title, string Detail, string Message)
    {
        private static readonly JsonSerializerOptions s_asText = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        public string Body =>
            $"{{\n   \"detail\" : {JsonSerializer.Serialize(Detail, s_asText)},\n   \"status\" : {Status}," +
            $"\n   \"title\" : {JsonSerializer.Serialize(Title, s_asText)}," +
            "\n   \"type\" : \"http://wiki.secondlife.com/wiki/llHTTPRequest\"\n}\n";
    }

    public static readonly Refusal Throttled = new(420, "Enhance Your Calm", "Too many HTTP requests too fast.",
        "Too many HTTP requests too fast.");

    private const int MaxCustomHeaderLength = 4096;     // names and values of all of them

    private static readonly string[] s_methods = ["GET", "POST", "PUT", "DELETE", "HEAD"];

    private static readonly string[] s_types =
    [
        "text/*", "application/xhtml+xml", "application/atom+xml", "application/json", "application/xml",
        "application/llsd+xml", "application/x-javascript", "application/javascript", "application/x-www-form-urlencoded",
        "application/rss+xml"
    ];

    /// <summary>
    /// Headers a script may not set. Second Life refused Host and the X-SecondLife ones; Content-Type is a script error
    /// there; the others are the ones the script engines already refuse.
    /// </summary>
    private static readonly HashSet<string> s_blocked = new(StringComparer.OrdinalIgnoreCase)
    {
        "Accept", "Accept-Charset", "Content-Type", "From", "Host", "Referer", "TE", "Trailer", "Upgrade", "User-Agent", "Via"
    };

    /// <summary>Headers the simulator sets itself, left out without a word. Second Life took a Cookie without an error.</summary>
    private static readonly HashSet<string> s_leftOut = new(StringComparer.OrdinalIgnoreCase)
    {
        "Connection", "Content-Length", "Cookie", "Cookie2", "Expect", "Keep-Alive", "Transfer-Encoding"
    };

    /// <summary>The options but HTTP_CUSTOM_HEADER, for <see cref="IHttpRequestModule.StartHttpRequest"/>.</summary>
    public List<string> Parameters { get; } = [];

    /// <summary>The script's own headers; the caller adds the simulator's.</summary>
    public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Why the request is refused, or null.</summary>
    public Refusal Refused { get; private set; }

    /// <summary>HTTP_EXTENDED_ERROR: the script wants a refusal as an http_response.</summary>
    public bool ExtendedError { get; private set; }

    private SecondLifeHttpRequest()
    {
    }

    /// <summary>Is this a type Second Life hands to scripts? It answers 415 for an image, whatever the script accepts.</summary>
    public static bool IsScriptType(string type)
    {
        type = type.Split(';')[0].Trim();
        return type.StartsWith("text/", StringComparison.OrdinalIgnoreCase) ||
            s_types.Contains(type, StringComparer.OrdinalIgnoreCase);
    }

    /// <param name="options">The options list, each element as the text the script would see.</param>
    public static SecondLifeHttpRequest Read(string url, IReadOnlyList<string> options)
    {
        SecondLifeHttpRequest request = new();
        request.ReadOptions(options);
        if (request.Refused is null && !IsUrl(url))
            request.Refused = new Refusal(471, "llHTTPRequest URL is invalid.", "URL passed to llHTTPRequest is not valid",
                "URL passed to llHTTPRequest is not valid");
        return request;
    }

    private static bool IsUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private void ReadOptions(IReadOnlyList<string> options)
    {
        int headerLength = 0;
        for (int i = 0; i < options.Count; i += 2)
        {
            int at = i;
            if (!int.TryParse(options[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int option) ||
                option < 0 || option > (int)HttpRequestConstants.HTTP_EXTENDED_ERROR)
            {
                Refuse(ParameterError($"HTTP parameter key {at + 1} is not recognized", at));
                return;     // where the next option starts is not known
            }

            bool header = option == (int)HttpRequestConstants.HTTP_CUSTOM_HEADER;
            if (i + (header ? 2 : 1) >= options.Count)
            {
                Refuse(ParameterError($"HTTP parameter key {at + 1} is missing a value", at));
                return;
            }

            string value = options[i + 1];
            switch ((HttpRequestConstants)option)
            {
                case HttpRequestConstants.HTTP_CUSTOM_HEADER:
                    headerLength += value.Length + options[i + 2].Length;
                    AddHeader(value, options[i + 2], at, headerLength);
                    i++;
                    continue;

                case HttpRequestConstants.HTTP_EXTENDED_ERROR:
                    ExtendedError = int.TryParse(value, out int wanted) && wanted != 0;
                    continue;

                case HttpRequestConstants.HTTP_METHOD when !s_methods.Contains(value):
                    Refuse(new Refusal(405, "Unrecognized HTTP Method.", $"HTTP method {value} is unsupported at position {at}.",
                        $"HTTP method {value} is unsupported"));
                    break;

                case HttpRequestConstants.HTTP_MIMETYPE when !HttpRequestMimeType.IsValid(value):
                    Refuse(TypeError($"HTTP_MIMETYPE {value} is invalid", at));
                    break;

                case HttpRequestConstants.HTTP_ACCEPT when !HttpRequestMimeType.IsValid(value):
                    Refuse(TypeError($"HTTP_ACCEPT: value '{value}' is invalid.", at));
                    break;

                case HttpRequestConstants.HTTP_ACCEPT when !IsScriptType(value):
                    Refuse(TypeError($"HTTP_ACCEPT: Unsupported mime type '{value}'", at));
                    break;

                case HttpRequestConstants.HTTP_USER_AGENT when !HttpRequestUserAgent.IsValid(value):
                    Refuse(ParameterError($"HTTP_USER_AGENT '{value}' is invalid", at));
                    break;
            }

            Parameters.Add(option.ToString(CultureInfo.InvariantCulture));
            Parameters.Add(value);
        }
    }

    private void AddHeader(string name, string value, int at, int headerLength)
    {
        if (!IsToken(name) || value.AsSpan().ContainsAny('\r', '\n') || headerLength > MaxCustomHeaderLength ||
            s_blocked.Contains(name) || name.StartsWith("X-SecondLife", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("Proxy-", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Sec-", StringComparison.OrdinalIgnoreCase))
        {
            Refuse(new Refusal(473, "llHTTPRequest parameter error.", $"Invalid custom header in position {at}",
                "HTTP_CUSTOM_HEADER value is an invalid header"));
            return;
        }

        if (!s_leftOut.Contains(name))
            Headers[name] = Headers.TryGetValue(name, out string earlier) ? earlier + ", " + value : value;
    }

    // An HTTP token (RFC 9110): anything else could not be one header's name.
    private static bool IsToken(string name) =>
        name.Length > 0 && name.All(c => char.IsAsciiLetterOrDigit(c) || "!#$%&'*+-.^_`|~".Contains(c));

    private static Refusal ParameterError(string message, int at) =>
        new(472, "llHTTPRequest parameter error.", $"{message} at position {at}.", message);

    private static Refusal TypeError(string message, int at) =>
        new(415, "llHTTPRequest parameter error.", $"{message} at position {at}.", message);

    /// <summary>The first fault is the one told; the rest is still read, for an HTTP_EXTENDED_ERROR after it.</summary>
    private void Refuse(Refusal why) => Refused ??= why;
}
