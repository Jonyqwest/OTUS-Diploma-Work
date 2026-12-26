using UnityEngine;

public class FirstPersonMode : ICameraMode
{

    [System.Serializable]
    public struct Settings
    {
        public float EyeHeight;          // Высота глаз над персонажем
        // public float AutoLookRelaxSpeed; // Скорость сброса угла в AutoLookPivot
    }

    public Settings settings = new Settings
    {
        EyeHeight = 0f,                // ← КЛЮЧ: высота глаз человека
        // AutoLookRelaxSpeed = 0.5f        // плавный сброс угла
    };

    private CameraContext ctx;
    // private Transform cachedAutoLookPivot;
    private Transform cachedHeadPivot;
    private ICameraDevice _device;
    private Transform cachedCameraArm;
    private MovementPivotController movementPivotController;
    private LookPivotController lookPivotController;
    private FirstPersonSettings config;
    private Core.Character.Controllers.BallCharacterController characterController;
    private float divePitch;
    private float divePitchVelocity;
    private float flightRoll;
    private float flightRollVelocity;
    private float flightRollHoldTime;
    private float flightRollHoldDirection;
    private float previousDesktopYaw;

    private Vector3 lastStableForward = Vector3.forward;

    private float SpeedRelaxAutoLook = 0.01f;



    [System.Obsolete]
    public void Enter(CameraContext context)
    {
        ctx = context;

        cachedHeadPivot = ctx.HeadPivot;
        cachedCameraArm = ctx.Arm;
        if (cachedCameraArm != null)
            cachedCameraArm.localRotation = Quaternion.identity;
        _device = ctx.Device;
        config = ctx.Settings != null ? ctx.Settings.firstPersonSettings : null;
        characterController = ctx.Target != null
            ? ctx.Target.GetComponentInParent<Core.Character.Controllers.BallCharacterController>()
            : null;
        divePitch = 0f;
        divePitchVelocity = 0f;
        flightRoll = 0f;
        flightRollVelocity = 0f;
        flightRollHoldTime = 0f;
        flightRollHoldDirection = 0f;
        previousDesktopYaw = _device != null ? _device.HeadRotation.eulerAngles.y : 0f;
        // movementPivotController = ctx.RigRoot.GetComponentInChildren<MovementPivotController>();
        movementPivotController = ctx.MovementPivot.GetComponent<MovementPivotController>();
        lookPivotController = ctx.RigRoot.GetComponentInChildren<LookPivotController>();
        
        // Скрываем части тела текущего юнита, за которым следит камера
        ApplyViewMode(true);
    }

    [System.Obsolete]
    public void Exit() {
        if (cachedCameraArm != null)
            cachedCameraArm.localRotation = Quaternion.identity;

        // Показываем части тела текущего юнита
        ApplyViewMode(false);
    }

    /// <summary>
    /// Переключает видимость частей тела юнита (1-е / 3-е лицо).
    /// Сначала ищет IViewModeSwitchable (на цели или через RigBall.Owner),
    /// а при его отсутствии делает fallback на InvisibleObjectsFromFirstPerson.
    /// </summary>
    private void ApplyViewMode(bool isFirstPerson)
    {
        if (ctx.Target == null) return;

        var switchable = ctx.Target.GetComponentInParent<IViewModeSwitchable>();
        if (switchable == null)
        {
            var rigBall = ctx.Target.GetComponentInParent<RigBall>();
            if (rigBall != null && rigBall.Owner != null)
            {
                switchable = rigBall.Owner.GetComponentInChildren<IViewModeSwitchable>();
            }
        }

        if (switchable != null)
        {
            if (isFirstPerson) switchable.SetFirstPersonView();
            else switchable.SetThirdPersonView();
            return;
        }

        // Fallback для совместимости
        var legacy = ctx.Target.GetComponentInParent<InvisibleObjectsFromFirstPerson>();
        if (legacy != null)
        {
            if (isFirstPerson) legacy.SwitchFirstView();
            else legacy.SwitchThirdView();
        }
    }


