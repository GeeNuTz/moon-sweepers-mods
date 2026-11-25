// Shipwright — replaces one vanilla vehicle's model with a hoverboard (or a bike).
//
// Why this shape: in Moon Sweepers a vehicle is a catalogue entry + a garage purchase +
// a MoonOwnedVehicle. The *model* comes from MoonPrototypeModels.Vehicle(int kind, Transform),
// which builds every vanilla vehicle procedurally with Part/Box/Cylinder/Rod and Mat(...)
// materials. Patch that one method for one kind and you get a real, enterable, saved,
// co-op-replicated vehicle that simply looks like a hoverboard.
//
// Nothing here spawns a Rigidbody or moves the player: the game owns all of that.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using MoonCleaners;
using UnityEngine;

namespace Shipwright
{
    [BepInPlugin(PluginGuid, "Shipwright", "1.1.0")]
    public sealed class ShipwrightPlugin : BasePlugin
    {
        public const string PluginGuid = "geenutz.moonsweepers.shipwright";

        internal static ManualLogSource L;
        private static ConfigEntry<string> _mode;
        private static ConfigEntry<string> _match;

        public override void Load()
        {
            L = Log;
            _mode = Config.Bind("Model", "Mode", "hoverboard", "hoverboard | bike | off");
            _match = Config.Bind("Model", "MatchName", "ride",
                "Catalogue name (case-insensitive substring) of the vehicle whose model is replaced.");

            Settings.Mode = _mode.Value;
            Settings.Match = _match.Value;

            // Log the catalogue up front so the config can name a vehicle we actually have.
            VehicleModelPatch.DumpCatalogue();

            try
            {
                var harmony = new Harmony(PluginGuid);
                var target = AccessTools.Method(typeof(MoonPrototypeModels), "Vehicle", new[] { typeof(int), typeof(Transform) });
                if (target == null)
                {
                    Log.LogError("MoonPrototypeModels.Vehicle(int, Transform) not found — mod inactive");
                    return;
                }
                // Postfix, not prefix: the vanilla model is built first and its exact
                // transform (position, rotation, scale) is copied onto ours. Guessing
                // those made the first build float and stand on end.
                var postfix = new HarmonyMethod(typeof(VehicleModelPatch).GetMethod(nameof(VehicleModelPatch.Postfix)));
                harmony.Patch(target, postfix: postfix);
                Log.LogInfo($"Shipwright 1.1.0 patched {target.DeclaringType?.Name}.{target.Name} — mode='{Settings.Mode}', match='{Settings.Match}'");
            }
            catch (Exception e)
            {
                Log.LogError("patching failed: " + e);
            }
        }
    }

    internal static class Settings
    {
        public static string Mode = "hoverboard";
        public static string Match = "ride";
    }

    public static class VehicleModelPatch
    {
        private static bool _resolved;
        private static int _target = -1;
        private static readonly Dictionary<int, string> _names = new();

        /// <summary>Logs every catalogue vehicle once, so the config can name a real one.</summary>
        internal static void DumpCatalogue()
        {
            try
            {
                var items = MoonPrototypeCatalog.Vehicles;
                if (items == null) { ShipwrightPlugin.L.LogWarning("catalogue: Vehicles is null"); return; }
                for (int i = 0; i < items.Length; i++)
                {
                    var it = items[i];
                    if (it == null) continue;
                    _names[i] = it.name;
                    ShipwrightPlugin.L.LogInfo($"vehicle[{i}] '{it.name}' speed={it.speed} turn={it.turn} cap={it.capacity}");
                }
            }
            catch (Exception e) { ShipwrightPlugin.L.LogError("catalogue dump failed: " + e.Message); }
        }

        private static int ResolveTarget()
        {
            if (_target >= 0) return _target;
            DumpCatalogue();
            var want = (Settings.Match ?? "").Trim().ToLowerInvariant();
            foreach (var kv in _names)
            {
                if (kv.Value != null && kv.Value.ToLowerInvariant().Contains(want))
                {
                    _target = kv.Key;
                    ShipwrightPlugin.L.LogInfo($"model target resolved: index {_target} = '{kv.Value}'");
                    return _target;
                }
            }
            ShipwrightPlugin.L.LogError($"no catalogue vehicle matches '{Settings.Match}' — model left vanilla");
            _target = -2;
            return _target;
        }

