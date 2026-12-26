using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using EditorAnimatorController = UnityEditor.Animations.AnimatorController;

namespace Core.Character.Animation.EditorTools
{
    /// <summary>
    /// Подключает Mixamo-пригибание к существующему Animator, не пересоздавая
    /// остальные состояния и переходы. Движение по-прежнему задаёт Rigidbody.
    /// </summary>
    [InitializeOnLoad]
    public static class PrepareCrouchLocomotion
    {
        private const string AnimationFolder = "Assets/Game/Animation/";
        private const string ControllerPath =
            "Assets/Game/PLUGINS(Diplom)/XR_Character_Contriller/Working files/Core/Character/Animation/HaraLocomotion.controller";
        private const string SessionKey = "HaraCrouchLocomotionPreparedMatchedStrideV5";
        // Темп, при котором каждый клип проходит около 3.5 м/с: скорость стопы в
        // опоре измерена по самим клипам. Точную подгонку под скорость тела делает
        // параметр LocomotionRate (AvatarAnimationBridge._crouchClipSpeed).
        private const float CrouchForwardPlaybackSpeed = 1f;
        private const float CrouchBackPlaybackSpeed = 1.9f;
        private const float CrouchLeftPlaybackSpeed = 2.1f;
        private const float CrouchRightPlaybackSpeed = 2.5f;
        private const float CrouchIdlePlaybackSpeed = 1.5f;
        private const string StateName = "CrouchLocomotion";

        static PrepareCrouchLocomotion()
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

