using System.Collections.Generic;
using UnityEngine;

namespace Core.Character.Animation
{
    /// <summary>
    /// Не пускает крылья сквозь стены: крыло складывается вдоль поверхности.
    /// Работает после Animator, в LateUpdate. Поворот делится между всеми костями
    /// от плеча до касания, поэтому крыло изгибается целиком, а не ломается у стены.
    /// Когда препятствий рядом нет, поза из клипа не меняется совсем.
    /// </summary>
    public sealed class WingObstacleAvoidance
    {
        private const string RootName = "Root_wing";
        // Зазор между перьями и поверхностью.
        private const float Skin = 0.02f;
        private const int Iterations = 12;
        // За один проход кость поворачивается не больше чем на столько градусов.
        private const float MaxStep = 20f;
        // За это время крыло расправляется, когда стена отпустила его.
        private const float ReturnTime = 0.15f;
        // Угол стены или столб задевает крыло внезапно: поправка догоняет его за пару кадров,
        // а не бросает кость на десятки градусов сразу. Взмах самого клипа предел расширяет.
        private const float MaxCorrectionSpeed = 900f;
        private const float AnimationSpeedShare = 1.5f;
        // Крыло, упёршееся в стену прямо, складывается назад и наружу, а не вперёд.
        private const float FoldBias = 1.2f;
        // Часть крыла за местом касания настолько разворачивается обратно, к позе клипа.
        private const float Unfold = 0.5f;
        // Насколько легче гнутся кости у кончика, чем у плеча.
        private const float TipFlexibility = 3f;
        // Кость прошла препятствие насквозь, если выталкивает её на такую глубину за плечо.
        private const float CrossingDepth = 0.1f;

        private sealed class Bone
        {
            public Transform Transform;
            public int Parent;
            // Кости одной ветки идут подряд: потомки занимают индексы до End.
            public int End;
            public float Flexibility;
            public Quaternion Align;
            public Vector3 Center;
            public Vector3 Extents;
            public Vector3 Tip;
            public BoxCollider Probe;

            public Vector3 Position;
            public Quaternion Rotation;
            public Quaternion Animated;
            public float AnimatedStep;
            public Quaternion Written;
            public Quaternion Correction = Quaternion.identity;
            public bool HasWritten;

            public Collider Blocker;
            public Vector3 BlockNormal;
            public float BlockOffset;
        }

        private sealed class Wing
        {
            public readonly List<Bone> Bones = new List<Bone>();
            public float Reach;
        }

        private readonly Transform _root;
        private readonly Transform _model;
        private readonly Transform _owner;
        private readonly Transform _body;
        private readonly List<Wing> _wings = new List<Wing>();
        private readonly Collider[] _overlaps = new Collider[32];
        private readonly List<Collider> _obstacles = new List<Collider>();
        private GameObject _probes;

        /// <param name="owner">Корень персонажа: его коллайдеры — не препятствия.</param>
        /// <param name="body">Физическое тело персонажа; у неуправляемого его нет.</param>
        public static WingObstacleAvoidance Create(Animator animator, Transform owner, Transform body)
        {
            if (animator == null)
                return null;

            Transform root = null;
            foreach (Transform candidate in animator.GetComponentsInChildren<Transform>(true))
            {
                if (candidate.name == RootName)
                    root = candidate;
            }
            if (root == null || root.childCount == 0)
                return null;

            WingObstacleAvoidance avoidance = new WingObstacleAvoidance(animator.transform, root, owner, body);
            return avoidance._wings.Count > 0 ? avoidance : null;
        }

        private WingObstacleAvoidance(Transform model, Transform root, Transform owner, Transform body)
        {
            _model = model;
            _root = root;
            _owner = owner != null ? owner : model;
            _body = body;
            _probes = new GameObject("WingObstacleProbes") { hideFlags = HideFlags.HideInHierarchy };
            _probes.transform.position = Vector3.down * 10000f;
            // Персонаж может пережить смену сцены, зонды должны пережить её вместе с ним.
            Object.DontDestroyOnLoad(_probes);

            Dictionary<Transform, List<Vector3>> points = CollectMeshPoints(model, root);
            foreach (Transform child in root)
            {
                Wing wing = new Wing();
                AddBones(wing, child, -1, points);
                if (wing.Bones.Count < 2)
                    continue;

                int depth = 0;
                foreach (Bone bone in wing.Bones)
                    depth = Mathf.Max(depth, Depth(wing, bone));
                foreach (Bone bone in wing.Bones)
                {
                    bone.Flexibility = Mathf.Lerp(1f, TipFlexibility, Depth(wing, bone) / (float)depth);
                    wing.Reach = Mathf.Max(wing.Reach, ChainLength(wing, bone));
                }
                _wings.Add(wing);
            }
        }

