using UnityEngine;

public class ThirdPersonMode : ICameraMode
{
    private ThirdPersonSettings settings;

    private CameraContext ctx;
    private Vector3 smoothVelocity = Vector3.zero;
    private Transform cachedAutoLookPivot;
    private Transform cachedHeadPivot;
    private Transform cachedCameraArm;
    private GameObject debugTargetSphere;
    private MovementPivotController movementPivotController;
    private ICameraDevice _device;
    private Vector3 lastStableForward = Vector3.forward;
    private Core.Character.Controllers.BallCharacterController _characterController;
    private float _currentFollowSmoothTime;

    // Поворот от A/D копится шагами физики (50 Гц). Камера проходит тот же угол,
    // но плавно: иначе на части кадров она стояла, на остальных прыгала.
    private const float SteeringSmoothTime = 0.06f;
    private const float ReturnSmoothTime = 0.12f;
    private const float ReturnStopTime = 0.1f;
    private float _steeringBacklog;   // сколько градусов от A/D камера ещё не прошла
    private float _steeringVelocity;
    private float _returnVelocity;

    public void Enter(CameraContext context)
    {
        

        ctx = context;

        settings = ctx.Settings.thirdPersonSettings;
        _steeringBacklog = _steeringVelocity = _returnVelocity = 0f;
        _currentFollowSmoothTime = Mathf.Max(0.001f, settings.SmoothTime);
        cachedAutoLookPivot = ctx.AutoLook;
        cachedHeadPivot = ctx.HeadPivot;
        cachedCameraArm = ctx.Arm;
        _device = ctx.Device;
        movementPivotController = ctx.RigRoot.GetComponentInChildren<MovementPivotController>();

        if (ctx.Target != null)
            _characterController = ctx.Target.GetComponentInParent<Core.Character.Controllers.BallCharacterController>();


        if (cachedCameraArm != null)
            cachedCameraArm.localPosition = new Vector3(0f, 0f, -settings.Distance);


        if (ctx.RigRoot != null)
        {
            if (settings.debugShowOrientationTargetShow)
            {
                debugTargetSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                debugTargetSphere.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
            }
            else
            {
                debugTargetSphere = new GameObject();
            }
            debugTargetSphere.name = "OrientationTarget";
            debugTargetSphere.transform.SetParent(ctx.RigRoot, false);

        }
    }

    public void Exit()
    {
        if (cachedCameraArm)
            cachedCameraArm.localPosition = new Vector3(0, 0, 0);

        if (debugTargetSphere)
            GameObject.Destroy(debugTargetSphere);
    }

    public Vector3 GetDesiredRigPosition(float dt)
    {
        return ctx.Target?.position + Vector3.up * settings.Height ?? Vector3.zero;
    }

    public void Tick(float dt)
    {
        if (ctx.Target is null || ctx.RigRoot is null)
            return;

        // 1. RigRoot следует за персонажем. В полёте задержка уменьшается,
        // но само значение SmoothTime переключается плавно, без рывка камеры.
        bool isFlying = _characterController != null && _characterController.IsFlying;
        float targetSmoothTime = isFlying ? settings.FlightSmoothTime : settings.SmoothTime;
        if (_characterController != null && _characterController.Boost != null)
        {
            BallCharacterConfig config = _characterController.Runtime.characterConfig;
            float boostFollowMultiplier = Mathf.Lerp(
                1f,
                Mathf.Clamp(config.boostCameraFollowSmoothMultiplier, 0.1f, 1f),
                _characterController.Boost.Blend);
            targetSmoothTime *= boostFollowMultiplier;
        }
        float followBlend = 1f - Mathf.Exp(-Mathf.Max(0f, settings.FlightFollowBlendSpeed) * dt);
        _currentFollowSmoothTime = Mathf.Lerp(
            _currentFollowSmoothTime,
            Mathf.Max(0.001f, targetSmoothTime),
            followBlend);

        ctx.RigRoot.position = Vector3.SmoothDamp(
            ctx.RigRoot.position,
            GetDesiredRigPosition(dt),
            ref smoothVelocity,
            _currentFollowSmoothTime,
            Mathf.Infinity,
            dt
        );

        
        // 3. Debug target sphere
        if (debugTargetSphere)
        {

            Vector3 forwardDir = ctx.Target.forward;
            Vector3 targetPos = ctx.Target.position + forwardDir * 2.0f;

            if (cachedAutoLookPivot)
                targetPos.y = cachedAutoLookPivot.position.y;
            else
                targetPos.y = ctx.Target.position.y + settings.Height;

            debugTargetSphere.transform.position = targetPos;
        }

        // 4. Автовозврат
        HandleAutoLookReturn(dt);
        movementPivotController?.Tick(dt);
    }

