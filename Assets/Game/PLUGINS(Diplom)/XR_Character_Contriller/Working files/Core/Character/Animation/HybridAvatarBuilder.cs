using System.Collections.Generic;
using UnityEngine;

namespace Core.Character.Animation
{
    /// <summary>
    /// Строит Humanoid-аватар непосредственно на текущей иерархии префаба.
    /// Это сохраняет и muscle-привязку тела Angel, и Generic-пути костей крыльев.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class HybridAvatarBuilder : MonoBehaviour
    {
        [SerializeField] private Animator _animator;
        [SerializeField] private bool _syncScapula;
        [SerializeField] private bool _syncShoulders = true;

        private readonly List<BoneSync> _boneSync = new List<BoneSync>();

        private sealed class BoneSync
        {
            public Transform Source;
            public Transform Target;
            public Matrix4x4 SourceRestInverse;
            public Matrix4x4 TargetRest;
        }

        private void Reset()
        {
            _animator = GetComponent<Animator>();
        }

        private void Awake()
        {
            if (_animator == null)
                _animator = GetComponent<Animator>();

            bool wasEnabled = _animator.enabled;
            _animator.enabled = false;

            DisableCompetingAnimators();
            BuildBoneSync();

            Avatar avatar = UnityEngine.AvatarBuilder.BuildHumanAvatar(
                gameObject,
                CreateDescription()
            );

            if (!avatar.isValid || !avatar.isHuman)
            {
                Debug.LogError("[HybridAvatar] Не удалось построить Humanoid-аватар", this);
                _animator.enabled = wasEnabled;
                return;
            }

            avatar.name = "AnghellHaraRuntimeAvatar";
            _animator.avatar = avatar;
            _animator.enabled = wasEnabled;
            Debug.Log("[HybridAvatar] Аватар построен на текущей иерархии", this);
        }

        private void DisableCompetingAnimators()
        {
            foreach (Animator child in GetComponentsInChildren<Animator>(true))
            {
                if (child != _animator && child.runtimeAnimatorController != null)
                    child.enabled = false;
            }
        }

        private void BuildBoneSync()
        {
            _boneSync.Clear();
            Transform mainRoot = transform.Find("Root_M");
            if (mainRoot == null)
                return;

            Dictionary<string, Transform> mainBones = new Dictionary<string, Transform>();
            foreach (Transform bone in mainRoot.GetComponentsInChildren<Transform>(true))
                mainBones[bone.name] = bone;

            HashSet<Transform> registered = new HashSet<Transform>();
            foreach (SkinnedMeshRenderer skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                foreach (Transform target in skin.bones)
                {
                    if (target == null || !mainBones.TryGetValue(target.name, out Transform source))
                        continue;
                    if (target == source || !registered.Add(target))
                        continue;

                    _boneSync.Add(new BoneSync
                    {
                        Source = source,
                        Target = target,
                        SourceRestInverse = source.worldToLocalMatrix,
                        TargetRest = target.localToWorldMatrix
                    });
                }
            }
        }

        private void LateUpdate()
        {
            foreach (BoneSync sync in _boneSync)
            {
                // Scapula двигает Shoulder через иерархию. На нестандартном меше
                // оставляем ключицы в rest-позе, чтобы не утягивать плечи внутрь.
                if (!_syncScapula && sync.Source.name.StartsWith("Scapula_"))
                    continue;
                if (!_syncShoulders && sync.Source.name.StartsWith("Shoulder_"))
                    continue;

                Matrix4x4 targetMatrix =
                    sync.Source.localToWorldMatrix
                    * sync.SourceRestInverse
                    * sync.TargetRest;

                sync.Target.rotation = targetMatrix.rotation;
                if (sync.Source.name == "Root_M")
                    sync.Target.position = targetMatrix.MultiplyPoint3x4(Vector3.zero);
            }
        }

        private HumanDescription CreateDescription()
        {
            Transform[] transforms = GetComponentsInChildren<Transform>(true);
            SkeletonBone[] skeleton = new SkeletonBone[transforms.Length];

            for (int i = 0; i < transforms.Length; i++)
            {
                Transform item = transforms[i];
                skeleton[i] = new SkeletonBone
                {
                    name = item.name,
                    position = item.localPosition,
                    rotation = item.localRotation,
                    scale = item.localScale
                };
            }

            return new HumanDescription
            {
                human = CreateHumanMapping(),
                skeleton = skeleton,
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0f,
                hasTranslationDoF = false
            };
        }

        private static HumanBone[] CreateHumanMapping()
        {
            return new[]
            {
                B("Root_M", "Hips"),
                B("Hip_L", "LeftUpperLeg"),
                B("Hip_R", "RightUpperLeg"),
                B("Knee_L", "LeftLowerLeg"),
                B("Knee_R", "RightLowerLeg"),
                B("Ankle_L", "LeftFoot"),
                B("Ankle_R", "RightFoot"),
                B("RootPart1_M", "Spine"),
                B("Spine1_M", "Chest"),
                B("Neck_M", "Neck"),
                B("Head_M", "Head"),
                B("Scapula_L", "LeftShoulder"),
                B("Scapula_R", "RightShoulder"),
                B("Shoulder_L", "LeftUpperArm"),
                B("Shoulder_R", "RightUpperArm"),
                B("Elbow_L", "LeftLowerArm"),
                B("Elbow_R", "RightLowerArm"),
                B("Wrist_L", "LeftHand"),
                B("Wrist_R", "RightHand"),
                B("Toes_L", "LeftToes"),
                B("Toes_R", "RightToes"),
                B("ThumbFinger1_L", "Left Thumb Proximal"),
                B("ThumbFinger2_L", "Left Thumb Intermediate"),
                B("ThumbFinger3_L", "Left Thumb Distal"),
                B("IndexFinger1_L", "Left Index Proximal"),
                B("IndexFinger2_L", "Left Index Intermediate"),
                B("IndexFinger3_L", "Left Index Distal"),
                B("MiddleFinger1_L", "Left Middle Proximal"),
                B("MiddleFinger2_L", "Left Middle Intermediate"),
                B("MiddleFinger3_L", "Left Middle Distal"),
                B("RingFinger1_L", "Left Ring Proximal"),
                B("RingFinger2_L", "Left Ring Intermediate"),
                B("RingFinger3_L", "Left Ring Distal"),
                B("PinkyFinger1_L", "Left Little Proximal"),
                B("PinkyFinger2_L", "Left Little Intermediate"),
                B("PinkyFinger3_L", "Left Little Distal"),
                B("ThumbFinger1_R", "Right Thumb Proximal"),
                B("ThumbFinger2_R", "Right Thumb Intermediate"),
                B("ThumbFinger3_R", "Right Thumb Distal"),
                B("IndexFinger1_R", "Right Index Proximal"),
                B("IndexFinger2_R", "Right Index Intermediate"),
                B("IndexFinger3_R", "Right Index Distal"),
                B("MiddleFinger1_R", "Right Middle Proximal"),
                B("MiddleFinger2_R", "Right Middle Intermediate"),
                B("MiddleFinger3_R", "Right Middle Distal"),
                B("RingFinger1_R", "Right Ring Proximal"),
                B("RingFinger2_R", "Right Ring Intermediate"),
                B("RingFinger3_R", "Right Ring Distal"),
                B("PinkyFinger1_R", "Right Little Proximal"),
                B("PinkyFinger2_R", "Right Little Intermediate"),
                B("PinkyFinger3_R", "Right Little Distal"),
                B("Chest_M", "UpperChest")
            };
        }

        private static HumanBone B(string boneName, string humanName)
        {
            return new HumanBone
            {
                boneName = boneName,
                humanName = humanName,
                limit = new HumanLimit { useDefaultValues = true }
            };
        }
    }
}
