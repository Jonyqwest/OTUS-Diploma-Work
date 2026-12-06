using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WeatherPlugin.Editor
{
    [InitializeOnLoad]
    public static class WeatherPluginSetupWizard
    {
        private const string MenuPath = "Tools/Weather Plugin/Setup Project for Clouds";
        private const string VolumetricCloudsMaterialGuid = "3748131af20412e478461c6445c73923";
        private const string SetupPrefsKey = "WeatherPlugin_SetupPrompted_v1";

        static WeatherPluginSetupWizard()
        {
            // Run check once editor is ready and after domain reload
            EditorApplication.delayCall += CheckAndPromptSetup;
        }

        private static void CheckAndPromptSetup()
        {
            // Do not prompt during Play mode
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            // Fast validation: if project is already fully configured, do nothing
            if (IsProjectAlreadyConfigured())
                return;

            // Friendly prompt on project launch if not yet configured
            bool configure = EditorUtility.DisplayDialog(
                "Weather Plugin Setup",
                "Weather Plugin is installed, but not yet connected to your active URP Pipeline!\n\n" +
                "To display Volumetric Clouds and proper depth occlusion, URP needs:\n" +
                "1. Enable Depth Texture on active URP Asset.\n" +
                "2. Add VolumetricCloudsURP Render Feature to Universal Renderer.\n\n" +
                "Connect Weather Plugin now?",
                "Connect Now (Recommended)",
                "Later"
            );

            if (configure)
            {
                SetupProject(silent: false);
            }
        }

        public static bool IsProjectAlreadyConfigured()
        {
            var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urpAsset == null)
                return true; // Not URP or not set up yet

            var serializedAsset = new SerializedObject(urpAsset);
            var requireDepthProp = serializedAsset.FindProperty("m_RequireDepthTexture");
            if (requireDepthProp == null || !requireDepthProp.boolValue)
                return false;

            var rendererDataListProp = serializedAsset.FindProperty("m_RendererDataList");
            if (rendererDataListProp == null || rendererDataListProp.arraySize == 0)
                return false;

            for (int i = 0; i < rendererDataListProp.arraySize; i++)
            {
                var rendererDataElement = rendererDataListProp.GetArrayElementAtIndex(i);
                var rendererData = rendererDataElement.objectReferenceValue as ScriptableRendererData;
                if (rendererData != null)
                {
                    bool hasFeature = false;
                    foreach (var feature in rendererData.rendererFeatures)
                    {
                        if (feature != null && feature.GetType() == typeof(VolumetricCloudsURP))
                        {
                            hasFeature = true;
                            break;
                        }
                    }

                    if (!hasFeature)
                        return false;
                }
            }

            return true;
        }

        [MenuItem(MenuPath, false, 100)]
        public static void ManualSetup()
        {
            SetupProject(silent: false);
            EditorPrefs.SetBool(SetupPrefsKey, true);
        }

        public static void SetupProject(bool silent)
        {
            int changesCount = 0;

            // 1. Get current URP Asset
            var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urpAsset == null)
            {
                if (!silent)
                {
                    EditorUtility.DisplayDialog(
                        "Weather Plugin Setup",
                        "URP is not active in Graphics Settings! Please ensure you are using Universal Render Pipeline.",
                        "OK");
                }
                return;
            }

            // 2. Enable Depth Texture on URP Asset
            var serializedAsset = new SerializedObject(urpAsset);
            var requireDepthProp = serializedAsset.FindProperty("m_RequireDepthTexture");
            if (requireDepthProp != null && !requireDepthProp.boolValue)
            {
                requireDepthProp.boolValue = true;
                serializedAsset.ApplyModifiedProperties();
                EditorUtility.SetDirty(urpAsset);
                changesCount++;
                Debug.Log("[Weather Plugin Setup] Enabled 'Depth Texture' on active URP Asset.");
            }

            // 3. Find UniversalRendererData
            var rendererDataListProp = serializedAsset.FindProperty("m_RendererDataList");
            if (rendererDataListProp != null && rendererDataListProp.arraySize > 0)
            {
                for (int i = 0; i < rendererDataListProp.arraySize; i++)
                {
                    var rendererDataElement = rendererDataListProp.GetArrayElementAtIndex(i);
                    var rendererData = rendererDataElement.objectReferenceValue as ScriptableRendererData;

                    if (rendererData != null)
                    {
                        changesCount += ConfigureRendererData(rendererData);
                    }
                }
            }

            AssetDatabase.SaveAssets();

            if (!silent)
            {
                EditorUtility.DisplayDialog(
                    "Weather Plugin Setup Complete",
                    $"Setup finished successfully!\n\n" +
                    $"• Depth Texture enabled on URP Pipeline Asset\n" +
                    $"• VolumetricCloudsURP Render Feature verified/added\n\n" +
                    $"Total adjustments made: {changesCount}",
                    "Awesome!");
            }
        }

        private static int ConfigureRendererData(ScriptableRendererData rendererData)
        {
            int changes = 0;
            var serializedRenderer = new SerializedObject(rendererData);

            // Find or add VolumetricCloudsURP feature
            bool hasFeature = false;
            foreach (var feature in rendererData.rendererFeatures)
            {
                if (feature != null && feature.GetType() == typeof(VolumetricCloudsURP))
                {
                    hasFeature = true;
                    // Ensure material reference is valid
                    EnsureFeatureMaterial(feature);
                    break;
                }
            }

            if (!hasFeature)
            {
                var newFeature = ScriptableObject.CreateInstance<VolumetricCloudsURP>();
                newFeature.name = "VolumetricCloudsURP";

                EnsureFeatureMaterial(newFeature);

                AssetDatabase.AddObjectToAsset(newFeature, rendererData);

                var rendererFeaturesProp = serializedRenderer.FindProperty("m_RendererFeatures");
                if (rendererFeaturesProp != null)
                {
                    rendererFeaturesProp.arraySize++;
                    var elem = rendererFeaturesProp.GetArrayElementAtIndex(rendererFeaturesProp.arraySize - 1);
                    elem.objectReferenceValue = newFeature;
                }

                var rendererFeaturesMapProp = serializedRenderer.FindProperty("m_RendererFeatureMap");
                if (rendererFeaturesMapProp != null)
                {
                    rendererFeaturesMapProp.arraySize++;
                    var mapElem = rendererFeaturesMapProp.GetArrayElementAtIndex(rendererFeaturesMapProp.arraySize - 1);
                    mapElem.longValue = (long)newFeature.GetInstanceID();
                }

                serializedRenderer.ApplyModifiedProperties();
                EditorUtility.SetDirty(rendererData);
                changes++;
                Debug.Log($"[Weather Plugin Setup] Added VolumetricCloudsURP feature to '{rendererData.name}'.");
            }

            return changes;
        }

        private static void EnsureFeatureMaterial(ScriptableRendererFeature feature)
        {
            var serializedFeature = new SerializedObject(feature);
            var materialProp = serializedFeature.FindProperty("material");
            if (materialProp != null && materialProp.objectReferenceValue == null)
            {
                Material mat = null;
                string matPath = AssetDatabase.GUIDToAssetPath(VolumetricCloudsMaterialGuid);
                if (!string.IsNullOrEmpty(matPath))
                {
                    mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                }

                if (mat == null)
                {
                    string[] guids = AssetDatabase.FindAssets("t:Material VolumetricClouds");
                    if (guids != null && guids.Length > 0)
                    {
                        string foundPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                        mat = AssetDatabase.LoadAssetAtPath<Material>(foundPath);
                    }
                }

                if (mat != null)
                {
                    materialProp.objectReferenceValue = mat;
                    serializedFeature.ApplyModifiedProperties();
                    EditorUtility.SetDirty(feature);
                }
            }
        }
    }
}
