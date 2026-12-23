using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using FBW = ControlsFilter.FlyByWire;

namespace GOverride
{
    // Do not write to serialized aircraft fields, even temporarily. In particular
    // GetGLimit(), the HUD and other aircraft continue to see the game's values.
    internal static class FlightHooks
    {
        private static readonly FieldInfo MaxRate = AccessTools.Field(typeof(FBW), "maxPitchAngularVel");
        private static readonly FieldInfo Strength = AccessTools.Field(typeof(FBW), "alphaLimiterStrength");
        private static readonly FieldInfo Angle = AccessTools.Field(typeof(FBW), "alphaLimiter");
        private static readonly FieldInfo Pitch = AccessTools.Field(typeof(ControlInputs), "pitch");
        private static readonly FieldInfo Target = AccessTools.Field(typeof(FBW), "targetPitchAngVel");
        private static readonly FieldInfo PositiveG = AccessTools.Field(typeof(FBW), "gLimitPositive");
        private static Harmony harmony;
        private static Aircraft owner;
        private static FBW controller;
        private static Limits active;
        private static GameState session;
        private static readonly PitchResponse response = new PitchResponse();
        internal static Limits Hooks { get; private set; }

        internal static void Install(ManualLogSource log)
        {
            harmony = new Harmony(Plugin.Id);
            var original = AccessTools.Method(typeof(FBW), "Filter",
                new Type[] {typeof(Aircraft), typeof(ControlInputs), typeof(Vector3), typeof(bool)});
            if (original == null) throw new MissingMethodException("FlyByWire.Filter");
            harmony.Patch(original, transpiler: new HarmonyMethod(typeof(FlightHooks), "Rewrite"));
            log.LogInfo("Flight control hooks: " + Hooks);
            if (Hooks != Limits.Both) log.LogWarning("Unknown filter layout. Unmatched features remain unavailable.");
        }

        internal static void Uninstall()
        {
            Clear();
            if (harmony != null) harmony.UnpatchSelf();
            harmony = null;
            Hooks = Limits.None;
        }

        internal static void Clear()
        {
            response.Reset();
            active = Limits.None;
            owner = null;
            controller = null;
        }

        internal static void Set(Aircraft aircraft, FBW fbw, Limits mask, GameState state)
        {
            if (mask == Limits.None) { Clear(); return; }
            if (!ReferenceEquals(owner, aircraft) || !ReferenceEquals(controller, fbw) ||
                session != state || (mask & Limits.G) == 0) response.Reset();
            owner = aircraft;
            controller = fbw;
            session = state;
            active = mask & Hooks;
        }

        private static bool Positive(FieldInfo f, FBW instance)
        {
            if (f == null || f.FieldType != typeof(float)) return false;
            float v = (float)f.GetValue(instance);
            return v > 0 && !float.IsInfinity(v);
        }

        internal static Limits Supported(FBW fbw)
        {
            if (fbw == null || !fbw.Enabled) return Limits.None;
            Limits result = Limits.None;
            if ((Hooks & Limits.G) != 0 && Positive(PositiveG, fbw) && Positive(MaxRate, fbw)) result |= Limits.G;
            if ((Hooks & Limits.AoA) != 0 && Positive(Strength, fbw) && Positive(Angle, fbw)) result |= Limits.AoA;
            return result;
        }

        internal static bool Manual(Aircraft plane)
        {
            if (!plane || !plane.LocalSim || plane.disabled || plane.HasEjected() || plane.pilots == null)
                return false;
            foreach (Pilot pilot in plane.pilots)
                if (pilot != null && pilot.currentState is PilotPlayerState) return true;
            return false;
        }

        private static bool Applies(Aircraft plane, FBW fbw, Limits flag)
        {
            return (active & flag) != 0 && ReferenceEquals(owner, plane) &&
                ReferenceEquals(controller, fbw) && GameManager.gameState == session &&
                Manual(plane) && GameManager.IsLocalAircraft(plane);
        }

        private static float Rate(float native, Aircraft plane, FBW fbw, float pitch, float maxRate)
        {
            if (!Applies(plane, fbw, Limits.G)) return native;
            return response.Apply(native, pitch, maxRate, Time.fixedTime, Time.fixedDeltaTime);
        }

        private static float AlphaStrength(float native, Aircraft plane, FBW fbw)
        {
            return Applies(plane, fbw, Limits.AoA) ? 0f : native;
        }

        private static bool Field(CodeInstruction ins, OpCode opcode, FieldInfo field)
        {
            return field != null && field.FieldType == typeof(float) &&
                ins.opcode == opcode && field.Equals(ins.operand);
        }

        // Match the native G-derived rate *before* low-speed and angle-of-attack
        // corrections. Keep the two changes independent, including across updates.
        internal static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            int g = -1, alpha = -1, gReads = 0, strengthReads = 0;
            for (int i = 0; i < code.Count; ++i)
            {
                if (Field(code[i], OpCodes.Ldfld, PositiveG))
                {
                    ++gReads;
                    if (i < 2 || !Field(code[i-2], OpCodes.Ldfld, Pitch) ||
                        MaxRate == null || MaxRate.FieldType != typeof(float)) continue;
                    for (int j = i+1; j < code.Count && j <= i+18; ++j)
                    {
                        if (!Field(code[j], OpCodes.Stfld, Target)) continue;
                        if (code[j-1].opcode == OpCodes.Div) g = j-1;
                        break;
                    }
                }
                if (Field(code[i], OpCodes.Ldfld, Strength))
                {
                    ++strengthReads;
                    if (i+3 < code.Count && code[i+1].opcode == OpCodes.Mul &&
                        code[i+2].opcode == OpCodes.Sub && code[i+3].opcode == OpCodes.Mul) alpha = i;
                }
            }
            if (gReads != 1) g = -1;
            if (strengthReads != 1) alpha = -1;
            Hooks = (g >= 0 ? Limits.G : Limits.None) | (alpha >= 0 ? Limits.AoA : Limits.None);
            // The original instruction and all branch targets stay in place.
            for (int i = 0; i < code.Count; ++i)
            {
                yield return code[i];
                if (i != g && i != alpha) continue;
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                if (i == g)
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_2);
                    yield return new CodeInstruction(OpCodes.Ldfld, Pitch);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld, MaxRate);
                }
                yield return new CodeInstruction(OpCodes.Call,
                    AccessTools.Method(typeof(FlightHooks), i == g ? "Rate" : "AlphaStrength"));
            }
        }
    }
}
