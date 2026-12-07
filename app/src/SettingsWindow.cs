// SPDX-License-Identifier: GPL-3.0-or-later
// VolumetricsPerformance, a KSP 1.12 plugin. See LICENSE in the repository root.
using System;
using UnityEngine;

namespace VolumetricsPerformance
{
    // Settings window (spec S5.6): KSP's own GUI skin, like most mod windows. Opened and closed by a right
    // click on the launcher button, closed by the small "x" in the top-right corner. Owned by the scene's
    // ToggleController, which calls Draw from OnGUI and UpdateCapture from Update.
    // Phase 3b: separator lines between the groups, dimmed help texts, "x" instead of the bottom Close button,
    // in-game name "Volumetrics Performance".
    internal sealed class SettingsWindow
    {
        internal const string Title = "Volumetrics Performance";
        private const int WindowId = 0x56504546;
        private const string LockId = "VolumetricsPerformance_window";
        private const float Width = 330f;

        private readonly Func<string> describeState;
        private readonly Action<bool> onKeepHiddenChanged;
        private Rect rect;
        private bool open;
        private bool capturing;
        private bool locked;
        private bool moved;
        private bool closeRequested;
        private int captureFrame = -1;
        private GUIStyle hintStyle;
        private GUIStyle closeStyle;
        private static Texture2D lineTexture;
        private static KeyCode[] allKeys;

        internal SettingsWindow(Func<string> stateText, Action<bool> keepHiddenChanged)
        {
            describeState = stateText;
            onKeepHiddenChanged = keepHiddenChanged;
        }

        internal bool IsOpen
        {
            get { return open; }
        }

        // True while the window waits for a new key, and in the frame the new key was taken, so the
        // controller does not toggle on that press.
        internal bool OwnsKeyboard
        {
            get { return capturing || captureFrame == Time.frameCount; }
        }

        // Right click on the launcher button.
        internal void Toggle()
        {
            if (open)
            {
                Close("button");
            }
            else
            {
                Open();
            }
        }

        internal void Open()
        {
            float x = Settings.WindowX;
            float y = Settings.WindowY;
            if (x < 0f || y < 0f || x > Screen.width - 50f || y > Screen.height - 50f)
            {
                x = (Screen.width - Width) / 2f;
                y = Screen.height / 4f;
            }
            rect = new Rect(x, y, Width, 10f);
            open = true;
            capturing = false;
            moved = false;
            closeRequested = false;
            Log.Info("window: open");
        }

        // reason: "x" (corner button), "button" (right click on the launcher button), "scene" (scene end).
        internal void Close(string reason)
        {
            if (!open)
            {
                return;
            }
            open = false;
            capturing = false;
            closeRequested = false;
            Unlock();
            if (moved)
            {
                Settings.WindowX = rect.x;
                Settings.WindowY = rect.y;
                Settings.Save("window moved");
                moved = false;
            }
            Log.Info("window: closed reason=" + reason);
        }

        internal void Draw()
        {
            if (!open)
            {
                Unlock();
                return;
            }

            GUISkin oldSkin = GUI.skin;
            GUI.skin = HighLogic.Skin;
            EnsureStyles();
            Rect before = rect;
            rect = GUILayout.Window(WindowId, rect, DrawContents, Title, GUILayout.Width(Width));
            GUI.skin = oldSkin;
            if (rect.x != before.x || rect.y != before.y)
            {
                moved = true;
            }

            // The "x" is handled here, after the window function, so the layout stays the same within a frame.
            if (closeRequested)
            {
                Close("x");
                return;
            }

            // Clicks on the window must not reach the game (buildings, parts, map objects).
            Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (rect.Contains(mouse))
            {
                Lock();
            }
            else
            {
                Unlock();
            }
        }

        internal void UpdateCapture()
        {
            if (!capturing || !Input.anyKeyDown)
            {
                return;
            }

            KeyCode[] keys = AllKeys();
            for (int i = 0; i < keys.Length; i++)
            {
                KeyCode key = keys[i];
                if (key == KeyCode.None || Settings.IsModifier(key) || IsMouseOrJoystick(key))
                {
                    continue;
                }
                if (!Input.GetKeyDown(key))
                {
                    continue;
                }

                KeyCode modifier = Settings.HeldModifier();
                capturing = false;
                captureFrame = Time.frameCount;
                if (key == KeyCode.Escape && modifier == KeyCode.None)
                {
                    Log.Info("settings: key change cancelled");
                    return;
                }
                SetBinding(modifier, key, "key changed");
                return;
            }
        }

