/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using Nini.Config;
using OpenMetaverse;
using OpenSim.Framework;
using OpenSim.Region.CoreModules.World.Estate;
using OpenSim.Region.Framework.Scenes;
using OpenSim.Region.ScriptEngine.Shared.Api;
using OpenSim.Region.ScriptEngine.Shared.ScriptBase;
using OpenSim.Tests.Common;
using Xunit;

namespace OpenSim.Region.ScriptEngine.Shared.Tests
{
    /// <summary>Second Life's llSetGroundTexture(list), and the older form of a texture and a layer.</summary>
    public class LSL_ApiSetGroundTextureTests : OpenSimTestCase
    {
        private readonly Scene m_scene;
        private readonly SceneObjectGroup m_object;
        private readonly LSL_Api m_api = new();
        private int m_changes;

        public LSL_ApiSetGroundTextureTests()
        {
            MockScriptEngine engine = new();
            m_scene = new SceneHelpers().SetupScene();
            SceneHelpers.SetupSceneModules(m_scene, new IniConfigSource(), engine);
            m_scene.Permissions.OnIsAdministrator += _ => false;   // an empty test scene is otherwise god-mode for all

            EstateManagementModule estate = new();
            estate.Initialise(new IniConfigSource());
            estate.AddRegion(m_scene);
            estate.OnRegionInfoChange += _ => m_changes++;

            UUID owner = TestHelpers.ParseTail(0x1);
            m_scene.RegionInfo.EstateSettings.EstateOwner = owner;
            m_object = SceneHelpers.AddSceneObject(m_scene, 1, owner, "host-", 0x100);
            m_api.Initialize(engine, m_object.RootPart, TaskInventoryHelpers.AddScript(m_scene.AssetService, m_object.RootPart));
        }

        private RegionSettings Settings => m_scene.RegionInfo.RegionSettings;

        private int Set(params object[] changes) => m_api.llSetGroundTexture(new LSL_Types.list(changes));

        [Fact]
        public void LlSetGroundTexture_WithAList_SetsTheTexturesAndHeightsAndTellsTheRegion()
        {
            UUID texture = UUID.Random();

            int answer = Set(new LSL_Types.LSLInteger(ScriptBaseClass.TERRAIN_DETAIL_2), new LSL_Types.LSLString(texture.ToString()),
                new LSL_Types.LSLInteger(ScriptBaseClass.TERRAIN_HEIGHT_RANGE_SE), new LSL_Types.LSLFloat(12.5), new LSL_Types.LSLInteger(40),
                new LSL_Types.LSLInteger(ScriptBaseClass.TERRAIN_PBR_SCALE_1), new LSL_Types.Vector3(1.0, 1.0, 0.0),
                new LSL_Types.LSLInteger(ScriptBaseClass.TERRAIN_HEIGHT_RANGE_NW), new LSL_Types.LSLFloat(3.0), new LSL_Types.LSLFloat(4.0));

            Assert.Equal(0, answer);
            Assert.Equal(texture, Settings.TerrainTexture2);
            Assert.Equal((12.5, 40.0), (Settings.Elevation1SE, Settings.Elevation2SE));
            Assert.Equal((3.0, 4.0), (Settings.Elevation1NW, Settings.Elevation2NW));
            Assert.Equal(1, m_changes);
        }

        [Fact]
        public void LlSetGroundTexture_WithNoTexture_PutsTheDefaultBack()
        {
            Set(ScriptBaseClass.TERRAIN_DETAIL_1, UUID.Random().ToString());

            Set(ScriptBaseClass.TERRAIN_DETAIL_1, "");

            Assert.Equal(RegionSettings.DEFAULT_TERRAIN_TEXTURE_1, Settings.TerrainTexture1);
        }

        [Fact]
        public void LlSetGroundTexture_WithAMaterial_PaintsWithItUntilATextureReplacesIt()
        {
            AssetBase material = AssetHelpers.CreateAsset(UUID.Random(), AssetType.Material, new byte[] { 1 }, UUID.Zero);
            m_scene.AssetService.Store(material);
            UUID before = Settings.TerrainTexture3;

            Set(ScriptBaseClass.TERRAIN_DETAIL_3, material.ID);

            Assert.Equal((before, material.FullID), (Settings.TerrainTexture3, Settings.TerrainPBR3));

            UUID texture = UUID.Random();
            Set(ScriptBaseClass.TERRAIN_DETAIL_3, texture.ToString());

            Assert.Equal((texture, UUID.Zero), (Settings.TerrainTexture3, Settings.TerrainPBR3));
        }

        [Theory]
        [InlineData("no such item")]
        [InlineData("")]
        public void LlSetGroundTexture_AListThatGoesWrong_IsAppliedUpToThere(string rest)
        {
            UUID texture = UUID.Random();
            double high = Settings.Elevation2SW;

            Set(ScriptBaseClass.TERRAIN_DETAIL_1, texture.ToString(), ScriptBaseClass.TERRAIN_HEIGHT_RANGE_SW, 5.0, rest, 6.0);

            Assert.Equal(texture, Settings.TerrainTexture1);
            Assert.Equal(high, Settings.Elevation2SW);
        }

        [Fact]
        public void LlSetGroundTexture_FromSomeoneWhoDoesNotManageTheEstate_ChangesNothing()
        {
            m_scene.RegionInfo.EstateSettings.EstateOwner = UUID.Random();
            UUID before = Settings.TerrainTexture1;

            Set(ScriptBaseClass.TERRAIN_DETAIL_1, UUID.Random().ToString());
            m_api.llSetGroundTexture(UUID.Random().ToString(), 0);

            Assert.Equal(before, Settings.TerrainTexture1);
            Assert.Equal(0, m_changes);
        }

        [Fact]
        public void LlSetGroundTexture_WithATextureAndALayer_StillWorksAndTellsTheRegion()
        {
            UUID texture = UUID.Random();

            m_api.llSetGroundTexture(texture.ToString(), 3);

            Assert.Equal(texture, Settings.TerrainTexture4);
            Assert.Equal(1, m_changes);
        }
    }
}
