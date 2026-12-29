using UnityEngine;

namespace Core.Character.States
{
    /// <summary>
    /// Планирование: сохраняет горизонтальную инерцию, плавно поворачивает
    /// траекторию и применяет нормированный коэффициент гравитации.
    /// </summary>
    public class FlightState
    {
        private readonly Rigidbody rb;
        private readonly BallCharacterConfig config;

        private Vector3 glideDirection = Vector3.forward;
        private bool isRisingAfterFlap;
        private float flightElapsed;
        private float brakeElapsed;
        private float lookControlRemaining;
        private float steeringHoldTime;
        private float steeringDirection;

        public bool IsPullingUp { get; private set; }
        public bool IsBraking { get; private set; }
        public float CurrentTurnSpeed { get; private set; }
        public float CurrentSteeringYawSpeed { get; private set; }

        public FlightState(Rigidbody rb, BallCharacterConfig config)
        {
            this.rb = rb;
            this.config = config;
        }

        public void Enter(Vector3 fallbackDirection)
        {
            Vector3 horizontalVelocity = HorizontalVelocity;
            Vector3 flatFallback = new Vector3(fallbackDirection.x, 0f, fallbackDirection.z);

            if (horizontalVelocity.sqrMagnitude > 0.0001f)
                glideDirection = horizontalVelocity.normalized;
            else if (flatFallback.sqrMagnitude > 0.0001f)
                glideDirection = flatFallback.normalized;
            else
                glideDirection = Vector3.forward;

            isRisingAfterFlap = false;
            IsPullingUp = false;
            IsBraking = false;
            brakeElapsed = 0f;
            lookControlRemaining = 0f;
            steeringHoldTime = 0f;
            steeringDirection = 0f;
            CurrentTurnSpeed = config.glideTurnSpeed;
            CurrentSteeringYawSpeed = 0f;
            flightElapsed = 0f;
            rb.useGravity = false;
            rb.linearDamping = config.flightDrag;
        }

        public void Flap(float impulse)
        {
            // Взмах требует работы крыльев: часть горизонтального хода теряется.
            Vector3 horizontalVelocity = HorizontalVelocity;
            float speedAfterFlap = Mathf.Max(
                0f,
                horizontalVelocity.magnitude - Mathf.Max(0f, config.wingFlapSpeedLoss));
            horizontalVelocity = horizontalVelocity.sqrMagnitude > 0.0001f
                ? horizontalVelocity.normalized * speedAfterFlap
                : Vector3.zero;
            rb.linearVelocity = new Vector3(
                horizontalVelocity.x,
                rb.linearVelocity.y,
                horizontalVelocity.z);

            // Во время взмаха возвращаем полную гравитацию, чтобы подъём имел
            // вершину даже при нулевом коэффициенте парения.
            rb.useGravity = true;
            rb.AddForce(Vector3.up * Mathf.Max(0f, impulse), ForceMode.VelocityChange);
            isRisingAfterFlap = rb.linearVelocity.y > 0f;
            IsPullingUp = false;
        }

