using System.Collections.Generic;
using UnityEngine;

namespace Core.Character.Animation
{
    /// <summary>
    /// Не даёт ступням уходить под пол. Клипы сняты на другой скелет, а у модели
    /// высокие когтистые ступни, поэтому подошва в опоре оказывалась ниже земли.
    /// Работает после Animator, в LateUpdate, только на подъём: шаг в воздухе не трогает.
    /// </summary>
    public sealed class FootGrounding
    {
        private const float MaxRootLift = 0.2f;
        private const float MaxBodyLift = 0.3f;
        private const float MaxFootLift = 0.4f;
        private const float BodyLiftSmooth = 10f;
        private const float WeightRate = 8f;
        // Ступня входит в пол плавно, но край ступеньки меняет высоту пола скачком.
        private const float FootLiftRate = 6f;
        private const float KneeAxisWeight = 0.2f;
        private const float HyperextensionFade = 0.06f;
        private const float RayUp = 0.5f;
        private const float RayDown = 1.5f;

        private sealed class Leg
        {
            public Transform Hip;
            public Transform Knee;
            public Transform Ankle;
            public readonly List<Transform> Bones = new List<Transform>();
            public readonly List<Vector3> Points = new List<Vector3>();
            public Vector3 KneeAxis;
            public float Lift;
        }

        private readonly Transform _root;
        private readonly Transform _body;
        private readonly Vector3 _rootLocalPosition;
        private readonly Leg _left;
        private readonly Leg _right;
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        private float _rootWeight;
        private float _footWeight;
        private float _bodyLift;

        /// <param name="body">Физическое тело персонажа: его коллайдеры — не пол.</param>
        public static FootGrounding Create(Animator animator, Transform body)
        {
            // Корень аватара каждый кадр ставит FallowModelFromCapsul,
            // поднимать можно только вложенную в него модель.
            if (animator == null || !animator.isHuman || body == null || animator.transform.parent == null)
                return null;

            Leg left = CreateLeg(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg,
                HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes);
            Leg right = CreateLeg(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
                HumanBodyBones.RightFoot, HumanBodyBones.RightToes);
            return left == null || right == null ? null : new FootGrounding(animator.transform, body, left, right);
        }

        private FootGrounding(Transform root, Transform body, Leg left, Leg right)
        {
            _root = root;
            _body = body;
            _rootLocalPosition = root.localPosition;
            _left = left;
            _right = right;
        }

        /// <summary>Возвращает модель на место, если посадку отключили.</summary>
        public void Reset()
        {
            if (_root != null)
                _root.localPosition = _rootLocalPosition;
            _rootWeight = _footWeight = _bodyLift = _left.Lift = _right.Lift = 0f;
        }

        public void Apply(bool grounded, bool plantFeet, LayerMask groundMask, float dt)
        {
            if (_root == null || _body == null || dt <= 0f)
                return;

            _rootWeight = Mathf.MoveTowards(_rootWeight, grounded ? 1f : 0f, WeightRate * dt);
            _footWeight = Mathf.MoveTowards(_footWeight, plantFeet ? 1f : 0f, WeightRate * dt);

            // Смещение каждый кадр считаем от исходного места, поэтому оно не копится.
            _root.localPosition = _rootLocalPosition;
            Vector3 rootPosition = _root.position;

            // 1. Корень модели — на поверхность пола под персонажем.
            float rootLift = 0f;
            if (_rootWeight > 0f && TryGetGround(rootPosition, groundMask, out Plane floor))
                rootLift = Mathf.Clamp(HeightBelow(floor, rootPosition), 0f, MaxRootLift) * _rootWeight;

            // 2. Если в пол уходят обе ступни, поднимаем тело, а не сгибаем колени.
            float leftDepth = _footWeight > 0f ? Depth(_left, groundMask) - rootLift : 0f;
            float rightDepth = _footWeight > 0f ? Depth(_right, groundMask) - rootLift : 0f;
            float bodyLift = Mathf.Clamp(Mathf.Min(leftDepth, rightDepth), 0f, MaxBodyLift) * _footWeight;
            _bodyLift = Mathf.Lerp(_bodyLift, bodyLift, 1f - Mathf.Exp(-BodyLiftSmooth * dt));

            _root.position = rootPosition + Vector3.up * (rootLift + _bodyLift);

            // 3. Остаток каждая нога убирает сама.
            Plant(_left, leftDepth - _bodyLift, dt);
            Plant(_right, rightDepth - _bodyLift, dt);
        }

