using Core.Character.Controllers;
using Core.Character.States;
using UnityEngine;

public class FlyControllModule : IControllModule
{
    public BallCharacterController Controller { get; }

    private FlightState _flightState;
    private bool _flightRequested;
    private float _wingFlapCooldown;

    public bool FlightRequested => _flightRequested;
    public bool IsDiving { get; private set; }
    public bool IsBraking => _flightState != null && _flightState.IsBraking;
    /// <summary>
    /// Столкновение с землёй завершает полёт раньше, чем обрабатывается
    /// приземление: без этой отметки кувырок после пикирования не включался.
    /// </summary>
    public bool WasDivingAtImpact => Time.time - _diveExitTime < 0.1f;
    private float _diveExitTime = -10f;
    public float FlightBankAngle { get; private set; }

    public FlyControllModule(BallCharacterController controller) => Controller = controller;

    public void Initialize()
    {
        _flightState = new FlightState(
            Controller.Rigidbody,
            Controller.Runtime.characterConfig);
        _flightRequested = false;
        _wingFlapCooldown = 0f;
        IsDiving = false;
        FlightBankAngle = 0f;
    }

    public void SetConfig()
    {
        _flightState = new FlightState(
            Controller.Rigidbody,
            Controller.Runtime.characterConfig);
    }

    public void RequestFlight() => _flightRequested = true;

    public void TickCooldown(float dt)
    {
        _wingFlapCooldown = Mathf.Max(0f, _wingFlapCooldown - dt);
    }

    public void ResetTransient()
    {
        _flightRequested = false;
        _wingFlapCooldown = 0f;
    }

    public void Enter(Vector3 fallbackDirection)
    {
        ResetTransient();
        IsDiving = false;
        FlightBankAngle = 0f;
        Controller.CurrentState = BallCharacterController.CharacterState.Flight;
        _flightState.Enter(fallbackDirection);
    }

    public void Exit()
    {
        Controller.CurrentState = Controller.GroundMod != null && Controller.GroundMod.CanJump()
            ? BallCharacterController.CharacterState.Grounded
            : BallCharacterController.CharacterState.Jumping;
        ResetTransient();
        if (IsDiving)
            _diveExitTime = Time.time;
        IsDiving = false;
        FlightBankAngle = 0f;
        Controller.Orientation.y = 0f;
        Controller.Orientation.Normalize();

        Controller.Rigidbody.useGravity = true;
        Controller.Runtime.SetRunMode();
    }

    public void TryWingFlap()
    {
        BallCharacterConfig config = Controller.Runtime.characterConfig;
        if (_wingFlapCooldown > 0f || config.wingFlapFrequency <= 0f)
            return;

        _flightState.Flap(config.wingFlapImpulse);
        _wingFlapCooldown = 1f / config.wingFlapFrequency;
        Controller.NotifyWingFlapStarted();
    }

    public void Run(MovementIntent intent, float dt)
    {
        IsDiving = intent.slide;

        Vector3 control = intent.moveRun.sqrMagnitude > 0.0001f
            ? intent.moveRun
            : intent.moveWalk;

        Vector3 viewDirection = intent.viewDirection;
        if (viewDirection.sqrMagnitude < 0.0001f)
            viewDirection = Controller.Orientation;

        float gravityScale = intent.glideGravityScale ??
                             Controller.Runtime.characterConfig.glideGravityScale;
        _flightState.Tick(
            control,
            viewDirection,
            gravityScale,
            IsDiving,
            Controller.IsFirstPerson,
            intent.directViewControl,
            intent.freeLook,
            dt,
            Controller.Boost.SpeedMultiplier,
            Controller.Boost.AccelerationMultiplier);

        // Повторяем рабочую связку бега: A/D поворачивает и траекторию,
        // и базу взгляда. Локальный yaw мыши остаётся относительным,
        // поэтому LookPivot не отменяет ручной поворот следующим кадром.
        if (!intent.freeLook)
        {
            Controller.AddSteeringLookYaw(_flightState.CurrentSteeringYawSpeed * dt);
        }

        float targetBank = Controller.IsFirstPerson
            ? 0f
            : -Mathf.Clamp(control.x, -1f, 1f) *
              Controller.Runtime.characterConfig.flightMaxBankAngle;
        float bankBlend = 1f - Mathf.Exp(
            -Mathf.Max(0f, Controller.Runtime.characterConfig.flightBankSmooth) * dt);
        FlightBankAngle = Mathf.LerpAngle(FlightBankAngle, targetBank, bankBlend);

        // Корпус следует за фактической траекторией, а взгляд остаётся
        // независимым и может использоваться для подруливания.
        Vector3 horizontalVelocity = new Vector3(
            Controller.Rigidbody.linearVelocity.x,
            0f,
            Controller.Rigidbody.linearVelocity.z);
        Vector3 flatHeading = horizontalVelocity.sqrMagnitude > 0.0001f
            ? horizontalVelocity.normalized
            : new Vector3(Controller.Orientation.x, 0f, Controller.Orientation.z).normalized;
        if (flatHeading.sqrMagnitude < 0.0001f)
            flatHeading = Vector3.forward;

        Vector3 targetOrientation = IsDiving
            ? (flatHeading + Vector3.down * 1.5f).normalized
            : _flightState.IsPullingUp
                ? (flatHeading + Vector3.up * Mathf.Clamp01(viewDirection.y)).normalized
                : flatHeading;

        if (horizontalVelocity.sqrMagnitude > 0.0001f || IsDiving)
        {
            Controller.Orientation = Vector3.RotateTowards(
                Controller.Orientation,
                targetOrientation,
                _flightState.CurrentTurnSpeed * Mathf.Deg2Rad * dt,
                0f).normalized;
        }
    }
}
