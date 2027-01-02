using System;
using System.Collections.Generic;
using System.IO;
using Game.Clouds;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    public static class CloudBaseBigStaticBillboardSetup
    {
        private const string PrefabPath = "Assets/Game/Resources/Prefabs/Clouds/ExSmall-Cloud.prefab";

        [MenuItem("Tools/Level Design/Заменить base big статическими билбордами")]
        public static void Build()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                GameObject quadSource = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Mesh quadMesh = quadSource.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.DestroyImmediate(quadSource);

                LODGroup group = root.GetComponent<LODGroup>();
                if (group == null)
                    throw new Exception("В ExSmall-Cloud отсутствует LODGroup.");

                var replacements = new List<GameObject>();
                foreach (Transform lodChild in root.transform)
                {
                    if (!lodChild.name.StartsWith("LOD_"))
                        continue;

                    foreach (Transform child in lodChild)
                    {
                        if (child.name != "base big" || child.GetComponent<ParticleSystem>() == null)
                            continue;

                        GameObject go = child.gameObject;
                        ParticleSystem ps = go.GetComponent<ParticleSystem>();
                        ParticleSystemRenderer psRenderer = go.GetComponent<ParticleSystemRenderer>();
                        Material material = psRenderer != null ? psRenderer.sharedMaterial : null;
                        float size = ps.main.startSize.constant;

                        UnityEngine.Object.DestroyImmediate(ps);
                        if (psRenderer != null)
                            UnityEngine.Object.DestroyImmediate(psRenderer);

                        MeshFilter filter = go.AddComponent<MeshFilter>();
                        filter.sharedMesh = quadMesh;
                        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                        renderer.sharedMaterial = material;
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.receiveShadows = false;

                        Vector3 oldScale = go.transform.localScale;
                        go.transform.localScale = new Vector3(oldScale.x * size, oldScale.y * size, oldScale.z * size);
                        go.AddComponent<WorldUpBillboard>();
                        replacements.Add(go);
                    }
                }

                if (replacements.Count == 0)
                    Debug.LogWarning("[CloudBaseBigStaticBillboardSetup] Эмиттеры base big уже заменены ранее.");

                // Сохраняем пороги, ширины переходов и size пользователя, обновляем только списки Renderer.
                LOD[] oldLods = group.GetLODs();
                var newLods = new LOD[oldLods.Length];
                for (int i = 0; i < oldLods.Length; i++)
                {
                    Transform lodObject = root.transform.Find("LOD_" + i);
                    Renderer[] renderers = lodObject != null
                        ? lodObject.GetComponentsInChildren<Renderer>(true)
                        : Array.Empty<Renderer>();

                    var lod = new LOD
                    {
                        screenRelativeTransitionHeight = oldLods[i].screenRelativeTransitionHeight,
                        fadeTransitionWidth = oldLods[i].fadeTransitionWidth,
                        renderers = renderers
                    };
                    newLods[i] = lod;
                }
                group.SetLODs(newLods);
                EditorUtility.SetDirty(group);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
                if (!success)
                    throw new Exception("Не удалось сохранить ExSmall-Cloud.prefab.");
                AssetDatabase.SaveAssets();
                Debug.Log("[CloudBaseBigStaticBillboardSetup] base big заменён статическими WorldUpBillboard.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

}