        private void Plant(Leg leg, float depth, float dt)
        {
            float target = Mathf.Clamp(depth, 0f, MaxFootLift) * _footWeight;
            leg.Lift = Mathf.MoveTowards(leg.Lift, target, FootLiftRate * dt);
            if (leg.Lift < 0.0005f)
                return;

            Quaternion footRotation = leg.Ankle.rotation;
            Vector3 hip = leg.Hip.position;
            Vector3 knee = leg.Knee.position;
            Vector3 ankle = leg.Ankle.position;
            Vector3 target3 = ankle + Vector3.up * leg.Lift;

            float thigh = Vector3.Distance(hip, knee);
            float shin = Vector3.Distance(knee, ankle);
            float reach = Mathf.Clamp(
                Vector3.Distance(hip, target3), Mathf.Abs(thigh - shin) + 0.01f, thigh + shin - 0.001f);

            // Сгибаем колено в той же плоскости, где оно согнуто клипом. У почти прямой
            // ноги эта плоскость случайна и колено выворачивало, поэтому добавляем
            // собственную ось сустава: с ней колено всегда идёт вперёд.
            Vector3 thighDirection = (knee - hip) / thigh;
            Vector3 shinDirection = (ankle - knee) / shin;
            Vector3 joint = Vector3.ProjectOnPlane(
                leg.Hip.TransformDirection(leg.KneeAxis), thighDirection).normalized;
            Vector3 bend = Vector3.Cross(thighDirection, shinDirection);
            if (Vector3.Dot(bend, joint) < 0f)
                bend = Vector3.zero;
            Vector3 axis = (bend + joint * KneeAxisWeight).normalized;

            float current = Vector3.SignedAngle(thighDirection, shinDirection, axis);
            float needed = 180f - Mathf.Acos(Mathf.Clamp(
                (thigh * thigh + shin * shin - reach * reach) / (2f * thigh * shin), -1f, 1f)) * Mathf.Rad2Deg;
            // В клипах колено местами выгнуто назад. Переводим его вперёд постепенно,
            // по мере подъёма ступни, а не за один кадр.
            if (current < 0f)
                needed = Mathf.Lerp(current, needed, leg.Lift / HyperextensionFade);
            leg.Knee.rotation = Quaternion.AngleAxis(needed - current, axis) * leg.Knee.rotation;
            leg.Hip.rotation = Quaternion.FromToRotation(
                leg.Ankle.position - hip, target3 - hip) * leg.Hip.rotation;
            leg.Ankle.rotation = footRotation;
        }

        /// <summary>На сколько самая низкая точка подошвы ниже пола; отрицательно — выше.</summary>
        private float Depth(Leg leg, LayerMask groundMask)
        {
            if (!TryGetGround(leg.Ankle.position, groundMask, out Plane floor))
                return -1f;

            float depth = -1f;
            for (int i = 0; i < leg.Points.Count; i++)
                depth = Mathf.Max(depth, HeightBelow(floor, leg.Bones[i].TransformPoint(leg.Points[i])));
            return depth;
        }

        private static float HeightBelow(Plane floor, Vector3 point) =>
            -floor.GetDistanceToPoint(point) / floor.normal.y;

        private bool TryGetGround(Vector3 point, LayerMask groundMask, out Plane floor)
        {
            Vector3 origin = new Vector3(point.x, _body.position.y + RayUp, point.z);
            int count = Physics.RaycastNonAlloc(
                origin, Vector3.down, _hits, RayUp + RayDown, groundMask, QueryTriggerInteraction.Ignore);

            floor = default;
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];
                // Стены и собственные коллайдеры полом не считаем.
                if (hit.distance >= nearest || hit.normal.y < 0.5f ||
                    hit.transform.IsChildOf(_body) || hit.transform.IsChildOf(_root.parent))
                    continue;

                nearest = hit.distance;
                floor = new Plane(hit.normal, hit.point);
            }
            return nearest < float.MaxValue;
        }

        private static Leg CreateLeg(
            Animator animator, HumanBodyBones hip, HumanBodyBones knee, HumanBodyBones ankle, HumanBodyBones toes)
        {
            Leg leg = new Leg
            {
                Hip = animator.GetBoneTransform(hip),
                Knee = animator.GetBoneTransform(knee),
                Ankle = animator.GetBoneTransform(ankle)
            };
            if (leg.Hip == null || leg.Knee == null || leg.Ankle == null)
                return null;

            leg.KneeAxis = leg.Hip.InverseTransformDirection(animator.transform.right);

            foreach (SkinnedMeshRenderer skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                AddSolePoints(leg, skin);

            // Сетку прочитать нельзя: берём точки на полу под лодыжкой и носком в исходной позе.
            if (leg.Points.Count == 0)
            {
                AddRestPoint(leg, leg.Ankle, animator.transform);
                Transform toe = animator.GetBoneTransform(toes);
                if (toe != null)
                    AddRestPoint(leg, toe, animator.transform);
            }
            return leg;
        }

        private static void AddRestPoint(Leg leg, Transform bone, Transform root)
        {
            Vector3 local = root.InverseTransformPoint(bone.position);
            local.y = 0f;
            leg.Bones.Add(bone);
            leg.Points.Add(bone.InverseTransformPoint(root.TransformPoint(local)));
        }

        /// <summary>
        /// Крайние точки ступни по каждой её кости. Подошву определяют только они,
        /// перебирать всю сетку каждый кадр не нужно.
        /// </summary>
        private static void AddSolePoints(Leg leg, SkinnedMeshRenderer skin)
        {
            Mesh mesh = skin.sharedMesh;
            if (mesh == null || !mesh.isReadable)
                return;

            Transform[] bones = skin.bones;
            BoneWeight[] weights = mesh.boneWeights;
            Matrix4x4[] bindposes = mesh.bindposes;
            Vector3[] vertices = mesh.vertices;
            for (int b = 0; b < bones.Length && b < bindposes.Length; b++)
            {
                if (bones[b] == null || !bones[b].IsChildOf(leg.Ankle))
                    continue;

                List<Vector3> points = new List<Vector3>();
                for (int v = 0; v < weights.Length; v++)
                {
                    if (weights[v].boneIndex0 == b && weights[v].weight0 > 0f)
                        points.Add(bindposes[b].MultiplyPoint3x4(vertices[v]));
                }

                HashSet<int> extremes = new HashSet<int>();
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    if (points.Count == 0 || (x == 0 && y == 0 && z == 0))
                        continue;
                    Vector3 direction = new Vector3(x, y, z);
                    int best = 0;
                    for (int i = 1; i < points.Count; i++)
                    {
                        if (Vector3.Dot(points[i], direction) > Vector3.Dot(points[best], direction))
                            best = i;
                    }
                    extremes.Add(best);
                }

                foreach (int index in extremes)
                {
                    leg.Bones.Add(bones[b]);
                    leg.Points.Add(points[index]);
                }
            }
        }
    }
}
