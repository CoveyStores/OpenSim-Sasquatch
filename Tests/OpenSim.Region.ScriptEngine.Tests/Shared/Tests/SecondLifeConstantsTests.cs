/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using OpenSim.Region.ScriptEngine.Shared.ScriptBase;
using Xunit;

namespace OpenSim.Region.ScriptEngine.Shared.Tests
{
    /// <summary>
    /// YEngine's constants and events against Second Life's own list (secondlife/lsl-definitions, the same file the
    /// Phlox tests use): a script that names one compiles, and the constant has Second Life's value.
    /// </summary>
    public class SecondLifeConstantsTests
    {
        private static readonly HashSet<string> s_leftDifferent =
        [
            // Text here, for scripts that hold it as text; a string says the same in a list of specifiers.
            "JSON_APPEND",

            // Numbered 0 to 5 here. Compiled scripts hold the numbers, and 4 means something else in each numbering.
            "ESTATE_ACCESS_ALLOWED_AGENT_ADD", "ESTATE_ACCESS_ALLOWED_AGENT_REMOVE",
            "ESTATE_ACCESS_ALLOWED_GROUP_ADD", "ESTATE_ACCESS_ALLOWED_GROUP_REMOVE",
            "ESTATE_ACCESS_BANNED_AGENT_ADD", "ESTATE_ACCESS_BANNED_AGENT_REMOVE",
        ];

        private static IEnumerable<string[]> Constants([CallerFilePath] string here = "")
        {
            string file = Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "..", "InWorldz.Phlox.Tests", "Fixtures", "sl-constants-680dd39.txt");
            return File.ReadAllLines(file).Where(line => line.Length > 0 && line[0] != '#').Select(line => line.Split('\t')).Where(parts => parts.Length == 3);
        }

        [Fact]
        public void Constants_OfSecondLife_AllExistWithItsTypeAndValue()
        {
            List<string> wrong = [];
            foreach (string[] constant in Constants())
            {
                string name = constant[0];
                object? value = typeof(ScriptBaseClass).GetField(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)?.GetValue(null);
                if (value is null)
                    wrong.Add($"{name} is missing");
                else if (!s_leftDifferent.Contains(name) && !Same(constant[1], constant[2], value))
                    wrong.Add($"{name} is {value.GetType().Name} {value}, Second Life has {constant[1]} {constant[2]}");
            }

            Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        }

        private static bool Same(string type, string expected, object value) => type switch
        {
            "integer" => value is int or LSL_Types.LSLInteger && value.ToString() == expected,
            "float" => value is double or float or LSL_Types.LSLFloat
                && Math.Abs(double.Parse(value.ToString()!, CultureInfo.InvariantCulture) - double.Parse(expected, CultureInfo.InvariantCulture)) < 1e-5,
            "string" or "key" => value is string or LSL_Types.LSLString && value.ToString() == Regex.Unescape(expected),
            _ => Numbers(value.ToString()!).SequenceEqual(Numbers(expected)),
        };

        private static IEnumerable<double> Numbers(string value) =>
            value.Trim('<', '>').Split(',').Select(part => double.Parse(part, CultureInfo.InvariantCulture));
    }
}
