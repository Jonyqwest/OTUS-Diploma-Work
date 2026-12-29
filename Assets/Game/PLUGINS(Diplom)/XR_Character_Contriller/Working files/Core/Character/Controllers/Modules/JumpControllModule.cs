using Core.Character.Controllers;
using Core.Character.Events;
using UnityEngine;

public class JumpControllModule : IControllModule
{
    public BallCharacterController Controller { get; }

    private JumpModule _jumpModule;
    private JumpProfile _currentJumpProfile;
    private int _jumpCount;

    public JumpPhase Phase => _jumpModule != null ? _jumpModule.Phase : JumpPhase.Grounded;

    public JumpControllModule(BallCharacterController controller) => Controller = controller;

    public void Initialize()
    {
        _jumpModule = new JumpModule(Controller.Rigidbody);
        _jumpCount = 0;
        _currentJumpProfile = null;
    }

    public void Reset()
    {
        _jumpCount = 0;
        _currentJumpProfile = null;
        _jumpModule?.OnGrounded();
    }

    internal void ResolveWallContact(Collision collision) =>
        _jumpModule?.ResolveWallContact(collision);

    public void Run(MovementIntent intent, float dt) => Run(ref intent, dt);

    public void Run(ref MovementIntent intent, float dt)
    {
        Controller.GroundMod.Tick();
        Controller.FlyControll.TickCooldown(dt);

        // Касание земли во время замаха — не приземление: иначе оно
        // отменяло уже принятый прыжок и нажатие пропадало.
        if (Controller.GroundMod.State.justLanded && !_jumpModule.IsImpulsePending)
            HandleLanding();

        if (intent.JumpPressedDequeue())
            HandleJumpPressed(intent);

        // VR: после начатого прыжка раскрытые руки используют тот же
        // отложенный вход в парение, что и второй прыжок.
        if (intent.flight && _jumpCount > 0 &&
            Controller.CurrentState != BallCharacterController.CharacterState.Flight)
        {
            Controller.FlyControll.RequestFlight();
        }

        bool wingFlapPressed = intent.WingFlapPressedDequeue();
        if (wingFlapPressed && Controller.CurrentState == BallCharacterController.CharacterState.Flight)
            Controller.FlyControll.TryWingFlap();

        if (Controller.FlyControll.FlightRequested &&
            Controller.CurrentState != BallCharacterController.CharacterState.Flight)
        {
            // После двойного нажатия запрещаем jump cut: исходный прыжок
            // обязан отработать на максимум до включения планирования.
            intent.jumpHeld = true;
            if (!Controller.GroundMod.IsGrounded && Controller.Rigidbody.linearVelocity.y <= 0f)
            {
                // Прыжок с разбега закончился полётом: мягкая посадка после него
                // не должна превращаться в кувырок этого прыжка.
                _currentJumpProfile = null;
                Controller.FlyControll.Enter(intent.viewDirection);
            }
        }

        // Доруливание в прыжке идёт относительно взгляда (LookPivot),
        // а не корпуса: повернул голову — прыгаешь/летишь туда.
        Vector3 jumpLook = intent.viewDirection;
        jumpLook.y = 0f;
        if (jumpLook.sqrMagnitude < 0.0001f)
            jumpLook = Controller.Orientation;

        if (Controller.CurrentState != BallCharacterController.CharacterState.Flight)
        {
            bool impulsePending = _jumpModule.IsImpulsePending;
            _jumpModule.Tick(
                intent,
                dt,
                jumpLook,
                Controller.Runtime.characterConfig.maxWalkSpeed,
                Controller.Runtime.characterConfig.airSteeringAuthority,
                Controller.Runtime.characterConfig.airControl
            );
            if (impulsePending && !_jumpModule.IsImpulsePending)
                Controller.GroundMod.NotifyJumped();
        }
    }

    private void HandleLanding()
    {
        // Определяем тип до Exit: он сбрасывает полёт, пикирование и профиль
        // текущего движения. Дальше событие несёт уже готовое решение.
        LandingKind landingKind = Controller.IsDiving || Controller.FlyControll.WasDivingAtImpact
            ? LandingKind.DartDive
            : !Controller.IsFlying &&
              _currentJumpProfile == Controller.Runtime.jumpHorizontalProfile
                ? LandingKind.JumpOver
                : LandingKind.Normal;

        _jumpModule.OnGrounded();
        _jumpCount = 0;
        // Иначе каждое следующее касание считалось приземлением JumpOver.
        _currentJumpProfile = null;
        Controller.FlyControll.ResetTransient();

        if (Controller.CurrentState == BallCharacterController.CharacterState.Flight)
            Controller.FlyControll.Exit();

        Controller.NotifyJumpEnded(landingKind);
    }

    private void HandleJumpPressed(MovementIntent intent)
    {
        if (Controller.CurrentState == BallCharacterController.CharacterState.Flight)
        {
            // Space в полёте — не выход, а очередной взмах крыльями.
            Controller.FlyControll.TryWingFlap();
            return;
        }

        if (Controller.FlyControll.FlightRequested)
        {
            // Полёт уже запрошен: ждём вершину, повторные нажатия игнорируем.
            return;
        }

        if (_jumpCount > 0)
        {
            // Второй Space принимаем сразу после регистрации первого прыжка,
            // даже во время анимационной задержки до физического отрыва.
            _jumpCount++;
            if (_jumpCount >= 2)
                Controller.FlyControll.RequestFlight();
            return;
        }

        if (Controller.GroundMod.CanJump())
        {
            StartJump(intent);
            return;
        }

        // После падения с края нужно два отдельных нажатия в воздухе.
        _jumpCount++;
        if (_jumpCount >= 2)
            Controller.FlyControll.RequestFlight();
    }

    /// <summary>Мгновенный прыжок из виса без наземной задержки на замах.</summary>
    internal void StartWallJump(Vector3 velocity)
    {
        _jumpCount = 1;
        _currentJumpProfile = null; // приземление после wall-jump обычное, без кувырка
        Controller.FlyControll.ResetTransient();
        _jumpModule.StartExternalJump(velocity, Controller.Runtime.jumpVerticalProfile);
        Controller.CurrentState = BallCharacterController.CharacterState.Jumping;
        Controller.GroundMod.NotifyJumped();
        Controller.NotifyJumpStarted();
    }

    private void StartJump(MovementIntent intent)
    {
        _jumpCount = 1;
        Controller.FlyControll.ResetTransient();
        _jumpModule.OnGrounded();

        _currentJumpProfile = Controller.SpeedDriver.SpeedHorMagnitude <
                              Controller.Runtime.characterConfig.moveWalke
            ? Controller.Runtime.jumpVerticalProfile
            : Controller.Runtime.jumpHorizontalProfile;

        _jumpModule.TryStartJump(
            intent,
            Controller.Runtime.characterConfig.jumpForce,
            _currentJumpProfile);

        bool isJumpOver = _currentJumpProfile == Controller.Runtime.jumpHorizontalProfile;
        if (isJumpOver)
            Controller.NotifyJumpOverStarted();
        else
            Controller.NotifyJumpStarted();
    }
}
