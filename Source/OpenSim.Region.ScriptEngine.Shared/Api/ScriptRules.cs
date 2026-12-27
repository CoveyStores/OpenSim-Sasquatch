/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using OpenMetaverse;
using C = OpenSim.Region.ScriptEngine.Shared.ScriptBase.ScriptBaseClass;

namespace OpenSim.Region.ScriptEngine.Shared.Api;

/// <summary>Which numbers name a vehicle's settings (https://wiki.secondlife.com/wiki/Linden_Vehicle_Tutorial).</summary>
public static class ScriptVehicles
{
    public static bool IsFloat(int parameter) =>
        parameter is (>= 24 and <= 40 and not (30 or 31 or 34 or 35)) or (>= 11001 and <= 11006);

    public static bool IsVector(int parameter) =>
        parameter is (>= 16 and <= 20) or 30 or 31 or 34 or 35 or 12001 or 12002;
}

public static class ScriptRays
{
    /// <summary>A ray that leaves out all of these can hit nothing.</summary>
    public static readonly int EveryType = ScriptBase.ScriptBaseClass.RC_REJECT_AGENTS | ScriptBase.ScriptBaseClass.RC_REJECT_PHYSICAL
        | ScriptBase.ScriptBaseClass.RC_REJECT_NONPHYSICAL | ScriptBase.ScriptBaseClass.RC_REJECT_LAND;
}

public static class ScriptSensors
{
    /// <summary>
    /// An llSensor or llSensorRepeat for no type or over no distance: Second Life gives it no answer at all, not even
    /// no_sensor.
    /// </summary>
    public static bool FindsNothing(int type, double range) => type == 0 || range <= 0;

    /// <summary>In Second Life an arc of 0 or less looks in every direction; the smallest one above 0 does limit it.</summary>
    public static double Arc(double arc) => arc <= 0 ? Math.PI : arc;

    /// <summary>
    /// What llDetectedType says in a sensor event: Second Life calls an avatar that stands still AGENT | ACTIVE, one that
    /// sits keeps what its seat does.
    /// </summary>
    public static void SetType(DetectParams detected)
    {
        if (detected.Type == C.AGENT) detected.Type |= C.ACTIVE;
    }
}

/// <summary>
/// What Second Life says about the values after a rule of llSetPrimitiveParams and its family, and about the rules of
/// llGetPrimitiveParams. The wording was measured with PRIM_COLOR, PRIM_SIZE and PRIM_TEXT; the other names are those of
/// https://wiki.secondlife.com/wiki/LlSetPrimitiveParams.
/// </summary>
public static class ScriptPrimRules
{
    private const string Integer = "integer", Float = "float", Text = "string", Vector = "vector", Rotation = "rotation";

    /// <summary>A rule's name and its values, each a type and a name; null for a rule that is not checked here.</summary>
    private static (string Name, (string Type, string Name)[] Values)? Describe(int rule) => rule switch
    {
        C.PRIM_SIZE => ("PRIM_SIZE", [(Vector, "size")]),
        C.PRIM_POSITION => ("PRIM_POSITION", [(Vector, "position")]),
        C.PRIM_POS_LOCAL => ("PRIM_POS_LOCAL", [(Vector, "position")]),
        C.PRIM_ROTATION => ("PRIM_ROTATION", [(Rotation, "rot")]),
        C.PRIM_ROT_LOCAL => ("PRIM_ROT_LOCAL", [(Rotation, "rot")]),
        C.PRIM_COLOR => ("PRIM_COLOR", [(Integer, "face"), (Vector, "color"), (Float, "alpha")]),
        C.PRIM_TEXT => ("PRIM_TEXT", [(Text, "text"), (Vector, "color"), (Float, "alpha")]),
        C.PRIM_TEXTURE => ("PRIM_TEXTURE",
            [(Integer, "face"), (Text, "texture"), (Vector, "repeats"), (Vector, "offsets"), (Float, "rotation_in_radians")]),
        C.PRIM_BUMP_SHINY => ("PRIM_BUMP_SHINY", [(Integer, "face"), (Integer, "shiny"), (Integer, "bump")]),
        C.PRIM_FULLBRIGHT => ("PRIM_FULLBRIGHT", [(Integer, "face"), (Integer, "boolean")]),
        C.PRIM_GLOW => ("PRIM_GLOW", [(Integer, "face"), (Float, "intensity")]),
        C.PRIM_NAME => ("PRIM_NAME", [(Text, "name")]),
        C.PRIM_DESC => ("PRIM_DESC", [(Text, "description")]),
        C.PRIM_OMEGA => ("PRIM_OMEGA", [(Vector, "axis"), (Float, "spinrate"), (Float, "gain")]),
        C.PRIM_POINT_LIGHT => ("PRIM_POINT_LIGHT",
            [(Integer, "boolean"), (Vector, "linear_color"), (Float, "intensity"), (Float, "radius"), (Float, "falloff")]),
        _ => null,
    };

