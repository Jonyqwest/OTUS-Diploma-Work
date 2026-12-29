using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    public static class CloudIslandCloudBuilder
    {
        private const string PrefabPath = "Assets/Game/Resources/Prefabs/Decore/Cloud_Island-small.prefab";
        private const string MaterialPath = "Assets/Game/Resources/Materials/Cloud_Island_SoftPuff.mat";
        private const string SmokeTexturePath = "Assets/Plugins/Zenject/OptionalExtras/SampleGame1 (Beginner)/Media/Imported/Textures/SmokeB.psd";

        [MenuItem("Tools/Level Design/Пересобрать облако Cloud_Island-small")]
        public static void Build()
        {
            Material cloudMaterial = GetOrCreateMaterial();
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Transform existingTop = root.transform.Find("Top_Floor");
                Transform top;
                if (existingTop == null)
                {
                    Vector3 originalScale = root.transform.localScale;
                    MeshFilter oldFilter = root.GetComponent<MeshFilter>();
                    MeshRenderer oldRenderer = root.GetComponent<MeshRenderer>();
                    BoxCollider oldCollider = root.GetComponent<BoxCollider>();

                    GameObject topObject = new GameObject("Top_Floor");
                    top = topObject.transform;
                    top.SetParent(root.transform, false);
                    top.localPosition = Vector3.zero;
                    top.localRotation = Quaternion.identity;
                    top.localScale = originalScale;
                    topObject.layer = root.layer;

                    if (oldFilter != null)
                    {
                        Mesh mesh = oldFilter.sharedMesh;
                        MeshFilter newFilter = topObject.AddComponent<MeshFilter>();
                        newFilter.sharedMesh = mesh;
                    }

                    if (oldRenderer != null)
                    {
                        MeshRenderer newRenderer = topObject.AddComponent<MeshRenderer>();
                        newRenderer.sharedMaterials = oldRenderer.sharedMaterials;
                        newRenderer.shadowCastingMode = oldRenderer.shadowCastingMode;
                        newRenderer.receiveShadows = oldRenderer.receiveShadows;
                    }

                    if (oldCollider != null)
                    {
                        Vector3 size = oldCollider.size;
                        Vector3 center = oldCollider.center;
                        PhysicsMaterial physicsMaterial = oldCollider.material;
                        bool isTrigger = oldCollider.isTrigger;
                        BoxCollider newCollider = topObject.AddComponent<BoxCollider>();
                        newCollider.size = size;
                        newCollider.center = center;
                        newCollider.isTrigger = isTrigger;
                        if (physicsMaterial != null)
                            newCollider.material = physicsMaterial;
                    }

                    if (oldFilter != null) UnityEngine.Object.DestroyImmediate(oldFilter);
                    if (oldRenderer != null) UnityEngine.Object.DestroyImmediate(oldRenderer);
                    if (oldCollider != null) UnityEngine.Object.DestroyImmediate(oldCollider);
                    root.transform.localScale = Vector3.one;
                }
                else
                {
                    top = existingTop;
                }

                Transform oldCloud = root.transform.Find("Cloud_Base");
                if (oldCloud != null)
                    UnityEngine.Object.DestroyImmediate(oldCloud.gameObject);

                GameObject cloudRoot = new GameObject("Cloud_Base");
                cloudRoot.transform.SetParent(root.transform, false);
                cloudRoot.transform.localPosition = new Vector3(0f, -5.5f, 0f);
                cloudRoot.transform.localRotation = Quaternion.identity;
                cloudRoot.transform.localScale = Vector3.one;
                cloudRoot.layer = root.layer;

                CreateLayer(
                    cloudRoot.transform, "01_Core", cloudMaterial,
                    localPosition: new Vector3(0f, 0.4f, 0f),
                    shapeScale: new Vector3(25f, 5.5f, 25f),
                    emission: 2.3f, maxParticles: 95,
                    lifetimeMin: 28f, lifetimeMax: 40f,
                    sizeMin: 7.5f, sizeMax: 11.5f,
                    alpha: 0.30f,
                    colorA: new Color(0.86f, 0.90f, 0.96f, 1f),
                    colorB: new Color(1f, 0.99f, 0.97f, 1f),
                    sortingOrder: -2, randomSeed: 12041);

                CreateLayer(
                    cloudRoot.transform, "02_Volume", cloudMaterial,
                    localPosition: new Vector3(0f, -0.4f, 0f),
                    shapeScale: new Vector3(30f, 6f, 30f),
                    emission: 2.8f, maxParticles: 115,
                    lifetimeMin: 26f, lifetimeMax: 38f,
                    sizeMin: 6.5f, sizeMax: 10f,
                    alpha: 0.25f,
                    colorA: new Color(0.91f, 0.94f, 0.99f, 1f),
                    colorB: new Color(1f, 1f, 1f, 1f),
                    sortingOrder: -1, randomSeed: 29073);

                CreateLayer(
                    cloudRoot.transform, "03_OuterBillows", cloudMaterial,
                    localPosition: new Vector3(0f, -1.1f, 0f),
                    shapeScale: new Vector3(34f, 5.5f, 34f),
                    emission: 1.9f, maxParticles: 90,
                    lifetimeMin: 30f, lifetimeMax: 42f,
                    sizeMin: 8f, sizeMax: 12.5f,
                    alpha: 0.20f,
                    colorA: new Color(0.92f, 0.95f, 1f, 1f),
                    colorB: new Color(1f, 0.99f, 0.98f, 1f),
                    sortingOrder: 0, randomSeed: 68119);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
                if (!success)
                    throw new Exception("PrefabUtility.SaveAsPrefabAsset вернул false.");

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[CloudIslandCloudBuilder] Облако создано: 3 плавных объёмных слоя.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Material GetOrCreateMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
                throw new Exception("Не найден шейдер Universal Render Pipeline/Particles/Unlit.");

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(SmokeTexturePath);
            if (texture == null)
                throw new Exception("Не найдена текстура SmokeB.psd для облачных частиц.");

            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.shader = shader;
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_AlphaClip", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_ColorMode", 0f);
            material.SetFloat("_SoftParticlesEnabled", 0f);
            material.SetFloat("_CameraFadingEnabled", 0f);
            material.SetFloat("_DistortionEnabled", 0f);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_SOFTPARTICLES_ON");
            material.DisableKeyword("_FADING_ON");
            material.DisableKeyword("_DISTORTION_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void CreateLayer(
            Transform parent, string name, Material material,
            Vector3 localPosition, Vector3 shapeScale,
            float emission, int maxParticles,
            float lifetimeMin, float lifetimeMax,
            float sizeMin, float sizeMax, float alpha,
            Color colorA, Color colorB, int sortingOrder, int randomSeed)
        {
            GameObject layerObject = new GameObject(name);
            layerObject.transform.SetParent(parent, false);
            layerObject.transform.localPosition = localPosition;
            layerObject.transform.localRotation = Quaternion.identity;
            layerObject.transform.localScale = Vector3.one;

            ParticleSystem system = layerObject.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.duration = 30f;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.simulationSpeed = 1f;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.maxParticles = maxParticles;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetimeMin, lifetimeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.015f, 0.06f);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);

            ParticleSystem.EmissionModule emissionModule = system.emission;
            emissionModule.enabled = true;
            emissionModule.rateOverTime = emission;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1f;
            shape.scale = shapeScale;
            shape.position = Vector3.zero;
            shape.randomDirectionAmount = 0f;

            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            Gradient alphaGradient = new Gradient();
            alphaGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(alpha, 0.20f),
                    new GradientAlphaKey(alpha * 0.94f, 0.78f),
                    new GradientAlphaKey(0f, 1f)
                });
            color.color = new ParticleSystem.MinMaxGradient(alphaGradient);

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.62f, 0f, 1.6f),
                new Keyframe(0.28f, 0.98f, 0.3f, 0.1f),
                new Keyframe(0.78f, 1.06f, 0f, 0f),
                new Keyframe(1f, 1.12f, 0.2f, 0f));
            size.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(Mathf.Deg2Rad * -1.6f, Mathf.Deg2Rad * 1.6f);

            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            noise.frequency = 0.075f;
            noise.scrollSpeed = new ParticleSystem.MinMaxCurve(0.012f, 0.025f);
            noise.damping = true;
            noise.octaveCount = 2;
            noise.octaveMultiplier = 0.45f;
            noise.octaveScale = 1.6f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            ParticleSystemRenderer renderer = layerObject.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.material = material;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.sortingOrder = sortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enableGPUInstancing = true;

            system.useAutoRandomSeed = false;
            system.randomSeed = (uint)randomSeed;
            system.Play();
        }
    }

}
