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
        private float targetSpeed;
        private bool isRisingAfterFlap;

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

            float maxSpeed = Mathf.Max(0f, config.maxFlySpeed);
            targetSpeed = Mathf.Clamp(
                Mathf.Max(horizontalVelocity.magnitude, config.glideSpeed),
                0f,
                maxSpeed);

            isRisingAfterFlap = false;
            rb.useGravity = false;
            rb.linearDamping = config.flightDrag;
        }

        public void Flap(float impulse)
        {
            // Во время взмаха возвращаем полную гравитацию, чтобы подъём имел
            // вершину даже при нулевом коэффициенте парения.
            rb.useGravity = true;
            rb.AddForce(Vector3.up * Mathf.Max(0f, impulse), ForceMode.VelocityChange);
            isRisingAfterFlap = rb.linearVelocity.y > 0f;
        }

        public void Tick(
            Vector3 control,
            Vector3 viewDirection,
            float gravityScale,
            bool diving,
            float dt)
        {
            Vector3 horizontalVelocity = HorizontalVelocity;
            float currentSpeed = horizontalVelocity.magnitude;
            Vector3 currentDirection = currentSpeed > 0.001f
                ? horizontalVelocity / currentSpeed
                : glideDirection;

            Vector3 desiredDirection = currentDirection;
            if (control.sqrMagnitude > 0.0001f)
            {
                Vector3 flatView = new Vector3(viewDirection.x, 0f, viewDirection.z);
                if (flatView.sqrMagnitude < 0.0001f)
                    flatView = currentDirection;
                flatView.Normalize();

                Vector3 right = Quaternion.AngleAxis(90f, Vector3.up) * flatView;
                Vector3 steering = flatView * Mathf.Clamp(control.z, -1f, 1f) +
                                   right * Mathf.Clamp(control.x, -1f, 1f);
                if (steering.sqrMagnitude > 0.0001f)
                    desiredDirection = steering.normalized;
            }

            float turnStep = Mathf.Max(0f, config.glideTurnSpeed) * Mathf.Deg2Rad * dt;
            glideDirection = Vector3.RotateTowards(
                currentDirection,
                desiredDirection,
                turnStep,
                0f).normalized;

            float maxSpeed = Mathf.Max(0f, config.maxFlySpeed);
            currentSpeed = Mathf.Min(currentSpeed, maxSpeed);
            currentSpeed = Mathf.MoveTowards(
                currentSpeed,
                targetSpeed,
                Mathf.Max(0f, config.glideAcceleration) * dt);

            Vector3 newHorizontalVelocity = glideDirection * currentSpeed;
            float verticalVelocity = rb.linearVelocity.y;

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
            else if (isRisingAfterFlap && verticalVelocity > 0f)
            {
                // Взмах отрабатывает как обычный баллистический подъём.
                rb.useGravity = true;
            }
            else
            {
                isRisingAfterFlap = false;
                gravityScale = Mathf.Clamp01(gravityScale);

                if (gravityScale <= 0.0001f)
                {
                    // Нулевой коэффициент: физическая гравитация отключена,
                    // высота теряется с заданной для персонажа скоростью.
                    rb.useGravity = false;
                    verticalVelocity = Mathf.MoveTowards(
                        verticalVelocity,
                        -Mathf.Abs(config.glideSinkSpeed),
                        Mathf.Max(0f, config.glideVerticalAcceleration) * dt);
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