    private static string TypeOf(object value) => value switch
    {
        int or LSL_Types.LSLInteger => Integer,
        float or double or LSL_Types.LSLFloat => Float,
        string or UUID or LSL_Types.LSLString or LSL_Types.key => Text,
        OpenMetaverse.Vector3 or LSL_Types.Vector3 => Vector,
        OpenMetaverse.Quaternion or LSL_Types.Quaternion => Rotation,
        _ => string.Empty,
    };

    /// <summary>
    /// What is wrong with the values of rule number <paramref name="number"/> (from 1), whose code stands at
    /// <paramref name="index"/>, or null. An integer will do for a float.
    /// </summary>
    public static string Problem(string function, long number, object[] rules, int index, int rule)
    {
        if (Describe(rule) is not var (name, values)) return null;
        for (int i = 0; i < values.Length; i++)
        {
            string start = $"{function} error running rule #{number} ({name}): arg #{i + 1} ";
            if (index + 1 + i >= rules.Length) return $"{start}({values[i].Name}) is missing.";
            string given = TypeOf(rules[index + 1 + i]), wanted = values[i].Type;
            if (given != wanted && !(wanted == Float && given == Integer))
                return $"{start}{(values[i].Name == "face" ? "(face number) " : "")}{wanted} expected but {given} given.";
        }
        return null;
    }

    /// <summary>What Second Life finds wrong with the lists of llSetKeyframedMotion, or null.</summary>
    public static string KeyframeProblem(object[] frames, object[] options)
    {
        int data = C.KFM_TRANSLATION | C.KFM_ROTATION;
        for (int i = 0; i + 1 < options.Length; i += 2)
        {
            if (TypeOf(options[i]) == Integer && Convert.ToInt32(options[i].ToString()) == C.KFM_DATA && TypeOf(options[i + 1]) == Integer)
                data = Convert.ToInt32(options[i + 1].ToString()) & (C.KFM_TRANSLATION | C.KFM_ROTATION);
        }

        if (data == 0) return SecondLifeErrors.KeyframeData;

        int size = data == (C.KFM_TRANSLATION | C.KFM_ROTATION) ? 3 : 2;
        for (int time = size - 1; time < frames.Length + size - 1; time += size)
        {
            if (time >= frames.Length || TypeOf(frames[time]) is not (Float or Integer))
                return SecondLifeErrors.KeyframeTimeMissing;
            double seconds = frames[time] switch
            {
                int whole => whole,
                LSL_Types.LSLInteger whole => whole.value,
                float number => number,
                double number => number,
                LSL_Types.LSLFloat number => number.value,
                _ => 0.0,
            };
            if (seconds < 0.1) return SecondLifeErrors.KeyframeTimeShort;
        }

        return null;
    }

    /// <summary>What is wrong with the rule at <paramref name="index"/> of a getter's list, or null.</summary>
    public static string GetterProblem(object[] rules, int index, int rule)
    {
        if (IsUnknown(rule)) return $"llGetPrimitiveParams error: Param {index} error, unknown parameter";
        return TakesFace(rule) && (index + 1 >= rules.Length || TypeOf(rules[index + 1]) != Integer)
            ? $"llGetPrimitiveParams error: Param {index} error, missing or bad face number."
            : null;
    }

    /// <summary>
    /// A number that names no rule, or one of the two that Second Life's main grid does not know in a getter, whatever its
    /// wiki says. It reads no further.
    /// </summary>
    private static bool IsUnknown(int rule) =>
        rule is C.PRIM_CAST_SHADOWS or C.PRIM_PROJECTOR or < C.PRIM_MATERIAL or (> C.PRIM_TYPE and < C.PRIM_TEXTURE) or (> 99 and < 11000);

    private static bool TakesFace(int rule) => rule is C.PRIM_TEXTURE or C.PRIM_COLOR or C.PRIM_BUMP_SHINY or C.PRIM_FULLBRIGHT
        or C.PRIM_TEXGEN or C.PRIM_GLOW or C.PRIM_SPECULAR or C.PRIM_NORMAL or C.PRIM_ALPHA_MODE or C.PRIM_RENDER_MATERIAL
        or C.PRIM_GLTF_NORMAL or C.PRIM_GLTF_EMISSIVE or C.PRIM_GLTF_METALLIC_ROUGHNESS or C.PRIM_GLTF_BASE_COLOR;
}
