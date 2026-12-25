using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using EditorAnimatorController = UnityEditor.Animations.AnimatorController;

namespace Core.Character.Animation.EditorTools
{
    /// <summary>
    /// Подключает старт прыжка на скорости, не пересоздавая остальной Animator.
    /// Перемещение и высота по-прежнему задаются Rigidbody, не Root Motion.
    /// </summary>
    [InitializeOnLoad]
    public static class PrepareJumpOverLocomotion
    {
        private const string SourcePath = "Assets/Game/Animation/Jump Over!.fbx";
        private const string CopyPath = "Assets/Game/Animation/JumpOverStart.anim";
        private const string ControllerPath =
            "Assets/Game/PLUGINS(Diplom)/XR_Character_Contriller/Working files/Core/Character/Animation/HaraLocomotion.controller";
        private const string SessionKey = "HaraJumpOverStartPreparedV1";

        static PrepareJumpOverLocomotion()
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

        [MenuItem("Tools/Animation/Prepare Jump Over Locomotion")]
        private static void Prepare()
        {
            try
            {
                AnimationClip start = PrepareStartClip();
                if (start == null)
                    return;

                EditorAnimatorController controller =
                    AssetDatabase.LoadAssetAtPath<EditorAnimatorController>(ControllerPath);
                if (controller == null)
                {
                    Debug.LogError($"[JumpOver] Не найден контроллер: {ControllerPath}");
                    return;
                }

                AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
                AnimatorState jump = FindState(stateMachine, "JumpStart");
                AnimatorState flight = FindState(stateMachine, "Flight");
                if (jump == null || flight == null)
                {
                    Debug.LogError("[JumpOver] Не найдены состояния JumpStart или Flight.");
                    return;
                }

                AnimatorState startState = FindState(stateMachine, "JumpOverStart");
                if (startState == null)
                    startState = stateMachine.AddState("JumpOverStart", new Vector3(420f, 120f, 0f));

                startState.motion = start;
                startState.speed = 1f;
                startState.writeDefaultValues = true;

                RemoveTransitions(startState, jump);
                RemoveTransitions(startState, flight);

                // Пока отдельной середины нет, продолжаем текущей воздушной анимацией.
                AnimatorStateTransition airborne = startState.AddTransition(jump);
                airborne.hasExitTime = true;
                airborne.exitTime = 0.95f;
                airborne.hasFixedDuration = true;
                airborne.duration = 0.08f;
                airborne.offset = 0f;
                airborne.interruptionSource = TransitionInterruptionSource.None;

                AnimatorStateTransition toFlight = startState.AddTransition(flight);
                toFlight.hasExitTime = false;
                toFlight.hasFixedDuration = true;
                toFlight.duration = 0f;
                toFlight.interruptionSource = TransitionInterruptionSource.None;
                toFlight.AddCondition(AnimatorConditionMode.If, 0f, "IsFlying");

                EditorUtility.SetDirty(startState);
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
                Debug.Log("[JumpOver] Старт прыжка на скорости подключён. Середина и завершение будут добавлены отдельными клипами.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static AnimationClip PrepareStartClip()
        {
            ModelImporter importer = AssetImporter.GetAtPath(SourcePath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[JumpOver] Не найден ModelImporter: {SourcePath}");
                return null;
            }

            // Этот Mixamo-риг использует префикс mixamorig6. Автоматический
            // маппинг не полагаем на угадывание таких имён: фиксируем кости явно.
            HumanDescription description = importer.humanDescription;
            description.human = CreateHumanMap();
            importer.humanDescription = description;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.autoGenerateAvatarMappingIfUnspecified = false;
            importer.SaveAndReimport();

            AnimationClip source = FindAnimationClip(SourcePath);
            if (source == null || !source.humanMotion)
            {
                Debug.LogError($"[JumpOver] Клип не стал Humanoid. Проверь Avatar: {SourcePath}");
                return null;
            }

            AnimationClip copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(CopyPath);
            if (copy == null)
            {
                copy = new AnimationClip { name = "JumpOverStart" };
                AssetDatabase.CreateAsset(copy, CopyPath);
            }

            EditorUtility.CopySerialized(source, copy);
            copy.name = "JumpOverStart";

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.level = -0.1f;
            settings.keepOriginalPositionY = false;
            settings.heightFromFeet = true;
            settings.keepOriginalPositionXZ = false;
            settings.keepOriginalOrientation = true;
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            CenterHorizontalRoot(copy);
            CorrectLegPose(copy);

            EditorUtility.SetDirty(copy);
            return copy;
        }

        private static HumanBone[] CreateHumanMap()
        {
            string[,] bones =
            {
                { "Hips", "Hips" },
                { "LeftUpperLeg", "LeftUpLeg" },
                { "RightUpperLeg", "RightUpLeg" },
                { "LeftLowerLeg", "LeftLeg" },
                { "RightLowerLeg", "RightLeg" },
                { "LeftFoot", "LeftFoot" },
                { "RightFoot", "RightFoot" },
                { "Spine", "Spine" },
                { "Chest", "Spine1" },
                { "UpperChest", "Spine2" },
                { "Neck", "Neck" },
                { "Head", "Head" },
                { "LeftShoulder", "LeftShoulder" },
                { "RightShoulder", "RightShoulder" },
                { "LeftUpperArm", "LeftArm" },
                { "RightUpperArm", "RightArm" },
                { "LeftLowerArm", "LeftForeArm" },
                { "RightLowerArm", "RightForeArm" },
                { "LeftHand", "LeftHand" },
                { "RightHand", "RightHand" },
                { "LeftToes", "LeftToeBase" },
                { "RightToes", "RightToeBase" }
            };

            HumanBone[] map = new HumanBone[bones.GetLength(0)];
            for (int i = 0; i < map.Length; i++)
            {
                map[i] = new HumanBone
                {
                    humanName = bones[i, 0],
                    boneName = "mixamorig6:" + bones[i, 1],
                    limit = new HumanLimit { useDefaultValues = true }
                };
            }
            return map;
        }

        private static void CorrectLegPose(AnimationClip clip)
        {
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                string property = binding.propertyName;
                bool isLeftSpread = property == "Left Upper Leg In-Out";
                bool isRightSpread = property == "Right Upper Leg In-Out";
                bool isUpperTwist = property == "Left Upper Leg Twist In-Out" ||
                                    property == "Right Upper Leg Twist In-Out";
                bool isLowerTwist = property == "Left Lower Leg Twist In-Out" ||
                                    property == "Right Lower Leg Twist In-Out";
                bool isKnee = property == "Left Lower Leg Stretch" ||
                              property == "Right Lower Leg Stretch";

                if (!isLeftSpread && !isRightSpread && !isUpperTwist && !isLowerTwist && !isKnee)
                    continue;

                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
                Keyframe[] keys = curve.keys;
                for (int i = 0; i < keys.Length; i++)
                {
                    float value = keys[i].value;
                    if (isLeftSpread)
                        value = Mathf.Clamp(Mathf.Abs(value), 0.05f, 0.25f);
                    else if (isRightSpread)
                        value = -Mathf.Clamp(Mathf.Abs(value), 0.05f, 0.25f);
                    else if (isUpperTwist)
                        value = Mathf.Clamp(value, -0.35f, 0.35f);
                    else if (isLowerTwist)
                        value = Mathf.Clamp(value, -0.25f, 0.25f);
                    else if (isKnee)
                        value = Mathf.Clamp(value, 0f, 0.75f);

                    keys[i].value = value;
                }

                curve.keys = keys;
                for (int i = 0; i < curve.length; i++)
                    curve.SmoothTangents(i, 0f);
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }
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

        private static AnimatorState FindState(AnimatorStateMachine stateMachine, string name)
        {
            foreach (ChildAnimatorState child in stateMachine.states)
            {
                if (child.state.name == name)
                    return child.state;
            }
            return null;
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
