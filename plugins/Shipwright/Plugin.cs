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
    [BepInPlugin(PluginGuid, "Shipwright", "19.0.0")]
    public sealed class ShipwrightPlugin : BasePlugin
    {
        /// <summary>
        /// Writes method name + native pointer for one type, so the exact function can be
        /// disassembled from GameAssembly.dll — the metadata (v108) is unreadable by every
        /// public dumper, but the runtime still knows where each method lives.
        /// </summary>
        private static Type _roadsterFlight;
        private static FieldInfo _roadsterBody;

        /// <summary>
        /// Option 2: keep LunarRoadster's own flight and only rewrite its vertical velocity.
        /// The Roadster already flies exactly as wanted; patching its postfix adds the height
        /// hold without reimplementing its thrust, attitude or takeoff.
        /// </summary>
        internal static void PatchRoadsterFlight(Harmony harmony)
        {
            try
            {
                var asm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => a.GetName().Name == "LunarRoadster");
                if (asm == null) { L.LogInfo("roadster patch: LunarRoadster not loaded"); return; }
                _roadsterFlight = asm.GetType("LunarRoadster.Flight");
                if (_roadsterFlight == null) { L.LogInfo("roadster patch: Flight type not found"); return; }
                _roadsterBody = AccessTools.Field(_roadsterFlight, "body");
                var fixedUpdate = AccessTools.Method(_roadsterFlight, "FixedUpdate");
                if (fixedUpdate == null) { L.LogInfo("roadster patch: FixedUpdate not found"); return; }
                var post = AccessTools.Method(typeof(VehicleModelPatch), nameof(RoadsterFlightPostfix));
                harmony.Patch(fixedUpdate, postfix: new HarmonyMethod(post));
                L.LogInfo("roadster patch: Flight.FixedUpdate postfixed (height hold only)");
            }
            catch (Exception e) { L.LogWarning("roadster patch failed: " + e.Message); }
        }

        /// <summary>Holds Settings.Altitude above the highest surface, or does nothing at 0.</summary>
        public static void RoadsterFlightPostfix(object __instance)
        {
            try
            {
                if (__instance == null || Settings.Altitude <= 0.05f) return;
                var body = _roadsterBody?.GetValue(__instance) as Rigidbody;
                if (body == null) return;

                var pos = body.position;
                float ground = float.NegativeInfinity;
                var hits = Physics.RaycastAll(pos + Vector3.up * 2f, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                {
                    var col = hits[i].collider;
                    if (col == null || col.transform == null) continue;
                    if (col.transform.IsChildOf(body.transform)) continue;
                    if (hits[i].point.y > ground) ground = hits[i].point.y;
                }
                if (float.IsNegativeInfinity(ground)) return;

                var target = ground + Settings.Altitude + 0.05f;
                var v = body.linearVelocity;
                v.y = Mathf.Clamp((target - pos.y) * 4f, -3f, 6f);
                body.linearVelocity = v;
            }
            catch { }
        }

        internal static void DumpMethods<T>(string label)
        {
            try
            {
                var klass = Il2CppClassPointerStore<T>.NativeClassPtr;
                // fully qualified: this file has no System.IO using
                var iter = IntPtr.Zero;
                var dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(ShipwrightPlugin).Assembly.Location) ?? ".", "api");
                System.IO.Directory.CreateDirectory(dir);
                var file = System.IO.Path.Combine(dir, label + ".txt");
                using var w = new System.IO.StreamWriter(file);
                int n = 0;
                while (true)
                {
                    var mi = IL2CPP.il2cpp_class_get_methods(klass, ref iter);
                    if (mi == IntPtr.Zero) break;
                    var name = System.Runtime.InteropServices.Marshal.PtrToStringAnsi(IL2CPP.il2cpp_method_get_name(mi)) ?? "?";
                    var ptr = System.Runtime.InteropServices.Marshal.ReadIntPtr(mi);
                    w.WriteLine($"{ptr.ToInt64():X16} {name}");
                    n++;
                }
                L.LogInfo($"dump: {n} methods of {label} -> {file}");
            }
            catch (Exception e) { L.LogWarning($"dump {label} failed: {e.Message}"); }
        }

        public override bool Unload()
        {
            try { _harmony?.UnpatchSelf(); Log.LogInfo("harmony patches removed on unload"); }
            catch (Exception e) { Log.LogWarning("unpatch: " + e.Message); }
            return true;
        }

        internal const string BuildTag = "roadster-patch";
        internal static bool HudEnabled = true;
        internal static GUIStyle HudStyle;

        public const string PluginGuid = "geenutz.moonsweepers.shipwright";

        internal static ManualLogSource L;
        internal static Harmony _harmony;
        internal static ConfigEntry<bool> FlyEntry;
        internal static ConfigEntry<bool> HirEntry;
        internal static ConfigEntry<float> AltEntry;
        internal static ConfigEntry<float> TargetEntry;
        internal static ConfigEntry<bool> CleanEntry;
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
        private static ConfigEntry<bool> _useObj;
        private static ConfigEntry<int> _slot;
        private static ConfigEntry<int> _base;
        private static ConfigEntry<bool> _fly;
        private static ConfigEntry<float> _altitude;

        public override void Load()
        {
            L = Log;
            _mode = Config.Bind("Model", "Mode", "vehicle", "hoverboard | bike | off");
            _match = Config.Bind("Model", "MatchName", "ride",
                "Catalogue name (case-insensitive substring) of the vehicle whose model is replaced.");

            _lift = Config.Bind("Model", "HoverLift", 0.22f,
                "Metres the body is raised above the vehicle's own origin. This is a look: the physics is still the base vehicle's.");
            _bob = Config.Bind("Model", "Bob", true, "Idle bob so it reads as hovering.");
            _speed = Config.Bind("Ride", "SpeedMultiplier", 2.2f, "Multiplies the base vehicle's catalogue speed.");
            _noClean = Config.Bind("Ride", "DisableCleaning", true, "Turn off the sweeper's cleaning parts so it is a ride, not a sweeper.");

            var rawMode = (_mode.Value ?? "").Trim();
            if (rawMode.Equals("off", StringComparison.OrdinalIgnoreCase)) Settings.Mode = "off";
            else if (rawMode.Equals("slot", StringComparison.OrdinalIgnoreCase)) Settings.Mode = "slot";
            else
            {
                Settings.Mode = "new";
                if (rawMode.Length > 0 && !rawMode.Equals("new", StringComparison.OrdinalIgnoreCase))
                    Log.LogWarning($"Model.Mode '{rawMode}' is not a mode (new | slot | off); using 'new'. The display name is Ride.VehicleName.");
            }
            Settings.Match = _match.Value;
            Settings.Lift = _lift.Value;
            Settings.Bob = _bob.Value;
            Settings.SpeedMultiplier = _speed.Value;
            Settings.NoClean = _noClean.Value;
            CleanEntry = _noClean;
            _name = Config.Bind("Ride", "VehicleName", "Hover Scooter", "Catalogue name shown in the garage and on pad.");
            // One-time rename: the old display name is replaced wherever it was saved.
            if (_name.Value == "Hovercraft" || _name.Value == "Hovercraft ")
            {
                _name.Value = "Hover Scooter";
                Config.Save();
                Log.LogInfo("renamed vehicle to 'Hovercraft'");
            }
            _targetKmh = Config.Bind("Ride", "TargetKmh", 100f, "Cruise speed in km/h (boost is the game's own Shift boost).");
            _kmhPerUnit = Config.Bind("Ride", "KmhPerCatalogueUnit", 1.48f,
                "km/h per catalogue speed unit. Measured: 85.4 units read 122 km/h in game, so 1.43.");
            Settings.VehicleName = _name.Value;
            Settings.TargetKmh = _targetKmh.Value;
            TargetEntry = _targetKmh;
            Settings.KmhPerUnit = _kmhPerUnit.Value;
            _footprint = Config.Bind("Ride", "SizeScale", 1.0f,
                "Body size multiplier on top of the rider-relative size (1.0 = 1.55 m long deck for a 1.3 m rider).");
            Settings.Footprint = _footprint.Value;
            _useObj = Config.Bind("Model", "UseObjModel", true,
                "Try the OBJ body through Moon Framework's AttachModel. Off: the framework rejects this mesh with ArgumentOutOfRangeException.");
            Settings.UseObj = _useObj.Value;
            HirEntry = Config.Bind("Ride", "Hud", true, "Show the hover readout on screen (height, altitude, surface).");
            HudEnabled = HirEntry.Value;
            _fly = Config.Bind("Ride", "Fly", false,
                "OFF: the game drives and steers the vehicle normally and the hover is only visual. ON: the mod takes over vertical and horizontal velocity (experimental, it fights the game's steering).");
            Settings.Fly = _fly.Value;
            FlyEntry = _fly;
            _base = Config.Bind("Ride", "BaseVehicle", 2,
                "Catalogue vehicle the new one copies: stats, prefab and collider size. 2 = Compact utility rover (not a sweeper, so no cleaning system).");
            Settings.BaseVehicle = _base.Value;
            _slot = Config.Bind("Ride", "NewVehicleIndex", 2,
                "Catalogue vehicle to take over in 'slot' mode: 0 Push sweeper, 1 Ride-on, 2 Compact rover, 3 Long-range scout, 4 Crew transport.");
            Settings.Slot = _slot.Value;
            HoverBob.LogActions();
            VehicleModelPatch.SetupNewVehicle();
            VehicleModelPatch.ReapplyToWorld();
            _altitude = Config.Bind("Ride", "HoverAltitude", 0f,
                "Flight height above the ground, in metres. The scroll wheel changes it in game (0..6).");
            Settings.Altitude = _altitude.Value;
            AltEntry = _altitude;
            // NB: do not overwrite Settings.Lift here. Lift (Model/HoverLift) is the
            // body's look offset; Altitude (Ride/HoverAltitude) is flight height.
            // Writing one into the other is why the model's height kept changing.

            // Log the catalogue up front so the config can name a vehicle we actually have.
            VehicleModelPatch.DumpCatalogue();

            ClassInjector.RegisterTypeInIl2Cpp<HoverBob>();

            try
            {
                _harmony = new Harmony(PluginGuid);
                var harmony = _harmony;
                var offerFor = AccessTools.Method(typeof(MoonWorld), "GarageOfferFor");
                if (offerFor != null)
                {
                    harmony.Patch(offerFor, prefix: new HarmonyMethod(AccessTools.Method(typeof(VehicleModelPatch), nameof(VehicleModelPatch.OfferForPrefix))));
                    Log.LogInfo("patched MoonWorld.GarageOfferFor for the new kind");
                }
                else Log.LogWarning("MoonWorld.GarageOfferFor not found");

                var prefabMethod = AccessTools.Method(typeof(MoonPrototypeCatalog), "AuthoredPrefab");
                if (prefabMethod != null)
                {
                    harmony.Patch(prefabMethod, postfix: new HarmonyMethod(AccessTools.Method(typeof(VehicleModelPatch), nameof(VehicleModelPatch.PrefabPostfix))));
                    Log.LogInfo("patched MoonPrototypeCatalog.AuthoredPrefab for the new kind");
                }
                else Log.LogWarning("MoonPrototypeCatalog.AuthoredPrefab not found");

                var render = AccessTools.Method(typeof(MoonGarageMenu), "Render");
                if (render != null)
                {
                    harmony.Patch(render, prefix: new HarmonyMethod(AccessTools.Method(typeof(VehicleModelPatch), nameof(VehicleModelPatch.RenderPrefix))));
                    Log.LogInfo("patched MoonGarageMenu.Render (portrait fallback)");
                }
                else Log.LogWarning("MoonGarageMenu.Render not found");

                var fixedUpdate = AccessTools.Method(typeof(MoonPrototypeVehicle), "FixedUpdate");
                if (fixedUpdate != null)
                {
                    // Hover runs from HoverDriver (a real MonoBehaviour, attached the same way
                    // VehicleSweepGuide does it) instead of patching the game's FixedUpdate.
                    try
                    {
                        PatchRoadsterFlight(harmony);
                        harmony.Patch(fixedUpdate,
                            prefix: new HarmonyMethod(AccessTools.Method(typeof(VehicleModelPatch), nameof(VehicleModelPatch.FixedUpdatePrefix))));
                        Log.LogInfo("patched MoonPrototypeVehicle.FixedUpdate (skipped while flying)");
                        if (!HoverDriver.Exists) AddComponent<HoverDriver>();
                        Log.LogInfo("hover driver attached (MoonWalker.mountedVehicle + LateUpdate)");
                    }
                    catch (Exception ex)
                    {
                        Log.LogError("hover driver could not attach: " + ex);
                    }
                }
                else Log.LogWarning("MoonPrototypeVehicle.FixedUpdate not found");

                var build = AccessTools.Method(typeof(MoonGarageMenu), "Build");
                if (build != null)
                {
                    harmony.Patch(build, prefix: new HarmonyMethod(AccessTools.Method(typeof(VehicleModelPatch), nameof(VehicleModelPatch.BuildPrefix))));
                    harmony.Patch(build, prefix: new HarmonyMethod(AccessTools.Method(typeof(VehicleModelPatch), nameof(VehicleModelPatch.SetupHook))));
                    Log.LogInfo("patched MoonGarageMenu.Build (offers before the page is built)");
                }
                else Log.LogWarning("MoonGarageMenu.Build not found");

                var row = AccessTools.Method(typeof(MoonGarageMenu), "Row");
                if (row != null)
                {
                    harmony.Patch(row, postfix: new HarmonyMethod(AccessTools.Method(typeof(VehicleModelPatch), nameof(VehicleModelPatch.RowArtPostfix))));
                    Log.LogInfo("patched MoonGarageMenu.Row for the offer list");
                }
                else Log.LogWarning("MoonGarageMenu.Row not found");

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
                var prefix = new HarmonyMethod(typeof(VehicleModelPatch).GetMethod(nameof(VehicleModelPatch.Prefix)));
                harmony.Patch(target, prefix: prefix, postfix: postfix);
                Log.LogInfo($"Shipwright 19.0.0 patched {target.DeclaringType?.Name}.{target.Name} — mode='{Settings.Mode}', match='{Settings.Match}'");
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
        public static float Lift = 0.22f;
        public static bool Bob = true;
        public static float SpeedMultiplier = 2.2f;
        public static bool NoClean = true;
        public static string VehicleName = "Hovercraft";
        public static float TargetKmh = 100f;
        public static float KmhPerUnit = 1.48f;
        public static float Footprint = 1.0f;
        public static bool UseObj = false;
        public static bool Fly = true;
        public static int Slot = 2;
        public static int BaseVehicle = 2;
        public static float Altitude = 0.6f;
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
        private MoonPrototypeVehicle _proto;
        private bool _cleaningLogged;

        private MoonPrototypeVehicle NearestVehicle()
        {
            try
            {
                var all = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<MoonPrototypeVehicle>());
                if (all == null) return null;
                MoonPrototypeVehicle best = null;
                float bestD = 8f;
                foreach (var o in all)
                {
                    var v = o.TryCast<MoonPrototypeVehicle>();
                    if (v == null) continue;
                    float d = Vector3.Distance(v.transform.position, transform.position);
                    if (d < bestD) { bestD = d; best = v; }
                }
                if (best != null) ShipwrightPlugin.L.LogInfo($"vehicle component found {bestD:F1} m away (driven={best.IsDriven})");
                return best;
            }
            catch (Exception e) { ShipwrightPlugin.L.LogWarning("vehicle lookup failed: " + e.Message); return null; }
        }
        private float _nextAltLog;

        private float _phase;
        private float _refreshAt;
        private float _scrollAcc;

        /// <summary>Re-read the config so edits made in game (LunarLink, Mod Manager) apply.</summary>
        private static bool _actionsLogged;

        internal static void LogActions()
        {
            if (_actionsLogged) return;
            _actionsLogged = true;
            try
            {
                var asset = UnityEngine.InputSystem.InputSystem.actions;
                if (asset == null) { ShipwrightPlugin.L.LogWarning("no input actions asset"); return; }
                int maps = 0, acts = 0;
                foreach (var map in asset.actionMaps)
                {
                    if (map == null || maps++ >= 12) break;
                    var names = new List<string>();
                    foreach (var a in map.actions)
                    {
                        if (a == null || acts++ >= 80) break;
                        names.Add(a.name);
                    }
                    ShipwrightPlugin.L.LogInfo($"input map '{map.name}': {string.Join(", ", names)}");
                }
            }
            catch (Exception e) { ShipwrightPlugin.L.LogWarning("action listing failed: " + e.Message); }
        }

        private static void RefreshSettings()
        {
            if (Time.time < _nextRefresh) return;
            _nextRefresh = Time.time + 1f;
            try
            {
                if (ShipwrightPlugin.FlyEntry != null) Settings.Fly = ShipwrightPlugin.FlyEntry.Value;
                if (ShipwrightPlugin.AltEntry != null) { Settings.Altitude = ShipwrightPlugin.AltEntry.Value; }
                if (ShipwrightPlugin.TargetEntry != null) Settings.TargetKmh = ShipwrightPlugin.TargetEntry.Value;
                if (ShipwrightPlugin.CleanEntry != null) Settings.NoClean = ShipwrightPlugin.CleanEntry.Value;
            }
            catch { }
        }

        private static float _nextRefresh;
        private bool _mouseLogged;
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

        private bool _aligned;
        private float _nextAlign;

        /// <summary>
        /// Straightens the vehicle whenever it is not flying: the borrowed chassis tips over on
        /// spawns and landings, and a hovercraft has no wheels to recover by itself.
        /// </summary>
        private float _nextUprightLog;

        private void KeepUpright()
        {
            try
            {
                var rb = GetComponentInParent(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>();
                if (rb == null)
                {
                    // the body may hang off a child of the vehicle root instead
                    var root = transform.root;
                    var all = root.GetComponentsInChildren(Il2CppType.Of<Rigidbody>(), true);
                    foreach (var o in all) { var c = o.TryCast<Rigidbody>(); if (c != null) { rb = c; break; } }
                }

                if (Time.time >= _nextUprightLog)
                {
                    _nextUprightLog = Time.time + 2f;
                    float d = rb != null ? Vector3.Dot(rb.rotation * Vector3.up, Vector3.up) : -2f;
                    ShipwrightPlugin.L.LogInfo($"upright check: rb={(rb != null)} dot={d:F2} flying={VehicleModelPatch.IsFlying} kinematic={(rb != null && rb.isKinematic)}");
                }

                if (rb == null || rb.isKinematic || VehicleModelPatch.IsFlying) return;
                if (Vector3.Dot(rb.rotation * Vector3.up, Vector3.up) > 0.93f) return;
                rb.rotation = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f);
                rb.angularVelocity = Vector3.zero;
                ShipwrightPlugin.L.LogInfo("uprighted the craft");
            }
            catch (Exception e) { ShipwrightPlugin.L.LogWarning("upright failed: " + e.Message); }
        }

        /// <summary>Slides the body so the seat sits under the rider, measured in world space.</summary>
        private void AlignToRider()
        {
            if (_aligned || Time.time < _nextAlign) return;
            _nextAlign = Time.time + 0.5f;

            try
            {
                var visuals = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<MoonPlayerVisual>());
                if (visuals == null || visuals.Length == 0) return;
                var pv = visuals[0].TryCast<MoonPlayerVisual>();
                if (pv == null) return;

                var anchor = transform.parent != null ? transform.parent : transform;
                float dist = Vector3.Distance(pv.transform.position, anchor.position);
                if (dist > 1.4f) return;                    // only align when he is standing on it

                var local = anchor.InverseTransformDirection(pv.transform.position - anchor.position);
                float seatZ = -0.30f * transform.localScale.z;
                var p = transform.localPosition;
                transform.localPosition = new Vector3(local.x, p.y, local.z - seatZ);
                _aligned = true;
                ShipwrightPlugin.L.LogInfo($"seat aligned at runtime: rider=({local.x:F2}, {local.z:F2}) dist={dist:F2}");
            }
            catch { }
        }

        /// <summary>Altitude hold: the vehicle itself is flown, not just its model.</summary>
        private void FixedUpdate()
        {
            if (!_rbSearched)
            {
                _rbSearched = true;
                var pv = _proto;
                _rb = pv != null
                    ? pv.GetComponent(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>()
                    : GetComponentInParent(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>();
                if (_rb == null && pv != null)
                    _rb = pv.GetComponentInChildren(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>();
                ShipwrightPlugin.L.LogInfo(_rb != null ? "flight: vehicle rigidbody found" : "flight: no rigidbody, staying grounded");
            }
            if (_rb == null) return;
            if (!Settings.Fly) return;      // default: the game owns the drive
            if (VehicleModelPatch.IsFlying) return;   // the FixedUpdate prefix is flying it

            // Parked craft must stay parked: no thrust and no altitude hold unless a
            // driver is in it, otherwise it copies the player's movement from afar.
            if (_proto == null) _proto = NearestVehicle();
            var proto = _proto;

            // Cleaning is a property on the vehicle, not a component: clear it.
            if (Settings.NoClean && proto != null)
            {
                try
                {
                    {
                        proto.Cleaning = false;
                        if (!_cleaningLogged) { _cleaningLogged = true; ShipwrightPlugin.L.LogInfo("cleaning switched off via MoonPrototypeVehicle.Cleaning"); }
                    }
                }
                catch (Exception e) { ShipwrightPlugin.L.LogWarning("cleaning off failed: " + e.Message); }
            }

            bool driven = proto != null && proto.IsDriven;
            if (proto != null && Time.time >= _nextAltLog)
                ShipwrightPlugin.L.LogInfo($"vehicle state: driven={proto.IsDriven} cleaning={proto.Cleaning} speed={proto.Speed:F2} forward={proto.ForwardSpeed:F2} max={proto.MaximumSpeed:F2} cruise={proto.CruiseSpeed:F2}");

            if (!driven)
            {
                if (Time.time >= _nextAltLog)
                {
                    _nextAltLog = Time.time + 5f;
                    ShipwrightPlugin.L.LogInfo("parked: altitude hold and thrust idle");
                }
                return;
            }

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

            float target = Mathf.Clamp(Settings.Altitude, 0.45f, 30f);
            if (Time.time >= _nextAltLog)
            {
                _nextAltLog = Time.time + 1f;
                var vv = _rb.linearVelocity;
                float ground = new Vector2(vv.x, vv.z).magnitude;
                ShipwrightPlugin.L.LogInfo(
                    $"altitude: dist={(float.IsPositiveInfinity(dist) ? -1 : dist):F2} target={target:F2} " +
                    $"vy={vv.y:F2} | speed {ground:F2} m/s = {ground * 3.6f:F0} km/h");
            }
            float error = target - dist;
            var v = _rb.linearVelocity;
            float vy = Mathf.Clamp(error * 2.5f, -5f, 5f);
            // Propulsion: a floating vehicle gets no wheel traction, so drive it directly.
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            try
            {
                var move = Keys2.ReadMove();
                var cam = Camera.main;
                if (cam != null && move.sqrMagnitude > 0.01f)
                {
                    var fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize();
                    var right = cam.transform.right; right.y = 0f; right.Normalize();
                    var want = fwd * move.y + right * move.x;
                    if (want.sqrMagnitude > 1f) want.Normalize();
                    flat = want * (Settings.TargetKmh / 3.6f);
                }
                else if (move.sqrMagnitude <= 0.01f)
                {
                    flat *= 0.92f;
                }
            }
            catch { }

            _rb.linearVelocity = new Vector3(flat.x, vy, flat.z);
        }

        private void Update()
        {
            KeepUpright();
            VehicleModelPatch.TryPendingAttach();
            AlignToRider();
            _phase += Time.deltaTime * 2.1f;

            RefreshSettings();

            // Hover height on the scroll wheel.
            try
            {
                var mouse = UnityEngine.InputSystem.Mouse.current;
                if (mouse != null)
                {
                    // Mouse scroll arrives as an accumulated delta, not a per-notch value:
                    // step once per 120 units so a single notch moves 5 cm.
                    if (!_mouseLogged) { _mouseLogged = true; ShipwrightPlugin.L.LogInfo("mouse: " + (mouse != null ? mouse.displayName : "null")); }
                    var delta = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(delta) > 0.01f) _scrollAcc += delta;

                    if (Mathf.Abs(_scrollAcc) >= 0.5f)
                    {
                        int notches = (int)Mathf.Sign(_scrollAcc);
                        _scrollAcc = 0f;
                        float lim = Settings.Fly ? 30f : 0.6f;
                        float step = Settings.Fly ? 0.5f : 0.1f;
                        Settings.Lift = Mathf.Clamp(Settings.Lift + notches * step, Settings.Fly ? 0.4f : 0f, lim);
                        Settings.Altitude = Settings.Lift;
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
            bool moving = speed > 0.8f;
            if (PadPlumeA != null)
            {
                PadPlumeA.gameObject.SetActive(moving);
                float ys = 0.14f + liftT * 0.55f;
                PadPlumeA.localScale = new Vector3(0.24f, ys, 0.24f);
                PadPlumeA.localPosition = new Vector3(PadPlumeA.localPosition.x, -0.16f - ys * 0.5f, PadPlumeA.localPosition.z);
            }
            if (PadPlumeB != null)
            {
                PadPlumeB.gameObject.SetActive(moving);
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

        internal static int CustomIndex = -1;   // set only in 'new' mode
        internal static int OwnedIndex = -1;    // the index our model/portrait answer for

        /// <summary>Adds a catalogue entry of our own, so the craft is its own vehicle.</summary>
        private static bool _built;
        private static string _basePrefab;

        /// <summary>
        /// Lunar Roadster's recipe: catalogue arrays are fixed and the shop validates by
        /// index, so a working new vehicle is an UNUSED vanilla index filled from a real
        /// one (work/width/depth/reach/turn/capacity), plus an offer in the world list.
        /// </summary>
        internal static void SetupNewVehicle()
        {
            if (_built || Settings.Mode != "new") return;
            try
            {
                var arr = MoonPrototypeCatalog.Vehicles;
                if (arr == null || arr.Length == 0) return;

                int baseIdx = Mathf.Clamp(Settings.BaseVehicle, 0, arr.Length - 1);
                int idx = Mathf.Clamp(Settings.Slot, 0, arr.Length - 1);
                var src = arr[baseIdx];
                var it = arr[idx];
                if (src == null || it == null) { ShipwrightPlugin.L.LogWarning("catalogue item missing"); return; }

                it.name = string.IsNullOrWhiteSpace(Settings.VehicleName) ? "Hover Scooter" : Settings.VehicleName;
                it.hint = "A single-seat hovercraft: no brushes, no hopper. It only flies.";
                it.work = src.work;
                it.width = src.width;
                it.depth = src.depth;
                it.reach = src.reach;
                it.turn = src.turn;
                it.capacity = 2;
                it.speed = Settings.TargetKmh / Mathf.Max(0.01f, Settings.KmhPerUnit);

                try { _basePrefab = MoonPrototypeCatalog.AuthoredPrefab(baseIdx); } catch { }

                OwnedIndex = idx;
                CustomIndex = idx;
                _target = idx;

                var offers = MoonWorld.GarageOffers;
                if (offers != null)
                {
                    for (int i = 0; i < offers.Length; i++)
                    {
                        var o = offers[i];
                        if (o != null && o.vehicle == idx) { _built = true; return; }
                    }
                    var grown = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<MoonWorld.GarageOffer>(offers.Length + 1);
                    for (int i = 0; i < offers.Length; i++) grown[i] = offers[i];
                    var offer = new MoonWorld.GarageOffer();
                    offer.vehicle = idx;
                    offer.price = new Il2CppSystem.Decimal(2000);
                    offer.summary = "A single-seat hovercraft that glides above the dust.";
                    grown[offers.Length] = offer;
                    MoonWorld.GarageOffers = grown;
                }

                _built = true;
                ShipwrightPlugin.L.LogInfo($"new vehicle: catalogue index {idx} built from {baseIdx} ('{it.name}', {it.speed:F1} units)");
            }
            catch (Exception e) { ShipwrightPlugin.L.LogError("new vehicle setup failed: " + e.Message); }
        }

        /// <summary>The shop's picture for our card, on the cards it built.</summary>
        public static void RowArtPostfix(MoonGarageMenu __instance)
        {
            if (OwnedIndex < 0) return;
            try
            {
                var art = Portrait();
                if (art == null) return;
                var cards = __instance.cards;
                if (cards == null) return;
                for (int i = 0; i < cards.Count; i++)
                {
                    var c = cards.get_Item(i);
                    if (c == null || c.vehicle != OwnedIndex) continue;
                    if (c.art != null) { c.art.sprite = art; c.art.enabled = true; }
                }
            }
            catch (Exception e) { ShipwrightPlugin.L.LogWarning("card art failed: " + e.Message); }
        }

        /// <summary>
        /// After a hot reload the world still holds the previous copy's body, attached to a
        /// type that no longer exists. Find every vehicle of our kind and rebuild the body
        /// for the new copy, otherwise the craft has no model and never counts as ours.
        /// </summary>
        internal static void ReapplyToWorld()
        {
            try
            {
                if (Settings.Mode != "new" || OwnedIndex < 0) return;
                var all = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<MoonPrototypeVehicle>());
                if (all == null) return;
                int rebuilt = 0;
                foreach (var o in all)
                {
                    var v = o.TryCast<MoonPrototypeVehicle>();
                    if (v == null || v.Index != OwnedIndex) continue;

                    var host = v.transform;
                    // drop the stale body from the previous copy
                    for (int i = host.childCount - 1; i >= 0; i--)
                    {
                        var c = host.GetChild(i);
                        if (c != null && c.name == "Hovercraft") UnityEngine.Object.Destroy(c.gameObject);
                    }

                    GameObject none = null;
                    Postfix(null, OwnedIndex, host, ref none);
                    rebuilt++;
                }
                if (rebuilt > 0) ShipwrightPlugin.L.LogInfo($"rebuilt the craft on {rebuilt} vehicle(s) after reload");
            }
            catch (Exception e) { ShipwrightPlugin.L.LogWarning("reapply failed: " + e.Message); }
        }

        /// <summary>Offer lookup happens before the page is built; make sure we exist first.</summary>
        public static void OfferForPrefix() { SetupNewVehicle(); }

        /// <summary>The shop asks for the page before anything else; build our vehicle then.</summary>
        public static void BuildPrefix() { SetupNewVehicle(); }
        public static void SetupHook() { SetupNewVehicle(); }

        public static void PrefabPostfix(int __0, ref string __result)
        {
            if (Settings.Mode != "new" || __0 != OwnedIndex || _basePrefab == null) return;
            __result = _basePrefab;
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
            if (Settings.Mode == "slot" && Settings.Slot >= 0)
            {
                _target = Settings.Slot;
                ShipwrightPlugin.L.LogInfo($"model target = slot {_target}");
                return _target;
            }
            var want = (Settings.Match ?? "").Trim().ToLowerInvariant();
            foreach (var kv in _names)
            {
                if (kv.Value != null && kv.Value.ToLowerInvariant().Contains(want))
                {
                    _target = kv.Key;
                    ShipwrightPlugin.L.LogInfo($"model target resolved: index {_target} = '{kv.Value}'");
                    if (Settings.Mode == "slot") ApplySpeed();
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
        private static bool _offerAdded;
        private static bool _flying;
        private static float _awaySince = -1f;
        private static bool _standPilotLogged;

        /// <summary>Is the local player standing on (or right beside) this craft?</summary>
        private static bool PlayerOnBoard(MoonPrototypeVehicle v)
        {
            try
            {
                var visuals = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<MoonPlayerVisual>());
                if (visuals == null || visuals.Length == 0) return false;
                var pv = visuals[0].TryCast<MoonPlayerVisual>();
                if (pv == null) return false;
                float d = Vector3.Distance(pv.transform.position, v.transform.position);
                return d < 2.5f;
            }
            catch { return false; }
        }
        internal static bool IsFlying => _flying;
        private static float _nextFlightLog;
        private static float _nextRbLog;
        private static Transform _hoverBody;
        private static MoonPrototypeVehicle _hoverOwner;
        private static float _nextHoverLog;
        private static float _bobPhase;
        private static readonly List<Transform> _riderRoots = new List<Transform>();
        internal static Transform VanillaVisual;

        private static void DriveVisualHover(MoonPrototypeVehicle vehicle)
        {
            try
            {
                if (_hoverOwner != vehicle || _hoverBody == null)
                {
                    _hoverOwner = vehicle;
                    _hoverBody = null;
                    var root = vehicle.transform;
                    _riderRoots.Clear();
                    for (int i = 0; i < root.childCount; i++)
                    {
                        var c = root.GetChild(i);
                        if (c == null || c.name == null) continue;
                        if (c.name.StartsWith("Hovercraft")) { _hoverBody = c; continue; }
                        var n = c.name.ToLowerInvariant();
                        if (n.Contains("seat") || n.Contains("driver") || n.Contains("passenger") ||
                            n.Contains("rider") || n.Contains("player"))
                        {
                            _riderRoots.Add(c);
                        }
                    }
                    if (_nextHoverLog <= Time.time)
                    {
                        _nextHoverLog = Time.time + 5f;
                        ShipwrightPlugin.L.LogInfo($"hover seats: {_riderRoots.Count} ({string.Join(", ", _riderRoots.ConvertAll(x => x.name))})");
                        try
                        {
                            var pl = GameObject.FindWithTag("Player");
                            var chain = "";
                            for (var t = pl != null ? pl.transform : null; t != null; t = t.parent)
                            {
                                chain += t.name + " < ";
                                if (chain.Length > 160) break;
                            }
                            ShipwrightPlugin.L.LogInfo("player chain: " + chain);
                        }
                        catch (Exception e) { ShipwrightPlugin.L.LogInfo("player chain unknown: " + e.Message); }
                    }
                }
                // Scroll wheel raises and lowers the craft; 0 = on its wheels.
                var scroll = UnityEngine.InputSystem.Mouse.current != null
                    ? UnityEngine.InputSystem.Mouse.current.scroll.ReadValue().y
                    : 0f;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    Settings.Altitude = Mathf.Clamp(Settings.Altitude + Mathf.Sign(scroll) * 0.25f, 0f, 4f);
                }

                if (_hoverBody == null) return;
                _bobPhase += Time.fixedDeltaTime * 1.6f;
                var bob = Settings.Bob ? Mathf.Sin(_bobPhase) * 0.03f : 0f;
                var p = _hoverBody.localPosition;
                // Height itself is applied to the rigidbody (FixedUpdatePostfix); the body only bobs.
                var wanted = bob;
                var delta = wanted - p.y;
                p.y = wanted;
                _hoverBody.localPosition = p;

                // The rider is parented to the vehicle, not to our body: carry anything in
                // the seat/passenger chain by the same delta so it rises with the craft.
                if (Mathf.Abs(delta) > 0.0001f && _riderRoots.Count > 0)
                {
                    foreach (var seat in _riderRoots)
                    {
                        if (seat == null) continue;
                        var sp = seat.localPosition;
                        sp.y += delta;
                        seat.localPosition = sp;
                    }
                }

                if (_hoverBody == null) return;
                if (Time.time >= _nextHoverLog)
                {
                    _nextHoverLog = Time.time + 5f;
                    ShipwrightPlugin.L.LogInfo($"hover body: height={Settings.Altitude:F2} m bodyY={p.y:F2}");
                }
            }
            catch { }
        }

        /// <summary>
        /// Takes over MoonPrototypeVehicle.FixedUpdate for our craft instead of adding
        /// velocity on top of the game's physics: that fight is what broke steering and
        /// pushed the hull into terrain. Returns false to skip the original.
        /// </summary>
        private static float _latestGroundY = float.NegativeInfinity;
        private static float _lastGround = float.NegativeInfinity;
        private static GameObject _hudGo;
        private static UnityEngine.UI.Text _hudText;

        /// <summary>Screen readout: hover height, absolute altitude and the surface below.</summary>
        private static void EnsureHud()
        {
            if (_hudGo != null) return;
            _hudGo = new GameObject("ShipwrightHUD");
            UnityEngine.Object.DontDestroyOnLoad(_hudGo);
            var canvas = _hudGo.AddComponent(Il2CppType.Of<Canvas>()).TryCast<UnityEngine.Canvas>();
            if (canvas != null)
            {
                canvas.renderMode = UnityEngine.RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 300;
            }
            var tgo = new GameObject("Readout");
            tgo.transform.SetParent(_hudGo.transform, false);
            var txt = tgo.AddComponent(Il2CppType.Of<UnityEngine.UI.Text>()).TryCast<UnityEngine.UI.Text>();
            if (txt == null) return;
            try
            {
                var font = Resources.GetBuiltinResource(Il2CppType.Of<UnityEngine.Font>(), "LegacyRuntime.ttf") as UnityEngine.Font
                           ?? Resources.GetBuiltinResource(Il2CppType.Of<UnityEngine.Font>(), "Arial.ttf") as UnityEngine.Font;
                if (font != null) txt.font = font;
            }
            catch { }
            txt.fontSize = 22;
            txt.color = new Color(0.35f, 1f, 0.95f, 1f);
            txt.alignment = UnityEngine.TextAnchor.LowerLeft;
            var rt = txt.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(28f, 200f);
            rt.sizeDelta = new Vector2(700f, 32f);
            _hudText = txt;
        }

        /// <summary>Screen readout, called from HoverDriver — the old call site died with the
        /// FixedUpdate postfix, which is why the HUD never appeared.</summary>
        internal static void ShowHud(float height, float y, float ground, bool flying)
        {
            try
            {
                if (!ShipwrightPlugin.HudEnabled) return;
                EnsureHud();
                if (_hudText == null) return;
                _hudText.text = $"HOVERCRAFT   {(flying ? "FLYING" : "parked")}   height {height:F1} m   altitude {y:F1} m   surface {ground:F1} m";
            }
            catch (Exception e) { ShipwrightPlugin.L.LogWarning("hud: " + e.Message); }
        }
        private static float _nextHoverProbeLog;

        /// <summary>
        /// Real hover, after the game has written the vehicle's transform: find the highest
        /// surface under the craft (ground, a belt, a mountain), then hold Ride/HoverAltitude
        /// metres above it. Smooth, so it does not teleport, and it never digs into terrain.
        /// </summary>
        public static void FixedUpdatePostfix(MoonPrototypeVehicle __instance)
        {
            try
            {
                if (__instance == null || Settings.Fly) return;
                var rb = __instance.GetComponent(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>();
                var tr = __instance.transform;
                if (tr == null) return;

                var origin = tr.position + Vector3.up * 2.0f;
                float ground = float.NegativeInfinity;
                var hits = Physics.RaycastAll(origin, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                {
                    var col = hits[i].collider;
                    if (col == null || col.transform == null) continue;
                    if (col.transform.IsChildOf(tr)) continue;      // our own body
                    ground = Mathf.Max(ground, hits[i].point.y);
                }
                _latestGroundY = ground;

                // No hit means the ray started inside geometry or nothing is below: keep the
                // last known surface instead of silently doing nothing (that is why no
                // `fly:` line ever appeared and the craft never lifted).
                if (float.IsNegativeInfinity(ground))
                {
                    if (float.IsNegativeInfinity(_lastGround)) return;
                    ground = _lastGround;
                }
                _lastGround = ground;
                var target = ground + Mathf.Max(0f, Settings.Altitude) + 0.05f;
                var y = Mathf.MoveTowards(tr.position.y, target, 12f * Time.fixedDeltaTime);

                if (rb != null)
                {
                    var p = rb.position;
                    p.y = y;
                    rb.position = p;
                }
                var tp = tr.position;
                tp.y = y;
                tr.position = tp;

                if (Time.time >= _nextHoverProbeLog)
                {
                    _nextHoverProbeLog = Time.time + 5f;
                    ShipwrightPlugin.L.LogInfo($"hover: ground={ground:F2} y={y:F2} target={target:F2} set={Settings.Altitude:F2}");
                    if (ShipwrightPlugin.HudEnabled)
                    {
                        EnsureHud();
                        if (_hudText != null)
                            _hudText.text = $"HOVERCRAFT   height {Settings.Altitude:F1} m   altitude {y:F1} m   surface {ground:F1} m";
                    }
                }
            }
            catch { }
        }

        public static bool FixedUpdatePrefix(MoonPrototypeVehicle __instance)
        {
            if (__instance == null) return true;
            // While the craft is airborne our driver owns the body; letting the game's
            // ground controller run too is what snapped it back to the surface.
            if (!Settings.Fly && Settings.Altitude > 0.05f) return false;

            // The vehicle's rigidbody is kinematic (the game drives it), so real flight is
            // not available through velocity. Hover is therefore visual: lift our body and
            // let the scroll wheel change the height. This runs even with Fly off.
            if (!Settings.Fly)
            {
                DriveVisualHover(__instance);
                return true;
            }

            if (OwnedIndex >= 0 && __instance.Index != OwnedIndex && !IsOurCraft(__instance)) return true;

            try
            {
                var rbu = __instance.GetComponent(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>();
                // Kinematic vehicles are driven by the game. Writing velocity there only
                // produces "Setting linear velocity of a kinematic body" and does nothing.
                if (rbu != null && rbu.isKinematic)
                {
                    if (Time.time >= _nextFlightLog)
                    {
                        _nextFlightLog = Time.time + 10f;
                        ShipwrightPlugin.L.LogInfo("flight skipped: vehicle rigidbody is kinematic (game-driven)");
                    }
                    return true;
                }
                if (rbu != null && !rbu.isKinematic && Vector3.Dot(rbu.rotation * Vector3.up, Vector3.up) < 0.5f)
                {
                    rbu.rotation = Quaternion.Euler(0f, rbu.rotation.eulerAngles.y, 0f);
                    rbu.angularVelocity = Vector3.zero;
                    ShipwrightPlugin.L.LogInfo("righted the craft");
                }
            }
            catch { }

            bool driven = __instance.IsDriven;
            if (driven && Time.time >= _nextRbLog)
            {
                _nextRbLog = Time.time + 5f;
                try
                {
                    var rb = __instance.GetComponent(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>();
                    ShipwrightPlugin.L.LogInfo(rb == null
                        ? "driven: no Rigidbody on the vehicle"
                        : $"driven: kinematic={rb.isKinematic} constraints={rb.constraints} mass={rb.mass:F1} useGravity={rb.useGravity} y={__instance.transform.position.y:F2}");
                }
                catch (Exception e) { ShipwrightPlugin.L.LogWarning("rb probe: " + e.Message); }
            }
            // Flight is for an occupied craft. Standing next to one must not lift it.
            bool near = driven && PlayerOnBoard(__instance);
            bool aboard = _flying ? (_awaySince < 0f || Time.time - _awaySince < 2f) : near;
            if (near) _awaySince = -1f;
            else if (_awaySince < 0f) _awaySince = Time.time;

            if (!aboard)
            {
                try
                {
                    var rbp = __instance.GetComponent(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>();
                    if (rbp != null && rbp.constraints != (RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ))
                    {
                        rbp.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                        rbp.rotation = Quaternion.Euler(0f, rbp.rotation.eulerAngles.y, 0f);
                        rbp.angularVelocity = Vector3.zero;
                        ShipwrightPlugin.L.LogInfo("parked: rotation locked upright");
                    }
                }
                catch { }
                if (Time.time >= _nextFlightLog)
                {
                    _nextFlightLog = Time.time + 5f;
                    var n = __instance.gameObject != null ? __instance.gameObject.name : "?";
                    ShipwrightPlugin.L.LogInfo($"flight idle: '{n}' driven={driven} aboard=false");
                }
                return true;
            }
            if (!driven && !_standPilotLogged)
            {
                _standPilotLogged = true;
                ShipwrightPlugin.L.LogInfo("piloting on foot: the player is standing on the craft");
            }
            if (!IsOurCraft(__instance))
            {
                if (Time.time >= _nextFlightLog) { _nextFlightLog = Time.time + 5f; ShipwrightPlugin.L.LogInfo("flight skipped: craft model not found on this vehicle"); }
                return true;
            }

            try
            {
                var rb = __instance.GetComponent(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>();
                if (rb == null) return true;

                foreach (var c in __instance.GetComponentsInChildren(Il2CppType.Of<Component>(), true))
                {
                    // nothing on this craft may knock a player out
                    var comp = c.TryCast<Component>();
                    if (comp != null && comp.GetIl2CppType().Name == "MoonVehicleRunOver") { UnityEngine.Object.Destroy(comp); }
                }

                if (!_flying)
                {
                    _flying = true;
                    if (rb.isKinematic) rb.isKinematic = false;
                    rb.useGravity = false;
                    rb.constraints = RigidbodyConstraints.None;
                    rb.angularVelocity = Vector3.zero;
                    // whatever it hit, start level: yaw kept, pitch/roll dropped
                    rb.rotation = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f);
                    ShipwrightPlugin.L.LogInfo($"flight engaged: mass={rb.mass:F0} drag={rb.linearDamping:F2}");
                }

                float dt = Time.fixedDeltaTime;
                var move = Keys2.ReadMove();
                bool up = Keys2.Held("space");
                bool down = Keys2.Held("ctrl");

                // A/D steer the craft, W/S drive it forward along its own nose.
                float yaw = rb.rotation.eulerAngles.y + move.x * 95f * dt;
                rb.rotation = Quaternion.Euler(0f, yaw, 0f);     // self-levelling

                float speed = move.y * (Settings.TargetKmh / 3.6f);



                // Altitude hold, measured from the hull down to whatever is below it.
                float target = Mathf.Clamp(Settings.Altitude, 0.4f, 60f);
                float dist = float.PositiveInfinity;
                var hits = Physics.RaycastAll(rb.position + Vector3.up * 0.3f, Vector3.down, 200f);
                foreach (var h in hits)
                {
                    var col = h.collider;
                    if (col == null || col.transform == null) continue;
                    if (col.transform.IsChildOf(rb.transform)) continue;
                    if (h.distance < dist) dist = h.distance;
                }
                float vy;
                if (up && !down) vy = -6f;                    // Space: down (as the game reads it)
                else if (down && !up) vy = 6f;                // Ctrl: up
                else if (float.IsPositiveInfinity(dist)) vy = 0f;
                else vy = Mathf.Clamp((Settings.Altitude - dist) * 1.5f, -2.5f, 2.5f);

                // land only when Ctrl is held into the ground and the craft has stopped
                if (up && !float.IsPositiveInfinity(dist) && dist <= 0.9f && rb.linearVelocity.magnitude < 3f)
                {
                    _flying = false;
                    rb.useGravity = true;
                    rb.constraints = RigidbodyConstraints.None;
                    rb.angularVelocity = Vector3.zero;
                    ShipwrightPlugin.L.LogInfo("flight released: landed");
                    return true;
                }

                rb.linearVelocity = rb.transform.forward * speed + Vector3.up * vy;

                if (Time.time >= _nextFlightLog)
                {
                    _nextFlightLog = Time.time + 2f;
                    ShipwrightPlugin.L.LogInfo($"flight: alt={(float.IsPositiveInfinity(dist) ? -1 : dist):F2} target={Settings.Altitude:F2} vy={vy:F1} up={up} down={down} speed={speed:F1} m/s");
                }
                return false;   // the game's own vehicle physics does not run
            }
            catch (Exception e)
            {
                ShipwrightPlugin.L.LogError("flight failed: " + e.Message);
                return true;
            }
        }

        private static bool IsOurCraft(MoonPrototypeVehicle v)
        {
            try
            {
                var models = v.GetComponentsInChildren(Il2CppType.Of<Transform>(), true);
                foreach (var m in models)
                {
                    var t = m.TryCast<Transform>();
                    if (t != null && t.name == "Hovercraft") return true;
                }
            }
            catch { }
            return false;
        }

        private static Sprite _portrait;

        /// <summary>UnityEngine.ImageConversion is a separate module here, so call it by reflection.</summary>
        private static bool DecodePng(Texture2D tex, byte[] bytes)
        {
            try
            {
                var data = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte>(bytes.Length);
                for (int i = 0; i < bytes.Length; i++) data[i] = bytes[i];

                foreach (var typeName in new[]
                {
                    "UnityEngine.ImageConversion, UnityEngine.ImageConversionModule",
                    "UnityEngine.ImageConversionModule, UnityEngine.ImageConversionModule",
                    "UnityEngine.ImageConversion, UnityEngine.CoreModule",
                })
                {
                    var t = Type.GetType(typeName);
                    var m = t?.GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte>) });
                    if (m == null) continue;
                    var r = m.Invoke(null, new object[] { tex, data });
                    if (r is bool ok && ok) { ShipwrightPlugin.L.LogInfo("portrait decoded via " + t.Name); return true; }
                }
            }
            catch (Exception e) { ShipwrightPlugin.L.LogWarning("png decode failed: " + e.Message); }
            return false;
        }

        internal static Sprite Portrait()
        {
            if (_portrait != null) return _portrait;
            try
            {
                var path = AssetPath("vehicles_hovercraft.png");
                if (!System.IO.File.Exists(path))
                {
                    ShipwrightPlugin.L.LogWarning("no portrait at " + path);
                    return null;
                }
                var bytes = System.IO.File.ReadAllBytes(path);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!DecodePng(tex, bytes))
                {
                    ShipwrightPlugin.L.LogWarning("portrait did not decode");
                    return null;
                }
                _portrait = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                ShipwrightPlugin.L.LogInfo($"portrait loaded {tex.width}x{tex.height}");
            }
            catch (Exception e) { ShipwrightPlugin.L.LogWarning("portrait failed: " + e.Message); }
            return _portrait;
        }

        // (Heft/StorageKg patches removed: index 18 has real entries, and forcing
        //  StorageKg to 0 made the game throw "Invalid vehicle storage" on recall.)
        private static bool HeftPrefixUnused(int __0, ref float __result)
        {
            if (Settings.Mode != "new" || __0 != CustomIndex) return true;
            __result = 260f;
            return false;
        }

        private static bool StoragePrefixUnused(int __0, ref double __result)
        {
            if (Settings.Mode != "new" || __0 != CustomIndex) return true;
            __result = 0.0;
            return false;
        }

        /// <summary>Our entry has no portrait, so reuse the ride-on's picture for the card.</summary>
        public static bool RenderPrefix(int __0, ref Sprite __result)
        {
            if (OwnedIndex < 0 || __0 != OwnedIndex) return true;
            try
            {
                var own = Portrait();
                if (own != null) { __result = own; return false; }
                __result = MoonGarageMenu.Render(1);
            }
            catch (Exception e) { ShipwrightPlugin.L.LogWarning("portrait fallback failed: " + e.Message); __result = null; }
            return false;
        }

        /// <summary>
        /// The garage renders rows from a List&lt;GarageOffer&gt; that it builds itself;
        /// the MoonWorld getters are never called. Add our offer to that list before it
        /// is rendered.
        /// </summary>
        public static void RowPrefix(Il2CppSystem.Collections.Generic.List<MoonWorld.GarageOffer> __1)
        {
            return;                                       // offers go into the world before Build
            int sell = CustomIndex;
            if (sell < 0 || __1 == null) return;
            try
            {
                var list = __1;
                int n = list.Count;
                bool vehiclesRow = false;
                for (int i = 0; i < n; i++)
                {
                    var o = list.get_Item(i);
                    if (o == null) continue;
                    if (o.vehicle == sell) return;              // already there
                    if (o.vehicle == 1) vehiclesRow = true;     // ride-on marks the vehicles row
                }
                if (!vehiclesRow) return;                       // leave the other row alone

                var offer = new MoonWorld.GarageOffer();
                offer.vehicle = sell;
                offer.price = new Il2CppSystem.Decimal(2000);
                offer.summary = "A single-seat hovercraft that glides above the dust.";
                list.Add(offer);
                _offerAdded = true;
                ShipwrightPlugin.L.LogInfo($"garage row list: had {n} offers, added vehicle {sell}");
            }
            catch (Exception e) { ShipwrightPlugin.L.LogWarning("row inject failed: " + e.Message); }
        }

        /// <summary>The garage filters offers through a bitmask; include our index.</summary>
        public static void MaskPostfix(ref int __result)
        {
            if (CustomIndex < 0) return;
            int bit = 1 << CustomIndex;
            if ((__result & bit) == 0)
            {
                __result |= bit;
                ShipwrightPlugin.L.LogInfo($"garage mask now includes vehicle {CustomIndex} (0x{__result:X})");
            }
        }

        /// <summary>Appends our vehicle to the garage's offer list the first time it is read.</summary>
        public static void OfferPostfix(ref Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<MoonWorld.GarageOffer> __result)
        {
            if (CustomIndex < 0 || _offerAdded) return;
            try
            {
                var arr = __result;
                int n = arr?.Length ?? 0;
                for (int i = 0; i < n; i++)
                {
                    var o = arr[i];
                    if (o != null && o.vehicle == CustomIndex) { _offerAdded = true; return; }
                }

                var grown = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<MoonWorld.GarageOffer>(n + 1);
                for (int i = 0; i < n; i++) grown[i] = arr[i];

                var offer = new MoonWorld.GarageOffer();
                offer.vehicle = CustomIndex;
                offer.price = new Il2CppSystem.Decimal(1000);
                offer.summary = "A two-seat hovercraft that rides above the dust.";
                grown[n] = offer;

                __result = grown;
                _offerAdded = true;
                ShipwrightPlugin.L.LogInfo($"garage offer added for vehicle {CustomIndex} at 1000");
            }
            catch (Exception e) { ShipwrightPlugin.L.LogWarning("garage offer failed: " + e.Message); }
        }

        // The vanilla model factory switches on the kind index; for our entry it has no
        // case, so we answer it ourselves and skip the original.
        public static bool Prefix(MoonPrototypeModels __instance, int index, Transform parent, ref GameObject __result)
        {
            return true;   // the postfix builds the body (it also hides the vanilla renderers)
            try
            {
                __result = BuildHoverboard(null, parent);
                ShipwrightPlugin.L.LogInfo($"built custom hovercraft model for kind {index}");
                return false;
            }
            catch (Exception e) { ShipwrightPlugin.L.LogError("custom model build failed: " + e.Message); return true; }
        }

        public static void Postfix(MoonPrototypeModels __instance, int index, Transform parent, ref GameObject __result)
        {
            if (!_resolved) { _resolved = true; ResolveTarget(); }
            if (_target < 0 || index != _target) return;
            if (string.Equals(Settings.Mode, "off", StringComparison.OrdinalIgnoreCase)) return;

            try
            {
                var vanilla = __result;
                VanillaVisual = vanilla != null ? vanilla.transform : null;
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
                    // Hide with Renderer.forceRenderingOff, not enabled=false: the colliders,
                    // the mount prompt and the seats live on those objects, and disabling the
                    // renderer took the whole interaction with it.
                    var renderers = vanilla.GetComponentsInChildren(Il2CppType.Of<Renderer>(), true);
                    var hiddenNames = new List<string>();
                    foreach (var r in renderers)
                    {
                        var rr = r.TryCast<Renderer>();
                        if (rr == null) continue;
                        try { rr.forceRenderingOff = true; }
                        catch { rr.enabled = false; }
                        hidden++;
                        if (hiddenNames.Count < 12 && rr.gameObject != null) hiddenNames.Add(rr.gameObject.name);
                    }
                    ShipwrightPlugin.L.LogInfo($"vanilla hidden: {hidden} ({string.Join(", ", hiddenNames)})");
                }

                // Prefer a real OBJ through Moon Framework (its AttachModel is documented
                // for vehicles): a smooth mesh instead of stacked primitives.
                GameObject built = null;
                _pendingHost = null;
                try
                {
                    var obj = AssetPath("hovercraft.obj");
                    var mf = Type.GetType("MoonFramework.Moon, MoonFramework");
                    var attach = mf?.GetMethod("AttachModel");
                    if (attach != null && Settings.UseObj && System.IO.File.Exists(obj))
                    {
                        built = attach.Invoke(null, new object[] { host, obj, new string[0] }) as GameObject;
                        if (built != null)
                        {
                            built.name = "Hovercraft";
                            ShipwrightPlugin.L.LogInfo($"OBJ model attached via MoonFramework: {obj}");
                        }
                    }
                    else if (attach == null) ShipwrightPlugin.L.LogInfo("MoonFramework not present — using primitive body");
                    else ShipwrightPlugin.L.LogInfo("OBJ body disabled (Model.UseObjModel=false) — using primitive body");
                }
                catch (Exception e)
                {
                    var inner = e.InnerException ?? e;
                    ShipwrightPlugin.L.LogWarning($"OBJ attach failed: {inner.GetType().Name}: {inner.Message}");
                    _pendingHost = host;
                    _pendingFallback = null;
                }

                if (built == null)
                {
                    built = string.Equals(Settings.Mode, "bike", StringComparison.OrdinalIgnoreCase)
                        ? BuildBike(__instance, host)
                        : BuildHoverboard(__instance, host);
                    if (_pendingHost != null) _pendingFallback = built;
                }

                var t = built.transform;
                if (t.parent != host) t.SetParent(host, false);
                t.localRotation = Quaternion.identity;

                // Uniform scale, sized to the rider rather than to the sweeper: a 3.4 m
                // vehicle forced non-uniform x/z stretch, which is what threw the
                // proportions and the balance off.
                float rider = RiderHeight();
                // Fixed physical size, not rider-relative: the deck primitive is 1.35 m long,
                // so this lands the craft at ~2.6 m — the rover is 2.8 m and the rider is 1.08 m.
                // Rider-relative scaling made it a 1.1 m toy that looked undrivable.
                float scale = (2.60f / 1.35f) * Mathf.Max(0.2f, Settings.Footprint);
                if (vanillaSize.z > 0.5f) scale = Mathf.Min(scale, vanillaSize.z * 0.42f / 1.55f);
                t.localScale = new Vector3(scale, scale, scale);

                // Alignment is done at runtime (HoverBob): at this point the model is
                // still at the world origin, so the player looks ~2 km away and any offset
                // computed here is garbage.
                var localPos = new Vector3(0f, vanillaBase + 0.05f, 0f);
                t.localPosition = localPos;
                ShipwrightPlugin.L.LogInfo($"body: rider={rider:F2} m, uniform scale {scale:F2}, deck y={t.localPosition.y:F2}");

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

                // No injected MonoBehaviour: LunarLink renames our types on reload and
                // Il2CppType.Of then fails, which is why the body was never built after a
                // reload. The body is placed flush on the chassis instead.
                if (Settings.Mode == "new") t.localPosition = new Vector3(t.localPosition.x, 0f, t.localPosition.z);

                ShipwrightPlugin.L.LogInfo($"hover body on kind {index}: parts={built.transform.childCount} renderers={shown} vanillaRenderersHidden={hidden} lift={Settings.Lift:F2}");
            }
            catch (Exception e)
            {
                ShipwrightPlugin.L.LogError("model build failed, keeping vanilla: " + e);
            }
        }

        // ---------------------------------------------------------------- material helper
        private static readonly Dictionary<string, Material> _mats = new();

        /// <summary>
        /// Materials built at runtime (Roadster's approach): the game's URP shaders are
        /// stripped, so find an Unlit/Lit shader that exists and colour it ourselves.
        /// </summary>
        private static Material GameMat(string name, Color color)
        {
            var key = name + color.ToString();
            if (_mats.TryGetValue(key, out var cached) && cached != null) return cached;

            Shader sh = null;
            foreach (var n in new[]
            {
                "Universal Render Pipeline/Unlit",
                "Universal Render Pipeline/Lit",
                "Universal Render Pipeline/Simple Lit",
                "Sprites/Default",
                "Standard",
            })
            {
                sh = Shader.Find(n);
                if (sh != null) break;
            }

            var mat = sh != null ? new Material(sh) : Mat(null, color);

            // URP reads _BaseColor; Material.color writes _Color, which URP ignores — that is
            // why every part came out shader-default white. Set both, plus the URP props.
            try { mat.color = color; } catch { }
            try { mat.SetColor("_BaseColor", color); } catch { }
            try { mat.SetFloat("_Smoothness", 0.35f); mat.SetFloat("_Metallic", 0.15f); } catch { }
            try
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 0.25f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            catch { }
            _mats[key] = mat;
            ShipwrightPlugin.L.LogInfo($"material '{name}' shader='{(sh != null ? sh.name : "fallback")}' base={(sh != null ? (mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor").ToString() : "n/a") : "n/a")}");
            return mat;
        }

        /// <summary>Rider height from their collider, so the craft is sized to a person.</summary>
        private static float RiderHeight()
        {
            try
            {
                var visuals = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<MoonPlayerVisual>());
                if (visuals != null && visuals.Length > 0)
                {
                    var pv = visuals[0].TryCast<MoonPlayerVisual>();
                    var col = pv != null ? pv.GetComponent(Il2CppType.Of<Collider>()).TryCast<Collider>() : null;
                    if (col != null && col.bounds.size.y > 0.3f) return col.bounds.size.y;
                }
            }
            catch { }
            return 1.30f;
        }

        private static Transform _pendingHost;
        private static GameObject _pendingFallback;
        private static float _nextAttach;

        /// <summary>The assets live beside the DLL, in plugins/ or hot/.</summary>
        internal static string AssetPath(string file)
        {
            var candidates = new[]
            {
                System.IO.Path.Combine(Paths.PluginPath, "Shipwright", file),
                System.IO.Path.Combine(Paths.PluginPath, "..", "hot", "Shipwright", file),
                System.IO.Path.Combine(Paths.ConfigPath, "..", "hot", "Shipwright", file),
            };
            foreach (var c in candidates)
            {
                try { if (System.IO.File.Exists(c)) return System.IO.Path.GetFullPath(c); } catch { }
            }
            return candidates[0];
        }

        internal static void TryPendingAttach() { }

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
            // The OBJ is a flat plate with an antenna (bounds 0.78 x 1.10 x 1.84), which reads
            // as a sliver from behind. The procedural body is the default until the mesh is
            // replaced; Model/UseObjModel=true still opts into it.
            var fromMesh = Settings.UseObj ? BuildFromMesh(parent) : null;
            if (fromMesh != null) return fromMesh;

            var root = new GameObject("Hovercraft");
            root.transform.SetParent(parent, false);

            var shell = GameMat("shell", new Color(0.86f, 0.87f, 0.90f));
            var dark  = GameMat("dark",  new Color(0.10f, 0.10f, 0.12f));
            var metal = GameMat("metal", new Color(0.72f, 0.74f, 0.78f));
            var cyan  = GameMat("cyan",  new Color(0.10f, 0.85f, 1.00f));
            var glass = GameMat("glass", new Color(0.55f, 0.85f, 0.95f));

            // Reference body, 1.0 scale = 1.55 m long and 0.62 wide. Everything below is
            // placed so the rider stands at z = -0.30 and the wheel is 0.40 m ahead of them.
            const float SeatZ = -0.30f;
            const float WheelZ = 0.10f;

            // Hull: low, wide, rounded ends. Wide relative to length keeps it stable.
            Part(root.transform, "Deck", PrimitiveType.Cube, new Vector3(0f, 0.10f, 0f), new Vector3(0.72f, 0.36f, 1.42f), shell);
            Part(root.transform, "Belly", PrimitiveType.Cube, new Vector3(0f, -0.02f, 0f), new Vector3(0.62f, 0.16f, 1.30f), dark);
            // cockpit: a canopy the rider sits inside, not a bare plank
            Part(root.transform, "Canopy", PrimitiveType.Cube, new Vector3(0f, 0.34f, -0.16f), new Vector3(0.52f, 0.30f, 0.86f), glass);
            Part(root.transform, "CanopyLip", PrimitiveType.Cube, new Vector3(0f, 0.47f, -0.16f), new Vector3(0.56f, 0.05f, 0.92f), metal);
            // side pods with the lift fans
            for (int i = 0; i < 2; i++)
            {
                var px = i == 0 ? -0.46f : 0.46f;
                Part(root.transform, "Pod", PrimitiveType.Cylinder, new Vector3(px, 0.06f, 0.05f), new Vector3(0.34f, 0.62f, 0.34f), metal).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Part(root.transform, "PodRing", PrimitiveType.Cylinder, new Vector3(px, 0.06f, 0.05f), new Vector3(0.40f, 0.05f, 0.40f), cyan).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var fin = Part(root.transform, "Fin", PrimitiveType.Cube, new Vector3(px * 0.7f, 0.42f, -0.72f), new Vector3(0.05f, 0.42f, 0.34f), shell);
                fin.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            }
            Part(root.transform, "Headlight", PrimitiveType.Cube, new Vector3(0f, 0.22f, 0.72f), new Vector3(0.30f, 0.07f, 0.04f), cyan);
            var nose = Part(root.transform, "DeckNose", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.68f), new Vector3(0.62f, 0.045f, 0.62f), dark);
            nose.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var tail = Part(root.transform, "DeckTail", PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.68f), new Vector3(0.62f, 0.045f, 0.62f), dark);
            tail.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Deck surface and side rails.
            Part(root.transform, "Surface", PrimitiveType.Cube, new Vector3(0f, 0.29f, 0f), new Vector3(0.50f, 0.02f, 1.15f), shell);
            foreach (var x in new[] { -0.30f, 0.30f })
                Part(root.transform, "Rail", PrimitiveType.Cube, new Vector3(x, 0.30f, 0f), new Vector3(0.035f, 0.03f, 1.30f), metal);

            // Seat: the rider stands here, so it is the anchor.
            Part(root.transform, "Seat", PrimitiveType.Cube, new Vector3(0f, 0.33f, SeatZ), new Vector3(0.42f, 0.06f, 0.40f), shell);

            // Steering column + wheel, one hand-span in front of the seat.
            Part(root.transform, "Column", PrimitiveType.Cube, new Vector3(0f, 0.30f, WheelZ + 0.06f), new Vector3(0.06f, 0.42f, 0.06f), metal);
            var wheelRoot = new GameObject("SteerWheel");
            wheelRoot.transform.SetParent(root.transform, false);
            wheelRoot.transform.localPosition = new Vector3(0f, 0.54f, WheelZ);
            wheelRoot.transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);
            var disc = Part(wheelRoot.transform, "WheelDisc", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.30f, 0.016f, 0.30f), dark);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var hub = Part(wheelRoot.transform, "Hub", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.08f, 0.026f, 0.08f), metal);
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            foreach (var x in new[] { -0.26f, 0.26f })
            {
                var grip = Part(wheelRoot.transform, "Grip", PrimitiveType.Cylinder, new Vector3(x, 0f, 0f), new Vector3(0.045f, 0.075f, 0.045f), dark);
                grip.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            // Small dash between seat and wheel.
            Part(root.transform, "Dash", PrimitiveType.Cube, new Vector3(0f, 0.26f, WheelZ - 0.06f), new Vector3(0.34f, 0.08f, 0.10f), metal);
            Part(root.transform, "Screen", PrimitiveType.Cube, new Vector3(0f, 0.38f, WheelZ - 0.05f), new Vector3(0.30f, 0.16f, 0.02f), glass);

            // Underglow: strips along the hull edges and a ring under each pad.
            foreach (var x in new[] { -0.28f, 0.28f })
                Part(root.transform, "GlowEdge", PrimitiveType.Cube, new Vector3(x, -0.05f, 0f), new Vector3(0.02f, 0.01f, 1.30f), cyan);
            Part(root.transform, "GlowNose", PrimitiveType.Cube, new Vector3(0f, -0.05f, 0.62f), new Vector3(0.34f, 0.01f, 0.10f), cyan);
            Part(root.transform, "GlowTail", PrimitiveType.Cube, new Vector3(0f, -0.05f, -0.62f), new Vector3(0.34f, 0.01f, 0.10f), cyan);

            // Hover pads: skirt, lit ring, plume.
            foreach (var z in new[] { -0.46f, 0.46f })
            {
                Part(root.transform, "Skirt", PrimitiveType.Cylinder, new Vector3(0f, -0.20f, z), new Vector3(0.36f, 0.014f, 0.36f), dark);
                Part(root.transform, "SkirtGlow", PrimitiveType.Cylinder, new Vector3(0f, -0.218f, z), new Vector3(0.28f, 0.005f, 0.28f), cyan);
                // No cylinder plumes: they read as drums. A thin glowing ring only.
                Part(root.transform, "PadRing", PrimitiveType.Cylinder, new Vector3(0f, -0.228f, z), new Vector3(0.30f, 0.004f, 0.30f), cyan);
            }

            // Rear thrusters under the tail.
            for (int i = 0; i < 2; i++)
            {
                var x = i == 0 ? -0.17f : 0.17f;
                var nozzle = Part(root.transform, "Nozzle", PrimitiveType.Cylinder, new Vector3(x, -0.05f, -0.72f), new Vector3(0.10f, 0.07f, 0.10f), metal);
                nozzle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var ex = Part(root.transform, i == 0 ? "ExhaustA" : "ExhaustB", PrimitiveType.Cylinder, new Vector3(x, -0.05f, -0.80f), new Vector3(0.07f, 0.004f, 0.07f), cyan);
                ex.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            return root;
        }

        private static GameObject BuildFromMesh(Transform parent)
        {
            try
            {
                var path = AssetPath("hovercraft.obj");
                // Try both axes and keep the flatter result: a vehicle is wider than it
                // is tall, so the wrong orientation shows up as a thin sliver.
                var a = ObjMesh.Load(path, true);
                var b = ObjMesh.Load(path, false);
                if (a.Count == 0 && b.Count == 0) { ShipwrightPlugin.L.LogWarning("no mesh at " + path); return null; }

                Bounds BoundsOf(List<ObjMesh.Part> parts)
                {
                    var first = true;
                    var bounds = new Bounds();
                    foreach (var part in parts)
                    {
                        if (first) { bounds = part.Mesh.bounds; first = false; }
                        else bounds.Encapsulate(part.Mesh.bounds);
                    }
                    return bounds;
                }

                var boundsA = a.Count > 0 ? BoundsOf(a) : new Bounds();
                var boundsB = b.Count > 0 ? BoundsOf(b) : new Bounds();
                ShipwrightPlugin.L.LogInfo(
                    $"mesh orientations: swapYZ size=({boundsA.size.x:F2}, {boundsA.size.y:F2}, {boundsA.size.z:F2}) | " +
                    $"raw size=({boundsB.size.x:F2}, {boundsB.size.y:F2}, {boundsB.size.z:F2})");
                float Flat(Bounds bd) => bd.size.y / Mathf.Max(0.001f, Mathf.Max(bd.size.x, bd.size.z));
                var useA = a.Count > 0 && (b.Count == 0 || Flat(boundsA) <= Flat(boundsB));
                var parts = useA ? a : b;
                var bounds = useA ? boundsA : boundsB;

                var colors = new Dictionary<string, Color>
                {
                    { "dark", new Color(0.10f, 0.10f, 0.12f) },
                    { "shell", new Color(0.86f, 0.87f, 0.90f) },
                    { "metal", new Color(0.72f, 0.74f, 0.78f) },
                    { "cyan", new Color(0.10f, 0.85f, 1.00f) },
                    { "orange", new Color(1.00f, 0.55f, 0.10f) },
                    { "glass", new Color(0.55f, 0.85f, 0.95f) },
                };

                // Hot reloads rebuilt this body over and over; each copy leaked its meshes and
                // materials until the game process reached 24 GB and the kernel killed it.
                for (int i = parent.childCount - 1; i >= 0; i--)
                {
                    var old = parent.GetChild(i);
                    if (old != null && old.name != null && old.name.StartsWith("Hovercraft"))
                        UnityEngine.Object.Destroy(old.gameObject);
                }

                var root = new GameObject("Hovercraft");
                root.transform.SetParent(parent, false);
                var body = new GameObject("Body");
                body.transform.SetParent(root.transform, false);

                foreach (var part in parts)
                {
                    var go = new GameObject(part.Name);
                    go.transform.SetParent(body.transform, false);
                    go.AddComponent(Il2CppType.Of<MeshFilter>());
                    var mf = go.GetComponent(Il2CppType.Of<MeshFilter>()).TryCast<MeshFilter>();
                    if (mf != null) mf.sharedMesh = part.Mesh;
                    go.AddComponent(Il2CppType.Of<MeshRenderer>());
                    var mr = go.GetComponent(Il2CppType.Of<MeshRenderer>()).TryCast<MeshRenderer>();
                    if (mr != null)
                    {
                        var key = colors.ContainsKey(part.Name) ? part.Name : "dark";
                        mr.material = GameMat(key, colors[key]);
                    }
                }

                // Normalise: longest horizontal side to the rover's length, centred on
                // the origin, lowest point on y = 0.
                var horizontal = Mathf.Max(bounds.size.x, bounds.size.z);
                var target = 2.2f * Mathf.Max(0.2f, Settings.Footprint);   // scooter length, not rover length
                var scale = horizontal > 0.001f ? target / horizontal : 1f;
                body.transform.localScale = new Vector3(scale, scale, scale);
                body.transform.localPosition = new Vector3(
                    -bounds.center.x * scale,
                    -bounds.min.y * scale,
                    -bounds.center.z * scale);

                ShipwrightPlugin.L.LogInfo(
                    $"mesh body: {parts.Count} groups, swapYZ={useA}, " +
                    $"bounds=({bounds.size.x:F2}, {bounds.size.y:F2}, {bounds.size.z:F2}) " +
                    $"scale={scale:F3} target={target:F2}");

                return root;
            }
            catch (Exception e)
            {
                ShipwrightPlugin.L.LogError("mesh body failed: " + e);
                return null;
            }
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

namespace Shipwright
{

    /// <summary>
    /// Minimal OBJ loader: the body ships as hovercraft.obj (Blender axes, one group per
    /// material). Primitives were never going to look like a vehicle, and this is a real mesh
    /// with per-material submeshes, no framework and no injected types.
    /// </summary>
    internal static class ObjMesh
    {
        internal sealed class Part
        {
            public string Name;
            public Mesh Mesh;
            public Vector3 Center;
        }

        internal static List<Part> Load(string path, bool swapYZ = true)
        {
            var result = new List<Part>();
            if (!System.IO.File.Exists(path)) return result;

            var verts = new List<Vector3>();
            var faces = new Dictionary<string, List<int[]>>();
            var normals = new List<Vector3>();
            string group = "default";

            foreach (var raw in System.IO.File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var t = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (t.Length == 0) continue;

                switch (t[0])
                {
                    case "v":
                        // Blender: X right, Y forward, Z up -> Unity: X right, Y up, Z forward.
                        // swapYZ=false keeps a file that is already Y-up.
                        var fx = float.Parse(t[1], System.Globalization.CultureInfo.InvariantCulture);
                        var fy = float.Parse(t[2], System.Globalization.CultureInfo.InvariantCulture);
                        var fz = float.Parse(t[3], System.Globalization.CultureInfo.InvariantCulture);
                        verts.Add(swapYZ ? new Vector3(fx, fz, fy) : new Vector3(fx, fy, fz));
                        break;
                    case "vn":
                        normals.Add(new Vector3(
                            float.Parse(t[1], System.Globalization.CultureInfo.InvariantCulture),
                            float.Parse(t[3], System.Globalization.CultureInfo.InvariantCulture),
                            float.Parse(t[2], System.Globalization.CultureInfo.InvariantCulture)));
                        break;
                    case "g":
                    case "o":
                        group = t.Length > 1 ? t[1] : group;
                        break;
                    case "usemtl":
                        if (t.Length > 1) group = t[1];
                        break;
                    case "f":
                        if (!faces.TryGetValue(group, out var list)) faces[group] = list = new List<int[]>();
                        var idx = new int[t.Length - 1];
                        for (int i = 1; i < t.Length; i++)
                        {
                            var part = t[i].Split('/');
                            int vi = int.Parse(part[0]) - 1;
                            idx[i - 1] = vi;
                        }
                        list.Add(idx);
                        break;
                }
            }

            foreach (var kv in faces)
            {
                var used = new Dictionary<int, int>();
                var pos = new List<Vector3>();
                var tris = new List<int>();
                foreach (var f in kv.Value)
                {
                    for (int i = 1; i + 1 < f.Length; i++)
                    {
                        foreach (var src in new[] { f[0], f[i], f[i + 1] })
                        {
                            if (!used.TryGetValue(src, out int at))
                            {
                                at = pos.Count;
                                used[src] = at;
                                pos.Add(verts[src]);
                            }
                            tris.Add(at);
                        }
                    }
                }
                if (pos.Count == 0) continue;

                var mesh = new Mesh();
                var vArr = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(pos.Count);
                for (int i = 0; i < pos.Count; i++) vArr[i] = pos[i];
                var tArr = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int>(tris.Count);
                for (int i = 0; i < tris.Count; i++) tArr[i] = tris[i];
                mesh.SetVertices(vArr);
                mesh.SetTriangles(tArr, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();

                var bounds = mesh.bounds;
                var part = new Part { Name = kv.Key, Mesh = mesh, Center = bounds.center };
                result.Add(part);
            }
            return result;
        }
    }

    internal static class Keys2
    {
        internal static bool Held(string key)
        {
            try
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb == null) return false;
                switch (key)
                {
                    case "space": return kb.spaceKey.isPressed;
                    case "leftCtrl":
                    case "ctrl": return kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                    default: return false;
                }
            }
            catch { return false; }
        }

        internal static UnityEngine.Vector2 ReadMove()
        {
            try
            {
                var asset = UnityEngine.InputSystem.InputSystem.actions;
                if (asset == null) return UnityEngine.Vector2.zero;
                var action = asset.FindAction("Player/Move");
                if (action == null) return UnityEngine.Vector2.zero;
                var boxed = action.ReadValueAsObject();
                if (boxed == null) return UnityEngine.Vector2.zero;
                return boxed.Unbox<UnityEngine.Vector2>();
            }
            catch { return UnityEngine.Vector2.zero; }
        }
    }

    /// <summary>
    /// Hover, driven the way VehicleSweepGuide 1.0.2 does it: a BepInEx-attached MonoBehaviour
    /// that reads <c>MoonWalker.mountedVehicle</c> each frame and moves the craft in LateUpdate,
    /// after the game has written its transform. No Harmony patch on FixedUpdate.
    /// </summary>
    public sealed class HoverDriver : MonoBehaviour
    {
        internal static bool Exists;
        private float _lastGround = float.NegativeInfinity;
        private bool _jumpLatch;
        internal static float HudHeight, HudAltitude, HudSurface;
        internal static bool HudFlying;

        public HoverDriver(IntPtr ptr) : base(ptr) { Exists = true; }

        public void OnDestroy() { Exists = false; }

        private MoonWalker _walker;
        private Vector3 _lastPos;
        private float _lastPosAt;
        private float _groundSpeed;
        private float _nextWalker;
        private float _nextLog;
        private bool _flying;
        private Rigidbody _body;

        public void Update()
        {
            try
            {
                var craft = Craft();
                if (craft != null)
                {
                    var now = Time.unscaledTime;
                    if (_lastPosAt > 0f && now > _lastPosAt)
                        _groundSpeed = Vector3.Distance(craft.transform.position, _lastPos) / (now - _lastPosAt);
                    _lastPos = craft.transform.position;
                    _lastPosAt = now;
                }
            }
            catch { }
            try
            {
                var scroll = UnityEngine.InputSystem.Mouse.current != null
                    ? UnityEngine.InputSystem.Mouse.current.scroll.ReadValue().y : 0f;
                if (Mathf.Abs(scroll) > 0.01f)
                    Settings.Altitude = Mathf.Clamp(Settings.Altitude + Mathf.Sign(scroll) * 0.25f, 0f, 6f);

                // Jump toggles takeoff/landing: a keyboard path that does not depend on the wheel.
                bool jump = false;
                try { jump = MoonInput.Jump.Pressed && !MoonInput.Typing; } catch { }
                // Jump reads as pressed for more than one frame, so the toggle fired every
                // frame: takeoff -> land -> takeoff, which looked like "it never lifts".
                if (!jump) _jumpLatch = false;
                if (jump && !_jumpLatch)
                {
                    _jumpLatch = true;
                {
                    if (Settings.Altitude > 0.05f)
                    {
                        Settings.Altitude = 0f;                       // cut the engines
                    }
                    else
                    {
                        var v = Craft();
                        var rb = v != null ? v.GetComponent(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>() : null;
                        var rbSpeed = rb != null ? rb.linearVelocity.magnitude : 0f;
                        var speed = Mathf.Max(rbSpeed, _groundSpeed);   // kinematic bodies report 0
                        if (true)   // no speed gate: a hover craft lifts from standstill
                        {
                            Settings.Altitude = 2.5f;
                            rb.isKinematic = false;
                            rb.useGravity = false;
                            rb.constraints = RigidbodyConstraints.None;
                            rb.rotation = Quaternion.Euler(-14f, rb.rotation.eulerAngles.y, 0f);   // TakeoffPitch
                            rb.angularVelocity = Vector3.zero;
                            rb.linearVelocity += Vector3.up * 11f;                                  // TakeoffJump
                            ShipwrightPlugin.L.LogInfo($"takeoff at {speed:F1} m/s (measured {_groundSpeed:F1})");
                        }
                        else
                        {
                            ShipwrightPlugin.L.LogInfo($"takeoff refused: rb={rbSpeed:F1} measured={_groundSpeed:F1} m/s < 10");
                        }
                    }
                }
                }
            }
            catch { }
        }

        private static Transform _jetA, _jetB;
        private static Light _jetGlow;

        /// <summary>LunarRoadster's jet look: cones that stretch with speed, 3.2x on boost,
        /// flickering with Perlin noise, plus a point light.</summary>
        private static void Jets(Transform craft, float k, bool boost)
        {
            try
            {
                if (_jetA == null || _jetA.parent == null)
                {
                    _jetA = FindDeep(craft, "ExhaustA");
                    _jetB = FindDeep(craft, "ExhaustB");
                    if (_jetA != null && _jetGlow == null)
                    {
                        var go = new GameObject("JetGlow");
                        go.transform.SetParent(_jetA.parent, false);
                        _jetGlow = go.AddComponent(Il2CppType.Of<Light>()).TryCast<Light>();
                        if (_jetGlow != null)
                        {
                            _jetGlow.type = LightType.Point;
                            _jetGlow.color = new Color(0.35f, 0.9f, 1f);
                            _jetGlow.range = 10f;
                        }
                    }
                }
                if (_jetA == null) return;
                var on = k >= 0.05f;
                if (_jetA.gameObject != null) _jetA.gameObject.SetActive(on);
                if (_jetB != null && _jetB.gameObject != null) _jetB.gameObject.SetActive(on);
                if (_jetGlow != null) _jetGlow.enabled = on;
                if (!on) return;

                var flicker = 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 22f, 0.3f);
                var len = (boost ? 3.2f : 1.4f) * k * flicker;
                for (int i = 0; i < 2; i++)
                {
                    var j = i == 0 ? _jetA : _jetB;
                    if (j == null) continue;
                    j.localScale = new Vector3(0.22f, len, 0.22f);
                    j.localRotation = Quaternion.FromToRotation(Vector3.down, Vector3.back);
                }
            }
            catch { }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c == null) continue;
                if (c.name == name) return c;
                var found = FindDeep(c, name);
                if (found != null) return found;
            }
            return null;
        }

        public void OnGUI()
        {
            try
            {
                if (!ShipwrightPlugin.HudEnabled) return;
                if (ShipwrightPlugin.HudStyle == null)
                {
                    // safe here: this is the only place Unity allows GUI access
                    ShipwrightPlugin.HudStyle = new GUIStyle(GUI.skin.label);
                    ShipwrightPlugin.HudStyle.fontSize = 16;
                    ShipwrightPlugin.HudStyle.normal.textColor = new Color(0.35f, 1f, 0.95f, 1f);
                }
                if (!HudFlying && HudAltitude <= 0.01f) return;
                var rect = new Rect(24f, Screen.height * 0.45f, 460f, 26f);
                GUI.Box(new Rect(rect.x - 6f, rect.y - 4f, rect.width + 12f, rect.height + 8f), GUIContent.none);
                var text = $"{(HudFlying ? "FLYING" : "parked")}   height {HudHeight:F1} m   altitude {HudAltitude:F1} m   surface {HudSurface:F1} m";
                GUI.Label(rect, text, ShipwrightPlugin.HudStyle);
            }
            catch { }
        }

        private MoonPrototypeVehicle Craft()
        {
            if (Time.unscaledTime >= _nextWalker || _walker == null)
            {
                _nextWalker = Time.unscaledTime + 1f;
                _walker = UnityEngine.Object.FindFirstObjectByType<MoonWalker>();
            }
            return _walker != null ? _walker.mountedVehicle : null;
        }

        // LunarRoadster 0.2.7 does it this way: flight is forces on a non-kinematic body.
        // Moving a kinematic transform every frame is what made the craft stick in terrain.
        private void FixedUpdate()
        {
            try
            {
                var v = Craft();
                if (v == null) { _flying = false; _body = null; return; }

                _body = v.GetComponent(Il2CppType.Of<Rigidbody>()).TryCast<Rigidbody>();
                if (_body == null) return;

                var want = Settings.Altitude > 0.05f;
                if (want && !_flying)
                {
                    _body.isKinematic = false;
                    _body.useGravity = false;
                    _body.constraints = RigidbodyConstraints.None;
                    _body.angularVelocity = Vector3.zero;
                    _flying = true;
                    ShipwrightPlugin.L.LogInfo("takeoff: non-kinematic, gravity off");
                }
                else if (!want && _flying)
                {
                    _body.isKinematic = true;
                    _body.useGravity = true;
                    _flying = false;
                    ShipwrightPlugin.L.LogInfo("landed: handing control back to the game");
                    return;
                }
                if (!_flying) return;

                var tr = v.transform;
                var origin = tr.position + Vector3.up * 2f;
                float ground = float.NegativeInfinity;
                var hits = Physics.RaycastAll(origin, Vector3.down, 150f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                {
                    var col = hits[i].collider;
                    if (col == null || col.transform == null) continue;
                    if (col.transform.IsChildOf(tr)) continue;
                    if (hits[i].point.y > ground) ground = hits[i].point.y;
                }
                // No hit means the ray started inside geometry or nothing is below: keep the
                // last known surface instead of silently doing nothing (that is why no
                // `fly:` line ever appeared and the craft never lifted).
                if (float.IsNegativeInfinity(ground))
                {
                    if (float.IsNegativeInfinity(_lastGround)) return;
                    ground = _lastGround;
                }
                _lastGround = ground;

                var targetY = ground + Settings.Altitude + 0.05f;
                var vel = _body.linearVelocity;

                // ---- flight model copied from LunarRoadster 0.2.7 ------------------
                // forward thrust toward cruise/boost, clamped accel (lines ~385-405)
                float throttle = 0f, steer = 0f;
                try { if (!MoonInput.Typing) { throttle = MoonInput.Throttle; steer = MoonInput.Steer; } }
                catch { }
                // Analogue axes never read exactly zero: without a dead zone the craft banks
                // and yaws on its own, which reads as "it goes left by itself".
                if (Mathf.Abs(throttle) < 0.15f) throttle = 0f;
                if (Mathf.Abs(steer) < 0.15f) steer = 0f;
                bool boosting = false;
                try { boosting = MoonInput.Boost.Held && !MoonInput.Typing; } catch { }

                var forward = tr.forward;
                float along = Vector3.Dot(vel, forward);
                float cruise = boosting ? 90f : 40f;                       // BoostSpeed / CruiseSpeed
                float accel = Mathf.Clamp((cruise - along) * 0.9f, -8f, boosting ? 45f : 22f);
                _body.AddForce(forward * accel, ForceMode.Acceleration);

                // attitude: pitch from throttle, bank from steer, with a level assist
                float pitchRate = 1.6f, rollRate = 2.4f;                    // PitchRate / RollRate
                float pitch = -throttle * pitchRate;
                float roll = -steer * rollRate;
                var wantSpin = tr.TransformDirection(new Vector3(pitch, 0f, roll));
                if (throttle == 0f && steer == 0f)
                {
                    // level assist: with no input, stop rolling and hold the current heading
                    wantSpin = Vector3.zero;
                    var av = _body.angularVelocity;
                    av.y *= 0.85f;
                    _body.angularVelocity = Vector3.Lerp(av, Vector3.zero, 3f * Time.fixedDeltaTime);
                }
                else
                {
                    _body.angularVelocity = Vector3.Lerp(_body.angularVelocity, wantSpin, 8f * Time.fixedDeltaTime);
                }

                // ---- the only change from the Roadster: hold the selected height ----
                vel = _body.linearVelocity;
                vel.y = Mathf.Clamp((targetY - tr.position.y) * 4f, -3f, 6f);
                _body.linearVelocity = vel;

                if (Time.time >= _nextLog)
                {
                    _nextLog = Time.time + 5f;
                    ShipwrightPlugin.L.LogInfo($"fly: ground={ground:F2} y={tr.position.y:F2} target={targetY:F2} set={Settings.Altitude:F2} vy={vel.y:F2} vh=({vel.x:F1},{vel.z:F1})");
                }
            }
            catch (Exception e)
            {
                if (Time.time >= _nextLog) { _nextLog = Time.time + 5f; ShipwrightPlugin.L.LogError("fly error: " + e); }
            }
        }
    }
}
