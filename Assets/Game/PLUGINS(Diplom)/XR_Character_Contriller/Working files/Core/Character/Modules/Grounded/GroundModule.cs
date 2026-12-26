using UnityEngine;

[System.Serializable]
public class GroundModule
{
    // Сколько секунд без контакта персонаж ещё считается стоящим на земле.
    // Шар подпрыгивает на стыках и неровностях: без допуска каждый такой
    // отскок превращался в ложные «отрыв + приземление».
    private const float GroundedGraceTime = 0.15f;
    // После импульса прыжка шар ещё касается пола: эти контакты не земля.
    private const float JumpContactIgnoreTime = 0.1f;

    private GroundState state;

    readonly LayerMask groundMask;
    readonly float maxSlopeAngle;

    // Контакты, собранные за последний шаг физики.
    private bool stepHasGround;
    private bool stepHasObstacle;
    private Vector3 stepNormal;
    private Vector3 stepObstacleNormal;
    private float timeSinceGroundContact = float.PositiveInfinity;
    private float jumpIgnoreTimer;
    
    public Transform frontSensor;
    public Transform leftSensor;
    public Transform rightSensor;

    public GroundState State => state;
    public bool IsGrounded => state.isGrounded;
    public bool IsContacted => state.isContacted;
    public ContactType ContactType => state.contactType;
    public Vector3 GroundNormal => state.normal;

    public GroundModule(
        LayerMask? groundMask = null,
        float maxSlopeAngle = 55f)
    {
        this.groundMask = groundMask ?? LayerMask.GetMask("Default");
        this.maxSlopeAngle = maxSlopeAngle;

        ResetState();
    }

    /// <summary>
    /// Сводит все контакты прошедшего шага физики в одно состояние земли.
    /// Вызывается один раз за FixedUpdate, до логики персонажа. Решение по всем
    /// контактам сразу не зависит от порядка OnCollisionStay/Exit: раньше стена
    /// или выход с соседней плиты сбрасывали землю, на которой персонаж стоял.
    /// </summary>
    public void ResolveContacts(float dt, bool bodySleeping)
    {
        // Спящее тело не присылает OnCollisionStay — его состояние не меняется.
        if (bodySleeping && !stepHasGround && !stepHasObstacle)
            return;

        jumpIgnoreTimer = Mathf.Max(0f, jumpIgnoreTimer - dt);
        bool touchesGround = stepHasGround && jumpIgnoreTimer <= 0f;
        timeSinceGroundContact = touchesGround ? 0f : timeSinceGroundContact + dt;

        state.isGrounded = timeSinceGroundContact <= GroundedGraceTime;
        state.isContacted = stepHasGround || stepHasObstacle;

        if (stepHasGround)
        {
            state.contactType = ContactType.Ground;
            state.normal = stepNormal;
        }
        else if (stepHasObstacle)
        {
            state.contactType = ContactType.Obstacle;
            state.normal = stepObstacleNormal;
        }
        else if (!state.isGrounded)
        {
            state.contactType = ContactType.None;
            state.normal = Vector3.up;
        }
        state.slopeAngle = Vector3.Angle(state.normal, Vector3.up);

        stepHasGround = false;
        stepHasObstacle = false;
    }

    /// <summary>Настоящий отрыв прыжком: допуск на неровности не действует.</summary>
    public void NotifyJumped()
    {
        jumpIgnoreTimer = JumpContactIgnoreTime;
        timeSinceGroundContact = float.PositiveInfinity;
        state.isGrounded = false;
    }

    // вызывается каждый FixedUpdate / Tick персонажа
    public void Tick()
    {
        state.justLanded = !state.wasGrounded && state.isGrounded;
        state.justLeftGround = state.wasGrounded && !state.isGrounded;

        state.wasGrounded = state.isGrounded;

        // Bump detection - проверяем дополнительные сенсоры
        UpdateBumpDetection();
    }

    // -------------------------
    // BUMP DETECTION (fallback - ручная проверка)
    // -------------------------

    public void UpdateBumpDetection()
    {
        // Fallback: используем Physics.Raycast как запасной вариант
        // Это сработает даже если триггеры не работают
        
        state.frontDetected = CheckWithRaycast(frontSensor);
        state.leftDetected = CheckWithRaycast(leftSensor);
        state.rightDetected = CheckWithRaycast(rightSensor);
    }

    bool CheckWithRaycast(Transform sensor)
    {
        if (sensor == null) return false;
        
        float distance = 1.5f; // Достаточно чтобы достать до земли
        bool hit = Physics.Raycast(sensor.position, Vector3.down, distance, groundMask);
        
        
        return hit;
    }

    // -------------------------
    // COLLISION ADAPTER API
    // -------------------------

    public void NotifyCollisionEnter(Collision collision)
    {
        ProcessCollision(collision);
    }

