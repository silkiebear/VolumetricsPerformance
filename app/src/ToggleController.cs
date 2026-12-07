// SPDX-License-Identifier: GPL-3.0-or-later
// VolumetricsPerformance, a KSP 1.12 plugin. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace VolumetricsPerformance
{
    // Runtime cloud toggle (spec S4 to S6). One instance per flight, tracking-station or Space Center scene;
    // the base class holds all state, the three subclasses only start it.
    // 0.2.1 (phase 2b): Space Center scene, key Left Alt + Equals.
    // 0.3.0 (phase 3): key from the settings file (Settings.cs), launcher button (LauncherButton.cs),
    // settings window (SettingsWindow.cs), "keep clouds hidden" for the body in view (spec S4.9).
    // Phase 3b: button tooltip, lightning expiry driven in every scene (spec S2.4), in-game name
    // "Volumetrics Performance".
    public abstract class ToggleController : MonoBehaviour
    {
        private sealed class HiddenEntry
        {
            internal Component layer;
            internal bool priorEnabled;
            internal bool hasFades;
            internal float density;
            internal float coverage;
        }

        private CelestialBody hiddenBody;
        private readonly List<HiddenEntry> hidden = new List<HiddenEntry>();
        private List<Component> layers = new List<Component>();
        private bool rescanPending = true;
        private string rescanReason = "first";
        private bool inventoryDone;
        private int reassertLines;
        private CelestialBody lastBodyInView;
        private bool onApplySubscribed;
        private float nextTimerScan;
        private bool hiddenByKeep;
        private LauncherButton button;
        private SettingsWindow window;
        private static KeyCode[] allKeys;

        private void Start()
        {
            try
            {
                Log.ResetScene();
                Log.Info("scene: " + HighLogic.LoadedScene + " start");

                window = new SettingsWindow(DescribeState, OnKeepHiddenChanged);
                button = new LauncherButton(OnButtonLeftClick, OnButtonRightClick);
                button.Start();

                if (!EveAccess.Ready)
                {
                    return;
                }

                GameEvents.OnMapExited.Add(OnMapExited);
                GameEvents.onVesselChange.Add(OnVesselChange);
                GameEvents.onGameSceneLoadRequested.Add(OnGameSceneLoadRequested);
                onApplySubscribed = EveAccess.AddOnApply(OnEveApply);
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.Start", e);
            }
        }

        private void OnDestroy()
        {
            try
            {
                GameEvents.OnMapExited.Remove(OnMapExited);
                GameEvents.onVesselChange.Remove(OnVesselChange);
                GameEvents.onGameSceneLoadRequested.Remove(OnGameSceneLoadRequested);
                EveAccess.RemoveOnApply(OnEveApply);
                onApplySubscribed = false;

                if (window != null)
                {
                    window.Destroy();
                }
                if (button != null)
                {
                    button.Destroy();
                }

                if (hiddenBody != null)
                {
                    Show("destroy");
                }
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.OnDestroy", e);
            }
        }

        private void OnMapExited()
        {
            try
            {
                RequestRescan("mapExit");
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.OnMapExited", e);
            }
        }

        private void OnVesselChange(Vessel vessel)
        {
            try
            {
                RequestRescan("vesselChange");
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.OnVesselChange", e);
            }
        }

        private void OnGameSceneLoadRequested(GameScenes scene)
        {
            try
            {
                if (hiddenBody != null)
                {
                    Show("scene change");
                }
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.OnGameSceneLoadRequested", e);
            }
        }

        private void OnEveApply()
        {
            try
            {
                RequestRescan("onApply");
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.OnEveApply", e);
            }
        }

        private void Update()
        {
            try
            {
                CaptureKeys();

                if (window != null)
                {
                    window.UpdateCapture();
                }

                if ((window == null || !window.OwnsKeyboard) && Settings.BindingPressed())
                {
                    Toggle("key");
                }

                CelestialBody body = BodyInView();
                if (hiddenBody != null && body != null && body != hiddenBody)
                {
                    Show("body change");
                }

                if (button != null)
                {
                    button.SetState(hiddenBody != null, Settings.KeepHidden);
                }
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.Update", e);
            }
        }

        private void LateUpdate()
        {
            try
            {
                if (!EveAccess.Ready)
                {
                    return;
                }

                float now = Time.realtimeSinceStartup;
                if (!onApplySubscribed && now >= nextTimerScan)
                {
                    onApplySubscribed = EveAccess.AddOnApply(OnEveApply);
                    if (!onApplySubscribed)
                    {
                        RequestRescan("timer");
                        nextTimerScan = now + 2f;
                    }
                }

                if (rescanPending)
                {
                    Rescan(rescanReason);
                }

                ApplyKeepHidden();

                if (hiddenBody != null)
                {
                    Reassert();

                    // Bolts on screen freeze while their layer is hidden; UpdateExisting lets them fade (spec S2.4).
                    // It does not use FlightCamera (only EVE's own spawning does), so it runs in every scene.
                    if (EveAccess.HasLightningUpdate)
                    {
                        EveAccess.UpdateLightning();
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.LateUpdate", e);
            }
        }

        private void OnGUI()
        {
            try
            {
                if (window != null)
                {
                    window.Draw();
                }
                if (button != null && (window == null || !window.IsOpen))
                {
                    button.DrawTooltip();
                }
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.OnGUI", e);
            }
        }

        private void OnButtonLeftClick()
        {
            Toggle("button");
        }

        private void OnButtonRightClick()
        {
            try
            {
                if (window != null)
                {
                    window.Toggle();
                }
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.OnButtonRightClick", e);
            }
        }

        // Called by the settings window when the option changes (spec S4.9 e). On: a body already hidden now
        // counts as hidden under the option; otherwise the body in view is hidden in the next LateUpdate
        // (ApplyKeepHidden). Off: a body hidden while the option was on is shown again at once.
        private void OnKeepHiddenChanged(bool on)
        {
            try
            {
                if (on && hiddenBody != null)
                {
                    hiddenByKeep = true;
                }
                if (!on && hiddenBody != null && hiddenByKeep)
                {
                    Show("option off");
                }
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.OnKeepHiddenChanged", e);
            }
        }

        private string DescribeState()
        {
            CelestialBody body = BodyInView();
            if (body == null)
            {
                return "No body in view.";
            }
            bool hidden = hiddenBody != null && hiddenBody == body;
            string text = "Body in view: " + body.bodyName + ", clouds " + (hidden ? "hidden" : "shown");
            if (Settings.KeepHidden && Settings.ShownByHand.Contains(body.bodyName))
            {
                text += " (shown by hand)";
            }
            return text + ".";
        }

        // Spec S4.9: with "keep clouds hidden" on, the body in view is hidden whenever nothing is hidden,
        // unless it was shown by hand in this KSP session. Runs after the re-scan in LateUpdate, so it also
        // covers scene starts, focus changes and sphere-of-influence changes.
        private void ApplyKeepHidden()
        {
            if (!Settings.KeepHidden || hiddenBody != null)
            {
                return;
            }
            CelestialBody body = BodyInView();
            if (body == null || Settings.ShownByHand.Contains(body.bodyName))
            {
                return;
            }
            Hide(body, "keep");
        }

        private void Toggle(string source)
        {
            try
            {
                if (!EveAccess.Ready)
                {
                    Message(SettingsWindow.Title + ": EVE changed, toggle disabled (see KSP.log)");
                    return;
                }

                if (hiddenBody != null)
                {
                    string name = hiddenBody.bodyName;
                    Show(source);
                    if (Settings.KeepHidden)
                    {
                        Settings.ShownByHand.Add(name);
                        Log.Info("keep: shown by hand body=" + name);
                    }
                    return;
                }

                CelestialBody body = BodyInView();
                if (body == null)
                {
                    Message("No body in view");
                    return;
                }

                if (Settings.ShownByHand.Remove(body.bodyName))
                {
                    Log.Info("keep: hidden by hand again body=" + body.bodyName);
                }
                Hide(body, source);
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.Toggle", e);
            }
        }

        private void Hide(CelestialBody body, string reason)
        {
            try
            {
                Rescan("hide");

                int n = 0;
                for (int i = 0; i < layers.Count; i++)
                {
                    Component layer = layers[i];
                    if (layer == null)
                    {
                        continue;
                    }
                    if (EveAccess.GetBody(layer) != body)
                    {
                        continue;
                    }
                    HideLayer(layer);
                    n++;
                }

                hiddenBody = body;
                hiddenByKeep = reason == "keep" || Settings.KeepHidden;
                reassertLines = 0;

                Log.Info("toggle: hide body=" + body.bodyName + " layers=" + n
                    + " map=" + MapView.MapIsEnabled + " scene=" + HighLogic.LoadedScene + " reason=" + reason);

                int zeroed = 0;
                for (int i = 0; i < hidden.Count; i++)
                {
                    if (hidden[i].hasFades)
                    {
                        zeroed++;
                    }
                }
                Log.Info("wet: body=" + body.bodyName + " zeroed=" + zeroed);

                if (EveAccess.HasLightningUpdate)
                {
                    Log.Info("lightning: expiry driven while hidden scene=" + HighLogic.LoadedScene);
                }

                if (reason != "keep")
                {
                    Message("Clouds hidden: " + body.bodyName + " (" + n + " layers)");
                }
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.Hide", e);
            }
        }

        private void HideLayer(Component layer)
        {
            HiddenEntry entry = new HiddenEntry();
            entry.layer = layer;
            entry.priorEnabled = EveAccess.GetEnabled(layer);

            float density;
            float coverage;
            if (EveAccess.TryGetFades(layer, out density, out coverage))
            {
                entry.hasFades = true;
                entry.density = density;
                entry.coverage = coverage;
                EveAccess.SetFades(layer, 0f, 0f);
            }

            EveAccess.SetEnabled(layer, false);
            EveAccess.SetLayer2DEnabled(layer, false);
            hidden.Add(entry);
        }

        private void Show(string reason)
        {
            try
            {
                string name = hiddenBody == null ? "none" : hiddenBody.bodyName;

                int count = 0;
                int restored = 0;
                for (int i = 0; i < hidden.Count; i++)
                {
                    HiddenEntry entry = hidden[i];
                    if (entry.layer == null)
                    {
                        continue;
                    }
                    if (entry.hasFades)
                    {
                        EveAccess.SetFades(entry.layer, entry.density, entry.coverage);
                        restored++;
                    }
                    EveAccess.SetEnabled(entry.layer, entry.priorEnabled);
                    count++;
                }

                Log.Info("toggle: show body=" + name + " layers=" + count + " reason=" + reason);
                Log.Info("wet: body=" + name + " restored=" + restored);

                if (reason != "destroy" && reason != "scene change")
                {
                    Message("Clouds shown: " + name);
                }

                hidden.Clear();
                hiddenBody = null;
                hiddenByKeep = false;
                reassertLines = 0;
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.Show", e);
            }
        }

        private void Rescan(string reason)
        {
            try
            {
                rescanPending = false;
                layers = EveAccess.FindLayers();

                for (int i = hidden.Count - 1; i >= 0; i--)
                {
                    if (hidden[i].layer == null)
                    {
                        hidden.RemoveAt(i);
                    }
                }

                Dictionary<string, int> bodyCounts = new Dictionary<string, int>(StringComparer.Ordinal);

                int newlyHidden = 0;
                if (hiddenBody != null)
                {
                    for (int i = 0; i < layers.Count; i++)
                    {
                        Component layer = layers[i];
                        if (layer == null)
                        {
                            continue;
                        }
                        if (EveAccess.GetBody(layer) != hiddenBody)
                        {
                            continue;
                        }
                        if (IsHidden(layer))
                        {
                            continue;
                        }
                        HideLayer(layer);
                        newlyHidden++;
                    }
                }

                for (int i = 0; i < layers.Count; i++)
                {
                    CelestialBody body = EveAccess.GetBody(layers[i]);
                    if (body == null)
                    {
                        continue;
                    }
                    int count;
                    bodyCounts.TryGetValue(body.bodyName, out count);
                    bodyCounts[body.bodyName] = count + 1;
                }

                Log.Info("rescan: reason=" + reason + " layers=" + layers.Count
                    + " bodies=" + bodyCounts.Count
                    + " hidden=" + (hiddenBody == null ? "none" : hiddenBody.bodyName)
                    + " newlyHidden=" + newlyHidden);

                if (!inventoryDone && layers.Count > 0)
                {
                    List<string> names = new List<string>(bodyCounts.Keys);
                    names.Sort(StringComparer.Ordinal);
                    List<string> parts = new List<string>();
                    for (int i = 0; i < names.Count; i++)
                    {
                        parts.Add(names[i] + "=" + bodyCounts[names[i]]);
                    }
                    Log.Info("inventory: " + string.Join(", ", parts.ToArray()));
                    inventoryDone = true;
                }
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.Rescan", e);
            }
        }

        private void RequestRescan(string reason)
        {
            rescanPending = true;
            rescanReason = reason;
        }

        private void Reassert()
        {
            try
            {
                int n = 0;
                for (int i = 0; i < hidden.Count; i++)
                {
                    HiddenEntry entry = hidden[i];
                    if (entry.layer == null)
                    {
                        continue;
                    }
                    if (EveAccess.GetEnabled(entry.layer))
                    {
                        EveAccess.SetEnabled(entry.layer, false);
                        if (entry.hasFades)
                        {
                            EveAccess.SetFades(entry.layer, 0f, 0f);
                        }
                        n++;
                    }
                }

                for (int i = 0; i < hidden.Count; i++)
                {
                    if (hidden[i].layer != null)
                    {
                        EveAccess.SetLayer2DEnabled(hidden[i].layer, false);
                    }
                }

                if (n > 0 && reassertLines < 20)
                {
                    Log.Info("reassert: body=" + (hiddenBody == null ? "none" : hiddenBody.bodyName)
                        + " reenabled=" + n);
                    reassertLines++;
                    if (reassertLines == 20)
                    {
                        Log.Info("reassert: further lines suppressed until the next toggle");
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.Reassert", e);
            }
        }

        private CelestialBody BodyInView()
        {
            try
            {
                bool flight = HighLogic.LoadedScene == GameScenes.FLIGHT;
                bool tracking = HighLogic.LoadedScene == GameScenes.TRACKSTATION;
                bool spaceCentre = HighLogic.LoadedScene == GameScenes.SPACECENTER;

                if (spaceCentre)
                {
                    CelestialBody home = HomeBody();
                    if (home != null)
                    {
                        lastBodyInView = home;
                    }
                    return home;
                }

                if (!flight && !tracking)
                {
                    return null;
                }

                if (tracking || (flight && MapView.MapIsEnabled))
                {
                    CelestialBody target = CameraTargetBody();
                    if (target != null)
                    {
                        lastBodyInView = target;
                        return target;
                    }
                    if (lastBodyInView != null)
                    {
                        return lastBodyInView;
                    }
                    if (flight)
                    {
                        target = FlightBody();
                        if (target != null)
                        {
                            lastBodyInView = target;
                        }
                        return target;
                    }
                    return null;
                }

                CelestialBody body = FlightBody();
                if (body != null)
                {
                    lastBodyInView = body;
                }
                return body;
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.BodyInView", e);
                return lastBodyInView;
            }
        }

        private static CelestialBody FlightBody()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            if (vessel != null)
            {
                return vessel.mainBody;
            }
            return FlightGlobals.currentMainBody;
        }

        // Space Center: the home body of the installed planet system (Kerbin in stock and OPM).
        // Primary: FlightGlobals.GetHomeBody(); fallback: Planetarium.fetch.Home (spec S4.1).
        private static CelestialBody HomeBody()
        {
            CelestialBody home = FlightGlobals.GetHomeBody();
            if (home != null)
            {
                return home;
            }

            Planetarium planetarium = Planetarium.fetch;
            if (planetarium != null)
            {
                return planetarium.Home;
            }
            return null;
        }

        private static CelestialBody CameraTargetBody()
        {
            PlanetariumCamera camera = PlanetariumCamera.fetch;
            if (camera == null)
            {
                return null;
            }

            MapObject target = camera.target;
            if (target == null)
            {
                return null;
            }

            if (target.type == MapObject.ObjectType.CelestialBody)
            {
                return target.celestialBody;
            }

            if (target.type == MapObject.ObjectType.Vessel)
            {
                Vessel vessel = target.vessel;
                if (vessel != null)
                {
                    return vessel.mainBody;
                }
            }

            return null;
        }

        // Diagnostic key capture (spec S5.2): while the binding's modifier is held, log every key that goes
        // down. Phase 4 moves this behind the diagnostic-mode setting.
        private void CaptureKeys()
        {
            KeyCode modifier = Settings.Modifier;
            if (modifier == KeyCode.None || !Input.GetKey(modifier) || !Input.anyKeyDown)
            {
                return;
            }

            KeyCode[] keys = AllKeys();
            for (int i = 0; i < keys.Length; i++)
            {
                KeyCode key = keys[i];
                if (key == modifier)
                {
                    continue;
                }
                if (Input.GetKeyDown(key))
                {
                    Log.Info("key: " + key + " pressed with " + modifier + " held");
                }
            }
        }

        private static KeyCode[] AllKeys()
        {
            if (allKeys == null)
            {
                allKeys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
            }
            return allKeys;
        }

        private bool IsHidden(Component layer)
        {
            for (int i = 0; i < hidden.Count; i++)
            {
                if (hidden[i].layer == layer)
                {
                    return true;
                }
            }
            return false;
        }

        private static void Message(string text)
        {
            try
            {
                ScreenMessages.PostScreenMessage(text, 3f, ScreenMessageStyle.UPPER_CENTER);
            }
            catch (Exception e)
            {
                Log.Error("ToggleController.Message", e);
            }
        }
    }

    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class ToggleFlight : ToggleController
    {
    }

    [KSPAddon(KSPAddon.Startup.TrackingStation, false)]
    public class ToggleTrackingStation : ToggleController
    {
    }

    [KSPAddon(KSPAddon.Startup.SpaceCentre, false)]
    public class ToggleSpaceCentre : ToggleController
    {
    }
}
