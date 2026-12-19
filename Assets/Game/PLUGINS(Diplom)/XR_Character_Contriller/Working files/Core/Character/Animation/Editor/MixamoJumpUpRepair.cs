using UnityEditor;
using UnityEngine;

namespace Core.Character.Animation.EditorTools
{
    public static class MixamoJumpUpRepair
    {
        private const string ClipPath = "Assets/Game/Animation/Standing Jumping Up.fbx";

        [MenuItem("Tools/Animation/Repair Mixamo Jump Up")]
        public static void Repair()
        {
            ModelImporter importer = AssetImporter.GetAtPath(ClipPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[JumpRepair] ModelImporter not found: " + ClipPath);
                return;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.autoGenerateAvatarMappingIfUnspecified = true;

            ModelImporterClipAnimation clip = new ModelImporterClipAnimation
            {
                name = "JumpUp",
                takeName = "mixamo.com",
                firstFrame = 1f,
                lastFrame = 10f,
                loopTime = false,
                loop = false,
                heightFromFeet = true,
                keepOriginalPositionY = false,
                heightOffset = 1f,
                keepOriginalOrientation = true,
                keepOriginalPositionXZ = true
            };
            importer.clipAnimations = new[] { clip };
            importer.SaveAndReimport();

            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(ClipPath);
            foreach (Object asset in assets)
            {
                if (asset is AnimationClip animation && !animation.name.StartsWith("__preview__"))
                    Debug.Log($"[JumpRepair] clip={animation.name} length={animation.length:F3}s frameRate={animation.frameRate:F1} humanMotion={animation.humanMotion}");
                if (asset is Avatar avatar)
                    Debug.Log($"[JumpRepair] avatar={avatar.name} valid={avatar.isValid} human={avatar.isHuman}");
            }
        }
    }
}
