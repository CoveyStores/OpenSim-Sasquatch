/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System.Globalization;
using OpenMetaverse;
using OpenSim.Framework;
using OpenSim.Region.Framework.Interfaces;
using OpenSim.Region.Framework.Scenes;
using OpenSim.Region.Framework.Scenes.Scripting;
using static OpenSim.Region.ScriptEngine.Shared.ScriptBase.ScriptBaseClass;

namespace OpenSim.Region.ScriptEngine.Shared.Api;

/// <summary>llSetGroundTexture for both engines: which textures the ground is painted with, and between which heights.</summary>
public static class ScriptedGroundTexture
{
    /// <summary>
    /// Second Life's form (https://wiki.secondlife.com/wiki/LlSetGroundTexture): a list of TERRAIN_* settings, each
    /// followed by its values. The function always answers 0 there. A list that breaks off or goes wrong is applied up
    /// to that point.
    /// </summary>
    public static int Apply(Scene scene, SceneObjectPart host, object[] changes, Action<string> reportError)
    {
        if (!MayChange(scene, host, reportError))
            return 0;

        RegionSettings settings = scene.RegionInfo.RegionSettings;
        bool changed = false;
        for (int i = 0; i < changes.Length;)
        {
            if (!TryNumber(changes[i++], out double name))
                break;

            int setting = (int)name;
            if (setting is >= TERRAIN_DETAIL_1 and <= TERRAIN_DETAIL_4)
            {
                if (i >= changes.Length)
                    break;

                changed |= SetTexture(scene, host, settings, setting - TERRAIN_DETAIL_1, changes[i++].ToString());
            }
            else if (setting is >= TERRAIN_HEIGHT_RANGE_SW and <= TERRAIN_HEIGHT_RANGE_NE)
            {
                if (i + 1 >= changes.Length || !TryNumber(changes[i], out double low) || !TryNumber(changes[i + 1], out double high))
                    break;

                i += 2;
                SetHeights(settings, setting, low, high);
                changed = true;
            }
            else if (setting is >= TERRAIN_PBR_SCALE_1 and <= TERRAIN_PBR_OFFSET_4)
            {
                // The region does not store how a material is laid on the ground, so the value is passed over.
                i++;
            }
            else
            {
                break;
            }
        }

        if (changed)
            Publish(scene, settings);

        return 0;
    }

    /// <summary>The older form of this simulator: one texture, for one of the four layers.</summary>
    public static void SetLayer(Scene scene, SceneObjectPart host, string texture, int layer, Action<string> reportError)
    {
        if (!MayChange(scene, host, reportError))
            return;

        if (!UUID.TryParse(texture, out UUID id))
        {
            id = ScriptUtils.GetAssetIdFromKeyOrItemName(host, texture, AssetType.Texture);
            if (id.IsZero())
                return;
        }

        SetTextureId(scene.RegionInfo.RegionSettings, Math.Clamp(layer, 0, 3), id);
        Publish(scene, scene.RegionInfo.RegionSettings);
    }

    private static bool MayChange(Scene scene, SceneObjectPart host, Action<string> reportError)
    {
        if (scene.RegionInfo.EstateSettings.IsEstateManagerOrOwner(host.OwnerID) || scene.Permissions.IsGod(host.OwnerID))
            return true;

        reportError("requires estate manager permissions");
        return false;
    }

    /// <summary>A key, an item's name, or nothing at all for the layer's default texture.</summary>
    private static bool SetTexture(Scene scene, SceneObjectPart host, RegionSettings settings, int layer, string value)
    {
        if (value.Length > 0 && !UUID.TryParse(value, out _) && host.Inventory.GetInventoryItem(value) is null)
            return false;

        UUID id = ScriptUtils.GetAssetIdFromKeyOrItemName(host, value);
        if (IsMaterial(scene, host, value, id))
            SetMaterialId(settings, layer, id);
        else
        {
            SetTextureId(settings, layer, id);
            SetMaterialId(settings, layer, UUID.Zero);   // a viewer that knows materials would go on showing the old one
        }

        return true;
    }

    private static bool IsMaterial(Scene scene, SceneObjectPart host, string value, UUID id)
    {
        if (id.IsZero())
            return false;

        TaskInventoryItem item = host.Inventory.GetInventoryItem(value);
        int? type = item?.Type ?? scene.AssetService?.GetMetadata(id.ToString())?.Type;
        return type == (int)AssetType.Material;
    }

    private static void SetTextureId(RegionSettings settings, int layer, UUID id)
    {
        switch (layer)
        {
            case 0: settings.TerrainTexture1 = id; break;
            case 1: settings.TerrainTexture2 = id; break;
            case 2: settings.TerrainTexture3 = id; break;
            case 3: settings.TerrainTexture4 = id; break;
        }
    }

    private static void SetMaterialId(RegionSettings settings, int layer, UUID id)
    {
        switch (layer)
        {
            case 0: settings.TerrainPBR1 = id; break;
            case 1: settings.TerrainPBR2 = id; break;
            case 2: settings.TerrainPBR3 = id; break;
            case 3: settings.TerrainPBR4 = id; break;
        }
    }

    private static void SetHeights(RegionSettings settings, int corner, double low, double high)
    {
        switch (corner)
        {
            case TERRAIN_HEIGHT_RANGE_SW: settings.Elevation1SW = low; settings.Elevation2SW = high; break;
            case TERRAIN_HEIGHT_RANGE_SE: settings.Elevation1SE = low; settings.Elevation2SE = high; break;
            case TERRAIN_HEIGHT_RANGE_NW: settings.Elevation1NW = low; settings.Elevation2NW = high; break;
            case TERRAIN_HEIGHT_RANGE_NE: settings.Elevation1NE = low; settings.Elevation2NE = high; break;
        }
    }

    /// <summary>Kept, and shown to everyone in the region, as a change made in the viewer's region window is.</summary>
    private static void Publish(Scene scene, RegionSettings settings)
    {
        settings.Save();
        IEstateModule estate = scene.RequestModuleInterface<IEstateModule>();
        estate?.TriggerRegionInfoChange();
        estate?.sendRegionHandshakeToAll();
    }

    private static bool TryNumber(object value, out double number)
    {
        bool read = double.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out number);
        return read && double.IsFinite(number) && Math.Abs(number) < int.MaxValue;
    }
}