        public void Tick(
            Vector3 control,
            Vector3 viewDirection,
            float gravityScale,
            bool diving,
            bool firstPerson,
            bool directViewControl,
            bool freeLook,
            float dt,
            float boostSpeedMultiplier,
            float boostAccelerationMultiplier)
        {
            Vector3 horizontalVelocity = HorizontalVelocity;
            float currentSpeed = horizontalVelocity.magnitude;
            Vector3 currentDirection = currentSpeed > 0.001f
                ? horizontalVelocity / currentSpeed
                : glideDirection;

            float turnSpeedRatio = config.maxFlySpeed > 0.001f
                ? Mathf.Clamp01(currentSpeed / config.maxFlySpeed)
                : 1f;
            float turnBlend = config.flightTurnSpeedBySpeed != null
                ? Mathf.Clamp01(config.flightTurnSpeedBySpeed.Evaluate(turnSpeedRatio))
                : turnSpeedRatio;
            CurrentTurnSpeed = Mathf.Lerp(
                Mathf.Max(0f, config.glideTurnSpeed),
                Mathf.Max(0f, config.glideTurnSpeedAtMaxSpeed),
                turnBlend);

            // После последнего движения мыши сохраняем её управление ещё
            // несколько секунд: персонаж должен закончить доворот к курсу,
            // прежде чем автолук камеры снова станет только наблюдателем.
            if (directViewControl)
                lookControlRemaining = Mathf.Max(0f, config.flightLookControlHoldTime);
            else
                lookControlRemaining = Mathf.Max(0f, lookControlRemaining - dt);

            glideDirection = currentDirection;
            if (!freeLook && (firstPerson || lookControlRemaining > 0f))
            {
                Vector3 desiredDirection = new Vector3(viewDirection.x, 0f, viewDirection.z);
                if (desiredDirection.sqrMagnitude > 0.0001f)
                {
                    glideDirection = Vector3.RotateTowards(
                        glideDirection,
                        desiredDirection.normalized,
                        CurrentTurnSpeed * Mathf.Deg2Rad * dt,
                        0f).normalized;
                }
            }

            float steeringInput = Mathf.Clamp(control.x, -1f, 1f);
            float currentSteeringDirection = Mathf.Abs(steeringInput) > 0.01f
                ? Mathf.Sign(steeringInput)
                : 0f;
            if (currentSteeringDirection == 0f || currentSteeringDirection != steeringDirection)
                steeringHoldTime = 0f;
            else
                steeringHoldTime += dt;
            steeringDirection = currentSteeringDirection;

            float steeringHoldRatio = steeringDirection == 0f
                ? 0f
                : Mathf.Clamp01(
                    steeringHoldTime / Mathf.Max(0.01f, config.flightSteeringTimeToMax));
            float steeringPower = config.flightSteeringPowerOverHoldTime != null
                ? Mathf.Clamp01(config.flightSteeringPowerOverHoldTime.Evaluate(steeringHoldRatio))
                : steeringHoldRatio;
            CurrentSteeringYawSpeed = steeringInput * CurrentTurnSpeed * steeringPower;

            if (Mathf.Abs(CurrentSteeringYawSpeed) > 0.0001f && glideDirection.sqrMagnitude > 0.0001f)
            {
                glideDirection = Quaternion.AngleAxis(
                    CurrentSteeringYawSpeed * dt,
                    Vector3.up) * glideDirection;
                glideDirection.Normalize();
            }

            flightElapsed += dt;
            float baseMaxSpeed = Mathf.Max(0f, config.maxFlySpeed);
            boostSpeedMultiplier = Mathf.Max(1f, boostSpeedMultiplier);
            boostAccelerationMultiplier = Mathf.Max(1f, boostAccelerationMultiplier);
            float maxSpeed = baseMaxSpeed * boostSpeedMultiplier;
            currentSpeed = Mathf.Min(currentSpeed, maxSpeed);
            float accelerationTime = Mathf.Max(0.01f, config.flightTimeToMaxSpeed);
            float timeRatio = Mathf.Clamp01(flightElapsed / accelerationTime);
            float speedRatio = config.flightSpeedOverTime != null
                ? Mathf.Clamp01(config.flightSpeedOverTime.Evaluate(timeRatio))
                : timeRatio;
            float targetSpeed = baseMaxSpeed * speedRatio;
            bool boostRequested = boostSpeedMultiplier > 1.0001f;
            if (boostRequested)
                targetSpeed = maxSpeed;
            IsBraking = !diving && control.z < -0.1f;
            if (!IsBraking)
                brakeElapsed = 0f;

            if (!IsBraking && currentSpeed < targetSpeed)
            {
                // Во время Boost не ждём медленную кривую парения: крылья
                // активно разгоняют тело, после отпускания возвращается обычная модель.
                float catchUpAcceleration = boostRequested
                    ? Mathf.Max(0f, config.acceleration) * boostAccelerationMultiplier
                    : baseMaxSpeed / accelerationTime * 2f;
                currentSpeed = Mathf.MoveTowards(
                    currentSpeed,
                    targetSpeed,
                    catchUpAcceleration * dt);
            }

            float verticalVelocity = rb.linearVelocity.y;

            IsPullingUp = false;
            if (diving)
            {
                // Dart в полёте прерывает подъём и переводит персонажа
                // в управляемое пикирование с заданной вертикальной скоростью.
                isRisingAfterFlap = false;
                rb.useGravity = false;
                verticalVelocity = Mathf.MoveTowards(
                    verticalVelocity,
                    -Mathf.Abs(config.glideDiveSpeed),
                    Mathf.Max(0f, config.glideDiveAcceleration) * dt);
            }
            else if (IsBraking)
            {
                // Назад — аэродинамическое торможение, а не включение гравитации.
                // Чем дольше удержание, тем сильнее теряем ход и высоту.
                isRisingAfterFlap = false;
                rb.useGravity = false;
                brakeElapsed += dt;
                float brakeRatio = Mathf.Clamp01(
                    brakeElapsed / Mathf.Max(0.01f, config.flightBrakeRampTime));
                float deceleration = Mathf.Lerp(
                    Mathf.Max(0f, config.flightBrakeDeceleration),
                    Mathf.Max(0f, config.flightBrakeMaxDeceleration),
                    brakeRatio);
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, deceleration * dt);

                float sinkSpeed = Mathf.Lerp(
                    Mathf.Abs(config.glideSinkSpeed),
                    Mathf.Abs(config.flightBrakeMaxSinkSpeed),
                    brakeRatio);
                verticalVelocity = Mathf.MoveTowards(
                    verticalVelocity,
                    -sinkSpeed,
                    Mathf.Max(0f, config.glideVerticalAcceleration) * dt);
            }
            else if (isRisingAfterFlap && verticalVelocity > 0f)
            {
                // Взмах отрабатывает как обычный баллистический подъём.
                rb.useGravity = true;
            }
            else
            {
                isRisingAfterFlap = false;
                gravityScale = Mathf.Clamp01(gravityScale);

                float pullUpInput = Mathf.Clamp01(viewDirection.y);
                IsPullingUp = pullUpInput > 0.01f && currentSpeed > config.pullUpMinSpeed;
                if (IsPullingUp)
                {
                    // Подъём носом не создаёт энергию: вертикальная скорость
                    // покупается за горизонтальную, пока не достигнут предел.
                    verticalVelocity = Mathf.MoveTowards(
                        verticalVelocity,
                        Mathf.Max(0f, config.pullUpVerticalSpeed) * pullUpInput,
                        Mathf.Max(0f, config.pullUpAcceleration) * pullUpInput * dt);
                    currentSpeed = Mathf.MoveTowards(
                        currentSpeed,
                        Mathf.Max(0f, config.pullUpMinSpeed),
                        Mathf.Max(0f, config.pullUpSpeedCost) * pullUpInput * dt);
                }

                if (gravityScale <= 0.0001f)
                {
                    // Нулевой коэффициент: физическая гравитация отключена.
                    // Обычное парение снижается, а подъём носом сохраняет набор.
                    rb.useGravity = false;
                    if (!IsPullingUp)
                    {
                        verticalVelocity = Mathf.MoveTowards(
                            verticalVelocity,
                            -Mathf.Abs(config.glideSinkSpeed),
                            Mathf.Max(0f, config.glideVerticalAcceleration) * dt);
                    }
                }
                else if (gravityScale >= 0.9999f)
                {
                    rb.useGravity = true;
                }
                else
                {
                    // Промежуточные значения: отключаем встроенную гравитацию
                    // и добавляем ровно её заданную долю.
                    rb.useGravity = false;
                    rb.AddForce(Physics.gravity * gravityScale, ForceMode.Acceleration);
                }
            }

            Vector3 newHorizontalVelocity = glideDirection * currentSpeed;
            if (newHorizontalVelocity.magnitude > maxSpeed)
                newHorizontalVelocity = newHorizontalVelocity.normalized * maxSpeed;
            if (newHorizontalVelocity.sqrMagnitude > 0.0001f)
                glideDirection = newHorizontalVelocity.normalized;

            rb.linearVelocity = new Vector3(
                newHorizontalVelocity.x,
                verticalVelocity,
                newHorizontalVelocity.z);
        }

        private Vector3 HorizontalVelocity => new Vector3(
            rb.linearVelocity.x,
            0f,
            rb.linearVelocity.z);
    }
}
