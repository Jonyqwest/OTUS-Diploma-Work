using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using EditorAnimatorController = UnityEditor.Animations.AnimatorController;

namespace Core.Character.Animation.EditorTools
{
    /// <summary>
    /// Добавляет видимые состояния края, не пересоздавая остальной Animator.
    /// Используются отдельные Humanoid-клипы виса, смещений и подъёма.
    /// </summary>
    [InitializeOnLoad]
    public static class PrepareLedgeGrabLocomotion
    {
        private const string HangSourcePath = "Assets/Game/Animation/Hanging Idle.fbx";
        private const string ShimmyLeftSourcePath = "Assets/Game/Animation/Braced Hang Shimmy left.fbx";
        private const string ShimmyRightSourcePath = "Assets/Game/Animation/Braced Hang Shimmy right.fbx";
        private const string ClimbSourcePath = "Assets/Game/Animation/Climbing up.fbx";
        private const string HangClipPath = "Assets/Game/Animation/LedgeHang.anim";
        private const string ShimmyLeftClipPath = "Assets/Game/Animation/LedgeShimmyLeft.anim";
        private const string ShimmyRightClipPath = "Assets/Game/Animation/LedgeShimmyRight.anim";
        private const string ClimbClipPath = "Assets/Game/Animation/LedgeClimb.anim";
        private const string ControllerPath =
            "Assets/Game/PLUGINS(Diplom)/XR_Character_Contriller/Working files/Core/Character/Animation/HaraLocomotion.controller";
        private const string SessionKey = "HaraLedgeGrabPreparedV2";

        static PrepareLedgeGrabLocomotion()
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