    public void NotifyCollisionStay(Collision collision)
    {
        ProcessCollision(collision);
    }

    public void NotifyCollisionExit(Collision collision)
    {
        // Выход из одного коллайдера ничего не говорит об остальных.
        // Отсутствие земли определяет ResolveContacts.
    }

    // -------------------------
    // INTERNAL LOGIC
    // -------------------------

    void ProcessCollision(Collision collision)
    {
        if (!IsLayerAllowed(collision.gameObject.layer))
            return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;

            if (Vector3.Angle(normal, Vector3.up) <= maxSlopeAngle)
            {
                // 🟢 земля: из нескольких опор берём самую ровную
                if (!stepHasGround || normal.y > stepNormal.y)
                    stepNormal = normal;
                stepHasGround = true;
            }
            else
            {
                // 🔴 стена / потолок
                stepObstacleNormal = normal;
                stepHasObstacle = true;
            }
        }
    }

    bool IsLayerAllowed(int layer)
    {
        return (groundMask.value & (1 << layer)) != 0;
    }

    // -------------------------
    // JUMP CHECK
    // -------------------------

    public bool CanJump()
    {
        bool canJump = state.isGrounded || state.frontDetected;
        // Debug.Log($"[CanJump] isGrounded={state.isGrounded} wasGrounded={state.wasGrounded} frontDetected={state.frontDetected} => canJump={canJump}");
        return canJump;
    }

    // Анимация равновесия - если слева и справа пусто, но основной на земле
    public bool NeedsBalanceAnimation()
    {
        return !state.leftDetected && !state.rightDetected && state.isGrounded;
    }

    // Прямое управление состоянием сенсоров (из BumpSensor)
    public void SetFrontDetected(bool detected) 
    {
        Debug.Log($"[SetFrontDetected] {state.frontDetected} -> {detected}");
        state.frontDetected = detected;
    }
    public void SetLeftDetected(bool detected) 
    {
        Debug.Log($"[SetLeftDetected] {state.leftDetected} -> {detected}");
        state.leftDetected = detected;
    }
    public void SetRightDetected(bool detected) 
    {
        Debug.Log($"[SetRightDetected] {state.rightDetected} -> {detected}");
        state.rightDetected = detected;
    }

    void ResetState()
    {
        state.isContacted = false;
        state.isGrounded = false;
        state.wasGrounded = false;
        state.justLanded = false;
        state.justLeftGround = false;
        state.contactType = ContactType.None;
        state.normal = Vector3.up;
        state.slopeAngle = 0f;
        state.frontDetected = false;
        state.leftDetected = false;
        state.rightDetected = false;
    }
}


//using UnityEngine;

//[System.Serializable]
//public class GroundModule
//{
//    GroundState state;

//    readonly LayerMask groundMask;
//    readonly float maxSlopeAngle;

//    public GroundState State => state;
//    public bool IsGrounded => state.isGrounded;
//    public Vector3 GroundNormal => state.normal;

//    public GroundModule(
//        LayerMask? groundMask = null,
//        float maxSlopeAngle = 55f)
//    {
//        this.groundMask = groundMask ?? LayerMask.GetMask("Default");
//        this.maxSlopeAngle = maxSlopeAngle;
//    }

//    // вызывается из Character.ApplyMovement
//    public void Tick()
//    {
//        state.justLanded = !state.wasGrounded && state.isGrounded;
//        state.justLeftGround = state.wasGrounded && !state.isGrounded;

//        state.wasGrounded = state.isGrounded;
//    }

//    // вызывается адаптером
//    public void NotifyCollisionEnter(Collision collision)
//    {
//        if (!IsGroundCollision(collision))
//            return;

//        state.isGrounded = true;
//        state.normal = collision.GetContact(0).normal;
//        Debug.Log("Colision state.isGrounded = " + state.isGrounded);
//    }

//    public void NotifyCollisionStay(Collision collision)
//    {
//        if (!IsGroundCollision(collision))
//            return;

//        state.isGrounded = true;
//        state.normal = collision.GetContact(0).normal;
//    }

//    public void NotifyCollisionExit(Collision collision)
//    {
//        if (!IsGroundCollision(collision))
//            return;

//        state.isGrounded = false;
//        state.normal = Vector3.up;
//    }

//    // -----------------------
//    // INTERNAL
//    // -----------------------

//    bool IsGroundCollision(Collision collision)
//    {
//        // контакт может отсутствовать на OnCollisionExit
//        if (collision.contactCount == 0)
//            return false;

//        int layer = collision.gameObject.layer;
//        if ((groundMask.value & (1 << layer)) == 0)
//            return false;

//        Vector3 normal = collision.GetContact(0).normal;
//        float slopeAngle = Vector3.Angle(normal, Vector3.up);

//        return slopeAngle <= maxSlopeAngle;
//    }
//}
