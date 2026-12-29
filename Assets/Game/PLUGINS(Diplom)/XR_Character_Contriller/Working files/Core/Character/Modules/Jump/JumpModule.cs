using UnityEngine;

[System.Serializable]
public class JumpModule
{
    public float strange = 3;
    private readonly Rigidbody rb;
    private JumpState state;

    private JumpProfile currentProfile;
    // Замах до отрыва. Клипы JumpStart/JumpOverStart стартуют со смещением,
    // подобранным под это время (см. PrepareLocomotionSync и
    // PrepareJumpOverLocomotion): менять их нужно вместе.
    public const float JumpStartDelay = 0.1f;
    private float jumpTimer;
    private bool _cutApplied;
    private bool _impulseApplied;

    public JumpModule(Rigidbody rigidbody
        //,float force
        )
    {
        rb = rigidbody;
        state.phase = JumpPhase.Grounded;
        //strange = force;
    }

    public JumpPhase Phase => state.phase;

    /// <summary>Прыжок принят, но импульса ещё не было: идёт замах на земле.</summary>
    public bool IsImpulsePending => state.phase != JumpPhase.Grounded && !_impulseApplied;

    // ----------------------------------
    // PUBLIC API
    // ----------------------------------

    private Vector3 _orientation = Vector3.forward;
    private float _minAirSpeed;
    private float _steeringAuthority = 1f;
    private float _airControl = 1f;

    /// <param name="orientation">Ориентация персонажа (ввод в воздухе поворачивается по ней).</param>
    /// <param name="minAirSpeed">Скорость шага: для прыжка с места движение идёт как при шаге.</param>
    /// <param name="steeringAuthority">Степень доруливания в полёте: 0 — никакого управления, 1 — полное.</param>
    public void Tick(MovementIntent intent, float dt, Vector3 orientation, float minAirSpeed, float steeringAuthority = 1f, float airControl = 1f)
    {
        if (state.phase == JumpPhase.Grounded)
            return;
        _orientation = orientation;
        _minAirSpeed = minAirSpeed;
        _steeringAuthority = Mathf.Clamp01(steeringAuthority);
        _airControl = Mathf.Clamp01(airControl);
        ApplyJumpForce(intent, dt);
    }

    public void TryStartJump(MovementIntent intent, float jumpForce, JumpProfile profile)
    {
        if (state.phase != JumpPhase.Grounded)
            return;
        strange = jumpForce;
        currentProfile = profile;
        jumpTimer = 0f;
        _cutApplied = false;
        _impulseApplied = false;
        state.phase = JumpPhase.Rising;
        state.lockedDirection = rb.linearVelocity;
    }

    /// <summary>Запускает воздушную фазу с уже заданной скоростью, без стартового импульса.</summary>
    public void StartExternalJump(Vector3 velocity, JumpProfile profile)
    {
        currentProfile = profile;
        jumpTimer = JumpStartDelay;
        _cutApplied = false;
        _impulseApplied = true;
        state.phase = JumpPhase.Rising;
        state.lockedDirection = velocity;
        rb.WakeUp();
        rb.linearVelocity = velocity;
    }

    public void OnGrounded()
    {
        state.phase = JumpPhase.Grounded;
        jumpTimer = 0f;
        currentProfile = null;
    }

