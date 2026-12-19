using UnityEditor;
using UnityEngine;

namespace Core.Character.Animation.EditorTools
{
    [InitializeOnLoad]
    public static class ConvertNewStandJump
    {
        private const string SessionKey = "Angel.NewStandJump.HumanoidConverted";
        private const string SourcePath = "Assets/Game/Animation/new_StandJump.fbx";
        private const string CopyPath = "Assets/Game/Animation/new_StandJump.anim";

        static ConvertNewStandJump()
        {
            EditorApplication.delayCall += Convert;
        }

        private static void Convert()
        {
            if (SessionState.GetBool(SessionKey, false))
                return;

            AnimationClip source = null;
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(SourcePath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview"))
                {
                    source = clip;
                    break;
                }
            }

            if (source == null)
            {
                Debug.LogError("[NewStandJump] В FBX не найден AnimationClip.");
                return;
            }
            if (!source.humanMotion)
            {
                Debug.LogError("[NewStandJump] FBX ещё не импортирован как Humanoid. Проверь Rig и Avatar.");
                return;
            }

            AnimationClip copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(CopyPath);
            if (copy == null)
            {
                Debug.LogError($"[NewStandJump] Не найдена копия: {CopyPath}");
                return;
            }

            EditorUtility.CopySerialized(source, copy);
            copy.name = "new_StandJump";

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.level = 0f;
            settings.keepOriginalPositionY = false;
            settings.heightFromFeet = true;
            settings.keepOriginalPositionXZ = true;
            settings.keepOriginalOrientation = true;
            AnimationUtility.SetAnimationClipSettings(copy, settings);

            bool raised = false;
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(copy))
            {
                if (binding.propertyName != "RootT.y")
                    continue;

                AnimationCurve curve = AnimationUtility.GetEditorCurve(copy, binding);
                Keyframe[] keys = curve.keys;
                for (int i = 0; i < keys.Length; i++)
                    keys[i].value += 1f;
                curve.keys = keys;
                AnimationUtility.SetEditorCurve(copy, binding, curve);
                raised = true;
                break;
            }

            if (!raised)
            {
                Debug.LogError("[NewStandJump] В Humanoid-клипе не найдена кривая RootT.y.");
                return;
            }

            EditorUtility.SetDirty(copy);
            AssetDatabase.SaveAssets();
            SessionState.SetBool(SessionKey, true);
            Debug.Log("[NewStandJump] Копия обновлена: Humanoid, RootT.y +1, Height Offset 0.");
        }
    }
}
