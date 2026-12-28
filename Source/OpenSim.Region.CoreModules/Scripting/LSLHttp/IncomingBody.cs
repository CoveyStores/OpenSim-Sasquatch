/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System.Text;

namespace OpenSim.Region.CoreModules.Scripting.LSLHttp;

/// <summary>
/// Reads an incoming request's body for a script with Second Life's limit: at most a set number of bytes, the rest
/// left unread. A UTF-8 character the limit would split is left out whole, so the script never sees half of one.
/// </summary>
public static class IncomingBody
{
    public static string Read(Stream body, int maxBytes)
    {
        byte[] buffer = new byte[maxBytes];
        int read = 0;
        while (read < maxBytes)
        {
            int n = body.Read(buffer, read, maxBytes - read);
            if (n <= 0)
                break;
            read += n;
        }

        int end = read;
        if (read == maxBytes && body.ReadByte() >= 0)
            end = WholeCharacters(buffer, read);
        return Encoding.UTF8.GetString(buffer, 0, end);
    }

    // The length that ends on a character boundary: steps back over a trailing lead byte and its continuation bytes
    // when the sequence they start is not complete.
    private static int WholeCharacters(byte[] bytes, int length)
    {
        int i = length - 1;
        int continuation = 0;
        while (i >= 0 && (bytes[i] & 0xC0) == 0x80 && continuation < 3)
        {
            i--;
            continuation++;
        }
        if (i < 0)
            return length;

        byte lead = bytes[i];
        int needed = lead < 0x80 ? 0 : lead >= 0xF0 ? 3 : lead >= 0xE0 ? 2 : lead >= 0xC0 ? 1 : 0;
        return needed > continuation ? i : length;
    }
}
