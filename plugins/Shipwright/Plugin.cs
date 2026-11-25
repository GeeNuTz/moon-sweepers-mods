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
    [BepInPlugin(PluginGuid, "Shipwright", "2.2.0")]
    public sealed class ShipwrightPlugin : BasePlugin
    {
        public const string PluginGuid = "geenutz.moonsweepers.shipwright";

        internal static ManualLogSource L;
        private static ConfigEntry<string> _mode;
        private static ConfigEntry<string> _match;
        private static ConfigEntry<float> _lift;
        private static ConfigEntry<bool> _bob;
        private static ConfigEntry<float> _speed;
        private static ConfigEntry<bool> _noClean;
        private static ConfigEntry<string> _name;
        private static ConfigEntry<float> _targetKmh;
        private static ConfigEntry<float> _kmhPerUnit;
        private static ConfigEntry<float> _footprint;

        public override void Load()
        {
            L = Log;
            _mode = Config.Bind("Model", "Mode", "hoverboard", "hoverboard | bike | off");
            _match = Config.Bind("Model", "MatchName", "ride",
                "Catalogue name (case-insensitive substring) of the vehicle whose model is replaced.");

            _lift = Config.Bind("Model", "HoverLift", 0.0f,
                "Metres the body is raised above the vehicle's own origin. This is a look: the physics is still the base vehicle's.");
            _bob = Config.Bind("Model", "Bob", true, "Idle bob so it reads as hovering.");
            _speed = Config.Bind("Ride", "SpeedMultiplier", 2.2f, "Multiplies the base vehicle's catalogue speed.");
            _noClean = Config.Bind("Ride", "DisableCleaning", true, "Turn off the sweeper's cleaning parts so it is a ride, not a sweeper.");

            Settings.Mode = _mode.Value;
            Settings.Match = _match.Value;
            Settings.Lift = _lift.Value;
            Settings.Bob = _bob.Value;
            Settings.SpeedMultiplier = _speed.Value;
            Settings.NoClean = _noClean.Value;
            _name = Config.Bind("Ride", "VehicleName", "Hovercraft", "Catalogue name shown in the garage and on pad.");
            _targetKmh = Config.Bind("Ride", "TargetKmh", 70f, "Cruise speed in km/h (boost is the game's own Shift boost).");
            _kmhPerUnit = Config.Bind("Ride", "KmhPerCatalogueUnit", 0.82f,
                "km/h per catalogue speed unit, measured in game: 15.84 units read 13 km/h.");
            Settings.VehicleName = _name.Value;
            Settings.TargetKmh = _targetKmh.Value;
            Settings.KmhPerUnit = _kmhPerUnit.Value;
            _footprint = Config.Bind("Ride", "FootprintScale", 0.55f,
                "Body size as a fraction of the base vehicle's bounding box. The Ride-on sweeper is 3.4 m long, so 1.0 is absurdly big.");
            Settings.Footprint = _footprint.Value;

            // Log the catalogue up front so the config can name a vehicle we actually have.
            VehicleModelPatch.DumpCatalogue();

            ClassInjector.RegisterTypeInIl2Cpp<HoverBob>();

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
                Log.LogInfo($"Shipwright 2.2.0 patched {target.DeclaringType?.Name}.{target.Name} — mode='{Settings.Mode}', match='{Settings.Match}'");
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
        public static float Lift = 0.0f;
        public static bool Bob = true;
        public static float SpeedMultiplier = 2.2f;
        public static bool NoClean = true;
        public static string VehicleName = "Hovercraft";
        public static float TargetKmh = 70f;
        public static float KmhPerUnit = 0.82f;
        public static float Footprint = 0.55f;
    }

    /// <summary>Tiny vertical idle so the parked model reads as floating.</summary>
    public sealed class HoverBob : MonoBehaviour
    {
        public HoverBob(IntPtr ptr) : base(ptr) { }

        public float BaseY;
        public Transform ExhaustA;
        public Transform ExhaustB;
        public Transform[] Pads;
        public Transform PadPlumeA;
        public Transform PadPlumeB;
        private Rigidbody _rb;
        private bool _rbSearched;

        private float _phase;
        private float _scrollAcc;
        private Vector3 _exhaustBase = Vector3.one;
        private bool _captured;
        private bool _fitted;

        private float _nextFit;
        private static readonly Color PadWhite = new Color(0.9f, 0.95f, 1f);

        /// <summary>
        /// Puts the deck under the rider's feet by measuring both, instead of assuming
        /// a height. Runs about twice a second and only while the rider is close.
        /// </summary>
        private void AutoFit()
        {
            if (_fitted) return;
            if (Time.time < _nextFit) return;
            _nextFit = Time.time + 0.5f;

            try
            {
                var visuals = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<MoonPlayerVisual>());
                if (visuals == null || visuals.Length == 0) return;
                var visual = visuals[0].TryCast<MoonPlayerVisual>();
                if (visual == null) return;

                var player = visual.transform;
                var deck = transform;
                float distance = Vector3.Distance(player.position, deck.position);
                if (distance > 3f) return;          // not on the bike; leave the height alone

                // Deck top in the vehicle's local space.
                float deckTop = deck.localPosition.y + 0.045f;
                float feet = deck.parent != null ? deck.parent.InverseTransformPoint(player.position).y : player.position.y;

                float delta = feet - deckTop;
                if (Mathf.Abs(delta) < 0.05f) { _fitted = true; ShipwrightPlugin.L.LogInfo($"auto-fit settled at lift {BaseY:F2}"); return; }

                if (Mathf.Abs(delta) > 0.02f && Mathf.Abs(delta) < 1.5f)
                {
                    BaseY = Mathf.Clamp(BaseY + delta * 0.5f, -0.10f, 0.35f);
                    Settings.Lift = BaseY;
                    ShipwrightPlugin.L.LogInfo($"auto-fit: feet={feet:F2} deckTop={deckTop:F2} delta={delta:F2} -> lift {BaseY:F2}");
                }
            }
            catch { }
        }

        /// <summary>Altitude hold: the vehicle itself is flown, not just its model.</summary>
        private void FixedUpdate()
        {
            if (!_rbSearched)
            {
                _rbSearched = true;
                _rb = GetComponentInParent(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>();
                ShipwrightPlugin.L.LogInfo(_rb != null ? "flight: vehicle rigidbody found" : "flight: no rigidbody, staying grounded");
            }
            if (_rb == null) return;

            float dist = float.PositiveInfinity;
            try
            {
                var origin = transform.position + Vector3.up * 0.25f;
                var hits = Physics.RaycastAll(origin, Vector3.down, 30f);
                foreach (var h in hits)
                {
                    var col = h.collider;
                    if (col == null) continue;
                    var ct = col.transform;
                    if (ct == null || ct.IsChildOf(transform.root)) continue;
                    if (h.distance < dist) dist = h.distance;
                }
            }
            catch { }
            if (float.IsPositiveInfinity(dist)) return;

            float target = Mathf.Max(0.35f, Settings.Lift + 0.35f);
            float error = target - dist;
            var v = _rb.linearVelocity;
            float vy = Mathf.Clamp(error * 2.5f, -5f, 5f);
            _rb.linearVelocity = new Vector3(v.x, vy, v.z);
        }

        private void Update()
        {
            _phase += Time.deltaTime * 2.1f;

            // Hover height on the scroll wheel.
            try
            {
                var mouse = UnityEngine.InputSystem.Mouse.current;
                if (mouse != null)
                {
                    // Mouse scroll arrives as an accumulated delta, not a per-notch value:
                    // step once per 120 units so a single notch moves 5 cm.
                    var delta = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(delta) > 0.01f) _scrollAcc += delta;

                    if (Mathf.Abs(_scrollAcc) >= 0.5f)
                    {
                        int notches = (int)Mathf.Sign(_scrollAcc);
                        _scrollAcc = 0f;
                        Settings.Lift = Mathf.Clamp(Settings.Lift + notches * 0.25f, 0f, 5f);
                        BaseY = Settings.Lift;
                        _fitted = true;                 // manual wins; stop auto-fitting
                        ShipwrightPlugin.L.LogInfo($"hover height {Settings.Lift:F2} m (manual)");
                    }
                }
            }
            catch { }

            var p = transform.localPosition;
            transform.localPosition = new Vector3(p.x, BaseY + Mathf.Sin(_phase) * 0.025f, p.z);

            // Exhaust: relative to the part's own size (1.6.0 blew it up 9x by
            // writing an absolute scale), and only visible while moving.
            float speed = 0f;
            try
            {
                var rb = GetComponentInParent(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>();
                if (rb != null) speed = rb.linearVelocity.magnitude;
            }
            catch { }

            if (ExhaustA != null && !_captured) { _exhaustBase = ExhaustA.localScale; _captured = true; }

            // Hover pads brighten and widen with ride height: higher = more lift showing.
            if (Pads != null)
            {
                float h = Mathf.Clamp01((BaseY + 0.10f) / 0.45f);
                foreach (var pad in Pads)
                {
                    if (pad == null) continue;
                    var r = pad.GetComponent(Il2CppType.Of<Renderer>()).TryCast<Renderer>();
                    if (r == null) continue;
                    float glow = 0.55f + h * 0.45f;
                    r.material.color = new Color(0.10f * glow, 0.85f * glow, 1f * glow);
                    pad.localScale = new Vector3(0.30f + h * 0.06f, 0.006f, 0.30f + h * 0.06f);
                }
            }

            float t = Mathf.Clamp01(speed / 14f);
            float flicker = 1f + Mathf.Sin(_phase * 7f) * 0.15f;
            var wanted = new Vector3(
                _exhaustBase.x * (0.8f + t * 0.5f),
                _exhaustBase.y * (0.5f + t * 2.6f) * flicker,
                _exhaustBase.z * (0.8f + t * 0.5f));

            if (ExhaustA != null) { ExhaustA.gameObject.SetActive(speed > 0.4f); ExhaustA.localScale = wanted; }
            if (ExhaustB != null) { ExhaustB.gameObject.SetActive(speed > 0.4f); ExhaustB.localScale = wanted; }

            // Pad thrusters: the higher it flies, the longer the plume.
            float liftT = Mathf.Clamp01(Settings.Lift / 3f);
            if (PadPlumeA != null)
            {
                float ys = 0.14f + liftT * 0.55f;
                PadPlumeA.localScale = new Vector3(0.24f, ys, 0.24f);
                PadPlumeA.localPosition = new Vector3(PadPlumeA.localPosition.x, -0.16f - ys * 0.5f, PadPlumeA.localPosition.z);
            }
            if (PadPlumeB != null)
            {
                float ys2 = 0.14f + liftT * 0.55f;
                PadPlumeB.localScale = new Vector3(0.24f, ys2, 0.24f);
                PadPlumeB.localPosition = new Vector3(PadPlumeB.localPosition.x, -0.16f - ys2 * 0.5f, PadPlumeB.localPosition.z);
            }
        }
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

        private static void ApplySpeed()
        {
            try
            {
                var items = MoonPrototypeCatalog.Vehicles;
                var it = items[_target];
                if (it == null) return;

                var before = it.speed;
                float wanted = Settings.KmhPerUnit > 0.01f
                    ? Settings.TargetKmh / Settings.KmhPerUnit
                    : before * Settings.SpeedMultiplier;
                it.speed = wanted;

                if (!string.IsNullOrWhiteSpace(Settings.VehicleName)) it.name = Settings.VehicleName;

                ShipwrightPlugin.L.LogInfo($"vehicle '{it.name}': speed {before:F1} -> {it.speed:F1} units (~{Settings.TargetKmh:F0} km/h)");
            }
            catch (Exception e) { ShipwrightPlugin.L.LogError("apply identity failed: " + e.Message); }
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
                    ApplySpeed();
                    return _target;
                }
            }
            ShipwrightPlugin.L.LogError($"no catalogue vehicle matches '{Settings.Match}' — model left vanilla");
            _target = -2;
            return _target;
        }

        // Harmony postfix: keep the game's model object (the vehicle holds references to
        // its children), hide its renderers, and hang our body on it. Destroying the
        // vanilla root made the whole vehicle render as nothing.
        public static void Postfix(MoonPrototypeModels __instance, int index, Transform parent, ref GameObject __result)
        {
            if (!_resolved) { _resolved = true; ResolveTarget(); }
            if (_target < 0 || index != _target) return;
            if (string.Equals(Settings.Mode, "off", StringComparison.OrdinalIgnoreCase)) return;

            try
            {
                var vanilla = __result;
                var host = vanilla != null ? vanilla.transform : parent;
                if (host == null) { ShipwrightPlugin.L.LogWarning("no host transform for the model"); return; }

                // Measure the game's own model first: the body is sized to it.
                Vector3 vanillaSize = Vector3.zero;
                float vanillaBase = 0f;
                if (vanilla != null)
                {
                    try
                    {
                        bool first = true;
                        var b = default(Bounds);
                        var hs = host.lossyScale;
                        foreach (var r in vanilla.GetComponentsInChildren(Il2CppType.Of<Renderer>(), true))
                        {
                            var rr = r.TryCast<Renderer>();
                            if (rr == null) continue;
                            if (first) { b = rr.bounds; first = false; }
                            else b.Encapsulate(rr.bounds);
                        }
                        if (!first)
                        {
                            vanillaSize = new Vector3(b.size.x / Mathf.Max(0.01f, hs.x), b.size.y / Mathf.Max(0.01f, hs.y), b.size.z / Mathf.Max(0.01f, hs.z));
                            vanillaBase = (b.min.y - host.position.y) / Mathf.Max(0.01f, hs.y);
                            ShipwrightPlugin.L.LogInfo($"vanilla bounds on kind {index}: size=({vanillaSize.x:F2}, {vanillaSize.y:F2}, {vanillaSize.z:F2}) baseY={vanillaBase:F2}");
                        }
                    }
                    catch (Exception e) { ShipwrightPlugin.L.LogWarning("bounds failed: " + e.Message); }
                }

                // Hide the vanilla renderers FIRST: once our body is a child of this
                // object, GetComponentsInChildren would find ours too and switch them off.
                int hidden = 0;
                if (vanilla != null)
                {
                    var renderers = vanilla.GetComponentsInChildren(Il2CppType.Of<Renderer>(), true);
                    foreach (var r in renderers)
                    {
                        var rr = r.TryCast<Renderer>();
                        if (rr == null) continue;
                        rr.enabled = false;
                        hidden++;
                    }
                }

                var built = string.Equals(Settings.Mode, "bike", StringComparison.OrdinalIgnoreCase)
                    ? BuildBike(__instance, host)
                    : BuildHoverboard(__instance, host);

                var t = built.transform;
                t.SetParent(host, false);
                t.localRotation = Quaternion.identity;

                // Our reference body is 0.74 wide and 2.0 long; scale it to the real
                // vehicle, keeping vertical scale at 1 so the deck stays a deck.
                float sx = 1f, sz = 1f;
                if (vanillaSize.x > 0.1f && vanillaSize.z > 0.1f)
                {
                    sx = Mathf.Clamp(vanillaSize.x * Settings.Footprint / 0.74f, 0.4f, 1.6f);
                    sz = Mathf.Clamp(vanillaSize.z * Settings.Footprint / 2.00f, 0.4f, 1.6f);
                }
                t.localScale = new Vector3(sx, 1f, sz);

                // Seat goes under the rider: measure him in vehicle space and offset our
                // root so the seat, not the middle of the deck, is where he stands.
                float seatZ = -0.52f * sz;
                Vector3 localPos = new Vector3(0f, vanillaBase + 0.05f, 0f);
                try
                {
                    var vis = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<MoonPlayerVisual>());
                    if (vis != null && vis.Length > 0)
                    {
                        var pv = vis[0].TryCast<MoonPlayerVisual>();
                        if (pv != null)
                        {
                            var lp = host.InverseTransformPoint(pv.transform.position);
                            localPos.x = lp.x;
                            localPos.z = lp.z - seatZ;
                            ShipwrightPlugin.L.LogInfo($"seat aligned: rider=({lp.x:F2}, {lp.z:F2}) offset=({localPos.x:F2}, {localPos.z:F2})");
                        }
                    }
                }
                catch { }
                t.localPosition = localPos;
                ShipwrightPlugin.L.LogInfo($"body scaled to vehicle: x{sx:F2} z{sz:F2}, deck y={t.localPosition.y:F2}");

                int shown = 0;
                foreach (var r in built.GetComponentsInChildren(Il2CppType.Of<Renderer>(), true))
                {
                    var rr = r.TryCast<Renderer>();
                    if (rr == null) continue;
                    rr.enabled = true;
                    if (rr.material == null || rr.material.shader == null)
                    {
                        var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
                        rr.material = new Material(sh) { color = new Color(0.8f, 0.8f, 0.85f) };
                    }
                    shown++;
                }

                if (Settings.NoClean && vanilla != null)
                {
                    int off = 0;
                    var vehicleRoot = vanilla.transform.parent != null ? vanilla.transform.parent : vanilla.transform;
                    foreach (var c in vehicleRoot.GetComponentsInChildren(Il2CppType.Of<Component>(), true))
                    {
                        var cc = c.TryCast<Component>();
                        if (cc == null) continue;
                        var n = cc.GetType().Name;
                        if (n.Contains("Sweep") || n.Contains("Brush") || n.Contains("Clean"))
                        {
                            if (cc.TryCast<Behaviour>() is Behaviour b) { b.enabled = false; off++; }
                        }
                    }
                    ShipwrightPlugin.L.LogInfo($"cleaning components disabled: {off}");
                }

                if (Settings.Bob)
                {
                    var bob = built.AddComponent(Il2CppType.Of<HoverBob>()).TryCast<HoverBob>();
                    if (bob != null)
                    {
                        bob.BaseY = Settings.Lift;
                        bob.ExhaustA = t.Find("ExhaustA");
                        bob.ExhaustB = t.Find("ExhaustB");
                        var pads = new List<Transform>();
                        for (int i = 0; i < t.childCount; i++)
                        {
                            var child = t.GetChild(i);
                            if (child != null && child.name == "SkirtGlow") pads.Add(child);
                        }
                        bob.Pads = pads.ToArray();
                        bob.PadPlumeA = t.Find("PadPlumeA");
                        bob.PadPlumeB = t.Find("PadPlumeB");
                        ShipwrightPlugin.L.LogInfo($"hover pads found: {pads.Count}, pad plumes {(bob.PadPlumeA != null && bob.PadPlumeB != null ? "wired" : "missing")}");
                    }
                }

                ShipwrightPlugin.L.LogInfo($"hover body on kind {index}: parts={built.transform.childCount} renderers={shown} vanillaRenderersHidden={hidden} lift={Settings.Lift:F2}");
            }
            catch (Exception e)
            {
                ShipwrightPlugin.L.LogError("model build failed, keeping vanilla: " + e);
            }
        }

        // ---------------------------------------------------------------- material helper
        private static readonly Dictionary<string, Material> _gameMats = new();

        /// <summary>The game's own materials (shell/dark/orange/metal/cyan/glass), read by reflection.</summary>
        private static Material GameMat(string field, Color fallback)
        {
            if (!string.IsNullOrEmpty(field))
            {
                if (_gameMats.TryGetValue(field, out var cached) && cached != null) return cached;
                try
                {
                    var f = AccessTools.Field(typeof(MoonPrototypeModels), field);
                    var mat = f?.GetValue(null) as Material;
                    if (mat != null)
                    {
                        _gameMats[field] = mat;
                        ShipwrightPlugin.L.LogInfo($"material '{field}' from the game (shader '{(mat.shader != null ? mat.shader.name : "?")}')");
                        return mat;
                    }
                }
                catch { }
            }
            return Mat(null, fallback);
        }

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
            var root = new GameObject("Hovercraft");
            root.transform.SetParent(parent, false);

            var shell = GameMat("shell", new Color(0.86f, 0.87f, 0.90f));
            var dark  = GameMat("dark",  new Color(0.12f, 0.13f, 0.16f));
            var orange = GameMat("orange", new Color(1.00f, 0.55f, 0.10f));
            var metal = GameMat("metal", new Color(0.72f, 0.74f, 0.78f));
            var cyan  = GameMat("cyan",  new Color(0.10f, 0.85f, 1.00f));
            var glass = GameMat("glass", new Color(0.55f, 0.85f, 0.95f));

            // Hull: the same shell colour the game uses on its machines.
            Part(root.transform, "Hull", PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.78f, 0.16f, 2.00f), shell);
            Part(root.transform, "HullTop", PrimitiveType.Cube, new Vector3(0f, 0.12f, -0.10f), new Vector3(0.66f, 0.08f, 1.30f), dark);
            Part(root.transform, "Nose", PrimitiveType.Cube, new Vector3(0f, 0.02f, 1.00f), new Vector3(0.62f, 0.12f, 0.30f), orange);
            Part(root.transform, "Tail", PrimitiveType.Cube, new Vector3(0f, 0.02f, -1.00f), new Vector3(0.66f, 0.12f, 0.24f), orange);
            Part(root.transform, "RailL", PrimitiveType.Cube, new Vector3(-0.36f, 0.10f, 0f), new Vector3(0.05f, 0.05f, 1.90f), metal);
            Part(root.transform, "RailR", PrimitiveType.Cube, new Vector3(0.36f, 0.10f, 0f), new Vector3(0.05f, 0.05f, 1.90f), metal);
            Part(root.transform, "StripeL", PrimitiveType.Cube, new Vector3(-0.30f, 0.09f, 0f), new Vector3(0.04f, 0.02f, 1.85f), cyan);
            Part(root.transform, "StripeR", PrimitiveType.Cube, new Vector3(0.30f, 0.09f, 0f), new Vector3(0.04f, 0.02f, 1.85f), cyan);

            // Hover pads under the hull.
            foreach (var z in new[] { -0.60f, 0.60f })
            {
                Part(root.transform, "Skirt", PrimitiveType.Cylinder, new Vector3(0f, -0.12f, z), new Vector3(0.44f, 0.02f, 0.44f), dark);
                Part(root.transform, "SkirtGlow", PrimitiveType.Cylinder, new Vector3(0f, -0.145f, z), new Vector3(0.34f, 0.006f, 0.34f), cyan);
                // Thruster plume hanging under each pad.
                var plume = Part(root.transform, z < 0 ? "PadPlumeA" : "PadPlumeB", PrimitiveType.Cylinder,
                    new Vector3(0f, -0.30f, z), new Vector3(0.26f, 0.16f, 0.26f), cyan);
                plume.name = z < 0 ? "PadPlumeA" : "PadPlumeB";
            }

            // Seat, like the game's ride-on.
            Part(root.transform, "SeatBase", PrimitiveType.Cube, new Vector3(0f, 0.26f, -0.52f), new Vector3(0.46f, 0.06f, 0.52f), dark);
            Part(root.transform, "Seat", PrimitiveType.Cube, new Vector3(0f, 0.32f, -0.52f), new Vector3(0.44f, 0.10f, 0.46f), shell);
            Part(root.transform, "SeatBack", PrimitiveType.Cube, new Vector3(0f, 0.46f, -0.74f), new Vector3(0.44f, 0.28f, 0.08f), dark);

            // Dash + windscreen.
            Part(root.transform, "Dash", PrimitiveType.Cube, new Vector3(0f, 0.34f, 0.20f), new Vector3(0.46f, 0.10f, 0.12f), metal);
            Part(root.transform, "Screen", PrimitiveType.Cube, new Vector3(0f, 0.50f, 0.24f), new Vector3(0.44f, 0.24f, 0.03f), glass);

            // Steering wheel with two grips.
            var wheelRoot = new GameObject("SteerWheel");
            wheelRoot.transform.SetParent(root.transform, false);
            wheelRoot.transform.localPosition = new Vector3(0f, 0.50f, 0.12f);
            wheelRoot.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            var disc = Part(wheelRoot.transform, "WheelDisc", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.32f, 0.018f, 0.32f), orange);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var hub = Part(wheelRoot.transform, "Hub", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.09f, 0.028f, 0.09f), metal);
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            foreach (var x in new[] { -0.28f, 0.28f })
            {
                var grip = Part(wheelRoot.transform, "Grip", PrimitiveType.Cylinder, new Vector3(x, 0f, 0f), new Vector3(0.05f, 0.085f, 0.05f), dark);
                grip.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            // Rear thrusters: dark nozzles with a glow inside, at the back where exhaust belongs.
            for (int i = 0; i < 2; i++)
            {
                var x = i == 0 ? -0.20f : 0.20f;
                var nozzle = Part(root.transform, "Nozzle", PrimitiveType.Cylinder, new Vector3(x, -0.06f, -1.02f), new Vector3(0.13f, 0.10f, 0.13f), metal);
                nozzle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Part(root.transform, i == 0 ? "ExhaustA" : "ExhaustB", PrimitiveType.Cylinder, new Vector3(x, -0.06f, -1.13f), new Vector3(0.09f, 0.012f, 0.09f), cyan)
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            // Foot wells.
            Part(root.transform, "FootL", PrimitiveType.Cube, new Vector3(-0.24f, 0.10f, 0.22f), new Vector3(0.22f, 0.02f, 0.34f), dark);
            Part(root.transform, "FootR", PrimitiveType.Cube, new Vector3(0.24f, 0.10f, 0.22f), new Vector3(0.22f, 0.02f, 0.34f), dark);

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
