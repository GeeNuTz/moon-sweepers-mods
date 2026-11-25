// Bang — a shooting mod for Moon Sweepers (co-op).
//
// The game has no combat system at all: no health, no damage, no weapons.
// What it does have is MoonRemotePlayer (every co-op partner) and
// MoonAstronautRagdoll (the astronaut ragdoll builder). This plugin fires a
// hitscan ray, and on a remote player it does the most it can locally:
// it shoves the remote body with a physics impulse and reports exactly which
// components were found, so the next iteration can pick the strongest hook
// that actually exists on a remote avatar.
//
// Keys:  F = fire   ·   G = dump every remote player and its components
using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using MoonCleaners;
using UnityEngine;

namespace Bang
{
    [BepInPlugin(PluginGuid, "Bang", "0.3.0")]
    public sealed class BangPlugin : BasePlugin
    {
        public const string PluginGuid = "geenutz.moonsweepers.bang";

        private static ConfigEntry<string> _fire;
        private static ConfigEntry<string> _dump;

        public override void Load()
        {
            _fire = Config.Bind("Keys", "Fire", "f8", "Fire key. Lowercase Input System name (f8..f12, insert, delete, home, end, pageup, pagedown).");
            _dump = Config.Bind("Keys", "Dump", "f9", "Dump remote-player key.");

            ClassInjector.RegisterTypeInIl2Cpp<BangBehaviour>();
            BangBehaviour.L = Log;
            BangBehaviour.FireKey = _fire.Value;
            BangBehaviour.DumpKey = _dump.Value;
            AddComponent<BangBehaviour>();

            Log.LogInfo($"Bang 0.6.0 loaded — fire='{_fire.Value}', dump='{_dump.Value}'");
            Keys.Report(Log, _fire.Value, _dump.Value);
        }
    }

    public sealed class BangBehaviour : MonoBehaviour
    {
        internal static ManualLogSource L;
        internal static string FireKey = "f8";
        internal static string DumpKey = "f9";

        public BangBehaviour(IntPtr ptr) : base(ptr) { }

        private void Awake()
        {
            L?.LogInfo("BangBehaviour awake");
        }

        private void Update()
        {
            if (Keys.Pressed(FireKey)) Fire();
            if (Keys.Pressed(DumpKey)) Dump();
        }


        private static void Fire()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                L?.LogWarning("fire: no Camera.main");
                return;
            }

            var origin = cam.transform.position;
            var dir = cam.transform.forward;

            if (!Physics.Raycast(origin, dir, out var hit, 200f))
            {
                L?.LogInfo("fire: miss");
                return;
            }

            L?.LogInfo($"fire: hit '{hit.collider.gameObject.name}' at {hit.point}, distance {hit.distance:F1}");

            var rp = hit.collider.GetComponentInParent(Il2CppType.Of<MoonRemotePlayer>()).TryCast<MoonRemotePlayer>();
            if (rp == null)
            {
                L?.LogInfo("fire: object is not a remote player");
                return;
            }

            L?.LogInfo($"fire: remote player '{rp.DisplayName}'");
            Hit(rp, dir, hit.point);
        }

        /// <summary>Report everything we can prove about this avatar, then the strongest reaction available.</summary>
        private static void Hit(MoonRemotePlayer rp, Vector3 dir, Vector3 point)
        {
            var ragdoll = rp.GetComponentInChildren(Il2CppType.Of<MoonAstronautRagdoll>(), true).TryCast<MoonAstronautRagdoll>();
            var body = rp.Body;
            var rb = body != null ? body.attachedRigidbody : null;
            var animator = rp.GetComponentInChildren(Il2CppType.Of<Animator>(), true).TryCast<Animator>();

            L?.LogInfo($"  ragdoll={ragdoll != null} body={body != null} rigidbody={rb != null} animator={animator != null}");

            if (rb != null)
            {
                L?.LogInfo($"  rigidbody: kinematic={rb.isKinematic} mass={rb.mass:F1} velocity={rb.linearVelocity}");
                if (!rb.isKinematic)
                {
                    rb.AddForce(dir * 9f + Vector3.up * 3f, ForceMode.Impulse);
                    L?.LogInfo("  impulse applied");
                }
                else
                {
                    L?.LogInfo("  kinematic body — impulse would be ignored, not applied");
                }
            }
            else if (ragdoll != null)
            {
                L?.LogInfo("  no rigidbody on Body; ragdoll present but Fall() semantics unverified");
            }
            else
            {
                L?.LogInfo("  nothing to push and no ragdoll on this avatar");
            }

            Tracer(point);
        }

        private static void Tracer(Vector3 point)
        {
            try
            {
                var cam = Camera.main;
                var go = new GameObject("BangTracer");
                var line = go.AddComponent(Il2CppType.Of<LineRenderer>()).TryCast<LineRenderer>();
                line.positionCount = 2;
                line.SetPosition(0, cam != null ? cam.transform.position + cam.transform.forward * 0.6f : point);
                line.SetPosition(1, point);
                line.startWidth = 0.012f;
                line.endWidth = 0.004f;
                line.useWorldSpace = true;
                line.material = new Material(Shader.Find("Sprites/Default"));
                UnityEngine.Object.Destroy(go, 0.12f);
            }
            catch (Exception e)
            {
                L?.LogWarning("tracer failed: " + e.Message);
            }
        }

        private static void Dump()
        {
            var players = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<MoonRemotePlayer>());
            L?.LogInfo($"dump: {players.Length} remote player(s)");
            foreach (var rawPlayer in players)
            {
                var p = rawPlayer.TryCast<MoonRemotePlayer>();
                if (p == null) continue;
                var t = p.transform;
                L?.LogInfo($"  '{p.DisplayName}' pos={t.position} children={t.childCount}");
                foreach (var raw in p.GetComponentsInChildren(Il2CppType.Of<Component>(), true))
                {
                    var c = raw.TryCast<Component>();
                    if (c == null) continue;
                    L?.LogInfo($"      {c.GetType().FullName} on '{c.gameObject.name}'");
                }
            }
        }
    }
}
