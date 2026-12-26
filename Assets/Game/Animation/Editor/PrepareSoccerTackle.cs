using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using EditorAnimatorController = UnityEditor.Animations.AnimatorController;

namespace Core.Character.Animation.EditorTools
{
    /// <summary>
    /// Готовит лёгкие Mixamo FBX к ретаргетингу на Hara и создаёт редактируемые
    /// Humanoid-клипы и наглядную ветку Animator с триггерными переходами.
    /// Сигналы начала, завершения и отмены отправляет DartModule.
    /// </summary>
    [InitializeOnLoad]
    public static class PrepareSoccerTackle
    {
        private const string ControllerPath =
            "Assets/Game/PLUGINS(Diplom)/XR_Character_Contriller/Working files/Core/Character/Animation/HaraLocomotion.controller";

        private const string SessionKey = "HaraSoccerTacklePreparedV3";

        private static readonly ClipSpec[] Clips =
        {
            new ClipSpec("SoccerTackleStaet(noModel).fbx", "SoccerTackleStart.anim", "SlideStart", false),
            new ClipSpec("SoccerTackleHold(noModel).fbx", "SoccerTackleHold.anim", "SlideHold", true),
            new ClipSpec("SoccerTackleEnd(noModel).fbx", "SoccerTackleEnd.anim", "SlideEnd", false),
        };

        static PrepareSoccerTackle()
        {
            EditorApplication.delayCall += PrepareOnce;
        }