        /// <summary>Возвращает крыльям позу клипа и убирает служебные коллайдеры.</summary>
        public void Dispose()
        {
            foreach (Wing wing in _wings)
            foreach (Bone bone in wing.Bones)
            {
                if (bone.HasWritten && bone.Transform != null && bone.Transform.localRotation.Equals(bone.Written))
                    bone.Transform.localRotation = bone.Animated;
            }
            if (_probes != null)
                Object.Destroy(_probes);
            _probes = null;
        }

        public void Apply(float dt)
        {
            if (_root == null || _probes == null)
                return;

            foreach (Wing wing in _wings)
            {
                bool active = Restore(wing);
                if (FindObstacles(wing))
                {
                    LoadPose(wing, dt);
                    active |= Solve(wing);
                }
                else if (active)
                {
                    LoadPose(wing, dt);
                }

                if (active)
                    WritePose(wing, dt);
            }
        }

        /// <summary>
        /// Запоминает позу клипа. Если Animator в этом кадре её не записал (пауза),
        /// в костях лежит наша прошлая поправка, и второй раз добавлять её нельзя.
        /// </summary>
        private static bool Restore(Wing wing)
        {
            bool corrected = false;
            foreach (Bone bone in wing.Bones)
            {
                Quaternion previous = bone.Animated;
                Quaternion current = bone.Transform.localRotation;
                if (bone.HasWritten && current.Equals(bone.Written))
                    bone.Transform.localRotation = bone.Animated;
                else
                    bone.Animated = current;
                bone.AnimatedStep = Quaternion.Angle(previous, bone.Animated);
                bone.HasWritten = false;
                corrected |= bone.Correction != Quaternion.identity;
            }
            return corrected;
        }

        private bool FindObstacles(Wing wing)
        {
            _obstacles.Clear();
            int count = Physics.OverlapSphereNonAlloc(
                wing.Bones[0].Transform.position, wing.Reach, _overlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = _overlaps[i];
                // Подвижные предметы крыло задевает, но под них не складывается.
                Rigidbody body = other.attachedRigidbody;
                if ((body == null || body.isKinematic) && !other.transform.IsChildOf(_owner) &&
                    (_body == null || !other.transform.IsChildOf(_body)))
                    _obstacles.Add(other);
            }
            return _obstacles.Count > 0;
        }

        /// <summary>Поза клипа плюс прошлая поправка, которая постепенно сходит на нет.</summary>
        private static void LoadPose(Wing wing, float dt)
        {
            List<Bone> bones = wing.Bones;
            float fade = 1f - Mathf.Exp(-dt / ReturnTime);
            foreach (Bone bone in bones)
            {
                bone.Position = bone.Transform.position;
                bone.Rotation = bone.Transform.rotation;
            }
            for (int i = 0; i < bones.Count; i++)
            {
                Bone bone = bones[i];
                if (bone.Correction == Quaternion.identity)
                    continue;

                Quaternion correction = Quaternion.Slerp(bone.Correction, Quaternion.identity, fade);
                Quaternion parent = bone.Rotation * Quaternion.Inverse(bone.Animated);
                Rotate(bones, i, parent * correction * Quaternion.Inverse(parent));
            }
        }

        private bool Solve(Wing wing)
        {
            List<Bone> bones = wing.Bones;
            float side = Vector3.Dot(bones[0].Position - _root.position, _model.right) < 0f ? -1f : 1f;
            Vector3 fold = (-_model.forward + _model.right * (0.5f * side) + _model.up * 0.05f).normalized;
            bool touched = false;
            for (int iteration = 0; iteration < Iterations; iteration++)
            {
                bool moved = false;
                foreach (Bone bone in bones)
                    bone.Blocker = null;
                for (int i = 0; i < bones.Count; i++)
                {
                    foreach (Collider obstacle in _obstacles)
                        moved |= Push(bones, i, obstacle, fold);
                }
                if (!moved)
                    break;
                touched = true;
            }
            return touched;
        }

