/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Nini.Config;
using ScenePresence = OpenSim.Region.Framework.Scenes.ScenePresence;
using OpenSim.Framework;
using OpenSim.Region.Framework.Scenes;

namespace OpenSim.Region.ScriptEngine.Shared.Api;

/// <summary>
/// Which results the script functions give, for every script engine. Second Life's were measured on its main grid on
/// 27 December 2026 by asking it and both engines the same questions.
/// </summary>
/// <param name="Corrected">
/// [LL-Functions] CorrectedResults, on by default: results that contradicted the function's own description are put right.
/// </param>
/// <param name="SecondLife">
/// [LL-Functions] SecondLifeResults, off by default: also Second Life's results and limits where OpenSimulator's are
/// different but may be relied on.
/// </param>
public sealed record ScriptResultSettings(bool Corrected, bool SecondLife)
{
    public static readonly ScriptResultSettings Default = new(true, false);

    public static ScriptResultSettings FromConfig(IConfigSource config)
    {
        IConfig section = config?.Configs["LL-Functions"];
        bool secondLife = section?.GetBoolean("SecondLifeResults", false) ?? false;
        return new ScriptResultSettings(secondLife || (section?.GetBoolean("CorrectedResults", true) ?? true), secondLife);
    }
}

/// <summary>Function results both script engines share. Each says what Second Life was seen to give.</summary>
public static class ScriptResults
{
    // ---------------------------------------------------------------- text by character, as Second Life counts it
    // "é€😀" has 3 characters there. A .NET string holds the last one as two, which only matters when there is one.

    private static bool HasPairs(string s) => s.AsSpan().IndexOfAnyInRange('\ud800', '\udfff') >= 0;

    /// <summary>The .NET index at which character number <paramref name="character"/> starts; the length when past the end.</summary>
    private static int IndexOfCharacter(string s, int character)
    {
        int index = 0;
        for (; character > 0 && index < s.Length; character--)
            index += char.IsHighSurrogate(s[index]) && index + 1 < s.Length && char.IsLowSurrogate(s[index + 1]) ? 2 : 1;
        return index;
    }

    public static int Length(string s)
    {
        if (string.IsNullOrEmpty(s) || !HasPairs(s))
            return s?.Length ?? 0;
        int count = 0;
        foreach (Rune _ in s.EnumerateRunes())
            count++;
        return count;
    }

    /// <summary>
    /// llGetSubString (<paramref name="keep"/>) or llDeleteSubString, with an inverted range taking the two ends.
    /// </summary>
    public static string SubString(string s, int start, int end, bool keep)
    {
        if (string.IsNullOrEmpty(s))
            return string.Empty;
        int length = Length(s);
        if (start < 0) start += length;
        if (end < 0) end += length;
        bool inverted = start > end;
        int first = Math.Clamp(inverted ? end + 1 : start, 0, length);
        int after = Math.Clamp(inverted ? start : end + 1, first, length);
        int from = IndexOfCharacter(s, first), to = IndexOfCharacter(s, after);
        return inverted != keep ? s[from..to] : string.Concat(s.AsSpan(0, from), s.AsSpan(to));
    }

    /// <summary>llInsertString. A position before the start or past the end is taken as that end.</summary>
    public static string Insert(string s, int position, string inserted, bool byCharacter) =>
        s.Insert(byCharacter ? IndexOfCharacter(s, position) : Math.Clamp(position, 0, s.Length), inserted);

    public static int IndexOf(string s, string pattern)
    {
        int index = s.IndexOf(pattern, StringComparison.Ordinal);
        return index <= 0 ? index : Length(s[..index]);
    }

    public static int CodePoint(string s, int index)
    {
        int length = Length(s);
        if (index < 0) index += length;
        if (index < 0 || index >= length)
            return 0;
        int at = IndexOfCharacter(s, index);
        return char.IsHighSurrogate(s[at]) && at + 1 < s.Length && char.IsLowSurrogate(s[at + 1])
            ? char.ConvertToUtf32(s[at], s[at + 1]) : s[at];
    }

