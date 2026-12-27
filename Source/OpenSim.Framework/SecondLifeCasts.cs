/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System;
using System.Globalization;

namespace OpenSim.Framework;

/// <summary>
/// LSL's casts between text and numbers as Second Life makes them, for both script engines ([LL-Functions]
/// SecondLifeResults). They follow C's strtod, sscanf and printf; measured on the main grid on 27 December 2026.
/// </summary>
public static class SecondLifeCasts
{
    /// <summary>(float)text: the number the text starts with. "inf", "nan" and hexadecimal ("0x1p3") are numbers.</summary>
    public static float ToFloat(string text)
    {
        int at = 0;
        return Float(text ?? string.Empty, ref at, out float value) ? value : 0f;
    }

    /// <summary>(vector)text, which must start with "&lt;". What follows the last number does not matter.</summary>
    public static bool TryVector(string text, out OpenMetaverse.Vector3 value)
    {
        Span<float> parts = stackalloc float[3];
        bool read = Tuple(text, parts);
        value = read ? new OpenMetaverse.Vector3(parts[0], parts[1], parts[2]) : OpenMetaverse.Vector3.Zero;
        return read;
    }

    /// <summary>(rotation)text, which must hold four numbers.</summary>
    public static bool TryRotation(string text, out OpenMetaverse.Quaternion value)
    {
        Span<float> parts = stackalloc float[4];
        bool read = Tuple(text, parts);
        value = read ? new OpenMetaverse.Quaternion(parts[0], parts[1], parts[2], parts[3]) : OpenMetaverse.Quaternion.Identity;
        return read;
    }

    /// <summary>
    /// (integer)number: -2147483648 for one an integer cannot hold. C#'s own cast gives the nearest integer, and 0 for
    /// NaN, since .NET 9.
    /// </summary>
    public static int ToInteger(double value) =>
        double.IsNaN(value) || value >= 2147483648.0 || value <= -2147483649.0 ? int.MinValue : (int)value;

    /// <summary>(string) of the parts of a vector or rotation, with five decimals. A negative zero keeps its sign.</summary>
    public static string ToText(params ReadOnlySpan<float> parts)
    {
        string[] texts = new string[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            texts[i] = ((double)parts[i]).ToString("F5", CultureInfo.InvariantCulture);
        return "<" + string.Join(", ", texts) + ">";
    }

    private static bool Tuple(string text, Span<float> parts)
    {
        int at = 0;
        text ??= string.Empty;
        for (int i = 0; i < parts.Length; i++)
        {
            if (at >= text.Length || text[at] != (i == 0 ? '<' : ','))
                return false;
            at++;
            if (!Float(text, ref at, out parts[i]))
                return false;
        }
        return true;
    }

    private static bool Float(string text, ref int at, out float value)
    {
        value = 0f;
        int i = at;
        while (i < text.Length && (text[i] == ' ' || (text[i] >= '\t' && text[i] <= '\r')))
            i++;

        double sign = 1.0;
        if (i < text.Length && (text[i] == '+' || text[i] == '-'))
            sign = text[i++] == '-' ? -1.0 : 1.0;

        if (Word(text, i, "infinity") || Word(text, i, "inf"))
        {
            at = i + (Word(text, i, "infinity") ? 8 : 3);
            value = (float)(sign * double.PositiveInfinity);
            return true;
        }
        if (Word(text, i, "nan"))
        {
            at = i + 3;
            value = float.NaN;
            return true;
        }

        bool hex = Word(text, i, "0x") && i + 2 < text.Length
            && (char.IsAsciiHexDigit(text[i + 2]) || (text[i + 2] == '.' && i + 3 < text.Length && char.IsAsciiHexDigit(text[i + 3])));
        int start = hex ? i += 2 : i;
        int digits = 0, decimals = 0;
        double hexValue = 0.0;
        for (bool point = false; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '.' && !point)
                point = true;
            else if (hex ? char.IsAsciiHexDigit(c) : char.IsAsciiDigit(c))
            {
                digits++;
                if (point)
                    decimals++;
                if (hex)
                    hexValue = hexValue * 16.0 + Convert.ToInt32(c.ToString(), 16);
            }
            else
                break;
        }
        if (digits == 0)
            return false;

        int exponent = 0, mantissaEnd = i;
        if (i < text.Length && char.ToLowerInvariant(text[i]) == (hex ? 'p' : 'e'))
        {
            int j = i + 1;
            bool negative = j < text.Length && text[j] == '-';
            if (j < text.Length && (text[j] == '-' || text[j] == '+'))
                j++;
            if (j < text.Length && char.IsAsciiDigit(text[j]))
            {
                for (; j < text.Length && char.IsAsciiDigit(text[j]); j++)
                    exponent = Math.Min(exponent * 10 + (text[j] - '0'), 100000);
                if (negative)
                    exponent = -exponent;
                i = j;
            }
        }

        double number = hex
            ? hexValue * Math.Pow(2.0, exponent - 4.0 * decimals)
            : double.Parse(text.AsSpan(start, mantissaEnd - start).ToString() + "e" + exponent.ToString(CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture);
        value = (float)(sign * number);
        at = i;
        return true;
    }

    /// <summary>Does a key hold as a condition? Only the text of a UUID other than NULL_KEY, in either case, does.</summary>
    public static bool IsKey(string text) =>
        text is { Length: 36 } && Guid.TryParseExact(text, "D", out Guid id) && id != Guid.Empty;

    private static bool Word(string text, int at, string word) =>
        string.Compare(text, at, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0;
}