        internal void Destroy()
        {
            Close("scene");
            Unlock();
        }

        // Styles are made inside OnGUI (GUI.skin is only valid there), from KSP's skin, once per window object.
        private void EnsureStyles()
        {
            if (hintStyle == null)
            {
                hintStyle = new GUIStyle(GUI.skin.label);
                hintStyle.wordWrap = true;
                hintStyle.normal.textColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            }
            if (closeStyle == null)
            {
                closeStyle = new GUIStyle(GUI.skin.button);
                closeStyle.padding = new RectOffset(0, 0, 0, 0);
                closeStyle.alignment = TextAnchor.MiddleCenter;
            }
            if (lineTexture == null)
            {
                lineTexture = new Texture2D(1, 1, TextureFormat.ARGB32, false);
                lineTexture.SetPixel(0, 0, new Color(0.6f, 0.6f, 0.6f, 0.45f));
                lineTexture.Apply();
            }
        }

        private void DrawContents(int id)
        {
            try
            {
                // Small close button in the title bar, top-right corner (KSP mod convention).
                if (GUI.Button(new Rect(rect.width - 25f, 3f, 20f, 18f), "x", closeStyle))
                {
                    closeRequested = true;
                }

                GUILayout.BeginVertical();

                GUILayout.Label(describeState == null ? "" : describeState());

                Separator();

                bool keep = GUILayout.Toggle(Settings.KeepHidden, " Keep clouds hidden");
                if (keep != Settings.KeepHidden)
                {
                    Settings.KeepHidden = keep;
                    Settings.ShownByHand.Clear();
                    Log.Info("keep: option " + (keep ? "on" : "off"));
                    Settings.Save("keep option");
                    if (onKeepHiddenChanged != null)
                    {
                        onKeepHiddenChanged(keep);
                    }
                }
                GUILayout.Space(2f);
                GUILayout.Label("When on, the clouds of every body you view are hidden, also after a scene change "
                    + "or a restart. The key or a left click shows one body again until you press again or quit KSP.",
                    hintStyle);

                Separator();

                if (capturing)
                {
                    GUILayout.Label("Press the new key, alone or with one Alt, Ctrl or Shift key held. Esc cancels.");
                }
                else
                {
                    GUILayout.Label("Toggle key: " + Settings.BindingText);
                    GUILayout.Space(2f);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Change key"))
                    {
                        capturing = true;
                        Log.Info("settings: waiting for a new key");
                    }
                    if (GUILayout.Button("Default (LeftAlt + Equals)"))
                    {
                        SetBinding(Settings.DefaultModifier, Settings.DefaultKey, "key reset");
                    }
                    GUILayout.EndHorizontal();
                }

                Separator();

                GUILayout.Label("Left click the toolbar button: show or hide the clouds of the body in view. "
                    + "Right click: this window.", hintStyle);

                GUILayout.EndVertical();
                GUI.DragWindow();
            }
            catch (Exception e)
            {
                Log.Error("SettingsWindow.DrawContents", e);
            }
        }

        // A thin grey line with some space above and below.
        private static void Separator()
        {
            GUILayout.Space(6f);
            Rect line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint && lineTexture != null)
            {
                GUI.DrawTexture(line, lineTexture);
            }
            GUILayout.Space(6f);
        }

        private static void SetBinding(KeyCode modifier, KeyCode key, string why)
        {
            Settings.Modifier = modifier;
            Settings.Key = key;
            Log.Info("settings: key set to " + Settings.BindingText);
            Settings.Save(why);
            ScreenMessages.PostScreenMessage("Cloud toggle key: " + Settings.BindingText, 3f, ScreenMessageStyle.UPPER_CENTER);
        }

        private void Lock()
        {
            if (!locked)
            {
                InputLockManager.SetControlLock(ControlTypes.ALLBUTCAMERAS, LockId);
                locked = true;
            }
        }

        private void Unlock()
        {
            if (locked)
            {
                InputLockManager.RemoveControlLock(LockId);
                locked = false;
            }
        }

        private static bool IsMouseOrJoystick(KeyCode key)
        {
            if (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6)
            {
                return true;
            }
            return key.ToString().StartsWith("Joystick", StringComparison.Ordinal);
        }

        private static KeyCode[] AllKeys()
        {
            if (allKeys == null)
            {
                allKeys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
            }
            return allKeys;
        }
    }
}
