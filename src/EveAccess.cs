// SPDX-License-Identifier: GPL-3.0-or-later
// VolumetricsPerformance, a KSP 1.12 plugin. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace VolumetricsPerformance
{
    // Reflection-only access to EVE (spec S3). No compile-time reference to Atmosphere.dll
    // (the plugin must load and do nothing harmful when EVE is missing or changed).
    internal static class EveAccess
    {
        private const string CloudsPqsTypeName = "Atmosphere.CloudsPQS";
        private const string CloudsManagerTypeName = "Atmosphere.CloudsManager";
        private const string LightningTypeName = "Atmosphere.Lightning";

        private const BindingFlags InstancePublicDeclared =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        private const BindingFlags InstanceNonPublic =
            BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags StaticPublic =
            BindingFlags.Public | BindingFlags.Static;

        private static bool initialized;

        private static Type cloudsPqsType;
        private static PropertyInfo enabledProperty;
        private static FieldInfo celestialBodyField;
        private static FieldInfo bodyField;
        private static FieldInfo layer2DField;
        private static PropertyInfo layer2DEnabledProperty;
        private static FieldInfo layerRaymarchedVolumeField;
        private static FieldInfo fadeDensityField;
        private static FieldInfo fadeCoverageField;
        private static FieldInfo onApplyField;
        private static MethodInfo updateExistingMethod;

        internal static bool Ready
        {
            get { return cloudsPqsType != null && enabledProperty != null && celestialBodyField != null; }
        }

        internal static bool HasBodyString
        {
            get { return bodyField != null; }
        }

        internal static bool HasLayer2D
        {
            get { return layer2DField != null && layer2DEnabledProperty != null; }
        }

        internal static bool HasFadeFields
        {
            get { return layerRaymarchedVolumeField != null && fadeDensityField != null && fadeCoverageField != null; }
        }

        internal static bool HasOnApply
        {
            get { return onApplyField != null; }
        }

        internal static bool HasLightningUpdate
        {
            get { return updateExistingMethod != null; }
        }

        internal static string MissingRequired
        {
            get
            {
                try
                {
                    List<string> missing = new List<string>();
                    if (cloudsPqsType == null)
                    {
                        missing.Add("CloudsPQS");
                    }
                    else
                    {
                        if (enabledProperty == null)
                        {
                            missing.Add("enabled");
                        }
                        if (celestialBodyField == null)
                        {
                            missing.Add("celestialBody");
                        }
                    }
                    return string.Join(", ", missing.ToArray());
                }
                catch (Exception e)
                {
                    Log.Error("EveAccess.MissingRequired", e);
                    return "unknown";
                }
            }
        }

        // Resolves R1 to R3 and O1 to O5 once, then writes the two spec S6 lines L2 and L3.
        internal static void Init()
        {
            if (initialized)
            {
                return;
            }
            initialized = true;

            try
            {
                Resolve();
            }
            catch (Exception e)
            {
                Log.Error("EveAccess.Init", e);
            }

            try
            {
                LogSummary();
            }
            catch (Exception e)
            {
                Log.Error("EveAccess.Init", e);
            }
        }

        // Layers are EVE clouds components whose GameObject belongs to a loaded scene (spec S3.3).
        internal static List<Component> FindLayers()
        {
            try
            {
                List<Component> layers = new List<Component>();
                if (cloudsPqsType == null)
                {
                    return layers;
                }

                UnityEngine.Object[] found = Resources.FindObjectsOfTypeAll(cloudsPqsType);
                if (found == null)
                {
                    return layers;
                }

                for (int i = 0; i < found.Length; i++)
                {
                    Component component = found[i] as Component;
                    if (component == null)
                    {
                        continue;
                    }
                    GameObject go = component.gameObject;
                    if (go == null)
                    {
                        continue;
                    }
                    if (!go.scene.IsValid())
                    {
                        continue;
                    }
                    layers.Add(component);
                }
                return layers;
            }
            catch (Exception e)
            {
                Log.Error("EveAccess.FindLayers", e);
                return new List<Component>();
            }
        }

        internal static CelestialBody GetBody(Component layer)
        {
            try
            {
                if (layer == null)
                {
                    return null;
                }

                if (celestialBodyField != null)
                {
                    CelestialBody body = celestialBodyField.GetValue(layer) as CelestialBody;
                    if (body != null)
                    {
                        return body;
                    }
                }

                if (HasBodyString)
                {
                    string name = bodyField.GetValue(layer) as string;
                    if (!string.IsNullOrEmpty(name) && FlightGlobals.Bodies != null)
                    {
                        for (int i = 0; i < FlightGlobals.Bodies.Count; i++)
                        {
                            CelestialBody body = FlightGlobals.Bodies[i];
                            if (body != null && string.Equals(body.bodyName, name, StringComparison.Ordinal))
                            {
                                return body;
                            }
                        }
                    }
                }
                return null;
            }
            catch (Exception e)
            {
                Log.Error("EveAccess.GetBody", e);
                return null;
            }
        }

        internal static bool GetEnabled(Component layer)
        {
            try
            {
                if (layer == null || enabledProperty == null)
                {
                    return false;
                }
                object value = enabledProperty.GetValue(layer, null);
                return value is bool && (bool)value;
            }
            catch (Exception e)
            {
                Log.Error("EveAccess.GetEnabled", e);
                return false;
            }
        }

        internal static void SetEnabled(Component layer, bool value)
        {
            try
            {
                if (layer == null || enabledProperty == null)
                {
                    return;
                }
                enabledProperty.SetValue(layer, value, null);
            }
            catch (Exception e)
            {
                Log.Error("EveAccess.SetEnabled", e);
            }
        }

        internal static void SetLayer2DEnabled(Component layer, bool value)
        {
            try
            {
                if (layer == null || !HasLayer2D)
                {
                    return;
                }
                object layer2D = layer2DField.GetValue(layer);
                if (layer2D == null)
                {
                    return;
                }
                layer2DEnabledProperty.SetValue(layer2D, value, null);
            }
            catch (Exception e)
            {
                Log.Error("EveAccess.SetLayer2DEnabled", e);
            }
        }

        internal static bool TryGetFades(Component layer, out float density, out float coverage)
        {
            density = 1f;
            coverage = 1f;
            try
            {
                if (layer == null || !HasFadeFields)
                {
                    return false;
                }
                object volume = layerRaymarchedVolumeField.GetValue(layer);
                if (volume == null)
                {
                    return false;
                }
                density = (float)fadeDensityField.GetValue(volume);
                coverage = (float)fadeCoverageField.GetValue(volume);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("EveAccess.TryGetFades", e);
                density = 1f;
                coverage = 1f;
                return false;
            }
        }

        internal static void SetFades(Component layer, float density, float coverage)
        {
            try
            {
                if (layer == null || !HasFadeFields)
                {
                    return;
                }
                object volume = layerRaymarchedVolumeField.GetValue(layer);
                if (volume == null)
                {
                    return;
                }
                fadeDensityField.SetValue(volume, density);
                fadeCoverageField.SetValue(volume, coverage);
            }
            catch (Exception e)
            {
                Log.Error("EveAccess.SetFades", e);
            }
        }

        // The EventVoid is created by EVE's CloudsManager constructor, so the field is read at call time.
        internal static bool AddOnApply(EventVoid.OnEvent handler)
        {
            try
            {
                EventVoid evt = CurrentOnApply();
                if (handler == null || evt == null)
                {
                    return false;
                }
                evt.Add(handler);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("EveAccess.AddOnApply", e);
                return false;
            }
        }

        internal static bool RemoveOnApply(EventVoid.OnEvent handler)
        {
            try
            {
                EventVoid evt = CurrentOnApply();
                if (handler == null || evt == null)
                {
                    return false;
                }
                evt.Remove(handler);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("EveAccess.RemoveOnApply", e);
                return false;
            }
        }

        internal static void UpdateLightning()
        {
            try
            {
                if (updateExistingMethod == null)
                {
                    return;
                }
                updateExistingMethod.Invoke(null, null);
            }
            catch (Exception e)
            {
                Log.Error("EveAccess.UpdateLightning", e);
            }
        }

        private static EventVoid CurrentOnApply()
        {
            if (onApplyField == null)
            {
                return null;
            }
            return onApplyField.GetValue(null) as EventVoid;
        }

        private static void Resolve()
        {
            cloudsPqsType = FindType(CloudsPqsTypeName);
            if (cloudsPqsType != null)
            {
                enabledProperty = FindProperty(cloudsPqsType, "enabled", InstancePublicDeclared);
                if (enabledProperty != null
                    && (!enabledProperty.CanRead || !enabledProperty.CanWrite || enabledProperty.PropertyType != typeof(bool)))
                {
                    enabledProperty = null;
                }

                celestialBodyField = FindField(cloudsPqsType, "celestialBody", InstanceNonPublic);

                bodyField = FindField(cloudsPqsType, "body", InstanceNonPublic);
                if (bodyField != null && bodyField.FieldType != typeof(string))
                {
                    bodyField = null;
                }

                layer2DField = FindField(cloudsPqsType, "layer2D", InstanceNonPublic);
                if (layer2DField != null && layer2DField.FieldType != null)
                {
                    layer2DEnabledProperty = FindProperty(layer2DField.FieldType, "enabled", InstancePublicDeclared);
                    if (layer2DEnabledProperty != null
                        && (!layer2DEnabledProperty.CanWrite || layer2DEnabledProperty.PropertyType != typeof(bool)))
                    {
                        layer2DEnabledProperty = null;
                    }
                }

                layerRaymarchedVolumeField = FindField(cloudsPqsType, "layerRaymarchedVolume", InstanceNonPublic);
                if (layerRaymarchedVolumeField != null && layerRaymarchedVolumeField.FieldType != null)
                {
                    fadeDensityField = FindField(layerRaymarchedVolumeField.FieldType, "currentTimeFadeDensity", InstanceNonPublic);
                    if (fadeDensityField != null && fadeDensityField.FieldType != typeof(float))
                    {
                        fadeDensityField = null;
                    }
                    fadeCoverageField = FindField(layerRaymarchedVolumeField.FieldType, "currentTimeFadeCoverage", InstanceNonPublic);
                    if (fadeCoverageField != null && fadeCoverageField.FieldType != typeof(float))
                    {
                        fadeCoverageField = null;
                    }
                }
            }

            Type cloudsManagerType = FindType(CloudsManagerTypeName);
            if (cloudsManagerType != null)
            {
                onApplyField = FindField(cloudsManagerType, "onApply", StaticPublic);
                if (onApplyField != null && onApplyField.FieldType != typeof(EventVoid))
                {
                    onApplyField = null;
                }
            }

            Type lightningType = FindType(LightningTypeName);
            if (lightningType != null)
            {
                updateExistingMethod = FindMethod(lightningType, "UpdateExisting", StaticPublic);
            }
        }

        private static void LogSummary()
        {
            Log.Info("eve: CloudsPQS=" + Status(cloudsPqsType != null)
                + " enabled=" + Status(enabledProperty != null)
                + " celestialBody=" + Status(celestialBodyField != null)
                + " body=" + Status(bodyField != null)
                + " layer2D=" + Status(HasLayer2D)
                + " fadeFields=" + Status(HasFadeFields)
                + " onApply=" + Status(HasOnApply)
                + " lightningUpdate=" + Status(HasLightningUpdate));

            if (Ready)
            {
                Log.Info("eve: toggle available");
            }
            else
            {
                Log.Info("eve: toggle DISABLED (missing: " + MissingRequired + ")");
            }
        }

        private static string Status(bool ok)
        {
            return ok ? "OK" : "MISSING";
        }

        private static Type FindType(string fullName)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Assembly assembly = assemblies[i];
                if (assembly == null)
                {
                    continue;
                }
                try
                {
                    Type type = assembly.GetType(fullName, false);
                    if (type != null)
                    {
                        return type;
                    }
                }
                catch
                {
                    // One bad assembly must not stop the search.
                }
            }
            return null;
        }

        private static PropertyInfo FindProperty(Type type, string name, BindingFlags flags)
        {
            try
            {
                return type.GetProperty(name, flags);
            }
            catch
            {
                return null;
            }
        }

        private static FieldInfo FindField(Type type, string name, BindingFlags flags)
        {
            try
            {
                return type.GetField(name, flags);
            }
            catch
            {
                return null;
            }
        }

        private static MethodInfo FindMethod(Type type, string name, BindingFlags flags)
        {
            try
            {
                MethodInfo method = type.GetMethod(name, flags);
                if (method == null || method.GetParameters().Length != 0)
                {
                    return null;
                }
                return method;
            }
            catch
            {
                return null;
            }
        }
    }
}
