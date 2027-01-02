using System;
using System.IO;
using Game.Clouds;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    public static class CloudParticleLodSetup
    {
        private const string PrefabPath = "Assets/Game/Resources/Prefabs/Clouds/ExSmall-Cloud.prefab";

        [MenuItem("Tools/Level Design/Настроить LOD облака ExSmall-Cloud")]
        public static void Build()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                LODGroup group = root.GetComponent<LODGroup>();
                if (group == null)
                    group = root.AddComponent<LODGroup>();

                float[] thresholds = { 0.5f, 0.25f, 0.08f, 0.01f };
                var levels = new LOD[thresholds.Length];
                for (int i = 0; i < thresholds.Length; i++)
                {
                    Transform lodObject = root.transform.Find("LOD_" + i);
                    if (lodObject == null)
                        throw new Exception("В ExSmall-Cloud не найден объект LOD_" + i);

                    ParticleSystemRenderer[] renderers =
                        lodObject.GetComponentsInChildren<ParticleSystemRenderer>(true);
                    if (renderers.Length == 0)
                        throw new Exception("В LOD_" + i + " нет ParticleSystemRenderer.");

                    foreach (ParticleSystemRenderer renderer in renderers)
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.receiveShadows = false;
                    }
                    levels[i] = new LOD(thresholds[i], renderers);
                }

                group.SetLODs(levels);
                group.fadeMode = LODFadeMode.None;
                group.animateCrossFading = false;
                group.enabled = true;

                // Размер LODGroup нужен для правильного пересчёта screenRelativeTransitionHeight.
                // Берём максимальный линейный размер мира объекта, включая разброс частиц.
                Bounds combined = new Bounds(root.transform.position, Vector3.one);
                bool boundsInitialized = false;
                foreach (LOD level in levels)
                {
                    foreach (Renderer renderer in level.renderers)
                    {
                        if (renderer == null) continue;
                        if (!boundsInitialized)
                        {
                            combined = renderer.bounds;
                            boundsInitialized = true;
                        }
                        else
                        {
                            combined.Encapsulate(renderer.bounds);
                        }
                    }
                }
                // Для несимулируемых систем в Prefab Mode renderer.bounds может быть нулевым.
                // Используем расчёт по физическому размеру эмиттера и частиц.
                float estimatedSize = 4.5f;
                foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
                {
                    float particleSize = ps.main.startSize.constant;
                    float shapeRadius = ps.shape.radius;
                    estimatedSize = Mathf.Max(estimatedSize, particleSize + shapeRadius * 2f + 1f);
                }
                group.size = estimatedSize;

                ParticleLodCpuSaver cpuSaver = root.GetComponent<ParticleLodCpuSaver>();
                if (cpuSaver == null)
                    cpuSaver = root.AddComponent<ParticleLodCpuSaver>();

                var serialized = new SerializedObject(cpuSaver);
                serialized.FindProperty("lodGroup").objectReferenceValue = group;
                SerializedProperty multipliers = serialized.FindProperty("emissionMultipliers");
                float[] values = { 1f, 0.65f, 0.4f, 0.2f };
                multipliers.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++)
                    multipliers.GetArrayElementAtIndex(i).floatValue = values[i];
                serialized.ApplyModifiedPropertiesWithoutUndo();

                EditorUtility.SetDirty(group);
                EditorUtility.SetDirty(cpuSaver);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
                if (!success)
                    throw new Exception("Не удалось сохранить ExSmall-Cloud.prefab.");
                AssetDatabase.SaveAssets();
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

}
