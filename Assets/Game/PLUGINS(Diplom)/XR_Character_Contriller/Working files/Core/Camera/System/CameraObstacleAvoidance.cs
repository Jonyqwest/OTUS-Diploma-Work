using Core.Character.Capsule;
using Core.Character.Controllers;
using Core.Character.Events;
using UnityEngine;

/// <summary>
/// Не пускает камеру от третьего лица в стены. Камера остаётся на линии
/// «персонаж → обычное место камеры»: при повороте и беге она скользит по стене,
/// а персонаж не сдвигается на экране. Узкие предметы (колонны) камера огибает сбоку.
/// Когда препятствий нет, положение камеры не меняется совсем.
/// </summary>
public sealed class CameraObstacleAvoidance
{
    // Зазор между камерой и поверхностью. Меньше радиуса персонажа (0.5),
    // поэтому рядом с ним для камеры всегда есть место.
    private const float Radius = 0.2f;
    private const float Skin = 0.02f;
    // Предмет не шире этого — колонна: его огибаем, а не прыгаем к персонажу.
    private const float NarrowWidth = 2.2f;
    // Если колонна закрывает персонажа дольше, камера всё же подъезжает к нему.
    private const float NarrowHideTime = 0.35f;
    private const float PullInTime = 0.12f;
    private const float PullOutTime = 0.35f;
    private const float SideReturnTime = 0.2f;
    // Чтобы обойти колонну, камере нужно пройти почти весь её диаметр.
    private const float MaxSideOffset = 4f;
    // Боковые лучи замечают угол стены заранее, и камера подъезжает плавно.
    private const float FeelerReach = 2f;
    private const int FeelersPerSide = 3;
    // Вплотную камера оказалась бы внутри модели: прячем её, как от первого лица.
    private const float HideBodyDistance = 0.8f;
    private const float ShowBodyDistance = 1.1f;
    // При смене персонажа камера летит через всю сцену: до прилёта не мешаем.
    private const float ArrivalDistance = 12f;

    private readonly RaycastHit[] _hits = new RaycastHit[24];
    private readonly Collider[] _overlaps = new Collider[16];

    private Transform _arm;
    private Transform _target;
    private Transform _body;
    private Transform _owner;
    private BallCharacterController _controller;
    private IViewModeSwitchable _visuals;
    private SphereCollider _probe;
    private Vector3 _armLocalPosition;
    private Vector3 _sideOffset;
    private float _ratio;
    private float _ratioVelocity;
    private float _hiddenTime;
    private bool _arrived;
    private bool _bodyHidden;

    public void Attach(Transform target, Transform arm)
    {
        Detach();
        if (target == null || arm == null)
            return;

        _target = target;
        _arm = arm;
        _armLocalPosition = arm.localPosition;
        _sideOffset = Vector3.zero;
        _ratio = 1f;
        _ratioVelocity = 0f;
        _hiddenTime = 0f;
        _arrived = false;

        _controller = target.GetComponentInParent<BallCharacterController>();
        _body = _controller != null ? _controller.transform : null;
        RigBall ball = target.GetComponentInParent<RigBall>();
        _owner = ball != null ? ball.Owner : null;
        _visuals = _owner != null ? _owner.GetComponentInChildren<IViewModeSwitchable>() : null;
    }

    /// <summary>Вызывать до выхода из режима камеры: он сам вернёт плечо на место.</summary>
    public void Detach()
    {
        if (_bodyHidden)
            SetBodyHidden(false);
        if (_arm != null)
            _arm.localPosition = _armLocalPosition;
        if (_probe != null)
            Object.Destroy(_probe.gameObject);
        _probe = null;
        _arm = null;
        _target = null;
    }

