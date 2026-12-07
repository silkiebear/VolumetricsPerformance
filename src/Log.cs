// SPDX-License-Identifier: GPL-3.0-or-later
// VolumetricsPerformance, a KSP 1.12 plugin. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace VolumetricsPerformance
{
    // Log wrapper. Every line starts with Prefix (spec S6); errors are logged once per "where"
    // until ResetScene() is called. Logging must never throw into the game loop.
    internal static class Log
    {
        internal const string Prefix = "[VolumetricsPerformance] ";

        private static readonly HashSet<string> reportedErrors = new HashSet<string>();

        internal static void Info(string message)
        {
            Debug.Log(Prefix + message);
        }

        internal static void Warn(string message)
        {
            Debug.LogWarning(Prefix + message);
        }

        internal static void Error(string where, Exception e)
        {
            try
            {
                if (string.IsNullOrEmpty(where))
                {
                    where = "unknown";
                }
                if (!reportedErrors.Add(where))
                {
                    return;
                }
                string detail = e == null ? "null exception" : e.Message;
                Debug.LogError(Prefix + "ERROR " + where + ": " + detail);
            }
            catch
            {
                // Logging must never throw into the game loop.
            }
        }

        internal static void ResetScene()
        {
            reportedErrors.Clear();
        }
    }
}