        // Harmony postfix: vanilla model exists, copy its placement, swap the mesh.
        public static void Postfix(MoonPrototypeModels __instance, int index, Transform parent, ref GameObject __result)
        {
            if (!_resolved) { _resolved = true; ResolveTarget(); }
            if (_target < 0 || index != _target) return;
            if (string.Equals(Settings.Mode, "off", StringComparison.OrdinalIgnoreCase)) return;

            try
            {
                var vanilla = __result;
                var lpos = Vector3.zero;
                var lrot = Quaternion.identity;
                var lscale = Vector3.one;
                if (vanilla != null)
                {
                    var vt = vanilla.transform;
                    lpos = vt.localPosition;
                    lrot = vt.localRotation;
                    lscale = vt.localScale;
                    ShipwrightPlugin.L.LogInfo($"vanilla model [{_target}] pos={lpos} rot={lrot.eulerAngles} scale={lscale} children={vt.childCount}");
                }

                var built = string.Equals(Settings.Mode, "bike", StringComparison.OrdinalIgnoreCase)
                    ? BuildBike(__instance, parent)
                    : BuildHoverboard(__instance, parent);

                var t = built.transform;
                t.SetParent(parent, false);
                t.localPosition = lpos;
                t.localRotation = lrot;
                t.localScale = lscale;

                if (vanilla != null) UnityEngine.Object.Destroy(vanilla);
                __result = built;
                ShipwrightPlugin.L.LogInfo($"replaced model for kind {index} with '{Settings.Mode}'");
            }
            catch (Exception e)
            {
                ShipwrightPlugin.L.LogError("model build failed, keeping vanilla: " + e);
            }
        }

        // ---------------------------------------------------------------- material helper
        private static Material Mat(MoonPrototypeModels m, Color c, float metallic = 0.2f)
        {
            // Prefer the game's own material factory so shading matches the rest of the game.
            try
            {
                var mi = AccessTools.Method(typeof(MoonPrototypeModels), "Mat", new[] { typeof(string), typeof(Color) });
                if (mi != null)
                {
                    var mat = mi.Invoke(m, new object[] { "shipwright", c }) as Material;
                    if (mat != null)
                    {
                        try { mat.color = c; } catch { }
                        return mat;
                    }
                }
            }
            catch { }

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default");
            var fallback = new Material(shader);
            fallback.color = c;
            try { fallback.SetFloat("_Metallic", metallic); } catch { }
            return fallback;
        }

        private static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent(Il2CppType.Of<Collider>());
            if (col != null) UnityEngine.Object.Destroy(col);   // the vehicle has its own collider
            var r = go.GetComponent(Il2CppType.Of<Renderer>()).TryCast<Renderer>();
            if (r != null && mat != null) r.material = mat;
            return go;
        }

        // ---------------------------------------------------------------- models
        private static GameObject BuildHoverboard(MoonPrototypeModels m, Transform parent)
        {
            var root = new GameObject("Hoverboard");
            root.transform.SetParent(parent, false);

            var deck = Mat(m, new Color(0.12f, 0.10f, 0.16f));      // dark deck
            var trim = Mat(m, new Color(0.10f, 0.85f, 1.00f));      // cyan trim
            var grip = Mat(m, new Color(0.05f, 0.05f, 0.06f));      // grip tape
            var glow = Mat(m, new Color(0.35f, 0.95f, 1.00f));      // underside glow

            // Deck: a wide, low slab with a kicked nose and tail.
            Part(root.transform, "Deck", PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.72f, 0.08f, 1.60f), deck);
            Part(root.transform, "Nose", PrimitiveType.Cube, new Vector3(0f, 0.045f, 0.86f), new Vector3(0.58f, 0.06f, 0.22f), trim);
            Part(root.transform, "Tail", PrimitiveType.Cube, new Vector3(0f, 0.045f, -0.86f), new Vector3(0.58f, 0.06f, 0.22f), trim);
            Part(root.transform, "GripL", PrimitiveType.Cube, new Vector3(-0.22f, 0.05f, 0f), new Vector3(0.20f, 0.02f, 1.30f), grip);
            Part(root.transform, "GripR", PrimitiveType.Cube, new Vector3(0.22f, 0.05f, 0f), new Vector3(0.20f, 0.02f, 1.30f), grip);
            Part(root.transform, "StripL", PrimitiveType.Cube, new Vector3(-0.34f, 0.05f, 0f), new Vector3(0.03f, 0.02f, 1.45f), trim);
            Part(root.transform, "StripR", PrimitiveType.Cube, new Vector3(0.34f, 0.05f, 0f), new Vector3(0.03f, 0.02f, 1.45f), trim);

