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

    public void Enter(CameraContext context)
    {
        

        ctx = context;

        settings = ctx.Settings.thirdPersonSettings;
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
            // относительным доруливанием и потому не сбрасывает поворот персонажа.
            if (Mathf.Abs(steeringLookYaw) > 0.0001f)
            {
                cachedAutoLookPivot.rotation =
                    Quaternion.AngleAxis(steeringLookYaw, Vector3.up) * cachedAutoLookPivot.rotation;
            }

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
            debugTargetSphere.transform.position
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

        // 5) Deadzone по углу чтобы не было вечной дрожи
        float angle = Vector3.Angle(currentForward, correctedTargetForward);
        if (angle < settings.MinAngleToRotate)
            return;

        // 6) Плавный поворот
        Vector3 newForward = Vector3.RotateTowards(
            currentForward,
            correctedTargetForward,
            settings.ReturnSpeed * dt,
            0f
        );

        cachedAutoLookPivot.rotation = Quaternion.LookRotation(newForward, Vector3.up);
    }

    private Vector3 GetForwardFromDebugSphere(Vector3 pivotWorldPos, Vector3 debugSphereWorldPos)
    {
        Vector3 dir = debugSphereWorldPos - pivotWorldPos;
        dir.y = 0f;

        if (dir.sqrMagnitude < settings.MinDistanceToUseTarget * settings.MinDistanceToUseTarget)
        {
            return lastStableForward;
        }
        lastStableForward = dir.normalized;
        return lastStableForward;
    }
}