    public Vector3 GetDesiredRigPosition(float dt)
    {
        // 🔑 ДОБАВЛЕНА ВЫСОТА ГЛАЗ!
        return ctx.Target?.position + Vector3.up * settings.EyeHeight ??
               Vector3.zero;
    }


    public void Tick(float dt)
    {
        if (!ctx.Target) return;

        ctx.RigRoot.position = ctx.Target.position;

        // В полёте A/D и стрелки поворачивают базу взгляда вместе с курсом.
        // Yaw мыши остаётся локальным доруливанием относительно этой базы.
        float steeringLookYaw = characterController != null
            ? characterController.ConsumeSteeringLookYaw()
            : 0f;
        if (Mathf.Abs(steeringLookYaw) > 0.0001f && ctx.AutoLook != null)
        {
            ctx.AutoLook.rotation =
                Quaternion.AngleAxis(steeringLookYaw, Vector3.up) * ctx.AutoLook.rotation;
        }

        // LookPivot — конечная истина о взгляде (мировой forward головы,
        // включая snap-turn XR Origin). Старый путь через device — только fallback.
        var targetForward = lookPivotController != null
            ? lookPivotController.Forward
            : _device.OrientalRotation * ctx.AutoLook.forward;
        targetForward.y = 0;
        if (targetForward.sqrMagnitude < 0.0001f)
            targetForward = ctx.AutoLook.forward;
        else 
            targetForward = targetForward.normalized;
        movementPivotController.SetMovementForward(targetForward);
        movementPivotController?.Tick(dt);

        float mouseLookYaw = 0f;
        if (_device is DesktopCameraDevice)
        {
            float currentDesktopYaw = _device.HeadRotation.eulerAngles.y;
            mouseLookYaw = Mathf.DeltaAngle(previousDesktopYaw, currentDesktopYaw);
            previousDesktopYaw = currentDesktopYaw;
        }

        UpdateDiveLook(dt, steeringLookYaw, mouseLookYaw);
    }