            // Hover pads: two flattened cylinders with a glowing disc under each.
            foreach (var z in new[] { -0.52f, 0.52f })
            {
                var pad = Part(root.transform, "Pad", PrimitiveType.Cylinder, new Vector3(0f, -0.09f, z), new Vector3(0.34f, 0.03f, 0.34f), deck);
                pad.transform.localRotation = Quaternion.identity;
                Part(root.transform, "PadGlow", PrimitiveType.Cylinder, new Vector3(0f, -0.12f, z), new Vector3(0.30f, 0.008f, 0.30f), glow);
            }

            // Standing foot plates and a grab bar so it reads as rideable at a glance.
            Part(root.transform, "FootL", PrimitiveType.Cube, new Vector3(-0.20f, 0.075f, 0.10f), new Vector3(0.24f, 0.03f, 0.42f), grip);
            Part(root.transform, "FootR", PrimitiveType.Cube, new Vector3(0.20f, 0.075f, 0.10f), new Vector3(0.24f, 0.03f, 0.42f), grip);

            return root;
        }

        private static GameObject BuildBike(MoonPrototypeModels m, Transform parent)
        {
            var root = new GameObject("MoonBike");
            root.transform.SetParent(parent, false);

            var frame = Mat(m, new Color(1.00f, 0.55f, 0.10f));
            var dark = Mat(m, new Color(0.08f, 0.08f, 0.09f));
            var metal = Mat(m, new Color(0.72f, 0.74f, 0.78f));
            var tyre = Mat(m, new Color(0.04f, 0.04f, 0.05f));

            Part(root.transform, "Frame", PrimitiveType.Cube, new Vector3(0f, 0.55f, 0f), new Vector3(0.14f, 0.14f, 1.30f), frame);
            Part(root.transform, "DownTube", PrimitiveType.Cube, new Vector3(0f, 0.34f, 0.36f), new Vector3(0.12f, 0.48f, 0.12f), frame);
            Part(root.transform, "SeatTube", PrimitiveType.Cube, new Vector3(0f, 0.34f, -0.44f), new Vector3(0.12f, 0.48f, 0.12f), frame);
            Part(root.transform, "Seat", PrimitiveType.Cube, new Vector3(0f, 0.70f, -0.44f), new Vector3(0.20f, 0.07f, 0.42f), dark);
            Part(root.transform, "Bars", PrimitiveType.Cube, new Vector3(0f, 0.86f, 0.60f), new Vector3(0.66f, 0.06f, 0.06f), metal);
            Part(root.transform, "Fork", PrimitiveType.Cube, new Vector3(0f, 0.46f, 0.66f), new Vector3(0.09f, 0.52f, 0.09f), metal);

            foreach (var z in new[] { 0.70f, -0.60f })
            {
                var w = Part(root.transform, "Wheel", PrimitiveType.Cylinder, new Vector3(0f, 0.28f, z), new Vector3(0.56f, 0.07f, 0.56f), tyre);
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                var rim = Part(root.transform, "Rim", PrimitiveType.Cylinder, new Vector3(0f, 0.28f, z), new Vector3(0.30f, 0.075f, 0.30f), metal);
                rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            return root;
        }
    }
}