    /// <summary>
    /// Не даём сохранённому импульсу прыжка после удара снова вдавливать тело
    /// в стену. Убираем только движение внутрь стены: скольжение вдоль неё
    /// и вертикальная составляющая остаются под контролем физики.
    /// </summary>
    internal void ResolveWallContact(Collision collision)
    {
        if (state.phase == JumpPhase.Grounded || collision == null)
            return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 wallNormal = Vector3.ProjectOnPlane(
                collision.GetContact(i).normal,
                Vector3.up
            );

            // Пол и потолок обрабатывают свои системы; здесь только стены
            // и достаточно крутые грани, на которых можно застрять.
            if (wallNormal.sqrMagnitude < 0.25f)
                continue;

            wallNormal.Normalize();

            if (Vector3.Dot(state.lockedDirection, wallNormal) < 0f)
                state.lockedDirection = Vector3.ProjectOnPlane(state.lockedDirection, wallNormal);

            if (Vector3.Dot(rb.linearVelocity, wallNormal) < 0f)
                rb.linearVelocity = Vector3.ProjectOnPlane(rb.linearVelocity, wallNormal);
        }
    }

    // ----------------------------------
    // INTERNAL LOGIC
    // ----------------------------------

    private void ApplyJumpForce(MovementIntent intent, float dt)
    {
        if (currentProfile == null)
            return;

        jumpTimer += dt;

        if (!_impulseApplied)
        {
            if (jumpTimer < JumpStartDelay)
                return;

            ApplyStartImpulse();
            return;
        }

        switch (state.phase)
        {
            case JumpPhase.RisingMin:
                // Больше не используется: стартовый импульс мгновенный.
                state.phase = JumpPhase.Rising;
                break;

            case JumpPhase.Rising:
                // Ранняя отпуск кнопки — срезаем подъём (классический jump cut):
                // чем дольше держим, тем выше прыжок, без постоянной силы-«ракеты».
                if (!intent.jumpHeld && !_cutApplied && rb.linearVelocity.y > 0f)
                {
                    rb.linearVelocity = new Vector3(
                        rb.linearVelocity.x,
                        rb.linearVelocity.y * 0.5f,
                        rb.linearVelocity.z
                    );
                    _cutApplied = true;
                }

                // Вершина пройдена — переходим в падение.
                if (rb.linearVelocity.y <= 0f)
                    state.phase = JumpPhase.Falling;
                break;

            case JumpPhase.Falling:
                // ApplyExtraGravity();
                break;
        }
        ApplyHorizontalDirection(intent,dt);
    }

    private void ApplyStartImpulse()
    {
        _impulseApplied = true;
        // Задаём скорость отрыва, а не прибавляем к падению: на спуске
        // прыжок терял высоту на величину скорости скатывания.
        Vector3 velocity = rb.linearVelocity;
        velocity.y = Mathf.Max(0f, velocity.y) + strange;
        rb.linearVelocity = velocity;

        float forwardPush = currentProfile.type == JumpType.JumpUp
            ? currentProfile.idleForwardPush
            : 0f;
        rb.linearVelocity += rb.transform.forward * forwardPush;
        state.lockedDirection = rb.linearVelocity;

    }

    // ----------------------------------
    // PHASES
    // ----------------------------------

    private void ApplyGuaranteedRise(float dt)
    {
        float force =
            (currentProfile.minHeight / currentProfile.minDuration) * strange;

        rb.AddForce(Vector3.up * force, ForceMode.Acceleration);
    }

    private void ApplyVariableRise()
    {
        float t = jumpTimer / currentProfile.duration;
        float curveValue = currentProfile.curve.Evaluate(t);

        float baseForce = strange * currentProfile.height;
        float force = baseForce * curveValue;

        rb.AddForce(Vector3.up * force, ForceMode.Acceleration);
    }

    // private void ApplyExtraGravity()
    // {
    //     rb.AddForce(
    //         Physics.gravity * (currentProfile.gravityMultiplier - 1f),
    //         ForceMode.Acceleration
    //     );
    // }


    void ApplyHorizontalDirection(MovementIntent intent, float dt)
    {
        Vector3 lockedHor = new Vector3(state.lockedDirection.x, 0f, state.lockedDirection.z);

        // Весь вектор ввода (вперёд/назад/вбок) доруливает относительно взгляда.
        Vector3 control = intent.moveRun.sqrMagnitude > 0.0001f
            ? intent.moveRun
            : intent.moveWalk;
        Vector3 input = new Vector3(control.x, 0f, control.z);

        if (_steeringAuthority <= 0f || input.sqrMagnitude <= 0.0001f || _orientation.sqrMagnitude <= 0.0001f)
        {
            // Управление выключено или ввода нет — летим строго по инерции.
            rb.linearVelocity = new Vector3(lockedHor.x, rb.linearVelocity.y, lockedHor.z);
            return;
        }

        Vector3 orient = new Vector3(_orientation.x, 0f, _orientation.z);
        Vector3 worldDir = Quaternion.LookRotation(orient) * Vector3.ClampMagnitude(input, 1f);

        Vector3 desired;
        if (lockedHor.magnitude <= _minAirSpeed)
        {
            // Прыжок с места: движение как при шаге во все стороны одинаково,
            // скорость пропорциональна власти.
            desired = worldDir * (_minAirSpeed * _steeringAuthority);
        }
        else
        {
            // На скорости: оруливаем инерцией — поворачиваем вектор скорости
            // к вводу. Полная власть (1) = 180°/сек, пропорционально ниже.
            float turnRate = 180f * _steeringAuthority * Mathf.Deg2Rad;
            desired = Vector3.RotateTowards(
                lockedHor,
                worldDir.normalized * lockedHor.magnitude,
                turnRate * dt,
                0f
            );
        }

        //вектор c учетом доруливания
        Vector3 velocity = Vector3.Lerp(lockedHor, desired, _airControl);

        //применяем как смещение
        rb.linearVelocity = new Vector3( velocity.x, rb.linearVelocity.y, velocity.z);
    }
}
 










////using UnityEngine;

////[System.Serializable]
////public class JumpModule
////{
////    private Rigidbody rb;
////    JumpState state;

////    private JumpProfile currentProfile;

////    //private bool isJumping;
////    private float jumpTimer;

////    public JumpModule(Rigidbody rigidbody)
////    {
////        rb = rigidbody;
////    }

////    // ----------------------------------
////    // PUBLIC API
////    // ----------------------------------

////    public void Tick(MovementIntent intent, float dt)
////    {
////        if (state.phase != JumpPhase.Grounded)
////        {
////            ApplyJumpForce(intent, dt);
////            Debug.Log("[LumpModule] Tick, state.phase =" + state.phase);
////        }
////    }

