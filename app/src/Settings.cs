// SPDX-License-Identifier: GPL-3.0-or-later
// VolumetricsPerformance, a KSP 1.12 plugin. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VolumetricsPerformance
{
    // Settings file and session state (spec S5.5 to S5.8).
    // File: GameData/VolumetricsPerformance/PluginData/settings.cfg. ModuleManager and KSP's
    // GameDatabase do not read PluginData folders, so no config patch can touch it. The file is
    // created on the first save; the release zip does not contain it, so updates keep it.
    internal static class Settings
    {
        internal const string NodeName = "VOLUMETRICS_PERFORMANCE";
        internal const KeyCode DefaultKey = KeyCode.Equals;
        internal const KeyCode DefaultModifier = KeyCode.LeftAlt;

        // Modifiers a binding may use. KeyCode.None means "no modifier held".
        internal static readonly KeyCode[] Modifiers =
        {
            KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftShift, KeyCode.RightShift
        };

        internal static KeyCode Key = DefaultKey;
        internal static KeyCode Modifier = DefaultModifier;
        internal static bool KeepHidden;
        internal static float WindowX = -1f;
        internal static float WindowY = -1f;

        // Bodies shown by hand while "keep clouds hidden" is on (spec S4.9). Session only, never saved.
        internal static readonly HashSet<string> ShownByHand = new HashSet<string>(StringComparer.Ordinal);

        private static bool loaded;

        internal static string FilePath
        {
            get
            {
                return Path.Combine(Path.Combine(Path.Combine(KSPUtil.ApplicationRootPath, "GameData"), "VolumetricsPerformance"),
                    Path.Combine("PluginData", "settings.cfg"));
            }
        }

        internal static string BindingText
        {
            get { return BindingName(Modifier, Key); }
        }

        internal static string BindingName(KeyCode modifier, KeyCode key)
        {
            return modifier == KeyCode.None ? key.ToString() : modifier + " + " + key;
        }

        internal static void Load()
        {
            if (loaded)
            {
                return;
            }
            loaded = true;

            string source = "default";
            try
            {
                string path = FilePath;
                if (File.Exists(path))
                {
                    ConfigNode root = ConfigNode.Load(path);
                    ConfigNode node = root == null ? null : root.GetNode(NodeName);
                    if (node != null)
                    {
                        source = "file";
                        Key = ParseKey(node.GetValue("toggleKey"), DefaultKey, false);
                        Modifier = ParseKey(node.GetValue("toggleModifier"), DefaultModifier, true);
                        KeepHidden = ParseBool(node.GetValue("keepHidden"), false);
                        WindowX = ParseFloat(node.GetValue("windowX"), -1f);
                        WindowY = ParseFloat(node.GetValue("windowY"), -1f);
                    }
                    else
                    {
                        source = "file without " + NodeName + " node, defaults used";
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("Settings.Load", e);
                source = "default (read error)";
            }

            Log.Info("settings: loaded keepHidden=" + KeepHidden + " key=" + BindingText + " source=" + source);
        }

        internal static void Save(string why)
        {
            try
            {
                string path = FilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                ConfigNode root = new ConfigNode();
                ConfigNode node = root.AddNode(NodeName);
                node.AddValue("toggleKey", Key.ToString());
                node.AddValue("toggleModifier", Modifier.ToString());
                node.AddValue("keepHidden", KeepHidden ? "True" : "False");
                node.AddValue("windowX", WindowX.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
                node.AddValue("windowY", WindowY.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
                root.Save(path);

                Log.Info("settings: saved (" + why + ") keepHidden=" + KeepHidden + " key=" + BindingText);
            }
            catch (Exception e)
            {
                Log.Error("Settings.Save", e);
            }
        }

        internal static bool IsModifier(KeyCode key)
        {
            for (int i = 0; i < Modifiers.Length; i++)
            {
                if (Modifiers[i] == key)
                {
                    return true;
                }
            }
            return key == KeyCode.AltGr || key == KeyCode.LeftCommand || key == KeyCode.RightCommand
                || key == KeyCode.LeftWindows || key == KeyCode.RightWindows;
        }

        // The first modifier held, or KeyCode.None.
        internal static KeyCode HeldModifier()
        {
            for (int i = 0; i < Modifiers.Length; i++)
            {
                if (Input.GetKey(Modifiers[i]))
                {
                    return Modifiers[i];
                }
            }
            return KeyCode.None;
        }

        // True in the frame the binding is pressed: the key goes down while the binding's modifier is held,
        // or, for a binding without modifier, while no modifier is held.
        internal static bool BindingPressed()
        {
            if (!Input.GetKeyDown(Key))
            {
                return false;
            }
            if (Modifier == KeyCode.None)
            {
                return HeldModifier() == KeyCode.None;
            }
            return Input.GetKey(Modifier);
        }

        private static KeyCode ParseKey(string text, KeyCode fallback, bool modifier)
        {
            if (string.IsNullOrEmpty(text))
            {
                return fallback;
            }
            try
            {
                KeyCode key = (KeyCode)Enum.Parse(typeof(KeyCode), text.Trim(), true);
                if (modifier)
                {
                    if (key == KeyCode.None || Array.IndexOf(Modifiers, key) >= 0)
                    {
                        return key;
                    }
                }
                else if (key != KeyCode.None && !IsModifier(key))
                {
                    return key;
                }
            }
            catch
            {
                // Falls through to the warning below.
            }
            Log.Warn("settings: bad value '" + text + "' for " + (modifier ? "toggleModifier" : "toggleKey") + ", using " + fallback);
            return fallback;
        }

        private static bool ParseBool(string text, bool fallback)
        {
            bool value;
            if (!string.IsNullOrEmpty(text) && bool.TryParse(text.Trim(), out value))
            {
                return value;
            }
            return fallback;
        }

        private static float ParseFloat(string text, float fallback)
        {
            float value;
            if (!string.IsNullOrEmpty(text)
                && float.TryParse(text.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value))
            {
                return value;
            }
            return fallback;
        }
    }
}