    private void HandleAutoLookReturn(float dt)
    {
        // На паузе SmoothDamp с нулевым шагом времени портит скорость (NaN).
        if (dt <= 0f)
            return;

        if (cachedAutoLookPivot is null ||
            cachedHeadPivot is null ||
            debugTargetSphere is null ||
            movementPivotController is null)
            return;

        if (!(ctx.Device is DesktopCameraDevice desktopDevice))
            return;

        float steeringLookYaw = _characterController != null
            ? _characterController.ConsumeSteeringLookYaw()
            : 0f;

        // bool isMouseIdle = (Time.time - desktopDevice.LastMouseActivityTime_) > settings.IdleMouseTimeout;
        if (desktopDevice.IsMouseEnable)
        {
            desktopDevice.ResetPitchReturn();

            // A/D поворачивает базу взгляда, а локальный yaw мыши остаётся
            // относительным доруливанием и не сбрасывает поворот персонажа.
            FollowSteering(steeringLookYaw, dt);

            var targetForward = _device.OrientalRotation * ctx.AutoLook.forward;
            targetForward.y = 0;
            if (targetForward.sqrMagnitude < 0.0001f)
                targetForward = ctx.AutoLook.forward;
            else 
                targetForward = targetForward.normalized;
            movementPivotController.SetMovementForward(targetForward);

            return;
        }

        // В ходьбе, обычном прыжке и при движении назад взгляд управляется
        // только мышью. В полёте от третьего лица автодоводчик разрешён:
        // камера плавно возвращается за фактическим направлением движения.
        if (_characterController != null &&
            (_characterController.WalkModeActive ||
             _characterController.ReverseLookBlock ||
             (!_characterController.IsGrounded && !_characterController.IsFlying)))
        {
            desktopDevice.ResetPitchReturn();
            FollowSteering(steeringLookYaw, dt);
            return;
        }

        float defaultPitch = Mathf.Atan2(
            settings.Height,
            Mathf.Max(settings.Distance, 0.01f)) * Mathf.Rad2Deg;
        desktopDevice.ReturnPitchToDefault(
            dt,
            defaultPitch,
            settings.PitchReturnSpeed,
            settings.PitchReturnSmoothTime);

        // 1) Берём forward направления движения (из сферы)
        Vector3 movementForward = GetForwardFromDebugSphere(
            cachedAutoLookPivot.position,
            debugTargetSphere.transform.position,
            ctx.Target.position
        );

        movementPivotController.SetMovementForward(movementForward);
        

        // 2) Берём yaw головы ТОЛЬКО ЛОКАЛЬНЫЙ (ключевой фикс!)
        float headLocalYaw = cachedHeadPivot.localEulerAngles.y;
        Quaternion headYawOnly = Quaternion.Euler(0f, headLocalYaw, 0f);

        // 3) Корректируем цель: AutoLookPivot должен так повернуться,
        // чтобы (AutoLookPivot * HeadPivot) смотрел в movementForward
        Vector3 correctedTargetForward = Quaternion.Inverse(headYawOnly) * movementForward;
        correctedTargetForward.y = 0f;

        if (correctedTargetForward.sqrMagnitude < 0.0001f)
            return;

        correctedTargetForward.Normalize();

        // 4) Текущий forward AutoLookPivot
        Vector3 currentForward = cachedAutoLookPivot.forward;
        currentForward.y = 0f;

        if (currentForward.sqrMagnitude < 0.0001f)
            return;

        currentForward.Normalize();

        // 5) Скорость поворота от A/D передаём автоповороту, чтобы не было толчка.
        _returnVelocity += _steeringVelocity;
        _steeringVelocity = 0f;

        // 6) Плавный разгон и остановка вместо постоянной скорости с мёртвой зоной:
        // на медленном повороте та чередовала «стоим» и «догоняем».
        float angle = Vector3.SignedAngle(currentForward, correctedTargetForward, Vector3.up);
        float step = Mathf.SmoothDamp(
            0f, angle, ref _returnVelocity, ReturnSmoothTime, settings.ReturnSpeed * Mathf.Rad2Deg, dt);
        RotateAutoLook(step);

        // 7) Запоминаем, какая часть оставшегося угла пришла от A/D: если игрок
        // тронет мышь, корпус не отскочит к отставшему взгляду.
        float left = angle - step;
        _steeringBacklog = _characterController != null && _characterController.IsFlying
            ? 0f
            : Mathf.Clamp(_steeringBacklog + steeringLookYaw - step, Mathf.Min(0f, left), Mathf.Max(0f, left));
        _characterController?.ReportSteeringLookLag(_steeringBacklog);
    }

    /// <summary>Автоповорот отключён: камера проходит только поворот от A/D.</summary>
    private void FollowSteering(float steeringLookYaw, float dt)
    {
        // Остаток автоповорота докатывается, а не замирает посреди движения.
        _returnVelocity *= Mathf.Exp(-dt / ReturnStopTime);

        _steeringBacklog += steeringLookYaw;
        float step = Mathf.SmoothDamp(
            0f, _steeringBacklog, ref _steeringVelocity, SteeringSmoothTime,
            settings.ReturnSpeed * Mathf.Rad2Deg, dt);
        _steeringBacklog -= step;

        RotateAutoLook(step + _returnVelocity * dt);
        _characterController?.ReportSteeringLookLag(_steeringBacklog);
    }

    private void RotateAutoLook(float yaw)
    {
        if (Mathf.Abs(yaw) > 0.00001f)
            cachedAutoLookPivot.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * cachedAutoLookPivot.rotation;
    }

    private Vector3 GetForwardFromDebugSphere(
        Vector3 pivotWorldPos, Vector3 debugSphereWorldPos, Vector3 targetWorldPos)
    {
        Vector3 ahead = debugSphereWorldPos - targetWorldPos;
        ahead.y = 0f;
        Vector3 lag = targetWorldPos - pivotWorldPos;
        lag.y = 0f;
        // Камера отстаёт от персонажа. При движении назад и крутом развороте она
        // оказывается впереди него, и направление переворачивалось бы на 180°.
        float along = Vector3.Dot(lag, ahead.normalized);
        if (along < 0f)
            lag -= ahead.normalized * along;

        Vector3 dir = lag + ahead;

        if (dir.sqrMagnitude < settings.MinDistanceToUseTarget * settings.MinDistanceToUseTarget)
        {
            return lastStableForward;
        }
        lastStableForward = dir.normalized;
        return lastStableForward;
    }
}
