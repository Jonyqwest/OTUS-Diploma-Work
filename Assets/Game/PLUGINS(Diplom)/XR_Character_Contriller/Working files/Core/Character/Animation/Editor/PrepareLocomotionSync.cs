using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using EditorAnimatorController = UnityEditor.Animations.AnimatorController;

namespace Core.Character.Animation.EditorTools
{
    /// <summary>
    /// Связывает темп шага со скоростью тела и убирает мгновенные смены позы
    /// в базовых переходах: прыжок с места, приземление, падение, полёт.
    /// Остальные состояния и ручные настройки Animator не пересоздаёт.
    /// </summary>
    [InitializeOnLoad]
    public static class PrepareLocomotionSync
    {
        private const string ControllerPath =
            "Assets/Game/PLUGINS(Diplom)/XR_Character_Contriller/Working files/Core/Character/Animation/HaraLocomotion.controller";
        private const string SessionKey = "HaraLocomotionSyncPreparedV2";
        private const string RateParameter = "LocomotionRate";
        private const string WingPhaseParameter = "WingPhase";

        // new_StandJump: ноги отрываются на 0.45 с, после 0.5 с клип резко
        // подбирает ноги к приземлению. Начинаем с нижней точки приседа, отрыв совпадает с импульсом
        // через JumpModule.JumpStartDelay, до приземления уходим в JumpAir.
        private const float TakeoffClipTime = 0.45f;
        private const float LeaveClipTime = 0.48f;
        private const float JumpPlaybackSpeed = 1.4f;
        private const float FallVerticalSpeed = -5f;
        // Полёт — горизонтальная поза: за 0.15 с корпус не ложился, а падал вперёд.
        private const float FlightDuration = 0.3f;
        private const float LandDuration = 0.16f;
        // Левая нога в клипах Run выносится вперёд на 0.35 цикла позже, чем в Walk.
        private const float RunCycleOffset = 0.35f;

        static PrepareLocomotionSync()
        {
            // Двойная задержка: после остальных Prepare*-скриптов.
            EditorApplication.delayCall += () => EditorApplication.delayCall += PrepareOnce;
        }

        private static void PrepareOnce()
        {
            if (SessionState.GetBool(SessionKey, false))
                return;

            SessionState.SetBool(SessionKey, true);
            Prepare();
        }