    /// <summary>llChar: "" for 0, U+FFFD for a number that is no character.</summary>
    public static string Character(int codePoint) =>
        codePoint == 0 ? string.Empty : Rune.IsValid(codePoint) ? new Rune(codePoint).ToString() : "\ufffd";

    // ---------------------------------------------------------------- URL and base64 text

    /// <summary>Second Life's llEscapeURL leaves only letters and digits as they are: "-_.~" are escaped too.</summary>
    public static string EscapeUrl(string text)
    {
        StringBuilder escaped = new();
        foreach (byte b in Encoding.UTF8.GetBytes(text))
        {
            if (char.IsAsciiLetterOrDigit((char)b))
                escaped.Append((char)b);
            else
                escaped.Append('%').Append(b.ToString("X2"));
        }
        return escaped.ToString();
    }

    /// <summary>
    /// Second Life's llUnescapeURL: a character of an escape that is not a hexadecimal digit counts as 0, so "%4z" is "@" and
    /// "%zz" ends the text; an escape that the end of the text cuts short is dropped, bytes that are
    /// not UTF-8 become "?", and the text ends at %00.
    /// </summary>
    public static string UnescapeUrl(string text)
    {
        List<byte> bytes = new(text.Length);
        int plain = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && text[i] != '%')
                continue;
            bytes.AddRange(Encoding.UTF8.GetBytes(text[plain..i]));
            if (i + 2 < text.Length)
                bytes.Add((byte)(HexDigit(text[i + 1]) << 4 | HexDigit(text[i + 2])));
            i += 2;
            plain = Math.Min(i + 1, text.Length);
        }

        // Unlike llBase64ToString, which gives one "?" for a character cut short, this gives one for each of its bytes.
        int end = bytes.IndexOf(0);
        ReadOnlySpan<byte> left = bytes.ToArray().AsSpan(0, end < 0 ? bytes.Count : end);
        StringBuilder read = new(left.Length);
        while (!left.IsEmpty)
        {
            bool valid = Rune.DecodeFromUtf8(left, out Rune c, out int used) == System.Buffers.OperationStatus.Done;
            read.Append(valid ? c.ToString() : "?");
            left = left[(valid ? used : 1)..];
        }
        return read.ToString();
    }

    private static int HexDigit(char c) => char.IsAsciiHexDigit(c) ? Convert.ToInt32(c.ToString(), 16) : 0;

    /// <summary>
    /// Second Life's llBase64ToString reads up to the first character that is not base64, with or without the "=" at the end.
    /// </summary>
    public static string Base64ToText(string base64)
    {
        List<byte> bytes = new(base64.Length);
        int bits = 0, held = 0;
        foreach (char c in base64)
        {
            int value = c switch
            {
                >= 'A' and <= 'Z' => c - 'A',
                >= 'a' and <= 'z' => c - 'a' + 26,
                >= '0' and <= '9' => c - '0' + 52,
                '+' => 62,
                '/' => 63,
                _ => -1,
            };
            if (value < 0)
                break;
            held = (held << 6 | value) & 0xFFFF;
            bits += 6;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)(held >> bits));
            }
        }
        return BytesToText(bytes.ToArray());
    }

    private static string BytesToText(byte[] bytes)
    {
        int end = Array.IndexOf(bytes, (byte)0);
        return Encoding.UTF8.GetString(bytes, 0, end < 0 ? bytes.Length : end).Replace('\ufffd', '?');
    }

    // ---------------------------------------------------------------- lists

    /// <summary>
    /// llListSort and llListSortStrided as Second Life sorts: each stride against every later one, swapped when it is greater
    /// going up, and when it is not greater going down. Items of two types are never greater or less, so a mixed list, and
    /// strides that compare equal, come out in Second Life's order.
    /// </summary>
    /// <returns>The sorted copy, or null where the engines' own faster sort gives the same or the list is too long for this.</returns>
    public static object[] SortAsSecondLife(object[] items, int stride, int index, bool ascending)
    {
        stride = Math.Max(stride, 1);
        if (index < 0)
            index += stride;
        int count = items.Length / stride;
        if (items.Length % stride != 0 || index < 0 || index >= stride || count > 4096)
            return null;
        (int Kind, double Number, string Text)[] keys = new (int, double, string)[count];
        for (int i = 0; i < count; i++)
            keys[i] = SortKey(items[i * stride + index]);
        if (stride == 1 && keys.All(k => k.Kind == keys[0].Kind && k.Kind is >= 1 and <= 3))
            return null;

        int[] order = Enumerable.Range(0, count).ToArray();
        for (int i = 0; i < count - 1; i++)
        {
            for (int j = i + 1; j < count; j++)
            {
                ref var a = ref keys[order[i]];
                ref var b = ref keys[order[j]];
                int compared = a.Kind != b.Kind ? 0 : a.Kind == 3 ? string.CompareOrdinal(a.Text, b.Text) : a.Number.CompareTo(b.Number);
                if (compared > 0 == ascending)
                    (order[i], order[j]) = (order[j], order[i]);
            }
        }

        object[] sorted = new object[items.Length];
        for (int i = 0; i < count; i++)
            Array.Copy(items, order[i] * stride, sorted, i * stride, stride);
        return sorted;
    }

    // Integers, floats and texts sort by their value, vectors by their length; rotations are all alike.
    private static (int Kind, double Number, string Text) SortKey(object item) => item switch
    {
        int i => (1, i, null),
        LSL_Types.LSLInteger i => (1, i.value, null),
        float f => (2, f, null),
        double f => (2, f, null),
        LSL_Types.LSLFloat f => (2, f.value, null),
        string s => (3, 0, s),
        LSL_Types.LSLString s => (3, 0, s.m_string),
        LSL_Types.key k => (3, 0, k.value),
        OpenMetaverse.Vector3 v => (4, v.LengthSquared(), null),
        LSL_Types.Vector3 v => (4, v.x * v.x + v.y * v.y + v.z * v.z, null),
        _ => (5, 0, null),
    };

    /// <summary>
    /// llCSV2List: a comma inside "&lt;...&gt;" belongs to its entry, and "" is one empty entry. Second Life drops only the
    /// spaces before an entry (<paramref name="keepTrailingSpaces"/>).
    /// </summary>
    public static List<string> CsvToList(string csv, bool keepTrailingSpaces)
    {
        List<string> entries = [];
        int depth = 0, start = 0;
        for (int i = 0; i <= csv.Length; i++)
        {
            if (i == csv.Length || (csv[i] == ',' && depth == 0))
            {
                string entry = csv[start..i];
                entries.Add(keepTrailingSpaces ? entry.TrimStart() : entry.Trim());
                start = i + 1;
            }
            else if (csv[i] == '<')
                depth++;
            else if (csv[i] == '>' && depth > 0)
                depth--;
        }
        return entries;
    }

    /// <summary>
    /// llListFindList and llListFindListNext: where match number <paramref name="instance"/> starts, from 0, or from -1 for
    /// the last one backwards. -1: there is none.
    /// </summary>
    public static int FindList(int sourceLength, int testLength, int instance, Func<int, int, bool> same)
    {
        // Second Life finds an empty list at every place of a list, and once in an empty one.
        int places = testLength == 0 ? Math.Max(sourceLength, 1) : sourceLength - testLength + 1;
        int step = instance < 0 ? -1 : 1;
        int left = instance < 0 ? -(instance + 1) : instance;
        for (int i = step > 0 ? 0 : places - 1; i >= 0 && i < places; i += step)
        {
            int j = 0;
            while (j < testLength && same(i + j, j))
                j++;
            if (j == testLength && left-- == 0)
                return i;
        }
        return -1;
    }

    /// <summary>llListStatistics. <paramref name="sorted"/> holds the list's numbers in rising order.</summary>
    public static double Statistics(int operation, List<double> sorted, bool harmonicMean)
    {
        int count = sorted.Count;
        if (count == 0)
            return 0.0;
        double sum = 0.0, squares = 0.0, product = 1.0, inverses = 0.0;
        foreach (double n in sorted)
        {
            sum += n;
            squares += n * n;
            product *= n;
            inverses += 1.0 / n;
        }
        double mean = sum / count;
        switch (operation)
        {
            case 0: return sorted[count - 1] - sorted[0];
            case 1: return sorted[0];
            case 2: return sorted[count - 1];
            case 3: return mean;
            case 4: return count % 2 == 0 ? (sorted[count / 2 - 1] + sorted[count / 2]) / 2.0 : sorted[count / 2];
            case 5:
                double spread = 0.0;
                foreach (double n in sorted)
                    spread += (n - mean) * (n - mean);
                return count < 2 ? 0.0 : Math.Sqrt(spread / (count - 1));
            case 6: return sum;
            case 7: return squares;
            case 8: return count;
            case 9: return Math.Exp(Math.Log(product) / count);
            // LIST_STAT_HARMONIC_MEAN is OpenSimulator's own: Second Life gives 0 for it, as for any number it does not know.
            case 100: return harmonicMean ? count / inverses : 0.0;
            default: return 0.0;
        }
    }

    // ---------------------------------------------------------------- numbers

    /// <summary>llRound: a half goes up, so -1.5 is -1.</summary>
    public static double Round(double value) => Math.Floor(value + 0.5);

    /// <summary>llLog and llLog10 give 0 for a number that has no logarithm.</summary>
    public static double Log(double value) => value > 0.0 ? Math.Log(value) : 0.0;

    /// <summary>llModPow: exact for any size, and never negative.</summary>
    public static int ModPow(int value, int power, int modulus)
    {
        if (modulus == 0 || power < 0)
            return 0;
        System.Numerics.BigInteger result = System.Numerics.BigInteger.ModPow(value, power, modulus);
        return (int)(result.Sign < 0 ? result + Math.Abs((long)modulus) : result);
    }

    /// <summary>HMAC (RFC 2104) over SHA-224, which .NET does not have.</summary>
    public static byte[] HmacSha224(byte[] key, byte[] message)
    {
        const int BlockSize = 64;
        using SHA224 hash = new();
        byte[] block = new byte[BlockSize];
        (key.Length > BlockSize ? hash.ComputeHash(key) : key).CopyTo(block, 0);
        byte[] inner = hash.ComputeHash([.. Array.ConvertAll(block, b => (byte)(b ^ 0x36)), .. message]);
        return hash.ComputeHash([.. Array.ConvertAll(block, b => (byte)(b ^ 0x5c)), .. inner]);
    }

    /// <summary>
    /// An object's name (63 characters) or description (127) as Second Life keeps it: "|", control characters and all that
    /// is not ASCII become "?", one for each byte of the character's UTF-8 form.
    /// </summary>
    public static string ObjectText(string text, int length)
    {
        StringBuilder kept = new();
        foreach (Rune c in (text ?? string.Empty).EnumerateRunes())
        {
            if (c.Value is >= ' ' and <= '~' and not '|')
                kept.Append((char)c.Value);
            else
                kept.Append('?', c.Utf8SequenceLength);
            if (kept.Length >= length)
                break;
        }
        return kept.Length > length ? kept.ToString(0, length) : kept.ToString();
    }

    /// <summary>
    /// A colour that goes to the viewers as three bytes, as Second Life gives it back: PRIM_POINT_LIGHT's 0.5 is 0.501961.
    /// </summary>
    public static float ColorByte(float value) => MathF.Floor(Math.Clamp(value, 0f, 1f) * 255f + 0.5f) / 255f;

    /// <summary>
    /// The largest and smallest factors an object can be scaled by in Second Life, where a prim's sides are 0.01 to 64 m
    /// whatever the region allows.
    /// </summary>
    public static float MaxScaleFactor(SceneObjectGroup group) =>
        group.Parts.Min(p => 64f / Math.Max(p.Scale.X, Math.Max(p.Scale.Y, p.Scale.Z)));

    public static float MinScaleFactor(SceneObjectGroup group) =>
        group.Parts.Max(p => 0.01f / Math.Min(p.Scale.X, Math.Min(p.Scale.Y, p.Scale.Z)));

    /// <summary>The bits of a changed event that Second Life's scripts know: CHANGED_POSITION and the like are OpenSimulator's.</summary>
    public static uint SecondLifeChanges(uint change) => change & ~(uint)(Changed.ANIMATION | Changed.POSITION | Changed.WEATHER);

    /// <summary>
    /// Second Life's main grid does not know these two in a getter, whatever its wiki says: it says so to the script and reads
    /// no further.
    /// </summary>
    public static bool IsUnknownGetter(int rule) => rule is ScriptBase.ScriptBaseClass.PRIM_CAST_SHADOWS or ScriptBase.ScriptBaseClass.PRIM_PROJECTOR;

    public static string UnknownGetterError(int index) => $"llGetPrimitiveParams error: Param {index} error, unknown parameter";

    /// <summary>PRIM_MEDIA_WIDTH_PIXELS and _HEIGHT_PIXELS: more than this is an error in Second Life.</summary>
    public const int MaxMediaPixels = 2048;

    private const uint VisiblePermissions = (uint)(PermissionMask.Copy | PermissionMask.Modify | PermissionMask.Move | PermissionMask.Transfer);

    /// <summary>
    /// A permission mask as a script sees it: PERM_ALL (2147483647) for full permissions, else the bits LSL has names for.
    /// Second Life gives the next owner's as bits only, also when they are all there.
    /// </summary>
    public static int Permissions(uint mask, bool nextOwner = false)
    {
        mask &= VisiblePermissions;
        return mask == VisiblePermissions && !nextOwner ? int.MaxValue : (int)mask;
    }

    /// <summary>
    /// llGetObjectPermMask and llGetInventoryPermMask in Second Life. MASK_COMBINED (16) takes away what the contents of the
    /// object do not allow, and an item that is not there allows nothing.
    /// </summary>
    public static int SecondLifePermissions(SceneObjectPart part, TaskInventoryItem item, bool ofItem, int mask)
    {
        if (ofItem && item is null)
            return 0;

        int kind = mask & ~16;
        uint value = item is null
            ? kind switch
            {
                0 => part.BaseMask, 1 => part.OwnerMask, 2 => part.GroupMask, 3 => part.EveryoneMask, 4 => part.NextOwnerMask, _ => 0,
            }
            : ItemMask(item, kind);

        if (item is null && (mask & 16) != 0)
        {
            foreach (TaskInventoryItem content in part.Inventory.GetInventoryItems())
                value &= ItemMask(content, kind) | (uint)PermissionMask.Move;
        }
        return Permissions(value, kind == 4);
    }

    /// <summary>
    /// llGetObjectDetails' OBJECT_HEALTH (50), OBJECT_DAMAGE, OBJECT_DAMAGE_TYPE, OBJECT_PERMS and OBJECT_PERMS_COMBINED (54),
    /// as integers and floats; null for any other. The permissions are five integers: base, owner, group, everyone and next
    /// owner. An avatar has all its own permissions and gives none.
    /// </summary>
    public static object[] CombatAndPermissionDetails(int flag, SceneObjectPart part, ScenePresence avatar) => flag switch
    {
        50 => [avatar?.Health ?? part.Health],
        51 => [avatar is null ? Math.Max(0f, part.ParentGroup.Damage) : 0f],
        52 => [0],   // DAMAGE_TYPE_GENERIC: the scene keeps no type
        53 or 54 when avatar is not null => [int.MaxValue, int.MaxValue, 0, 0, 0],
        53 or 54 => [.. new[] { 0, 1, 2, 3, 4 }.Select(kind =>
            (object)SecondLifePermissions(part, null, false, flag == 54 ? kind | 16 : kind))],
        _ => null,
    };

    private static uint ItemMask(TaskInventoryItem item, int kind) => kind switch
    {
        0 => item.BasePermissions, 1 => item.CurrentPermissions, 2 => item.GroupPermissions, 3 => item.EveryonePermissions,
        4 => item.NextPermissions, _ => 0,
    };
}
