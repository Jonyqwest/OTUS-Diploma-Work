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
        private const string DiveClipPath =
            "Assets/Game/PLUGINS(Diplom)/AssetStores/Hara/Animations/AnimationsWing/Anim@Fly_speedup_wing.fbx";
        private const string ControllerPath =
            "Assets/Game/PLUGINS(Diplom)/XR_Character_Contriller/Working files/Core/Character/Animation/HaraLocomotion.controller";
        private const string SessionKey = "HaraJumpOverLandingPreparedV14";

        // Толчок ногой в клипе — на 0.28 с. Начинаем позже и чуть быстрее, чтобы он
        // совпал с импульсом физики через JumpModule.JumpStartDelay.
        private const float TakeoffClipTime = 0.28f;
        private const float StartPlaybackSpeed = 1.2f;
        // До этого момента JumpOverEnd показывает падение в воздухе. Его уже
        // отработала физика, поэтому после касания начинаем сразу с опоры.
        private const float LandingContactTime = 0.45f;
        // Отрицательное смещение поднимает тело: таз в нырке на той же высоте,
        // что и в толчке, руки касаются пола в момент физического касания.
        private const float LandingLevel = -0.05f;
        private const float AirLevel = -0.8f;
        // Клип полёта вниз головой длится 0.53 с, а прыжок в воздухе — около 0.85 с:
        // на обычной скорости тело доходило до крайней позы и застывало.
        private const float AirPlaybackSpeed = 0.62f;
        private const float FlightBlendDuration = 0.3f;
        private const float DiveBlendDuration = 0.25f;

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
                startState.speed = StartPlaybackSpeed;
                startState.writeDefaultValues = true;

                RemoveTransitions(locomotion, startState);
                RemoveAnyStateTransitions(stateMachine, startState);
                // Из любого состояния: прыжок во время кувырка или подката раньше
                // оставался без анимации, а триггер срабатывал с опозданием.
                AnimatorStateTransition enter = stateMachine.AddAnyStateTransition(startState);
                enter.hasExitTime = false;
                enter.hasFixedDuration = true;
                enter.duration = 0.1f;
                enter.offset = Mathf.Clamp01(
                    (TakeoffClipTime - JumpModule.JumpStartDelay * StartPlaybackSpeed) / start.length);
                enter.interruptionSource = TransitionInterruptionSource.None;
                enter.canTransitionToSelf = false;
                enter.AddCondition(AnimatorConditionMode.If, 0f, "JumpOverStart");

                AnimatorState airState = FindState(stateMachine, "JumpOverAir");
                if (airState == null)
                    airState = stateMachine.AddState("JumpOverAir", new Vector3(560f, -40f, 0f));

                // Зацикленная воздушная фаза вместо FlightNormal: остаёмся
                // в ней до события контроллера о приземлении.
                airState.motion = process;
                airState.speed = AirPlaybackSpeed;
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
                airborne.exitTime = 0.85f;
                airborne.hasFixedDuration = true;
                airborne.duration = 0.15f;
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

                // Отдельное видимое состояние пикирования. Наклон корпуса вниз
                // задаёт физика, а клип — со сложенными назад крыльями: на клипе
                // медленного полёта персонаж пикировал и одновременно махал крыльями.
                AnimatorState diveState = FindState(stateMachine, "DartDive");
                if (diveState == null)
                    diveState = stateMachine.AddState("DartDive", new Vector3(700f, -180f, 0f));
                AnimationClip diveClip = FindAnimationClip(DiveClipPath);
                diveState.motion = diveClip != null ? diveClip : flight.motion;
                diveState.speed = 1f;
                diveState.writeDefaultValues = true;

                RemoveTransitions(flight, diveState);
                RemoveTransitions(flight, endState);
                RemoveTransitions(diveState, flight);
                RemoveTransitions(startState, endState);
                RemoveTransitions(airState, endState);
                RemoveTransitions(diveState, endState);

                ConfigureLandingTransition(startState.AddTransition(endState), end);
                ConfigureLandingTransition(airState.AddTransition(endState), end);
                // Приземление должно быть приоритетнее выхода из пикирования.
                AnimatorStateTransition diveLanding = diveState.AddTransition(endState);
                ConfigureLandingTransition(diveLanding, end);
                // Из пикирования до позы кувырка дальше, чем из прыжка.
                diveLanding.duration = 0.16f;
                // Если земля встретилась во время входа Flight -> DartDive,
                // триггер не должен потеряться в промежуточном состоянии.
                ConfigureLandingTransition(flight.AddTransition(endState), end);
                ConfigureDiveTransitions(stateMachine, diveState, flight, locomotion);

                RemoveTransitions(endState, locomotion);

                // Приземление играется полностью, без досрочного выхода по скорости.
                AnimatorStateTransition landed = endState.AddTransition(locomotion);
                landed.hasExitTime = true;
                landed.exitTime = 0.9f;
                landed.hasFixedDuration = true;
                landed.duration = 0.2f;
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

        private static void ConfigureLandingTransition(
            AnimatorStateTransition transition, AnimationClip landing)
        {
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0.1f;
            transition.offset = Mathf.Clamp01(LandingContactTime / landing.length);
            transition.interruptionSource = TransitionInterruptionSource.None;
            transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.If, 0f, "JumpOverEnd");
        }

        /// <summary>
        /// Пикирование начинается сразу из любого полётного состояния и возвращает
        /// в то, которое соответствует скорости. Безусловный выход в Locomotion,
        /// из-за которого долгое пикирование сменялось бегом в воздухе, убираем.
        /// </summary>
        private static void ConfigureDiveTransitions(
            AnimatorStateMachine stateMachine,
            AnimatorState dive,
            AnimatorState flight,
            AnimatorState locomotion)
        {
            AnimatorState normal = FindState(stateMachine, "FlightNormal");
            AnimatorState speedup = FindState(stateMachine, "FlightSpeedup");
            AnimatorState flap = FindState(stateMachine, "WingFlap");
            foreach (AnimatorState from in new[] { flight, normal, speedup, flap })
            {
                if (from == null)
                    continue;

                RemoveTransitions(from, dive);
                ConfigureDiveTransition(from.AddTransition(dive), true);
                // Пикирование важнее смены клипа по скорости.
                MoveTransitionFirst(from, dive);
                EditorUtility.SetDirty(from);
            }

            RemoveTransitions(dive, locomotion);
            AnimatorStateTransition interrupted = dive.AddTransition(locomotion);
            interrupted.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsFlying");
            interrupted.hasExitTime = false;
            interrupted.hasFixedDuration = true;
            interrupted.duration = 0.2f;
            interrupted.canTransitionToSelf = false;

            foreach (AnimatorState to in new[] { speedup, normal, flight })
            {
                if (to == null)
                    continue;

                RemoveTransitions(dive, to);
                AnimatorStateTransition exit = dive.AddTransition(to);
                ConfigureDiveTransition(exit, false);
                exit.AddCondition(AnimatorConditionMode.If, 0f, "IsFlying");
                if (to != flight)
                    exit.AddCondition(AnimatorConditionMode.Greater, to == speedup ? 38f : 14f, "Speed");
            }
        }

        private static void MoveTransitionFirst(AnimatorState from, AnimatorState to)
        {
            AnimatorStateTransition[] transitions = from.transitions;
            Array.Sort(transitions, (a, b) =>
                (b.destinationState == to).CompareTo(a.destinationState == to));
            from.transitions = transitions;
        }

        private static void ConfigureDiveTransition(AnimatorStateTransition transition, bool entering)
        {
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = DiveBlendDuration;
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
            transition.duration = FlightBlendDuration;
            transition.interruptionSource = TransitionInterruptionSource.None;
            transition.canTransitionToSelf = false;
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
            // Высоту нельзя считать от ступней: в нырке и перекате ноги выше таза,
            // и тело проваливалось под пол либо зависало над ним. В воздухе высоту
            // даёт физика, в перекате — собственная траектория клипа.
            bool isLanding = clipName == "JumpOverEnd";
            settings.level = isLanding ? LandingLevel : clipName == "JumpOverStart" ? -0.1f : AirLevel;
            settings.keepOriginalPositionY = clipName != "JumpOverProcess2";
            settings.heightFromFeet = false;
            settings.loopBlendPositionY = isLanding;
            settings.keepOriginalPositionXZ = false;
            settings.keepOriginalOrientation = true;
            // Поворот оставляем в позе. Иначе Mecanim выделяет из него курс, а тот
            // не определён, когда тело вниз головой: таз прокручивался на 180° за кадр.
            settings.loopBlendOrientation = true;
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

        private static void RemoveAnyStateTransitions(AnimatorStateMachine stateMachine, AnimatorState to)
        {
            foreach (AnimatorStateTransition transition in stateMachine.anyStateTransitions)
            {
                if (transition.destinationState == to)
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