        [MenuItem("Tools/Animation/Prepare Locomotion Sync")]
        private static void Prepare()
        {
            EditorAnimatorController controller =
                AssetDatabase.LoadAssetAtPath<EditorAnimatorController>(ControllerPath);
            if (controller == null)
            {
                Debug.LogError($"[LocomotionSync] Не найден контроллер: {ControllerPath}");
                return;
            }

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState locomotion = FindState(machine, "Locomotion");
            AnimatorState crouch = FindState(machine, "CrouchLocomotion");
            AnimatorState jumpStart = FindState(machine, "JumpStart");
            AnimatorState jumpAir = FindState(machine, "JumpAir");
            AnimatorState flight = FindState(machine, "Flight");
            if (locomotion == null || crouch == null || jumpStart == null || jumpAir == null || flight == null ||
                jumpStart.motion == null)
            {
                Debug.LogError("[LocomotionSync] Не найдены базовые состояния контроллера.");
                return;
            }

            EnsureRate(controller);
            foreach (AnimatorState state in new[] { locomotion, crouch })
            {
                state.speedParameter = RateParameter;
                state.speedParameterActive = true;
            }

            AlignRunPhase(locomotion.motion as BlendTree);
            AlignWingPhase(controller, machine);

            // Прыжок с места.
            float jumpLength = Mathf.Max(0.01f, jumpStart.motion.averageDuration);
            jumpStart.speed = JumpPlaybackSpeed;
            foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
            {
                if (transition.destinationState == jumpStart)
                {
                    Smooth(transition, 0.1f);
                    transition.offset = Mathf.Clamp01(
                        (TakeoffClipTime - JumpModule.JumpStartDelay * JumpPlaybackSpeed) / jumpLength);
                }
                else if (transition.destinationState == locomotion && transition.duration < LandDuration)
                {
                    // Land и SlideCancel.
                    Smooth(transition, LandDuration);
                }
                else if (transition.destinationState != null &&
                         transition.destinationState.name == "SlideStart")
                {
                    Smooth(transition, 0.08f);
                }
            }

            foreach (AnimatorStateTransition transition in jumpStart.transitions)
            {
                if (transition.destinationState == jumpAir)
                {
                    transition.hasExitTime = true;
                    transition.exitTime = LeaveClipTime / jumpLength;
                    transition.hasFixedDuration = true;
                    transition.duration = 0.25f;
                }
                else if (transition.destinationState == flight)
                {
                    Smooth(transition, FlightDuration);
                }
            }

            // Шаг с края: без этого в воздухе продолжался бег.
            RemoveTransitions(locomotion, jumpAir);
            AnimatorStateTransition fall = locomotion.AddTransition(jumpAir);
            Smooth(fall, 0.25f);
            fall.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
            fall.AddCondition(AnimatorConditionMode.Less, FallVerticalSpeed, "VerticalSpeed");
            fall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsFlying");

            // Страховка, если событие Land не придёт (например, управление
            // передали другому юниту, пока этот был в воздухе).
            RemoveTransitions(jumpAir, locomotion);
            AnimatorStateTransition touchdown = jumpAir.AddTransition(locomotion);
            Smooth(touchdown, LandDuration);
            touchdown.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
            touchdown.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsFlying");

            // Вход в полёт и выход из него.
            foreach (AnimatorState from in new[] { locomotion, crouch, jumpAir, flight })
            {
                foreach (AnimatorStateTransition transition in from.transitions)
                {
                    if (transition.destinationState == flight)
                        transition.duration = FlightDuration;
                    else if (from == flight && transition.destinationState == locomotion)
                        transition.duration = 0.2f;
                }
            }

            // Выход из полёта на FlightNormal/FlightSpeedup вёл только через Flight.
            foreach (string name in new[] { "FlightNormal", "FlightSpeedup" })
            {
                AnimatorState state = FindState(machine, name);
                if (state == null)
                    continue;

                RemoveTransitions(state, locomotion);
                AnimatorStateTransition exit = state.AddTransition(locomotion);
                Smooth(exit, 0.2f);
                exit.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsFlying");
                EditorUtility.SetDirty(state);
            }

            EditorUtility.SetDirty(locomotion);
            EditorUtility.SetDirty(crouch);
            EditorUtility.SetDirty(jumpStart);
            EditorUtility.SetDirty(jumpAir);
            EditorUtility.SetDirty(flight);
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("[LocomotionSync] Темп шага и базовые переходы синхронизированы с физикой.");
        }

        /// <summary>
        /// Без общей фазы разгон и торможение смешивали шаг одной ногой
        /// с беговым шагом другой: ноги мельтешили и скользили.
        /// </summary>
        private static void AlignRunPhase(BlendTree tree)
        {
            if (tree == null)
                return;

            ChildMotion[] children = tree.children;
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].motion != null && children[i].motion.name.StartsWith("Run"))
                    children[i].cycleOffset = RunCycleOffset;
            }
            tree.children = children;
            EditorUtility.SetDirty(tree);
        }

        /// <summary>
        /// Прыжок, полёт и торможение машут крыльями с одинаковым периодом. Общая
        /// фаза не даёт переходу смешивать поднятые крылья с опущенными: крыло
        /// прокручивалось через корпус за один кадр.
        /// </summary>
        private static void AlignWingPhase(EditorAnimatorController controller, AnimatorStateMachine machine)
        {
            if (!Array.Exists(controller.parameters, parameter => parameter.name == WingPhaseParameter))
                controller.AddParameter(WingPhaseParameter, AnimatorControllerParameterType.Float);

            foreach (string name in new[] { "JumpAir", "Flight", "FlightBraking" })
            {
                AnimatorState state = FindState(machine, name);
                if (state == null)
                    continue;

                state.timeParameter = WingPhaseParameter;
                state.timeParameterActive = true;
                EditorUtility.SetDirty(state);
            }
        }

        private static void EnsureRate(EditorAnimatorController controller)
        {
            if (Array.Exists(controller.parameters, parameter => parameter.name == RateParameter))
                return;

            // 1 по умолчанию: без моста (превью, NPC) анимация не должна замереть.
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = RateParameter,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f
            });
        }

        private static void Smooth(AnimatorStateTransition transition, float duration)
        {
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = duration;
            transition.canTransitionToSelf = false;
        }

        private static void RemoveTransitions(AnimatorState from, AnimatorState to)
        {
            foreach (AnimatorStateTransition transition in from.transitions)
            {
                if (transition.destinationState == to)
                    from.RemoveTransition(transition);
            }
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
    }
}
