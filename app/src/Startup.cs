// SPDX-License-Identifier: GPL-3.0-or-later
// VolumetricsPerformance, a KSP 1.12 plugin. See LICENSE in the repository root.
using System;
using UnityEngine;

namespace VolumetricsPerformance
{
    // Loaded once at game start (spec S7.1, version 0.3.0, phase 3b). Logs the version, loads the
    // settings file and resolves the EVE members; the toggle itself is in ToggleController.cs.
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public class Startup : MonoBehaviour
    {
        private void Awake()
        {
            try
            {
                Log.Info("loaded, version " + typeof(Startup).Assembly.GetName().Version + " (phase 3b)");
                Settings.Load();
                EveAccess.Init();
            }
            catch (Exception e)
            {
                Log.Error("Startup.Awake", e);
            }
        }
    }
}
