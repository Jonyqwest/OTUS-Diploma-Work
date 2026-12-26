using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using EditorAnimatorController = UnityEditor.Animations.AnimatorController;

namespace Core.Character.Animation.EditorTools
{
    /// <summary>
    /// Добавляет только состояние падения, сохраняя все остальные ручные настройки Animator.
    /// Перемещение персонажа по-прежнему полностью контролируется физикой.
    /// </summary>
    [InitializeOnLoad]
    public static class PrepareSlipLocomotion
    {
        private const string SourcePath = "Assets/Game/Animation/Sweep Fall.fbx";
        private const string CopyPath = "Assets/Game/Animation/SweepFall.anim";
        private const string ControllerPath =
            "Assets/Game/PLUGINS(Diplom)/XR_Character_Contriller/Working files/Core/Character/Animation/HaraLocomotion.controller";
        private const string SessionKey = "HaraSweepFallPreparedV1";

        static PrepareSlipLocomotion()
        {
            EditorApplication.delayCall += PrepareOnce;
        }

        private static void PrepareOnce()
        {
            if (SessionState.GetBool(SessionKey, false))
                return;

            SessionState.SetBool(SessionKey, true);
            Prepare();
        }

        [MenuItem("Tools/Animation/Prepare Sweep Fall")]
        private static void Prepare()
        {
            try
            {
                ModelImporter importer = AssetImporter.GetAtPath(SourcePath) as ModelImporter;
                if (importer == null)
                {
                    Debug.LogError($"[Slip] Не найден ModelImporter: {SourcePath}");
                    return;
                }

                HumanDescription description = importer.humanDescription;
                description.human = new HumanBone[0];
                importer.humanDescription = description;
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.autoGenerateAvatarMappingIfUnspecified = true;
                importer.SaveAndReimport();

                AnimationClip source = FindAnimationClip(SourcePath);
                if (source == null || !source.humanMotion)
                {
                    Debug.LogError($"[Slip] Клип не стал Humanoid. Проверь Avatar: {SourcePath}");
                    return;
                }

                AnimationClip copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(CopyPath);
                if (copy == null)
                {
                    copy = new AnimationClip { name = "SweepFall" };
                    AssetDatabase.CreateAsset(copy, CopyPath);
                }

                EditorUtility.CopySerialized(source, copy);
                copy.name = "SweepFall";
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(copy);
                settings.heightFromFeet = true;
                settings.keepOriginalPositionY = false;
                settings.keepOriginalPositionXZ = true;
                settings.keepOriginalOrientation = true;
                settings.loopTime = false;
                AnimationUtility.SetAnimationClipSettings(copy, settings);
                EditorUtility.SetDirty(copy);

                EditorAnimatorController controller =
                    AssetDatabase.LoadAssetAtPath<EditorAnimatorController>(ControllerPath);
                if (controller == null)
                {
                    Debug.LogError($"[Slip] Не найден контроллер: {ControllerPath}");
                    return;
                }

                AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
                AnimatorState locomotion = FindState(stateMachine, "Locomotion");
                if (locomotion == null)
                {
                    Debug.LogError("[Slip] Не найдено состояние Locomotion.");
                    return;
                }

                AnimatorState fall = FindState(stateMachine, "SweepFall");
                if (fall == null)
                    fall = stateMachine.AddState("SweepFall", new Vector3(850f, 280f, 0f));

                fall.motion = copy;
                fall.speed = 1f;
                fall.writeDefaultValues = true;

                RemoveAnyStateTransitions(stateMachine, fall);
                AnimatorStateTransition enter = stateMachine.AddAnyStateTransition(fall);
                enter.hasExitTime = false;
                enter.hasFixedDuration = true;
                enter.duration = 0.05f;
                enter.offset = 0f;
                enter.interruptionSource = TransitionInterruptionSource.None;
                enter.canTransitionToSelf = false;
                enter.AddCondition(AnimatorConditionMode.If, 0f, "SlipStart");

                RemoveTransitions(fall, locomotion);
                AnimatorStateTransition recover = fall.AddTransition(locomotion);
                recover.hasExitTime = false;
                recover.hasFixedDuration = true;
                recover.duration = 0.15f;
                recover.offset = 0f;
                recover.interruptionSource = TransitionInterruptionSource.None;
                recover.canTransitionToSelf = false;
                recover.AddCondition(AnimatorConditionMode.If, 0f, "SlipRecover");

                EditorUtility.SetDirty(fall);
                EditorUtility.SetDirty(stateMachine);
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
                Debug.Log("[Slip] Sweep Fall подключён к SlipStart и SlipRecover.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static AnimationClip FindAnimationClip(string path)
        {
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview"))
                    return clip;
            }
            return null;
        }

        private static AnimatorState FindState(AnimatorStateMachine stateMachine, string name)
        {
            foreach (ChildAnimatorState child in stateMachine.states)
            {
                if (child.state.name == name)
                    return child.state;
            }
            return null;
        }

        private static void RemoveAnyStateTransitions(AnimatorStateMachine stateMachine, AnimatorState destination)
        {
            foreach (AnimatorStateTransition transition in stateMachine.anyStateTransitions)
            {
                if (transition.destinationState == destination)
                    stateMachine.RemoveAnyStateTransition(transition);
            }
        }

        private static void RemoveTransitions(AnimatorState from, AnimatorState to)
        {
            foreach (AnimatorStateTransition transition in from.transitions)
            {
                if (transition.destinationState == to)
                    from.RemoveTransition(transition);
            }
        }
    }
}
