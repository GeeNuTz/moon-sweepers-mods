// Shared key plumbing: config-driven keys that are checked against the game's
// own action map before they are trusted.
//
// The game binds H to "manual" — a hardcoded H stole the manual key and made the
// mod unusable. Keys now come from BepInEx config and every one of them is
// verified against InputSystem.actions at load; a conflicting key is logged as
// such and never silently steals a game binding.
using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Bang
{
    internal static class Keys
    {
        /// <summary>Supported names; anything else is a config error, not a crash.</summary>
        private static readonly string[] Supported =
        {
            "f1", "f2", "f3", "f4", "f5", "f6", "f7", "f8", "f9", "f10", "f11", "f12",
            "insert", "delete", "home", "end", "pageup", "pagedown", "pause",
        };

        internal static bool IsSupported(string name) =>
            name != null && Array.IndexOf(Supported, name.ToLowerInvariant()) >= 0;

        internal static KeyControl Control(string name)
        {
            var kb = Keyboard.current;
            if (kb == null || string.IsNullOrEmpty(name)) return null;

            switch (name.ToLowerInvariant())
            {
                case "f1": return kb.f1Key;
                case "f2": return kb.f2Key;
                case "f3": return kb.f3Key;
                case "f4": return kb.f4Key;
                case "f5": return kb.f5Key;
                case "f6": return kb.f6Key;
                case "f7": return kb.f7Key;
                case "f8": return kb.f8Key;
                case "f9": return kb.f9Key;
                case "f10": return kb.f10Key;
                case "f11": return kb.f11Key;
                case "f12": return kb.f12Key;
                case "insert": return kb.insertKey;
                case "delete": return kb.deleteKey;
                case "home": return kb.homeKey;
                case "end": return kb.endKey;
                case "pageup": return kb.pageUpKey;
                case "pagedown": return kb.pageDownKey;
                case "pause": return kb.pauseKey;
                default: return null;
            }
        }

        internal static bool Pressed(string name)
        {
            var c = Control(name);
            return c != null && c.wasPressedThisFrame;
        }

        /// <summary>Logs every binding in the game's action map and whether our keys collide with one.</summary>
        internal static void Report(ManualLogSource log, params string[] ours)
        {
            var bound = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var asset = InputSystem.actions;
                if (asset == null)
                {
                    log.LogWarning("InputSystem.actions is null — key conflicts could not be verified");
                }
                else
                {
                    int maps = 0, actions = 0;
                    foreach (var map in asset.actionMaps)
                    {
                        maps++;
                        foreach (var action in map.actions)
                        {
                            actions++;
                            foreach (var binding in action.bindings)
                            {
                                var path = binding.effectivePath;
                                if (!string.IsNullOrEmpty(path)) bound.Add(path);
                            }
                        }
                    }
                    log.LogInfo($"game action map: {maps} map(s), {actions} action(s), {bound.Count} distinct binding(s)");
                }
            }
            catch (Exception e)
            {
                log.LogWarning("could not read the game action map: " + e.GetType().Name + ": " + e.Message);
            }

            foreach (var key in ours)
            {
                if (!IsSupported(key))
                {
                    log.LogError($"key '{key}' is not supported — use one of: {string.Join(", ", Supported)}");
                    continue;
                }

                var path = "<Keyboard>/" + key.ToLowerInvariant();
                var clash = bound.Contains(path);
                if (clash) log.LogError($"key '{key}' COLLIDES with a game binding ({path}) — change it in the plugin config");
                else log.LogInfo($"key '{key}' is free ({path} not bound by the game)");
            }
        }
    }
}