        [MenuItem("Tools/Animation/Prepare Ledge Grab")]
        public static void Prepare()
        {
            try
            {
                AnimationClip hangClip = PrepareClip(
                    HangSourcePath, HangClipPath, "LedgeHang", true);
                AnimationClip shimmyLeftClip = PrepareClip(
                    ShimmyLeftSourcePath, ShimmyLeftClipPath, "LedgeShimmyLeft", true);
                AnimationClip shimmyRightClip = PrepareClip(
                    ShimmyRightSourcePath, ShimmyRightClipPath, "LedgeShimmyRight", true);
                AnimationClip climbClip = PrepareClip(
                    ClimbSourcePath, ClimbClipPath, "LedgeClimb", false);
                if (hangClip == null || shimmyLeftClip == null ||
                    shimmyRightClip == null || climbClip == null)
                    return;

                EditorAnimatorController controller =
                    AssetDatabase.LoadAssetAtPath<EditorAnimatorController>(ControllerPath);
                if (controller == null)
                {
                    Debug.LogError($"[Ledge] Не найден контроллер: {ControllerPath}");
                    return;
                }

                EnsureParameter(controller, "IsLedgeHanging", AnimatorControllerParameterType.Bool);
                EnsureParameter(controller, "IsLedgeClimbing", AnimatorControllerParameterType.Bool);
                EnsureParameter(controller, "LedgeMove", AnimatorControllerParameterType.Float);

                AnimatorStateMachine machine = controller.layers[0].stateMachine;
                AnimatorState locomotion = FindState(machine, "Locomotion");
                AnimatorState jumpAir = FindState(machine, "JumpAir");
                if (locomotion == null)
                {
                    Debug.LogError("[Ledge] Не найдено состояние Locomotion.");
                    return;
                }
                AnimatorState air = jumpAir != null ? jumpAir : locomotion;

                AnimatorState hang = EnsureState(machine, "LedgeHang", new Vector3(1080f, 40f));
                hang.motion = hangClip;
                hang.speed = 1f;
                hang.writeDefaultValues = true;

                AnimatorState left = EnsureState(machine, "LedgeShimmyLeft", new Vector3(1080f, 150f));
                left.motion = shimmyLeftClip;
                left.speed = 1f;
                left.mirror = false;
                left.writeDefaultValues = true;

                AnimatorState right = EnsureState(machine, "LedgeShimmyRight", new Vector3(1080f, 260f));
                right.motion = shimmyRightClip;
                right.speed = 1f;
                right.mirror = false;
                right.writeDefaultValues = true;

                AnimatorState climb = EnsureState(machine, "LedgeClimb", new Vector3(1080f, -100f));
                climb.motion = climbClip;
                // По умолчанию физический подъём длится 1 с: проигрываем весь новый
                // клип ровно за это время, независимо от его исходной длительности.
                climb.speed = climbClip.length > 0.001f ? climbClip.length : 1f;
                climb.writeDefaultValues = true;

                RemoveAnyTransitions(machine, hang);
                RemoveAnyTransitions(machine, left);
                RemoveAnyTransitions(machine, right);
                RemoveAnyTransitions(machine, climb);

                AnimatorStateTransition climbEnter = AddAny(machine, climb, 0.12f);
                climbEnter.AddCondition(AnimatorConditionMode.If, 0f, "IsLedgeClimbing");

                AnimatorStateTransition hangEnter = AddAny(machine, hang, 0.1f);
                hangEnter.offset = 0f;
                hangEnter.AddCondition(AnimatorConditionMode.If, 0f, "IsLedgeHanging");
                hangEnter.AddCondition(AnimatorConditionMode.Greater, -0.1f, "LedgeMove");
                hangEnter.AddCondition(AnimatorConditionMode.Less, 0.1f, "LedgeMove");

                AnimatorStateTransition leftEnter = AddAny(machine, left, 0.1f);
                leftEnter.AddCondition(AnimatorConditionMode.If, 0f, "IsLedgeHanging");
                leftEnter.AddCondition(AnimatorConditionMode.Less, -0.1f, "LedgeMove");

                AnimatorStateTransition rightEnter = AddAny(machine, right, 0.1f);
                rightEnter.AddCondition(AnimatorConditionMode.If, 0f, "IsLedgeHanging");
                rightEnter.AddCondition(AnimatorConditionMode.Greater, 0.1f, "LedgeMove");

                foreach (AnimatorState state in new[] { hang, left, right })
                {
                    RemoveTransitions(state, air);
                    RemoveTransitions(state, locomotion);
                    AnimatorStateTransition fall = state.AddTransition(air);
                    ConfigureTransition(fall, 0.15f);
                    fall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsLedgeHanging");
                    fall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsLedgeClimbing");
                    fall.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");

                    if (air != locomotion)
                    {
                        AnimatorStateTransition stand = state.AddTransition(locomotion);
                        ConfigureTransition(stand, 0.15f);
                        stand.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsLedgeHanging");
                        stand.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsLedgeClimbing");
                        stand.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
                    }
                }

                RemoveTransitions(climb, locomotion);
                AnimatorStateTransition climbed = climb.AddTransition(locomotion);
                ConfigureTransition(climbed, 0.15f);
                climbed.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsLedgeClimbing");

                EditorUtility.SetDirty(hang);
                EditorUtility.SetDirty(left);
                EditorUtility.SetDirty(right);
                EditorUtility.SetDirty(climb);
                EditorUtility.SetDirty(machine);
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
                Debug.Log("[Ledge] Подключены Hanging Idle, оба Braced Hang Shimmy и Climbing up.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static AnimationClip PrepareClip(
            string sourcePath, string copyPath, string clipName, bool loop)
        {
            ModelImporter importer = AssetImporter.GetAtPath(sourcePath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[Ledge] Не найден ModelImporter: {sourcePath}");
                return null;
            }

            AnimationClip source = FindAnimationClip(sourcePath);
            if (source == null || !source.humanMotion)
            {
                HumanDescription description = importer.humanDescription;
                description.human = new HumanBone[0];
                importer.humanDescription = description;
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.autoGenerateAvatarMappingIfUnspecified = true;
                importer.SaveAndReimport();
                source = FindAnimationClip(sourcePath);
            }
            if (source == null || !source.humanMotion)
            {
                Debug.LogError($"[Ledge] Клип не стал Humanoid: {sourcePath}");
                return null;
            }

            AnimationClip copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(copyPath);
            if (copy == null)
            {
                copy = new AnimationClip { name = clipName };
                AssetDatabase.CreateAsset(copy, copyPath);
            }
            EditorUtility.CopySerialized(source, copy);
            copy.name = clipName;

            // Траектория задаётся LedgeGrabModule, поэтому движение корня клипа
            // запекаем в позу и не переносим на физический драйвер вторично.
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.heightFromFeet = false;
            settings.keepOriginalPositionY = true;
            settings.loopBlendPositionY = true;
            settings.keepOriginalPositionXZ = true;
            settings.loopBlendPositionXZ = true;
            settings.keepOriginalOrientation = true;
            settings.loopBlendOrientation = true;
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            EditorUtility.SetDirty(copy);
            return copy;
        }

        private static AnimatorState EnsureState(AnimatorStateMachine machine, string name, Vector3 position)
        {
            return FindState(machine, name) ?? machine.AddState(name, position);
        }

        private static AnimatorStateTransition AddAny(
            AnimatorStateMachine machine, AnimatorState destination, float duration)
        {
            AnimatorStateTransition transition = machine.AddAnyStateTransition(destination);
            ConfigureTransition(transition, duration);
            transition.canTransitionToSelf = false;
            return transition;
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

        private static void EnsureParameter(
            EditorAnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            if (!Array.Exists(controller.parameters, parameter => parameter.name == name))
                controller.AddParameter(name, type);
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

        private static AnimatorState FindState(AnimatorStateMachine machine, string name)
        {
            foreach (ChildAnimatorState child in machine.states)
            {
                if (child.state.name == name)
                    return child.state;
            }
            return null;
        }

        private static void RemoveAnyTransitions(AnimatorStateMachine machine, AnimatorState destination)
        {
            foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
            {
                if (transition.destinationState == destination)
                    machine.RemoveAnyStateTransition(transition);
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
