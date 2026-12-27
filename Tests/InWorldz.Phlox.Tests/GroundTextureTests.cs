/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using OpenMetaverse;
using OpenSim.Framework;
using Xunit;

namespace InWorldz.Phlox.Tests;

/// <summary>Both forms of llSetGroundTexture from a script: Second Life's list, and a texture with its layer.</summary>
public class GroundTextureTests
{
    [Fact]
    public void LlSetGroundTexture_WithAListAndWithALayer_BothSetTheGround()
    {
        using var h = new SchedulerHarness();
        h.Prim.OwnerID = h.Scene.RegionInfo.EstateSettings.EstateOwner = UUID.Random();
        UUID first = UUID.Random();
        UUID second = UUID.Random();

        h.RezScript("default { state_entry() { integer answer = llSetGroundTexture([TERRAIN_DETAIL_1, \"" + first + "\", TERRAIN_HEIGHT_RANGE_NE, 7.0, 9]);"
            + " llSetGroundTexture(\"" + second + "\", 1); llSay(0, \"answer=\" + (string)answer); } }");
        h.PumpUntil(() => h.Said.Count > 0);

        RegionSettings settings = h.Scene.RegionInfo.RegionSettings;
        Assert.Contains("answer=0", h.Said);
        Assert.Equal((first, second), (settings.TerrainTexture1, settings.TerrainTexture2));
        Assert.Equal((7.0, 9.0), (settings.Elevation1NE, settings.Elevation2NE));
    }
}