    public void Tick(float dt, float boostDistanceMultiplier = 1f)
    {
        if (_arm == null || _target == null || dt <= 0f)
            return;

        // Приближение является частью желаемой позиции камеры, а не сдвигом
        // после проверки стен: эффект скорости не должен проталкивать её в геометрию.
        boostDistanceMultiplier = Mathf.Clamp(boostDistanceMultiplier, 0.1f, 1f);
        _arm.localPosition = new Vector3(
            _armLocalPosition.x,
            _armLocalPosition.y,
            _armLocalPosition.z * boostDistanceMultiplier);
        Vector3 desired = _arm.position;
        Vector3 origin = GetSafeOrigin();
        Vector3 line = desired - origin;
        float length = line.magnitude;
        if (!_arrived)
        {
            if (length > ArrivalDistance)
                return;
            _arrived = true;
        }
        if (length < 0.01f)
            return;

        Vector3 direction = line / length;
        FindLimits(origin, desired, direction, length, dt, out float wall, out float comfort);

        // Плавно подъезжаем и отъезжаем, но за поверхность стены не заходим никогда.
        _ratio = Mathf.SmoothDamp(
            _ratio, comfort, ref _ratioVelocity, comfort < _ratio ? PullInTime : PullOutTime, Mathf.Infinity, dt);
        if (_ratio > wall)
        {
            _ratio = wall;
            _ratioVelocity = Mathf.Min(_ratioVelocity, 0f);
        }
        if (comfort >= 1f && _ratio > 0.9995f)
        {
            _ratio = 1f;
            _ratioVelocity = 0f;
        }

        Vector3 onLine = origin + direction * (length * _ratio);
        Vector3 position = SlideAroundNarrow(onLine, dt);
        if (position != desired)
            _arm.position = position;

        float distance = Vector3.Distance(origin, position);
        if (_bodyHidden ? distance > ShowBodyDistance : distance < HideBodyDistance)
            SetBodyHidden(!_bodyHidden);
    }

    /// <summary>Голова может оказаться у самого потолка: поднимаемся к ней от центра тела.</summary>
    private Vector3 GetSafeOrigin()
    {
        if (_body == null)
            return _target.position;

        Vector3 start = _body.position;
        Vector3 up = _target.position - start;
        float height = up.magnitude;
        if (height < 0.01f)
            return start;

        up /= height;
        Cast(start, up, height, up, out float any, out _);
        return start + up * any;
    }

    /// <param name="wall">Доля пути, дальше которой камере нельзя.</param>
    /// <param name="comfort">Доля пути, к которой камера плавно стремится.</param>
    private void FindLimits(
        Vector3 origin, Vector3 desired, Vector3 direction, float length, float dt, out float wall, out float comfort)
    {
        Vector3 right = Vector3.Cross(Vector3.up, direction);
        right = right.sqrMagnitude > 0.0001f ? right.normalized : _arm.right;

        Cast(origin, direction, length, right, out float any, out float wide);
        wall = wide / length;
        comfort = wall;
        bool surrounded = any < length;

        for (int i = 1; i <= FeelersPerSide; i++)
        {
            float side = FeelerReach * i / (FeelersPerSide + 1);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 feeler = desired + right * (side * sign) - origin;
                float feelerLength = feeler.magnitude;
                Cast(origin, feeler / feelerLength, feelerLength, right, out float feelerAny, out float feelerWide);
                surrounded &= feelerAny < feelerLength;
                // Чем дальше луч в стороне, тем слабее он притягивает камеру.
                comfort = Mathf.Min(comfort, Mathf.Lerp(feelerWide / feelerLength, 1f, side / FeelerReach));
            }
        }

