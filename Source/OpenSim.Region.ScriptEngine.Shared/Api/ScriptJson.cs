/*
 * Copyright (c) InWorldz Halcyon Developers
 * Copyright (c) Contributors, http://opensimulator.org/
 *
 * Ported from LSL_Api.cs
 * Massively adapted by InWorldz, LLC in March 2011
 */

// Moved from Phlox.ScriptEngine's LSLSystemAPI.cs, whose parts ported from Halcyon carry the licence above.


using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using static OpenSim.Region.ScriptEngine.Shared.ScriptBase.ScriptBaseClass;

namespace OpenSim.Region.ScriptEngine.Shared.Api;

/// <summary>
/// The llJson* functions, as Phlox has always given them, and as Second Life gives them with [LL-Functions]
/// SecondLifeResults (secondLife), on either engine. Paths and lists hold int, float, double and string; toText writes any other item.
/// The text is read with System.Text.Json. A leading byte-order mark is skipped, as Halcyon's StripBOM does; an integer
/// specifier indexes an array and a string specifier names an object member, anything else is JSON_INVALID (Halcyon
/// JsonGetSpecific; YEngine JsonFind). Second Life also takes "0" for an array and 0 for a member named "0".
/// </summary>
public static class ScriptJson
{
    private const int JSON_APPEND = -1;

    /// <summary>
    /// A JSON string's text. Second Life knows the short escapes such as \n, but only drops the backslash of a \u escape:
    /// "\u00e9" is "u00e9" there.
    /// </summary>
    private static string StringOf(JsonElement el, bool secondLife)
    {
        string raw;
        if (!secondLife || !(raw = el.GetRawText()).Contains("\\u"))
            return el.GetString() ?? string.Empty;
        // An escaped backslash before a "u" is not one of these escapes.
        return JsonSerializer.Deserialize<string>(Regex.Replace(raw, @"\\(.)", m => m.Groups[1].Value == "u" ? "u" : m.Value));
    }

    public static string Get(string json, object[] path, bool secondLife)
    {
        if (path == null || !TryJsonFind(json, path, secondLife, out var el)) return JSON_INVALID;
        // SL: llJsonGetValue("true", []) is JSON_TRUE; a null value gives JSON_NULL. A string comes back unquoted;
        // numbers, objects and arrays as their JSON text.
        return el.ValueKind switch
        {
            JsonValueKind.String => StringOf(el, secondLife),
            JsonValueKind.True   => JSON_TRUE,
            JsonValueKind.False  => JSON_FALSE,
            JsonValueKind.Null   => JSON_NULL,
            _                                     => el.GetRawText()
        };
    }

    public static string ValueType(string json, object[] path, bool secondLife)
    {
        if (!TryJsonFind(json, path ?? [], secondLife, out var el)) return JSON_INVALID;
        return el.ValueKind switch
        {
            JsonValueKind.Object => JSON_OBJECT,
            JsonValueKind.Array  => JSON_ARRAY,
            JsonValueKind.Number => JSON_NUMBER,
            JsonValueKind.String => JSON_STRING,
            JsonValueKind.True   => JSON_TRUE,
            JsonValueKind.False  => JSON_FALSE,
            JsonValueKind.Null   => JSON_NULL,
            _                                     => JSON_INVALID
        };
    }

    /// <summary>Parse <paramref name="json"/> and follow <paramref name="path"/>; false when either fails.</summary>
    private static bool TryJsonFind(string json, object[] path, bool secondLife, out JsonElement found)
    {
        found = default;
        if (!TryJsonParse(json, out var cur)) return false;
        foreach (object seg in path)
        {
            if (cur.ValueKind == JsonValueKind.Array && (seg is int || (secondLife && int.TryParse(seg as string, out _))))
            {
                int idx = seg is int given ? given : int.Parse((string)seg);
                if (idx < 0 || idx >= cur.GetArrayLength()) return false;
                cur = cur[idx];
            }
            else if (cur.ValueKind == JsonValueKind.Object && (seg is string || (secondLife && seg is int)))
            {
                if (!cur.TryGetProperty(seg.ToString(), out var next)) return false;
                cur = next;
            }
            else return false;
        }
        found = cur;
        return true;
    }