        // Раз за сессию, как остальные Prepare*-скрипты. Раньше контроллер
        // перезаписывался при каждом входе в Play Mode, прямо во время игры.
        private static void PrepareOnce()
        {
            if (SessionState.GetBool(SessionKey, false) ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            SessionState.SetBool(SessionKey, true);
            Prepare();
        }

        [MenuItem("Tools/Animation/Prepare Soccer Tackle")]
        private static void Prepare()
        {
            try
            {
                foreach (ClipSpec spec in Clips)
                    PrepareClip(spec);

                EditorAnimatorController controller = AssetDatabase.LoadAssetAtPath<EditorAnimatorController>(ControllerPath);
                if (controller == null)
                {
                    Debug.LogError($"[SoccerTackle] Не найден контроллер: {ControllerPath}");
                    return;
                }

                EnsureTrigger(controller, "SlideStart");
                EnsureTrigger(controller, "SlideEnd");
                EnsureTrigger(controller, "SlideCancel");

                AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
                for (int i = 0; i < Clips.Length; i++)
                {
                    ClipSpec spec = Clips[i];
                    AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(spec.CopyPath);
                    if (clip == null)
                        continue;

                    AnimatorState state = FindState(stateMachine, spec.StateName);
                    if (state == null)
                        state = stateMachine.AddState(spec.StateName, new Vector3(560f, 280f + i * 110f, 0f));

                    state.motion = clip;
                    state.speed = 1f;
                    state.writeDefaultValues = true;
                    state.transitions = Array.Empty<AnimatorStateTransition>();
                }

                AnimatorState start = FindState(stateMachine, "SlideStart");
                AnimatorState hold = FindState(stateMachine, "SlideHold");
                AnimatorState end = FindState(stateMachine, "SlideEnd");
                AnimatorState locomotion = FindState(stateMachine, "Locomotion");
                if (start != null && hold != null && end != null && locomotion != null)
                {
                    RemoveSlideAnyStateTransitions(stateMachine);

                    AnimatorStateTransition enter = stateMachine.AddAnyStateTransition(start);
                    enter.AddCondition(AnimatorConditionMode.If, 0f, "SlideStart");
                    ConfigureTransition(enter, false, 0f, 0.08f);
                    enter.canTransitionToSelf = false;

                    ConfigureTransition(start.AddTransition(hold), true, 0.85f, 0.15f);

                    AnimatorStateTransition finish = hold.AddTransition(end);
                    finish.AddCondition(AnimatorConditionMode.If, 0f, "SlideEnd");
                    ConfigureTransition(finish, false, 0f, 0.25f);

                    ConfigureTransition(end.AddTransition(locomotion), true, 0.85f, 0.2f);

                    AnimatorStateTransition cancel = stateMachine.AddAnyStateTransition(locomotion);
                    cancel.AddCondition(AnimatorConditionMode.If, 0f, "SlideCancel");
                    ConfigureTransition(cancel, false, 0f, 0.16f);
                    cancel.canTransitionToSelf = false;
                }

                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
                Debug.Log("[SoccerTackle] Готово: Humanoid-клипы SlideStart → SlideHold → SlideEnd подключены.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void PrepareClip(ClipSpec spec)
        {
            ModelImporter importer = AssetImporter.GetAtPath(spec.SourcePath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[SoccerTackle] Не найден ModelImporter: {spec.SourcePath}");
                return;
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
            if (importedClips != null && importedClips.Length > 0)
            {
                if (importedClips[0].loopTime != spec.Loop)
                {
                    importedClips[0].loopTime = spec.Loop;
                    importer.clipAnimations = importedClips;
                    importChanged = true;
                }
            }

            if (importChanged)
                importer.SaveAndReimport();

            AnimationClip source = FindAnimationClip(spec.SourcePath);
            if (source == null)
            {
                Debug.LogError($"[SoccerTackle] В FBX не найден AnimationClip: {spec.SourcePath}");
                return;
            }
            if (!source.humanMotion)
            {
                Debug.LogError($"[SoccerTackle] Клип не стал Humanoid. Проверь Avatar: {spec.SourcePath}");
                return;
            }

            AnimationClip copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(spec.CopyPath);
            if (copy == null)
            {
                copy = new AnimationClip { name = spec.ClipName };
                AssetDatabase.CreateAsset(copy, spec.CopyPath);
                EditorUtility.CopySerialized(source, copy);
                copy.name = spec.ClipName;
                Debug.Log($"[SoccerTackle] Создан {spec.ClipName}: {copy.length:F3} с, Humanoid.");
            }

            // Перемещение задаёт Rigidbody. Исходные Mixamo RootT.xz и RootQ не
            // должны сдвигать/разворачивать модель при смене отдельных клипов.
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.level = 0f;
            settings.keepOriginalPositionY = false;
            settings.heightFromFeet = true;
            settings.loopBlendPositionXZ = true;
            settings.keepOriginalPositionXZ = false;
            settings.loopBlendOrientation = true;
            settings.keepOriginalOrientation = false;
            settings.orientationOffsetY = spec.StateName == "SlideHold" || spec.StateName == "SlideEnd" ? 90f : 0f;
            settings.loopTime = spec.Loop;
            // Удержание — три кадра с разными краями: без сведения цикла тело
            // дёргалось на стыке каждые 0.1 с.
            settings.loopBlend = spec.Loop;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            CenterHorizontalRoot(copy);
            EditorUtility.SetDirty(copy);
        }

        private static void CenterHorizontalRoot(AnimationClip clip)
        {
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.propertyName != "RootT.x" && binding.propertyName != "RootT.z")
                    continue;

                // В исходном Soccer Tackle таз проезжает несколько метров. Нам
                // нужны только позы: горизонтальную траекторию задаёт Rigidbody.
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

        private static void EnsureTrigger(EditorAnimatorController controller, string name)
        {
            if (!Array.Exists(controller.parameters, parameter => parameter.name == name))
                controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
        }

        private static void ConfigureTransition(
            AnimatorStateTransition transition,
            bool hasExitTime,
            float exitTime,
            float duration = 0f)
        {
            transition.hasExitTime = hasExitTime;
            transition.exitTime = exitTime;
            transition.hasFixedDuration = true;
            transition.duration = duration;
            transition.offset = 0f;
            transition.interruptionSource = TransitionInterruptionSource.None;
        }

        private static void RemoveSlideAnyStateTransitions(AnimatorStateMachine stateMachine)
        {
            AnimatorStateTransition[] transitions = stateMachine.anyStateTransitions;
            foreach (AnimatorStateTransition transition in transitions)
            {
                bool isSlideTransition = transition.destinationState != null &&
                    (transition.destinationState.name == "SlideStart" ||
                     transition.destinationState.name == "SlideEnd" ||
                     transition.destinationState.name == "SlideHold");

                foreach (AnimatorCondition condition in transition.conditions)
                {
                    if (condition.parameter == "SlideStart" || condition.parameter == "SlideCancel")
                        isSlideTransition = true;
                }

                if (isSlideTransition)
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

        private sealed class ClipSpec
        {
            public readonly string SourcePath;
            public readonly string CopyPath;
            public readonly string ClipName;
            public readonly string StateName;
            public readonly bool Loop;

            public ClipSpec(string sourceFile, string copyFile, string stateName, bool loop)
            {
                SourcePath = "Assets/Game/Animation/" + sourceFile;
                CopyPath = "Assets/Game/Animation/" + copyFile;
                ClipName = copyFile.Replace(".anim", string.Empty);
                StateName = stateName;
                Loop = loop;
            }
        }
    }
}