        private static bool Push(List<Bone> bones, int index, Collider obstacle, Vector3 fold)
        {
            Bone bone = bones[index];
            if (!TryGetSurface(bones, bone, obstacle, out Vector3 normal, out float offset))
                return false;

            // Плечо может само лежать на полу: дальше его плоскости крыло не отгибаем.
            offset = Mathf.Min(offset, Vector3.Dot(bones[0].Position, normal));
            Vector3 point = LowestCorner(bone, normal);
            float depth = offset - Vector3.Dot(point, normal);
            if (depth < 0.0005f)
                return false;

            Vector3 slide = Vector3.ProjectOnPlane(fold, normal) * FoldBias;
            float total = 0f;
            for (int i = index; i >= 0; i = bones[i].Parent)
            {
                float effect = Effect(bones[i], point, normal, slide, out _);
                total += effect * effect * bones[i].Flexibility;
            }
            if (total < 1e-6f)
                return false;

            // От плеча к кончику, каждая кость берёт долю по своему плечу рычага.
            float share = depth / total;
            Quaternion totalTurn = Quaternion.identity;
            for (int i = index; i >= 0; i = bones[i].Parent)
            {
                float effect = Effect(bones[i], point, normal, slide, out Vector3 axis);
                if (effect <= 0f)
                    continue;
                float angle = Mathf.Min(share * effect * bones[i].Flexibility * Mathf.Rad2Deg, MaxStep);
                Quaternion turn = Quaternion.AngleAxis(angle, axis);
                point = bones[i].Position + turn * (point - bones[i].Position);
                Rotate(bones, i, turn);
                totalTurn = turn * totalTurn;
            }

            Quaternion unfold = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(totalTurn), Unfold);
            for (int i = index + 1; i < bone.End; i = bones[i].End)
                Rotate(bones, i, unfold);
            return true;
        }

        /// <summary>На сколько метров точка отойдёт от поверхности при повороте кости на радиан.</summary>
        private static float Effect(Bone bone, Vector3 point, Vector3 normal, Vector3 slide, out Vector3 axis)
        {
            Vector3 arm = point - bone.Position;
            axis = Vector3.zero;
            float length = arm.magnitude;
            if (length < 0.02f)
                return 0f;

            // Чем прямее кость смотрит в стену, тем сильнее уводим её назад.
            // Лёжа вдоль стены, она только отодвигается, лишнего не складывается.
            float facing = Mathf.Max(0f, -Vector3.Dot(arm, normal) / length);
            axis = Vector3.Cross(arm, normal + slide * facing);
            float size = axis.magnitude;
            if (size < 1e-5f)
                return 0f;

            axis /= size;
            return Mathf.Max(Vector3.Dot(Vector3.Cross(axis, arm), normal), 0.25f * length);
        }

        /// <summary>Плоскость, за которую кость не должна заходить.</summary>
        private static bool TryGetSurface(
            List<Bone> bones, Bone bone, Collider obstacle, out Vector3 normal, out float offset)
        {
            // Родитель проткнул стену: вся остальная ветка должна вернуться на его сторону.
            Bone parent = bone.Parent >= 0 ? bones[bone.Parent] : null;
            if (parent != null && parent.Blocker == obstacle)
            {
                normal = parent.BlockNormal;
                offset = parent.BlockOffset;
                Block(bone, obstacle, normal, offset);
                return true;
            }

            normal = Vector3.zero;
            offset = 0f;
            if (bone.Probe == null || !Physics.ComputePenetration(
                    bone.Probe, bone.Position, bone.Rotation * bone.Align,
                    obstacle, obstacle.transform.position, obstacle.transform.rotation,
                    out normal, out float depth))
                return false;

            offset = Vector3.Dot(LowestCorner(bone, normal), normal) + depth;
            if (Vector3.Dot(bone.Position, normal) > offset - CrossingDepth)
                return true;

            // Кратчайший выход — по другую сторону тонкой стены. Берём ту грань,
            // через которую кость в неё вошла.
            Vector3 line = bone.Rotation * bone.Tip;
            if (obstacle.Raycast(new Ray(bone.Position, line), out RaycastHit hit, line.magnitude))
            {
                normal = hit.normal;
                offset = Vector3.Dot(hit.point, normal) + Skin;
                Block(bone, obstacle, normal, offset);
            }
            return true;
        }

        private static void Block(Bone bone, Collider obstacle, Vector3 normal, float offset)
        {
            bone.Blocker = obstacle;
            bone.BlockNormal = normal;
            bone.BlockOffset = offset;
        }

        private static Vector3 LowestCorner(Bone bone, Vector3 normal)
        {
            Quaternion rotation = bone.Rotation * bone.Align;
            Vector3 local = Quaternion.Inverse(rotation) * normal;
            Vector3 corner = bone.Center - new Vector3(
                Mathf.Sign(local.x) * bone.Extents.x,
                Mathf.Sign(local.y) * bone.Extents.y,
                Mathf.Sign(local.z) * bone.Extents.z);
            return bone.Position + rotation * corner;
        }

        private static void Rotate(List<Bone> bones, int index, Quaternion turn)
        {
            Vector3 pivot = bones[index].Position;
            for (int i = index; i < bones[index].End; i++)
            {
                Bone bone = bones[i];
                bone.Position = pivot + turn * (bone.Position - pivot);
                bone.Rotation = turn * bone.Rotation;
            }
        }

