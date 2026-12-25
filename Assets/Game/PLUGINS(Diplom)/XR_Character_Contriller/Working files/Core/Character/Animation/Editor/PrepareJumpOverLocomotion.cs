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
        private const string SourceStartPath = "Assets/Game/Animation/Jump Over!.fbx";
        private const string StartCopyPath = "Assets/Game/Animation/JumpOverStart.anim";
        private const string SourceEndPath = "Assets/Game/Animation/Jump OverEnd!.fbx";
        private const string EndCopyPath = "Assets/Game/Animation/JumpOverEnd.anim";
        private const string SourceProcessPath = "Assets/Game/Animation/JumpOverProcess2.fbx";
        private const string ProcessCopyPath = "Assets/Game/Animation/JumpOverProcess2.anim";
        private const string ControllerPath =
            "Assets/Game/PLUGINS(Diplom)/XR_Character_Contriller/Working files/Core/Character/Animation/HaraLocomotion.controller";
        private const string SessionKey = "HaraJumpOverLandingPreparedV12";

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
                AnimationClip start = PrepareClip(SourceStartPath, StartCopyPath, "JumpOverStart");
                AnimationClip process = PrepareClip(SourceProcessPath, ProcessCopyPath, "JumpOverProcess2");
                AnimationClip end = PrepareClip(SourceEndPath, EndCopyPath, "JumpOverEnd");
                if (start == null || process == null || end == null)
                    return;

                EditorAnimatorController controller =
                    AssetDatabase.LoadAssetAtPath<EditorAnimatorController>(ControllerPath);
                if (controller == null)
                {
                    Debug.LogError($"[JumpOver] Не найден контроллер: {ControllerPath}");
                    return;
                }

                AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
                EnsureTrigger(controller, "JumpOverStart");
                EnsureTrigger(controller, "JumpOverEnd");
                EnsureBool(controller, "IsDiving");
                AnimatorState flight = FindState(stateMachine, "Flight");
                AnimatorState locomotion = FindState(stateMachine, "Locomotion");
                if (flight == null || locomotion == null)
                {
                    Debug.LogError("[JumpOver] Не найдены состояния Flight или Locomotion.");
                    return;
                }

                AnimatorState startState = FindState(stateMachine, "JumpOverStart");
                if (startState == null)
                    startState = stateMachine.AddState("JumpOverStart", new Vector3(420f, 120f, 0f));

                startState.motion = start;
                startState.speed = 1f;
                startState.writeDefaultValues = true;

                RemoveTransitions(locomotion, startState);
                AnimatorStateTransition enter = locomotion.AddTransition(startState);
                enter.hasExitTime = false;
                enter.hasFixedDuration = true;
                enter.duration = 0.15f;
                enter.offset = 0f;
                enter.interruptionSource = TransitionInterruptionSource.None;
                enter.canTransitionToSelf = false;
                enter.AddCondition(AnimatorConditionMode.If, 0f, "JumpOverStart");

                AnimatorState airState = FindState(stateMachine, "JumpOverAir");
                if (airState == null)
                    airState = stateMachine.AddState("JumpOverAir", new Vector3(560f, -40f, 0f));

                // Зацикленная воздушная фаза вместо FlightNormal: остаёмся
                // в ней до события контроллера о приземлении.
                airState.motion = process;
                airState.speed = 1f;
                airState.writeDefaultValues = true;

                RemoveTransitions(startState, airState);
                RemoveTransitions(startState, flight);
                RemoveTransitions(airState, flight);
                AnimatorState obsoleteJump = FindState(stateMachine, "JumpStart");
                if (obsoleteJump != null)
                    RemoveTransitions(startState, obsoleteJump);

                // После идеального старта остаёмся в горизонтальном положении
                // до команды контроллера о приземлении.
                AnimatorStateTransition airborne = startState.AddTransition(airState);
                airborne.hasExitTime = true;
                airborne.exitTime = 0.95f;
                airborne.hasFixedDuration = true;
                airborne.duration = 0.08f;
                airborne.offset = 0f;
                airborne.interruptionSource = TransitionInterruptionSource.None;

                AnimatorStateTransition startToFlight = startState.AddTransition(flight);
                ConfigureFlightTransition(startToFlight);
                AnimatorStateTransition airToFlight = airState.AddTransition(flight);
                ConfigureFlightTransition(airToFlight);

                AnimatorState endState = FindState(stateMachine, "JumpOverEnd");
                if (endState == null)
                    endState = stateMachine.AddState("JumpOverEnd", new Vector3(700f, 120f, 0f));

                endState.motion = end;
                endState.speed = 1f;
                endState.writeDefaultValues = true;

                // Отдельное видимое состояние пикирования. Физика задаёт наклон
                // корпуса вниз, поэтому используем текущий полётный Blend Tree.
                AnimatorState diveState = FindState(stateMachine, "DartDive");
                if (diveState == null)
                    diveState = stateMachine.AddState("DartDive", new Vector3(700f, -180f, 0f));
                diveState.motion = flight.motion;
                diveState.speed = 1f;
                diveState.writeDefaultValues = true;

                RemoveTransitions(flight, diveState);
                RemoveTransitions(flight, endState);
                RemoveTransitions(diveState, flight);
                RemoveTransitions(startState, endState);
                RemoveTransitions(airState, endState);
                RemoveTransitions(diveState, endState);

                ConfigureDiveTransition(flight.AddTransition(diveState), true);
                ConfigureLandingTransition(startState.AddTransition(endState));
                ConfigureLandingTransition(airState.AddTransition(endState));
                // Приземление должно быть приоритетнее выхода из пикирования.
                ConfigureLandingTransition(diveState.AddTransition(endState));
                // Если земля встретилась во время входа Flight -> DartDive,
                // триггер не должен потеряться в промежуточном состоянии.
                ConfigureLandingTransition(flight.AddTransition(endState));
                ConfigureDiveTransition(diveState.AddTransition(flight), false);

                RemoveTransitions(endState, locomotion);

                // Приземление играется полностью, без досрочного выхода по скорости.
                AnimatorStateTransition landed = endState.AddTransition(locomotion);
                landed.hasExitTime = true;
                landed.exitTime = 1f;
                landed.hasFixedDuration = true;
                landed.duration = 0.1f;
                landed.offset = 0f;
                landed.interruptionSource = TransitionInterruptionSource.None;

                EditorUtility.SetDirty(airState);
                EditorUtility.SetDirty(endState);
                EditorUtility.SetDirty(startState);
                EditorUtility.SetDirty(diveState);
                EditorUtility.SetDirty(flight);
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
                Debug.Log("[JumpOver] Старт и полное приземление прыжка на скорости подключены.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void EnsureTrigger(EditorAnimatorController controller, string name)
        {
            if (!Array.Exists(controller.parameters, parameter => parameter.name == name))
                controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
        }

        private static void EnsureBool(EditorAnimatorController controller, string name)
        {
            if (!Array.Exists(controller.parameters, parameter => parameter.name == name))
                controller.AddParameter(name, AnimatorControllerParameterType.Bool);
        }

        private static void ConfigureLandingTransition(AnimatorStateTransition transition)
        {
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0f;
            transition.offset = 0f;
            transition.interruptionSource = TransitionInterruptionSource.None;
            transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.If, 0f, "JumpOverEnd");
        }

        private static void ConfigureDiveTransition(AnimatorStateTransition transition, bool entering)
        {
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0.1f;
            transition.offset = 0f;
            transition.interruptionSource = TransitionInterruptionSource.None;
            transition.canTransitionToSelf = false;
            transition.AddCondition(entering ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot,
                0f, "IsDiving");
        }

        private static void ConfigureFlightTransition(AnimatorStateTransition transition)
        {
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0f;
            transition.interruptionSource = TransitionInterruptionSource.None;
            transition.AddCondition(AnimatorConditionMode.If, 0f, "IsFlying");
        }

        private static AnimationClip PrepareClip(string sourcePath, string copyPath, string clipName)
        {
            ModelImporter importer = AssetImporter.GetAtPath(sourcePath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[JumpOver] Не найден ModelImporter: {sourcePath}");
                return null;
            }

            // Имена в потоке анимации не обязаны совпадать с Transform иерархии.
            // Оставляем Unity рабочий автоматический маппинг исходного Mixamo-рига.
            HumanDescription description = importer.humanDescription;
            description.human = new HumanBone[0];
            importer.humanDescription = description;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.autoGenerateAvatarMappingIfUnspecified = true;
            importer.SaveAndReimport();

            AnimationClip source = FindAnimationClip(sourcePath);
            if (source == null || !source.humanMotion)
            {
                Debug.LogError($"[JumpOver] Клип не стал Humanoid. Проверь Avatar: {sourcePath}");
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

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.level = clipName == "JumpOverEnd" ? -0.8f : -0.1f;
            settings.keepOriginalPositionY = clipName == "JumpOverStart";
            settings.heightFromFeet = clipName != "JumpOverStart";
            settings.keepOriginalPositionXZ = false;
            settings.keepOriginalOrientation = true;
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            CenterHorizontalRoot(copy);
            CorrectLegPose(copy, clipName == "JumpOverEnd");
            if (clipName == "JumpOverStart")
                AnimateStartHeight(copy);

            EditorUtility.SetDirty(copy);
            return copy;
        }

        private static void AnimateStartHeight(AnimationClip clip)
        {
            const float startHeight = -0.2f;
            const float endHeight = 0.7f;
            float duration = Mathf.Max(0.01f, clip.length);
            float slopeChange = (endHeight - startHeight) / duration;

            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.propertyName != "RootT.y")
                    continue;

                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
                Keyframe[] keys = curve.keys;
                for (int i = 0; i < keys.Length; i++)
                {
                    float progress = Mathf.Clamp01(keys[i].time / duration);
                    keys[i].value += Mathf.Lerp(startHeight, endHeight, progress);
                    keys[i].inTangent += slopeChange;
                    keys[i].outTangent += slopeChange;
                }

                curve.keys = keys;
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }
        }

        private static void CorrectLegPose(AnimationClip clip, bool preserveLandingRoll)
        {
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                string property = binding.propertyName;
                bool isLeftSpread = property == "Left Upper Leg In-Out";
                bool isRightSpread = property == "Right Upper Leg In-Out";
                bool isUpperTwist = !preserveLandingRoll &&
                                    (property == "Left Upper Leg Twist In-Out" ||
                                     property == "Right Upper Leg Twist In-Out");
                bool isLowerTwist = !preserveLandingRoll &&
                                    (property == "Left Lower Leg Twist In-Out" ||
                                     property == "Right Lower Leg Twist In-Out");
                bool isKnee = !preserveLandingRoll &&
                              (property == "Left Lower Leg Stretch" ||
                               property == "Right Lower Leg Stretch");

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
