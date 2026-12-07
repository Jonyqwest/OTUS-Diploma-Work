using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using EditorAnimatorController = UnityEditor.Animations.AnimatorController;

namespace Core.Character.Animation.EditorTools
{
    public static class HaraLocomotionControllerGenerator
    {
        private const string AnimationFolder =
            "Assets/Game/PLUGINS(Diplom)/XR_Character_Contriller/Working files/Core/Character/Animation";

        private const string ControllerPath = AnimationFolder + "/HaraLocomotion.controller";

        private const string ClipRoot = "Assets/Game/PLUGINS(Diplom)/Suriyun/Animations/AnimationsWing/";

        private const float WalkThreshold = 1.5f;
        private const float RunThreshold = 4f;
        private const float FlyNormalThreshold = 2f;
        private const float FlySpeedupThreshold = 5f;
        private const float WalkRadius = 2f;
        private const float RunRadius = 6f;

        [MenuItem("Tools/Animation/Generate Hara Locomotion Controller")]
        public static void Generate()
        {
            AnimationClip idle = LoadClip("Anim@Idle_A_wing", "Idle_A_wing");
            AnimationClip walk = LoadClip("Anim@Walk_wing", "Walk_wing");
            AnimationClip run = LoadClip("Anim@RunA_wing", "RunA_wing");
            AnimationClip walkBack = LoadClip("Anim@Walk_back_wing", "Walk_back_wing");
            AnimationClip walkLeft = LoadClip("Anim@Walk_L_wing", "Walk_L_wing");
            AnimationClip walkRight = LoadClip("Anim@Walk_R_wing", "Walk_R_wing");
            AnimationClip runLeft = LoadClip("Anim@RunA_L_wing", "RunA_L_wing");
            AnimationClip runRight = LoadClip("Anim@RunA_R_wing", "RunA_R_wing");
            AnimationClip jumpClip = LoadClip("Anim@Jump_wing", "Jump_wing");
            AnimationClip flyIdle = LoadClip("Anim@Fly_idle_wing", "Fly_idle_wing");
            AnimationClip flyNormal = LoadClip("Anim@Fly_narmalA_wing", "Fly_narmalA_wing");
            AnimationClip flySpeedup = LoadClip("Anim@Fly_speedup_wing", "Fly_speedup_wing");

            if (idle == null || walk == null || run == null ||
                walkBack == null || walkLeft == null || walkRight == null ||
                runLeft == null || runRight == null || jumpClip == null ||
                flyIdle == null || flyNormal == null || flySpeedup == null)
            {
                Debug.LogError("[HaraLocomotion] Не удалось найти один или несколько клипов. Проверьте пути.");
                return;
            }

            AssetDatabase.DeleteAsset(ControllerPath);

            EditorAnimatorController controller =
                EditorAnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            AddParameters(controller);

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;

            AnimatorState locomotion = stateMachine.AddState("Locomotion");
            locomotion.motion = CreateLocomotionBlendTree(
                controller, idle, walk, run, walkBack, walkLeft, walkRight, runLeft, runRight);

            AnimatorState flight = stateMachine.AddState("Flight");
            flight.motion = CreateBlendTree(controller, "FlightBlend", flyIdle, flyNormal, flySpeedup, true);

            AnimatorState jump = stateMachine.AddState("Jump");
            jump.motion = jumpClip;

            AnimatorState land = stateMachine.AddState("Land");
            land.motion = idle;

            stateMachine.defaultState = locomotion;

            AddAnyStateTransition(stateMachine, jump, "Jump");
            AddAnyStateTransition(stateMachine, land, "Land");

            AddFlyingTransition(locomotion, flight, true);
            AddFlyingTransition(flight, locomotion, false);
            AddFlyingTransition(jump, flight, true);

            AddExitTransition(jump, locomotion, 0.85f);
            AddExitTransition(land, locomotion, 0.6f);
            AddExitTransition(flight, locomotion, 0.85f, "IsFlying", false);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = controller;
            Debug.Log("[HaraLocomotion] Контроллер создан: " + ControllerPath);
        }