        private static void WritePose(Wing wing, float dt)
        {
            foreach (Bone bone in wing.Bones)
            {
                Quaternion parent = bone.Parent >= 0
                    ? wing.Bones[bone.Parent].Rotation
                    : bone.Transform.parent.rotation;
                Quaternion correction =
                    (Quaternion.Inverse(parent) * bone.Rotation * Quaternion.Inverse(bone.Animated)).normalized;
                bone.Correction = Quaternion.RotateTowards(
                    bone.Correction, correction, MaxCorrectionSpeed * dt + AnimationSpeedShare * bone.AnimatedStep);
                if (Quaternion.Angle(bone.Correction, Quaternion.identity) < 0.05f)
                {
                    bone.Correction = Quaternion.identity;
                    continue;
                }

                bone.Transform.localRotation = bone.Correction * bone.Animated;
                bone.Written = bone.Transform.localRotation;
                bone.HasWritten = true;
            }
        }

        private int AddBones(Wing wing, Transform transform, int parent, Dictionary<Transform, List<Vector3>> points)
        {
            int index = wing.Bones.Count;
            Bone bone = new Bone { Transform = transform, Parent = parent, Align = Quaternion.identity };
            wing.Bones.Add(bone);
            float scale = Mathf.Abs(transform.lossyScale.x);
            if (transform.childCount > 0)
                bone.Tip = transform.GetChild(0).localPosition * scale;

            if (points.TryGetValue(transform, out List<Vector3> cloud))
            {
                // Коробку кладём вдоль кости: так она плотнее облегает перья.
                if (bone.Tip.sqrMagnitude > 0.01f)
                    bone.Align = Quaternion.LookRotation(bone.Tip, Vector3.up);
                Quaternion toBox = Quaternion.Inverse(bone.Align);
                Bounds bounds = new Bounds(toBox * bone.Tip, Vector3.zero);
                bounds.Encapsulate(Vector3.zero);
                foreach (Vector3 point in cloud)
                    bounds.Encapsulate(toBox * (point * scale));

                bone.Center = bounds.center;
                bone.Extents = bounds.extents + Vector3.one * Skin;
                bone.Probe = _probes.AddComponent<BoxCollider>();
                bone.Probe.isTrigger = true;
                bone.Probe.center = bone.Center;
                bone.Probe.size = bone.Extents * 2f;
            }

            foreach (Transform child in transform)
                AddBones(wing, child, index, points);
            bone.End = wing.Bones.Count;
            return index;
        }

        private static int Depth(Wing wing, Bone bone)
        {
            int depth = 0;
            for (int i = bone.Parent; i >= 0; i = wing.Bones[i].Parent)
                depth++;
            return depth;
        }

        private static float ChainLength(Wing wing, Bone bone)
        {
            float length = bone.Center.magnitude + bone.Extents.magnitude;
            while (bone.Parent >= 0)
            {
                Bone parent = wing.Bones[bone.Parent];
                length += Vector3.Distance(bone.Transform.position, parent.Transform.position);
                bone = parent;
            }
            return length;
        }

        /// <summary>Вершины сетки в осях той кости, которая двигает их сильнее всего.</summary>
        private static Dictionary<Transform, List<Vector3>> CollectMeshPoints(Transform model, Transform root)
        {
            Dictionary<Transform, List<Vector3>> points = new Dictionary<Transform, List<Vector3>>();
            foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = skin.sharedMesh;
                Transform[] bones = skin.bones;
                if (mesh == null || !mesh.isReadable ||
                    !System.Array.Exists(bones, b => b != null && b != root && b.IsChildOf(root)))
                    continue;

                BoneWeight[] weights = mesh.boneWeights;
                Matrix4x4[] bindposes = mesh.bindposes;
                Vector3[] vertices = mesh.vertices;
                for (int v = 0; v < weights.Length; v++)
                {
                    int index = weights[v].boneIndex0;
                    Transform bone = index < bones.Length ? bones[index] : null;
                    if (bone == null || weights[v].weight0 <= 0f || !bone.IsChildOf(root))
                        continue;
                    if (!points.TryGetValue(bone, out List<Vector3> cloud))
                        points[bone] = cloud = new List<Vector3>();
                    cloud.Add(bindposes[index].MultiplyPoint3x4(vertices[v]));
                }
            }

            // Сетку прочитать нельзя: считаем перо тонким стержнем вдоль кости.
            if (points.Count == 0)
            {
                foreach (Transform bone in root.GetComponentsInChildren<Transform>(true))
                {
                    if (bone != root && bone.childCount > 0)
                        points[bone] = new List<Vector3> { Vector3.one * 0.03f, Vector3.one * -0.03f };
                }
            }
            return points;
        }
    }
}