        // Ряд узких предметов — та же стена. Одиночная колонна подтягивает камеру,
        // только если персонаж остаётся за ней.
        _hiddenTime = any < Mathf.Min(wide, length) ? _hiddenTime + dt : 0f;
        if (surrounded || _hiddenTime > NarrowHideTime)
            comfort = Mathf.Min(comfort, any / length);
    }

    private void Cast(
        Vector3 origin, Vector3 direction, float length, Vector3 right, out float any, out float wide)
    {
        any = wide = length;
        int count = Physics.SphereCastNonAlloc(
            origin, Radius, direction, _hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = _hits[i];
            if (hit.distance >= wide || !IsObstacle(hit.collider))
                continue;

            float distance = Mathf.Max(0f, hit.distance - Skin);
            any = Mathf.Min(any, distance);
            Vector3 size = hit.collider.bounds.size;
            // Ширина поперёк взгляда. Считаем габарит овальным: у круглой колонны
            // она одинакова со всех сторон, а не растёт по диагонали.
            if (new Vector2(size.x * right.x, size.z * right.z).magnitude > NarrowWidth)
                wide = Mathf.Min(wide, distance);
        }
    }

    /// <summary>
    /// Обводит камеру вокруг узкого предмета. Смещение помним между кадрами: камера
    /// возвращается на линию по касательной к предмету, а не насквозь через него.
    /// </summary>
    private Vector3 SlideAroundNarrow(Vector3 onLine, float dt)
    {
        Vector3 start = PushOut(onLine + _sideOffset, out Vector3 normal);
        Vector3 back = onLine - start;
        float distance = back.magnitude;
        Vector3 position = start;
        if (distance > 0.001f)
        {
            float step = distance * (1f - Mathf.Exp(-dt / SideReturnTime));
            position = PushOut(start + back / distance * step, out Vector3 contact);
            if (contact != Vector3.zero)
                normal = contact;

            if (normal != Vector3.zero)
            {
                // Прямо по центру колонны касательной нет: выбираем сторону сами.
                Vector3 tangent = Vector3.ProjectOnPlane(back / distance, normal);
                if (tangent.sqrMagnitude < 0.0004f)
                    tangent = Vector3.Cross(Vector3.up, normal);
                if (tangent.sqrMagnitude > 0.0001f)
                    position = PushOut(start + tangent.normalized * step, out _);
            }
        }

        Vector3 offset = position - onLine;
        float shift = offset.magnitude;
        if (shift < 0.001f || shift > MaxSideOffset)
        {
            _sideOffset = Vector3.zero;
            return onLine;
        }

        // Огибая колонну, не заходим в стену рядом с ней.
        Vector3 side = offset / shift;
        Cast(onLine, side, shift, Vector3.Cross(Vector3.up, side), out _, out float free);
        _sideOffset = side * free;
        return onLine + _sideOffset;
    }

    private Vector3 PushOut(Vector3 position, out Vector3 normal)
    {
        normal = Vector3.zero;
        for (int pass = 0; pass < 4; pass++)
        {
            int count = Physics.OverlapSphereNonAlloc(
                position, Radius, _overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool moved = false;
            for (int i = 0; i < count; i++)
            {
                Collider other = _overlaps[i];
                if (!IsObstacle(other) || !Physics.ComputePenetration(
                        GetProbe(), position, Quaternion.identity,
                        other, other.transform.position, other.transform.rotation,
                        out Vector3 away, out float depth))
                    continue;

                position += away * (depth + 0.001f);
                normal = away;
                moved = true;
            }
            if (!moved)
                break;
        }
        return position;
    }

    private bool IsObstacle(Collider other)
    {
        // Вис — особый контакт: удерживаемая плита не должна прижимать камеру
        // к телу и включать скрытие меша. Остальные стены работают как обычно.
        if (_controller != null && _controller.IsHeldLedgeCollider(other))
            return false;

        // Подвижные предметы и персонажи камеру не толкают.
        Rigidbody body = other.attachedRigidbody;
        if (body != null && !body.isKinematic)
            return false;

        Transform transform = other.transform;

        // Игроки, NPC и боты гонки — не препятствия для камеры. Их коллайдеры
        // часто кинематические или вовсе без Rigidbody, поэтому проверки одной
        // только физики мало: при подходе вплотную камера должна смотреть сквозь
        // соперника, а не приближаться к нему и не обходить его сбоку.
        if (other is CharacterController ||
            other.GetComponentInParent<IControllable>() != null ||
            other.GetComponentInChildren<IControllable>() != null ||
            other.GetComponentInParent<BallCharacterController>() != null ||
            other.GetComponentInParent<ISlideKnockdownTarget>() != null ||
            other.GetComponentInParent<RigBall>() != null ||
            other.GetComponentInParent<CharacterController>() != null)
        {
            return false;
        }

        return !(_body != null && transform.IsChildOf(_body)) &&
               !(_owner != null && transform.IsChildOf(_owner)) &&
               !transform.IsChildOf(_arm.root);
    }

    private SphereCollider GetProbe()
    {
        if (_probe != null)
            return _probe;

        GameObject probe = new GameObject("CameraObstacleProbe") { hideFlags = HideFlags.HideInHierarchy };
        probe.transform.position = Vector3.down * 10000f;
        _probe = probe.AddComponent<SphereCollider>();
        _probe.isTrigger = true;
        _probe.radius = Radius;
        return _probe;
    }

    private void SetBodyHidden(bool hidden)
    {
        _bodyHidden = hidden;
        // Аватар мог быть уничтожен вместе со сценой.
        if (_visuals == null || (_visuals is Object visuals && visuals == null))
            return;

        if (hidden) _visuals.SetFirstPersonView();
        else _visuals.SetThirdPersonView();
    }
}
