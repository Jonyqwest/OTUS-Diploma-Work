using UnityEngine;

public static class MovementUtil{
    
    [Tooltip("Ниже этой скорости (м/с) горизонталь полностью гасится.")]
    public static float stopSpeed = 0.1f;
    [Header("Coasting / Braking")]
    [Tooltip("Торможение при отпущенных кнопках на высокой скорости, м/с². Меньше = дольше инерция.")]
    public static float coastDecel = 33.3f;
    [Tooltip("Торможение на низкой скорости (ходьба), м/с².")]
    public static float lowSpeedDecel = 3f;
            
    
    public static void StopMovement(ref Rigidbody rb, SpeedStruct _speed, RunTimeConfigurator runtime, MovementIntent intent, float dt)
    {
        var _walkSpeed = runtime.characterConfig.maxWalkSpeed;
        bool hasRunInput = intent.moveRun.sqrMagnitude > 0.0001f;
        bool hasWalkInput = intent.moveWalk.magnitude > 0.01f;

        // Если есть любой ввод, торможение не нужно
        if (hasRunInput || hasWalkInput) return;

        Vector3 hor = _speed.speedHorVector;
        float speed = hor.magnitude;

        if (speed < 0.0001f) return;

        // Очень медленно: полностью останавливаем горизонталь
        if (speed < stopSpeed)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            return;
        }

        // Выше порога ходьбы: слабое торможение (инерция)
        // Ниже порога: более сильное, чтобы объект уверенно останавливался
        bool isWalkRange = speed <= _walkSpeed;
        if (isWalkRange) runtime.SetWalkMode();

        float decel = isWalkRange ? lowSpeedDecel : coastDecel;

        // Не даём торможению развернуть объект за один кадр
        decel = Mathf.Min(decel, speed / dt);

        Vector3 dir = hor / speed;

        // ForceMode.Force: сила = масса × ускорение, поэтому торможение
        // одинаково по ускорению для любой массы (как трение)
        rb.AddForce(-dir * (decel * rb.mass), ForceMode.Force);
    }
}