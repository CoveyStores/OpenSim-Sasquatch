/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System;
using System.Linq;
using OpenSim.Region.ScriptEngine.Yengine;
using Xunit;

namespace OpenSim.Region.ScriptEngine.Yengine.Tests
{
    /// <summary>A script that handles any of Second Life's events compiles on YEngine.</summary>
    public class SecondLifeEventsTests
    {
        // secondlife/lsl-definitions @ 680dd39
        private const string Events = "state_entry state_exit touch_start touch touch_end collision_start collision collision_end land_collision_start "
            + "land_collision land_collision_end timer listen on_rez sensor no_sensor control money email at_target not_at_target at_rot_target "
            + "not_at_rot_target run_time_permissions changed attach dataserver link_message moving_start moving_end object_rez remote_data http_response "
            + "http_request experience_permissions transaction_result path_update experience_permissions_denied linkset_data game_control on_death on_damage final_damage";

        [Fact]
        public void Events_OfSecondLife_AreAllKnown()
        {
            string[] handlers = typeof(IEventHandlers).GetMethods().Select(method => method.Name).ToArray();

            string[] missing = Events.Split(' ').Where(name => !handlers.Contains(name) || !Enum.TryParse<ScriptEventCode>(name, out _)).ToArray();

            Assert.True(missing.Length == 0, string.Join(", ", missing));
        }

        [Fact]
        public void Events_NumbersAllFitTheTableOfHandlers()
        {
            Assert.All(Enum.GetValues<ScriptEventCode>().Where(code => code != ScriptEventCode.Size), code => Assert.True((int)code < (int)ScriptEventCode.Size));
        }
    }
}