    /// <summary>The JSON text as an element that outlives its document; false when it is not JSON.</summary>
    private static bool TryJsonParse(string json, out JsonElement root)
    {
        root = default;
        json = StripBom(json);
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            root = doc.RootElement.Clone();
            return true;
        }
        catch (JsonException) { return false; }
    }

    private static string StripBom(string s) => s?.TrimStart('﻿');

    /// <summary>
    /// A string as a JSON string: quoted, with the quote, the backslash and every control character escaped. Other
    /// characters are written as they are (System.Text.Json's serializer would write non-ASCII as \u escapes).
    /// </summary>
    private static string JsonQuote(string s, bool escapeSlash = false)
    {
        var sb = new StringBuilder(s.Length + 2);
        sb.Append('"');
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '/' when escapeSlash: sb.Append("\\/"); break;
                default:
                    if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    /// <summary>A number as JSON writes one (RFC 8259): no NaN, Infinity, thousands separators or spaces.</summary>
    private static readonly Regex JsonNumber =
        new(@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+-]?[0-9]+)?$", RegexOptions.CultureInvariant);

    public static string Set(string json, object[] path, string value, bool secondLife)
    {
        if (path == null)
            return JSON_INVALID;
        // With no path the value replaces the whole text (Second Life: llJsonSetValue("{}", [], "5") is "5").
        if (path.Length == 0)
            return value == JSON_DELETE ? JSON_INVALID : JsonNodeSerialize(JsonValueToNode(value, secondLife), secondLife);
        json = StripBom(json);
        try
        {
            // Empty input: the specifiers build the whole value, so an index starts an array, as Halcyon and
            // YEngine start one (llJsonSetValue("", [0], "x") is ["x"]), and a key starts an object.
            // Second Life treats text that is not JSON the same way.
            if (string.IsNullOrEmpty(json) || (secondLife && !TryJsonParse(json, out _)))
                return JsonNodeSerialize(JsonBuildRest(path, 0, value, secondLife), secondLife);
            using var doc = JsonDocument.Parse(json);
            // Clone root into a mutable structure, apply the set, serialize back
            var root = JsonElementToNode(doc.RootElement);
            if (root == null) return JSON_INVALID;
            if (!JsonSetAtPath(root, path, 0, value, secondLife))
                return JSON_INVALID;
            return JsonNodeSerialize(root, secondLife);
        }
        catch { return JSON_INVALID; }
    }

    // ── JSON mutable node types ───────────────────────────────────────────
    // System.Text.Json is read-only, so we convert to simple mutable wrappers.

    private abstract class JNode { }
    private class JObject : JNode
    {
        public List<KeyValuePair<string, JNode>> Members = new();
        public readonly HashSet<string> SetByScript = new();
        public bool TryGet(string key, out JNode val)
        {
            foreach (var kv in Members)
                if (kv.Key == key) { val = kv.Value; return true; }
            val = null;
            return false;
        }
        public void Set(string key, JNode val)
        {
            SetByScript.Add(key);
            for (int i = 0; i < Members.Count; i++)
                if (Members[i].Key == key) { Members[i] = new(key, val); return; }
            Members.Add(new(key, val));
        }
        public bool Remove(string key)
        {
            for (int i = 0; i < Members.Count; i++)
                if (Members[i].Key == key) { Members.RemoveAt(i); return true; }
            return false;
        }
    }
    private class JArray : JNode { public List<JNode> Items = new(); }
    private class JValue : JNode { public string Raw; public JValue(string raw) { Raw = raw; } }

    private static JNode JsonElementToNode(JsonElement el)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Object:
                var obj = new JObject();
                foreach (var prop in el.EnumerateObject())
                    obj.Members.Add(new(prop.Name, JsonElementToNode(prop.Value)));
                return obj;
            case JsonValueKind.Array:
                var arr = new JArray();
                foreach (var item in el.EnumerateArray())
                    arr.Items.Add(JsonElementToNode(item));
                return arr;
            default:
                return new JValue(el.GetRawText());
        }
    }

    private static string JsonNodeSerialize(JNode node, bool sortKeys)
    {
        if (node is JObject obj)
        {
            // Second Life writes an object's members in the order of their names.
            if (sortKeys)
                obj.Members.Sort((x, y) => string.CompareOrdinal(x.Key, y.Key));
            var sb = new StringBuilder("{");
            for (int i = 0; i < obj.Members.Count; i++)
            {
                if (i > 0) sb.Append(',');
                // Second Life escapes a "/" in what a script sets, and leaves the rest of the text alone.
                sb.Append(JsonQuote(obj.Members[i].Key, sortKeys && obj.SetByScript.Contains(obj.Members[i].Key)));
                sb.Append(':');
                sb.Append(JsonNodeSerialize(obj.Members[i].Value, sortKeys));
            }
            sb.Append('}');
            return sb.ToString();
        }
        if (node is JArray arr)
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < arr.Items.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(JsonNodeSerialize(arr.Items[i], sortKeys));
            }
            sb.Append(']');
            return sb.ToString();
        }
        if (node is JValue val) return val.Raw;
        return "null";
    }

    /// <summary>
    /// Convert an LSL value string to a JNode for insertion into the tree. JSON_TRUE, JSON_FALSE and JSON_NULL, and
    /// the plain words true, false and null, are literals (Halcyon DetectJson and YEngine JsonSetSpecific agree);
    /// framed JSON objects and arrays are parsed; a number is written bare only when it is a JSON number; anything
    /// else, quoted values included, is a JSON string.
    /// </summary>
    private static JNode JsonValueToNode(string value, bool secondLife)
    {
        if (value == null) return new JValue("null");
        if (value == JSON_TRUE || value == "true") return new JValue("true");
        if (value == JSON_FALSE || value == "false") return new JValue("false");
        if (value == JSON_NULL || value == "null") return new JValue("null");
        // If it looks like JSON structure, parse it
        string trimmed = value.Trim();
        if ((trimmed.StartsWith("{") && trimmed.EndsWith("}")) ||
            (trimmed.StartsWith("[") && trimmed.EndsWith("]")))
        {
            try
            {
                using var d = JsonDocument.Parse(trimmed);
                return JsonElementToNode(d.RootElement);
            }
            catch { /* fall through to string */ }
        }
        if (secondLife && trimmed.StartsWith('"') && IsFramedJson(trimmed)) return new JValue(trimmed);
        if (JsonNumber.IsMatch(trimmed)) return new JValue(trimmed);
        return new JValue(JsonQuote(value, secondLife));
    }

    /// <summary>
    /// Recursively set/delete a value at the given specifier path.
    /// Faithful port of Halcyon's JsonSetSpecific / JsonBuildRestOfSpec logic.
    /// </summary>
    private static bool JsonSetAtPath(JNode node, object[] specs, int i, string value, bool secondLife)
    {
        if (i >= specs.Length) return false;
        object spec = specs[i];
        bool isLast = (i == specs.Length - 1);
        bool isDelete = (value == JSON_DELETE);

        if (node is JArray arr)
        {
            if (!(spec is int))
            {
                if (int.TryParse(spec.ToString(), out int parsed)) spec = parsed;
                else return false;
            }
            int idx = (int)spec;

            if (idx == JSON_APPEND)
            {
                // Append: build the rest of the path as a new subtree
                arr.Items.Add(JsonBuildRest(specs, i + 1, value, secondLife));
                return true;
            }
            if (idx < 0 || idx > arr.Items.Count) return false;
            if (idx == arr.Items.Count)
            {
                if (isDelete) return false;
                arr.Items.Add(JsonBuildRest(specs, i + 1, value, secondLife));
                return true;
            }
            if (isLast)
            {
                if (isDelete) { arr.Items.RemoveAt(idx); return true; }
                arr.Items[idx] = JsonBuildRest(specs, i + 1, value, secondLife);
                return true;
            }
            // Recurse into existing element
            var child = arr.Items[idx];
            // If child type doesn't match next specifier, replace subtree
            object nextSpec = specs[i + 1];
            bool nextIsInt = (nextSpec is int) || int.TryParse(nextSpec.ToString(), out _);
            if ((nextIsInt && !(child is JArray)) || (!nextIsInt && !(child is JObject)))
            {
                arr.Items[idx] = JsonBuildRest(specs, i + 1, value, secondLife);
                return true;
            }
            return JsonSetAtPath(child, specs, i + 1, value, secondLife);
        }
        else if (node is JObject obj)
        {
            string key;
            if (spec is string skey) key = skey;
            else key = spec.ToString();

            if (isLast)
            {
                if (isDelete) return obj.Remove(key);
                obj.Set(key, JsonBuildRest(specs, i + 1, value, secondLife));
                return true;
            }
            if (obj.TryGet(key, out JNode objChild))
            {
                // Recurse into existing member
                object nextSpec = specs[i + 1];
                bool nextIsInt = (nextSpec is int) || int.TryParse(nextSpec.ToString(), out _);
                if ((nextIsInt && !(objChild is JArray)) || (!nextIsInt && !(objChild is JObject)))
                {
                    obj.Set(key, JsonBuildRest(specs, i + 1, value, secondLife));
                    return true;
                }
                return JsonSetAtPath(objChild, specs, i + 1, value, secondLife);
            }
            else
            {
                if (isDelete) return false;
                obj.Set(key, JsonBuildRest(specs, i + 1, value, secondLife));
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Build a new subtree for the remaining specifiers.
    /// Port of Halcyon's JsonBuildRestOfSpec.
    /// </summary>
    private static JNode JsonBuildRest(object[] specs, int i, string value, bool secondLife)
    {
        if (i >= specs.Length)
            return JsonValueToNode(value, secondLife);

        object spec = specs[i];
        bool specIsInt = (spec is int) || int.TryParse(spec.ToString(), out _);

        if (specIsInt)
        {
            var arr = new JArray();
            arr.Items.Add(JsonBuildRest(specs, i + 1, value, secondLife));
            return arr;
        }
        else
        {
            var obj = new JObject();
            obj.Set(spec.ToString(), JsonBuildRest(specs, i + 1, value, secondLife));
            return obj;
        }
    }

    /// <summary>
    /// SL (llList2Json, https://wiki.secondlife.com/wiki/LlList2Json): string items are treated as JSON text;
    /// true, false and null (and JSON_TRUE, JSON_FALSE,
    /// JSON_NULL) become literals; strings are trimmed; JSON objects, arrays and quoted strings are kept as they are;
    /// a string that holds a valid JSON number is converted to a JSON string; a JSON_OBJECT list must be strided
    /// key, value
    /// pairs, else JSON_INVALID (Halcyon :15438-15444).
    /// </summary>
    public static string FromList(string type, object[] values, bool secondLife, Func<object, string> toText)
    {
        if (values == null) return JSON_INVALID;
        try
        {
            if (type == JSON_ARRAY)
            {
                var sb = new StringBuilder("[");
                for (int i = 0; i < values.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(JsonValueFromObject(values[i], secondLife, toText));
                }
                sb.Append(']');
                return sb.ToString();
            }
            else if (type == JSON_OBJECT)
            {
                if (values.Length % 2 != 0) return JSON_INVALID;
                var sb = new StringBuilder("{");
                for (int i = 0; i < values.Length; i += 2)
                {
                    if (!(values[i] is string key)) return JSON_INVALID;
                    if (i > 0) sb.Append(',');
                    sb.Append(JsonQuote(key, secondLife));
                    sb.Append(':');
                    sb.Append(JsonValueFromObject(values[i + 1], secondLife, toText));
                }
                sb.Append('}');
                return sb.ToString();
            }
            return JSON_INVALID;
        }
        catch { return JSON_INVALID; }
    }

    /// <summary>One llList2Json item as JSON text.</summary>
    private static string JsonValueFromObject(object o, bool secondLife, Func<object, string> toText)
    {
        if (o == null) return "null";
        if (o is int iv) return iv.ToString(CultureInfo.InvariantCulture);
        if (o is float || o is double)
        {
            double d = Convert.ToDouble(o);
            // JSON has no NaN or infinity; they go as strings, as YEngine writes them (LSL_Api.cs ListToJson).
            if (double.IsNaN(d)) return "\"NaN\"";
            if (double.IsInfinity(d)) return d > 0 ? "\"Inf\"" : "\"-Inf\"";
            // Second Life writes six decimals, as (string) does; the default writes the shortest text, 1E+10 included.
            if (secondLife) return d.ToString("F6", CultureInfo.InvariantCulture);
            return o is float fv ? fv.ToString(CultureInfo.InvariantCulture)
                                 : d.ToString(CultureInfo.InvariantCulture);
        }
        if (o is string sv)
        {
            string t = sv.Trim();
            if (t == JSON_TRUE || t == "true") return "true";
            if (t == JSON_FALSE || t == "false") return "false";
            if (t == JSON_NULL || t == "null") return "null";
            if (IsFramedJson(t)) return t;
            return JsonQuote(t, secondLife);
        }
        return JsonQuote(toText(o), secondLife);
    }

    /// <summary>An object, an array or a quoted string that is valid JSON, which llList2Json keeps as it is.</summary>
    private static bool IsFramedJson(string t)
    {
        if (t.Length < 2) return false;
        char first = t[0], last = t[t.Length - 1];
        if (!((first == '{' && last == '}') || (first == '[' && last == ']') || (first == '"' && last == '"'))) return false;
        return TryJsonParse(t, out _);
    }

    /// <summary>
    /// SL (llJson2List, https://wiki.secondlife.com/wiki/LlJson2List): a single value gives a one-item list; an
    /// object gives a strided list in which each key is followed by its value; nested objects and arrays come back
    /// as JSON strings. true, false and null give JSON_TRUE, JSON_FALSE and JSON_NULL. Text that is not JSON comes
    /// back as a one-item list of itself, as Halcyon (:15296-15305) and YEngine return it.
    /// </summary>
    public static object[] ToList(string src, bool secondLife)
    {
        if (string.IsNullOrEmpty(src)) return [];
        if (!TryJsonParse(src, out var root)) return [StripBom(src)];
        var result = new List<object>();
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in root.EnumerateArray())
                result.Add(JsonElementToLSL(el, secondLife));
        }
        else if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in root.EnumerateObject())
            {
                result.Add(prop.Name);
                result.Add(JsonElementToLSL(prop.Value, secondLife));
            }
        }
        else result.Add(JsonElementToLSL(root, secondLife));
        return result.ToArray();
    }

    private static object JsonElementToLSL(JsonElement el, bool secondLife)
    {
        return el.ValueKind switch
        {
            JsonValueKind.Number =>
                el.TryGetInt32(out int i) ? (object)i : (object)el.GetSingle(),
            JsonValueKind.String  => StringOf(el, secondLife),
            JsonValueKind.True    => JSON_TRUE,
            JsonValueKind.False   => JSON_FALSE,
            JsonValueKind.Null    => JSON_NULL,
            _                                      => el.GetRawText()
        };
    }
}
