using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using EditorAnimatorController = UnityEditor.Animations.AnimatorController;

namespace Core.Character.Animation.EditorTools
{
    /// <summary>
    /// Подключает полёт Hara к скорости планера и отдельному событию взмаха.
    /// Не изменяет импорт FBX и не пересоздаёт остальные состояния Animator.
    /// </summary>
    [InitializeOnLoad]
    public static class PrepareFlightLocomotion
    {
        private const string ControllerPath =
            "Assets/Game/PLUGINS(Diplom)/XR_Character_Contriller/Working files/Core/Character/Animation/HaraLocomotion.controller";
        private const string ClipFolder =
            "Assets/Game/PLUGINS(Diplom)/AssetStores/Hara/Animations/AnimationsWing/";
        private const string SessionKey = "HaraFlightLocomotionPreparedV3";
        private const string FlapStateName = "WingFlap";
        private const string BrakeStateName = "FlightBraking";
        private const string NormalStateName = "FlightNormal";
        private const string SpeedupStateName = "FlightSpeedup";
        private const float NormalSpeedThreshold = 14f;
        private const float SpeedupThreshold = 40f;

        static PrepareFlightLocomotion()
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

        [MenuItem("Tools/Animation/Prepare Flight Locomotion")]
        private static void Prepare()
        {
            try
            {
                AnimationClip flap = LoadClip("Anim@Fly_idle_wing");
                AnimationClip normalA = LoadClip("Anim@Fly_narmalA_wing");
                AnimationClip normalB = LoadClip("Anim@Fly_narmalB_wing");
                AnimationClip speedup = LoadClip("Anim@Fly_speedup_wing");
                if (flap == null || normalA == null || normalB == null || speedup == null)
                    return;

                EditorAnimatorController controller =
                    AssetDatabase.LoadAssetAtPath<EditorAnimatorController>(ControllerPath);
                if (controller == null)
                {
                    Debug.LogError($"[FlightLocomotion] Не найден контроллер: {ControllerPath}");
                    return;
                }

                EnsureTrigger(controller, "WingFlap");
                EnsureBool(controller, "FlightBraking");
                AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
                AnimatorState flight = FindState(stateMachine, "Flight");
                AnimatorState locomotion = FindState(stateMachine, "Locomotion");
                if (flight == null || locomotion == null)
                {
                    Debug.LogError("[FlightLocomotion] Не найдены состояния Flight или Locomotion.");
                    return;
                }

                // Три отдельных состояния вместо Blend Tree: скорость выбирает
                // анимацию напрямую, без смешивания соседних клипов.
                BlendTree oldTree = flight.motion as BlendTree;
                flight.motion = normalA;
                flight.speed = 1f;
                if (oldTree != null)
                    UnityEngine.Object.DestroyImmediate(oldTree, true);

                AnimatorState normal = FindState(stateMachine, NormalStateName);
                if (normal == null)
                    normal = stateMachine.AddState(NormalStateName, new Vector3(660f, -80f, 0f));
                normal.motion = normalB;
                normal.speed = 1f;
                normal.writeDefaultValues = true;

                AnimatorState speedupState = FindState(stateMachine, SpeedupStateName);
                if (speedupState == null)
                    speedupState = stateMachine.AddState(SpeedupStateName, new Vector3(660f, -220f, 0f));
                speedupState.motion = speedup;
                speedupState.speed = 1f;
                speedupState.writeDefaultValues = true;

                ConfigureSpeedTransitions(flight, normal, speedupState);
                EditorUtility.SetDirty(normal);
                EditorUtility.SetDirty(speedupState);

                AnimatorState wingFlap = FindState(stateMachine, FlapStateName);
                if (wingFlap == null)
                    wingFlap = stateMachine.AddState(FlapStateName, new Vector3(420f, 80f, 0f));
                wingFlap.motion = flap;
                wingFlap.speed = 1f;
                wingFlap.writeDefaultValues = true;

                RemoveAnyStateTransitions(stateMachine, wingFlap);
                RemoveTransitions(wingFlap, flight);
                RemoveTransitions(wingFlap, locomotion);

                AnimatorStateTransition enter = stateMachine.AddAnyStateTransition(wingFlap);
                enter.AddCondition(AnimatorConditionMode.If, 0f, "IsFlying");
                enter.AddCondition(AnimatorConditionMode.If, 0f, "WingFlap");
                ConfigureTransition(enter, 0.08f, false);

                AnimatorStateTransition completed = wingFlap.AddTransition(flight);
                ConfigureTransition(completed, 0.12f, true, 0.9f);

                AnimatorStateTransition interrupted = wingFlap.AddTransition(locomotion);
                interrupted.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsFlying");
                ConfigureTransition(interrupted, 0.08f, false);

                // Торможение использует ту же анимацию взмахов, что и взлёт
                // с места, но остаётся активным всё время удержания кнопки назад.
                AnimatorState braking = FindState(stateMachine, BrakeStateName);
                if (braking == null)
                    braking = stateMachine.AddState(BrakeStateName, new Vector3(420f, 220f, 0f));
                braking.motion = flap;
                braking.speed = 1f;
                braking.writeDefaultValues = true;

                RemoveAnyStateTransitions(stateMachine, braking);
                RemoveTransitions(braking, flight);
                RemoveTransitions(braking, locomotion);

                AnimatorStateTransition brakeEnter = stateMachine.AddAnyStateTransition(braking);
                brakeEnter.AddCondition(AnimatorConditionMode.If, 0f, "IsFlying");
                brakeEnter.AddCondition(AnimatorConditionMode.If, 0f, "FlightBraking");
                ConfigureTransition(brakeEnter, 0.12f, false);

                AnimatorStateTransition brakeInterrupted = braking.AddTransition(locomotion);
                brakeInterrupted.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsFlying");
                ConfigureTransition(brakeInterrupted, 0.08f, false);

                AnimatorStateTransition brakeReleased = braking.AddTransition(flight);
                brakeReleased.AddCondition(AnimatorConditionMode.If, 0f, "IsFlying");
                brakeReleased.AddCondition(AnimatorConditionMode.IfNot, 0f, "FlightBraking");
                ConfigureTransition(brakeReleased, 0.12f, false);

                EditorUtility.SetDirty(braking);
                EditorUtility.SetDirty(flight);
                EditorUtility.SetDirty(wingFlap);
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
                Debug.Log("[FlightLocomotion] Полёт по скорости и анимация взмаха подключены.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static AnimationClip LoadClip(string fileName)
        {
            string path = ClipFolder + fileName + ".fbx";
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview"))
                    return clip;
            }

            Debug.LogError($"[FlightLocomotion] Не найден AnimationClip: {path}");
            return null;
        }

        private static void ConfigureSpeedTransitions(
            AnimatorState slow,
            AnimatorState normal,
            AnimatorState speedup)
        {
            AnimatorState[] states = { slow, normal, speedup };
            foreach (AnimatorState from in states)
            {
                foreach (AnimatorState to in states)
                {
                    if (from != to)
                        RemoveTransitions(from, to);
                }
            }

            // Порядок важен: сначала проверяем самый высокий диапазон.
            AddSpeedTransition(slow, speedup, AnimatorConditionMode.Greater, SpeedupThreshold);
            AddSpeedTransition(slow, normal, AnimatorConditionMode.Greater, NormalSpeedThreshold);

            AddSpeedTransition(normal, speedup, AnimatorConditionMode.Greater, SpeedupThreshold);
            AddSpeedTransition(normal, slow, AnimatorConditionMode.Less, NormalSpeedThreshold);

            AddSpeedTransition(speedup, slow, AnimatorConditionMode.Less, NormalSpeedThreshold);
            AddSpeedTransition(speedup, normal, AnimatorConditionMode.Less, SpeedupThreshold);
        }

        private static void AddSpeedTransition(
            AnimatorState from,
            AnimatorState to,
            AnimatorConditionMode mode,
            float threshold)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.AddCondition(mode, threshold, "Speed");
            ConfigureTransition(transition, 0f, false);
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

        private static void ConfigureTransition(
            AnimatorStateTransition transition,
            float duration,
            bool hasExitTime,
            float exitTime = 0f)
        {
            transition.hasExitTime = hasExitTime;
            transition.exitTime = exitTime;
            transition.hasFixedDuration = true;
            transition.duration = duration;
            transition.offset = 0f;
            transition.interruptionSource = TransitionInterruptionSource.None;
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

        private static void RemoveAnyStateTransitions(
            AnimatorStateMachine stateMachine,
            AnimatorState destination)
        {
            foreach (AnimatorStateTransition transition in stateMachine.anyStateTransitions)
            {
                if (transition.destinationState == destination)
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