        private static void AddParameters(EditorAnimatorController controller)
        {
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsFlying", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Land", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ActionId", AnimatorControllerParameterType.Int);
            controller.AddParameter("Action", AnimatorControllerParameterType.Trigger);
        }

        private static BlendTree CreateLocomotionBlendTree(
            EditorAnimatorController controller,
            AnimationClip idle,
            AnimationClip walk,
            AnimationClip run,
            AnimationClip walkBack,
            AnimationClip walkLeft,
            AnimationClip walkRight,
            AnimationClip runLeft,
            AnimationClip runRight)
        {
            BlendTree tree = new BlendTree
            {
                name = "LocomotionBlend",
                blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = "MoveX",
                blendParameterY = "MoveZ",
                useAutomaticThresholds = false
            };

            AssetDatabase.AddObjectToAsset(tree, controller);

            tree.AddChild(idle, new Vector2(0f, 0f));
            tree.AddChild(walk, new Vector2(0f, WalkRadius));
            tree.AddChild(run, new Vector2(0f, RunRadius));
            tree.AddChild(walkBack, new Vector2(0f, -WalkRadius));
            tree.AddChild(walkBack, new Vector2(0f, -RunRadius));
            tree.AddChild(walkLeft, new Vector2(-WalkRadius, 0f));
            tree.AddChild(walkRight, new Vector2(WalkRadius, 0f));
            tree.AddChild(runLeft, new Vector2(-RunRadius, 0f));
            tree.AddChild(runRight, new Vector2(RunRadius, 0f));

            ChildMotion[] children = tree.children;
            children[4].timeScale = 2f;
            tree.children = children;

            return tree;
        }

        private static BlendTree CreateBlendTree(
            EditorAnimatorController controller,
            string name,
            AnimationClip idle,
            AnimationClip walkOrNormal,
            AnimationClip runOrSpeedup,
            bool flying)
        {
            BlendTree tree = new BlendTree
            {
                name = name,
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };

            AssetDatabase.AddObjectToAsset(tree, controller);

            tree.AddChild(idle, 0f);
            tree.AddChild(walkOrNormal, WalkThreshold);
            tree.AddChild(runOrSpeedup, RunThreshold);

            if (flying)
            {
                tree.children[1].threshold = FlyNormalThreshold;
                tree.children[2].threshold = FlySpeedupThreshold;
            }

            return tree;
        }

        private static void AddAnyStateTransition(
            AnimatorStateMachine stateMachine,
            AnimatorState destination,
            string trigger)
        {
            AnimatorStateTransition transition = stateMachine.AddAnyStateTransition(destination);
            transition.hasExitTime = false;
            transition.duration = 0.1f;
            transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        }

        private static void AddFlyingTransition(
            AnimatorState from,
            AnimatorState to,
            bool flying)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = 0.2f;
            transition.AddCondition(
                flying ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, "IsFlying");
        }

        private static void AddExitTransition(AnimatorState from, AnimatorState to, float exitTime)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = exitTime;
            transition.duration = 0.2f;
        }

        private static void AddExitTransition(
            AnimatorState from,
            AnimatorState to,
            float exitTime,
            string boolParameter,
            bool expected)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = exitTime;
            transition.duration = 0.2f;
            transition.AddCondition(
                expected ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, boolParameter);
        }

        private static AnimationClip LoadClip(string fileName, string clipName)
        {
            string path = ClipRoot + fileName + ".fbx";
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);

            foreach (Object asset in assets)
            {
                if (asset is AnimationClip clip && clip.name == clipName)
                    return clip;
            }

            foreach (Object asset in assets)
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    return clip;
            }

            Debug.LogWarning("[HaraLocomotion] Клип не найден: " + path);
            return null;
        }
    }
}