    private void UpdateDiveLook(float dt, float steeringYaw, float mouseYaw)
    {
        if (cachedCameraArm == null)
            return;

        bool enabled = config == null || config.VRDiveLookEnabled;
        float maxPitch = config != null ? config.VRDiveMaxPitch : 35f;
        float minSpeed = config != null ? config.VRDiveMinSpeed : 1f;
        float referenceSpeed = config != null ? config.VRDiveReferenceSpeed : 30f;
        float smoothTime = config != null ? config.VRDivePitchSmoothTime : 0.8f;
        float returnSmoothTime = config != null ? config.VRDivePitchReturnSmoothTime : 0.3f;
        float targetPitch = 0f;

        bool airborne = characterController != null &&
                        (characterController.IsFlying || !characterController.IsGrounded);
        if (enabled && airborne && characterController.Rigidbody != null)
        {
            float descentSpeed = -characterController.Rigidbody.linearVelocity.y;
            if (descentSpeed > minSpeed)
            {
                float speedBlend = Mathf.InverseLerp(
                    minSpeed,
                    Mathf.Max(minSpeed + 0.01f, referenceSpeed),
                    descentSpeed);
                targetPitch = maxPitch * Mathf.SmoothStep(0f, 1f, speedBlend);
            }
        }

        bool returningFromDive = targetPitch < divePitch;
        float activeSmoothTime = returningFromDive ? returnSmoothTime : smoothTime;
        divePitch = Mathf.SmoothDampAngle(
            divePitch,
            targetPitch,
            ref divePitchVelocity,
            Mathf.Max(0.01f, activeSmoothTime),
            Mathf.Infinity,
            dt);

        bool rollEnabled = config == null || config.DesktopFlightRollEnabled;
        float maxRoll = config != null ? config.DesktopFlightRollMaxAngle : 3f;
        float referenceYawSpeed = config != null
            ? config.DesktopFlightRollReferenceYawSpeed
            : 90f;
        float rollSmoothTime = config != null ? config.DesktopFlightRollSmoothTime : 0.25f;
        bool desktopFlight = rollEnabled &&
                             _device is DesktopCameraDevice &&
                             characterController != null &&
                             characterController.Rigidbody != null &&
                             characterController.IsFlying;
        float speedRoll = 0f;
        float holdRatio = 0f;

        if (desktopFlight)
        {
            float steeringDirection = Mathf.Abs(steeringYaw) > 0.0001f
                ? Mathf.Sign(steeringYaw)
                : 0f;
            if (steeringDirection == 0f || steeringDirection != flightRollHoldDirection)
                flightRollHoldTime = 0f;
            else
                flightRollHoldTime += dt;
            flightRollHoldDirection = steeringDirection;

            Vector3 velocity = characterController.Rigidbody.linearVelocity;
            float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            float maxFlySpeed = Mathf.Max(
                0.01f,
                characterController.Runtime.characterConfig.maxFlySpeed);
            float speedRatio = Mathf.Clamp01(horizontalSpeed / maxFlySpeed);
            speedRoll = config != null && config.DesktopFlightRollBySpeed != null
                ? Mathf.Clamp01(config.DesktopFlightRollBySpeed.Evaluate(speedRatio))
                : speedRatio;

            float timeToMax = config != null ? config.DesktopFlightRollTimeToMax : 1.5f;
            holdRatio = flightRollHoldDirection == 0f
                ? 0f
                : Mathf.Clamp01(flightRollHoldTime / Mathf.Max(0.01f, timeToMax));
        }
        else
        {
            flightRollHoldTime = 0f;
            flightRollHoldDirection = 0f;
        }

        float holdRoll = config != null && config.DesktopFlightRollOverHoldTime != null
            ? Mathf.Clamp01(config.DesktopFlightRollOverHoldTime.Evaluate(holdRatio))
            : holdRatio;
        float targetRoll = -flightRollHoldDirection * holdRoll *
                           Mathf.Max(0f, maxRoll) * speedRoll;

        // Мышь сохраняет короткий отклик, но тоже усиливается с ростом скорости.
        if (desktopFlight)
        {
            float mouseYawSpeed = mouseYaw / Mathf.Max(0.0001f, dt);
            float mouseRatio = Mathf.Clamp(
                mouseYawSpeed / Mathf.Max(0.01f, referenceYawSpeed),
                -1f,
                1f);
            targetRoll -= mouseRatio * Mathf.Max(0f, maxRoll) * speedRoll;
            targetRoll = Mathf.Clamp(targetRoll, -maxRoll, maxRoll);
        }
        flightRoll = Mathf.SmoothDampAngle(
            flightRoll,
            targetRoll,
            ref flightRollVelocity,
            Mathf.Max(0.01f, rollSmoothTime),
            Mathf.Infinity,
            dt);

        // CameraSystem применит поворот устройства после этого метода. Делаем
        // это здесь заранее, чтобы взять правую ось камеры текущего кадра.
        if (cachedHeadPivot != null && _device != null)
        {
            cachedHeadPivot.localRotation = _device.HeadRotation;
            cachedHeadPivot.localPosition = _device.HeadPosition;
        }

        // Сначала убираем прошлый искусственный наклон, затем поворачиваем
        // вокруг фактической правой оси камеры. Так yaw мыши/шлема не даёт крена.
        cachedCameraArm.localRotation = Quaternion.identity;
        Transform head = lookPivotController != null ? lookPivotController.head : null;
        if (head == null)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
                head = mainCamera.transform;
        }
        if (head == null)
            return;

        cachedCameraArm.rotation =
            Quaternion.AngleAxis(divePitch, head.right) * cachedCameraArm.rotation;
        cachedCameraArm.rotation =
            Quaternion.AngleAxis(flightRoll, head.forward) * cachedCameraArm.rotation;
    }
     
}