////    public void TryStartJump(MovementIntent intent, JumpProfile profile)
////    {
////        if (!intent.jumpPressed || state.phase != JumpPhase.Grounded)
////            return;

////        state.phase = JumpPhase.Rising;
////        currentProfile = profile;
////        //isJumping = true;
////        jumpTimer = 0f;
////    }

////    public void OnGrounded()
////    {
////        state.phase = JumpPhase.Grounded;
////        jumpTimer = 0f;
////        currentProfile = null;
////    }

////    // ----------------------------------
////    // INTERNAL LOGIC
////    // ----------------------------------

////    private void ApplyJumpForce(MovementIntent intent, float dt)
////    {
////        if (currentProfile == null)
////        {
////            Debug.Log("Нет профайла");
////            return;
////        }


////        jumpTimer += dt;
////        bool canApplyForce =
////            intent.jumpHeld &&
////            jumpTimer <= currentProfile.duration;

////        if (!canApplyForce)
////        {
////            state.phase = JumpPhase.Falling;
////            Debug.Log("прыжек прекращен! state.phase= "+ state.phase);
////            return;
////        }

////        // нормализованное время 0..1
////        float t = jumpTimer / currentProfile.duration;

////        // значение кривой
////        float curveValue = currentProfile.curve.Evaluate(t);
////        // расчёт силы:
////        // F = h / t² (упрощённая баллистика)
////        float baseForce = 15f * currentProfile.height;

////        float force = baseForce * curveValue;

////        rb.AddForce(Vector3.up * force, ForceMode.Acceleration);

////        // усиленная гравитация при отпускании
////        if (state.phase == JumpPhase.Falling)
////        {
////            rb.AddForce(
////                Physics.gravity * (currentProfile.gravityMultiplier - 1f),
////                ForceMode.Acceleration
////            );
////        }
////    }
////}











//////using UnityEngine;

//////public class JumpModule
//////{
//////    readonly Rigidbody rb;

//////    JumpState state;

//////    public bool IsJumping => state.phase != JumpPhase.Grounded;

//////    public JumpModule(Rigidbody rb)
//////    {
//////        this.rb = rb;
//////        state.phase = JumpPhase.Grounded;
//////    }

//////    // вызывается Character'ом
//////    public void TryStartJump(MovementIntent intent, JumpProfile profile)
//////    {
//////        if (state.phase != JumpPhase.Grounded)
//////            return;

//////        if (!intent.jumpPressed)
//////            return;

//////        state.profile = profile;
//////        state.phase = JumpPhase.Rising;
//////        state.time = 0f;
//////        state.startY = rb.position.y;

//////        // 🔒 фиксируем горизонтальное направление
//////        state.lockedDirection = rb.velocity;
//////        state.lockedDirection.y = 0f;

//////        rb.velocity = new Vector3(
//////            state.lockedDirection.x,
//////            0f,
//////            state.lockedDirection.z
//////        );
//////    }

//////    public void Tick(MovementIntent intent, float dt)
//////    {
//////        if (state.phase == JumpPhase.Grounded)
//////            return;

//////        state.time += dt;

//////        UpdateVertical(intent);
//////        UpdateHorizontal(intent, dt);
//////        ApplyGravity(dt);
//////    }

//////    void UpdateVertical(MovementIntent intent)
//////    {

//////        var profile = state.profile;
//////        float t = Mathf.Clamp01(state.time / profile.duration);
//////        float curveY = profile.curve.Evaluate(t);

//////        float targetY = state.startY + curveY * profile.height;

//////        if (targetY > rb.position.y)
//////        {
//////            rb.MovePosition(new Vector3(
//////                rb.position.x,
//////                targetY,
//////                rb.position.z
//////            ));
//////        }

//////        // ✂️ ранний отпуск
//////        if (!intent.jumpHeld && state.phase == JumpPhase.Rising)
//////        {
//////            state.phase = JumpPhase.Falling;
//////        }

//////        // ⛔ достигли пика
//////        if (t >= 1f)
//////        {
//////            state.phase = JumpPhase.Falling;
//////        }
//////    }

//////    void UpdateHorizontal(MovementIntent intent, float dt)
//////    {
//////        var profile = state.profile;

//////        Vector3 desired = new Vector3(
//////            intent.move.x,
//////            0f,
//////            intent.move.y
//////        );

//////        Vector3 velocity = Vector3.Lerp(
//////            state.lockedDirection,
//////            desired,
//////            profile.airControl
//////        );

//////        rb.velocity = new Vector3(
//////            velocity.x,
//////            rb.velocity.y,
//////            velocity.z
//////        );
//////    }

////    //void ApplyGravity(float dt)
//////    {
//////        rb.velocity += Physics.gravity * state.profile.gravityMultiplier * dt;
//////    }

//////    public void OnGrounded()
//////    {
//////        state.phase = JumpPhase.Grounded;
//////        state.time = 0f;
//////    }
//////}
///