        [MenuItem("Tools/Animation/Prepare Crouch Locomotion")]
        private static void Prepare()
        {
            try
            {
                AnimationClip idle = PrepareClip("Crouch Idle.fbx", "CrouchIdle.anim", "CrouchIdle");
                AnimationClip walk = PrepareClip("Sneak Walk.fbx", "SneakWalk.anim", "SneakWalk");
                AnimationClip left = PrepareClip(
                    "Crouched Sneaking Left.fbx", "CrouchLeft.anim", "CrouchLeft", 60f);
                AnimationClip right = PrepareClip(
                    "Crouched Sneaking Right.fbx", "CrouchRight.anim", "CrouchRight");
                AnimationClip back = PrepareClip(
                    "Crouch Walk Back.fbx", "CrouchBack.anim", "CrouchBack", -70f);
                if (idle == null || walk == null || left == null || right == null || back == null)
                    return;

                EditorAnimatorController controller =
                    AssetDatabase.LoadAssetAtPath<EditorAnimatorController>(ControllerPath);
                if (controller == null)
                {
                    Debug.LogError($"[CrouchLocomotion] Не найден контроллер: {ControllerPath}");
                    return;
                }

                EnsureInt(controller, "LocomotionMode");
                AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
                AnimatorState locomotion = FindState(stateMachine, "Locomotion");
                AnimatorState flight = FindState(stateMachine, "Flight");
                if (locomotion == null || flight == null)
                {
                    Debug.LogError("[CrouchLocomotion] Не найдены состояния Locomotion или Flight.");
                    return;
                }

                AnimatorState crouch = FindState(stateMachine, StateName);
                if (crouch == null)
                    crouch = stateMachine.AddState(StateName, new Vector3(420f, -310f, 0f));

                BlendTree tree = crouch.motion as BlendTree;
                if (tree == null || tree.name != "CrouchBlend")
                {
                    tree = new BlendTree
                    {
                        name = "CrouchBlend",
                        blendType = BlendTreeType.FreeformCartesian2D,
                        useAutomaticThresholds = false
                    };
                    AssetDatabase.AddObjectToAsset(tree, controller);
                    crouch.motion = tree;
                }

                tree.blendType = BlendTreeType.FreeformCartesian2D;
                // Свои параметры, а не MoveX/MoveZ бега: во время перехода обе смеси
                // видны сразу, и общий параметр мгновенно менял позу уходящей.
                EnsureFloat(controller, "CrouchX");
                EnsureFloat(controller, "CrouchZ");
                tree.blendParameter = "CrouchX";
                tree.blendParameterY = "CrouchZ";
                tree.useAutomaticThresholds = false;
                // cycleOffset ставит левую ногу всех клипов в одну фазу: иначе
                // на диагоналях смешиваются противоположные шаги.
                tree.children = new[]
                {
                    new ChildMotion { motion = idle, position = Vector2.zero, timeScale = CrouchIdlePlaybackSpeed },
                    new ChildMotion { motion = walk, position = new Vector2(0f, 2f), timeScale = CrouchForwardPlaybackSpeed, cycleOffset = 0.30f },
                    new ChildMotion { motion = back, position = new Vector2(0f, -2f), timeScale = CrouchBackPlaybackSpeed, cycleOffset = 0.77f },
                    new ChildMotion { motion = left, position = new Vector2(-2f, 0f), timeScale = CrouchLeftPlaybackSpeed, cycleOffset = 0.81f },
                    new ChildMotion { motion = right, position = new Vector2(2f, 0f), timeScale = CrouchRightPlaybackSpeed, cycleOffset = 0.72f }
                };
                crouch.speed = 1f;
                crouch.writeDefaultValues = true;

                RemoveCrouchTransitions(locomotion, crouch);
                RemoveCrouchTransitions(crouch, locomotion);
                RemoveCrouchTransitions(crouch, flight);
                RemoveCrouchAnyStateTransitions(stateMachine, crouch);

                AnimatorStateTransition enter = stateMachine.AddAnyStateTransition(crouch);
                enter.AddCondition(AnimatorConditionMode.Equals, 1f, "LocomotionMode");
                ConfigureTransition(enter, 0.15f);

                AnimatorStateTransition toFlight = crouch.AddTransition(flight);
                toFlight.AddCondition(AnimatorConditionMode.If, 0f, "IsFlying");
                ConfigureTransition(toFlight, 0.15f);

                AnimatorStateTransition airborne = crouch.AddTransition(locomotion);
                airborne.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
                ConfigureTransition(airborne, 0.08f);

                AnimatorStateTransition stand = crouch.AddTransition(locomotion);
                stand.AddCondition(AnimatorConditionMode.Equals, 0f, "LocomotionMode");
                ConfigureTransition(stand, 0.15f);

                // Фоновый Locomotion не должен перебивать особые режимы из Any State.
                foreach (AnimatorStateTransition transition in stateMachine.anyStateTransitions)
                {
                    if (transition.destinationState != locomotion)
                        continue;

                    if (!Array.Exists(transition.conditions,
                        condition => condition.parameter == "LocomotionMode"))
                    {
                        transition.AddCondition(AnimatorConditionMode.Equals, 0f, "LocomotionMode");
                        EditorUtility.SetDirty(transition);
                    }
                }

                EditorUtility.SetDirty(tree);
                EditorUtility.SetDirty(crouch);
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
                Debug.Log("[CrouchLocomotion] Crouch Idle и Sneak Walk подключены к режиму ходьбы.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static AnimationClip PrepareClip(
            string sourceName, string copyName, string clipName, float orientationOffsetY = -45f)
        {
            string sourcePath = AnimationFolder + sourceName;
            string copyPath = AnimationFolder + copyName;
            ModelImporter importer = AssetImporter.GetAtPath(sourcePath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[CrouchLocomotion] Не найден ModelImporter: {sourcePath}");
                return null;
            }

            bool importChanged = false;
            if (importer.animationType != ModelImporterAnimationType.Human ||
                importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importChanged = true;
            }

            ModelImporterClipAnimation[] importedClips = importer.defaultClipAnimations;
            if (importedClips != null && importedClips.Length > 0 && !importedClips[0].loopTime)
            {
                importedClips[0].loopTime = true;
                importer.clipAnimations = importedClips;
                importChanged = true;
            }

            if (importChanged)
                importer.SaveAndReimport();

            AnimationClip source = FindAnimationClip(sourcePath);
            if (source == null || !source.humanMotion)
            {
                Debug.LogError($"[CrouchLocomotion] Клип не стал Humanoid. Проверь Avatar: {sourcePath}");
                return null;
            }

            AnimationClip copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(copyPath);
            if (copy == null)
            {
                copy = new AnimationClip { name = clipName };
                AssetDatabase.CreateAsset(copy, copyPath);
                EditorUtility.CopySerialized(source, copy);
                copy.name = clipName;
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.level = -0.1f;
            settings.keepOriginalPositionY = false;
            settings.heightFromFeet = true;
            settings.loopBlendPositionXZ = true;
            settings.keepOriginalPositionXZ = false;
            settings.loopBlendOrientation = true;
            settings.keepOriginalOrientation = false;
            settings.orientationOffsetY = orientationOffsetY;
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            CenterHorizontalRoot(copy);
            EditorUtility.SetDirty(copy);
            return copy;
        }

        private static void CenterHorizontalRoot(AnimationClip clip)
        {
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.propertyName != "RootT.x" && binding.propertyName != "RootT.z")
                    continue;

                AnimationCurve centered = new AnimationCurve(
                    new Keyframe(0f, 0f),
                    new Keyframe(Mathf.Max(0.01f, clip.length), 0f));
                AnimationUtility.SetEditorCurve(clip, binding, centered);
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

        private static void EnsureFloat(EditorAnimatorController controller, string name)
        {
            if (!Array.Exists(controller.parameters, parameter => parameter.name == name))
                controller.AddParameter(name, AnimatorControllerParameterType.Float);
        }

        private static void EnsureInt(EditorAnimatorController controller, string name)
        {
            if (!Array.Exists(controller.parameters, parameter => parameter.name == name))
                controller.AddParameter(name, AnimatorControllerParameterType.Int);
        }

        private static void ConfigureTransition(AnimatorStateTransition transition, float duration)
        {
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = duration;
            transition.offset = 0f;
            transition.interruptionSource = TransitionInterruptionSource.None;
            transition.canTransitionToSelf = false;
        }

        private static void RemoveCrouchTransitions(AnimatorState from, AnimatorState to)
        {
            foreach (AnimatorStateTransition transition in from.transitions)
            {
                if (transition.destinationState == to)
                    from.RemoveTransition(transition);
            }
        }

        private static void RemoveCrouchAnyStateTransitions(
            AnimatorStateMachine stateMachine,
            AnimatorState crouch)
        {
            foreach (AnimatorStateTransition transition in stateMachine.anyStateTransitions)
            {
                if (transition.destinationState == crouch)
                    stateMachine.RemoveAnyStateTransition(transition);
            }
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
    }
}
