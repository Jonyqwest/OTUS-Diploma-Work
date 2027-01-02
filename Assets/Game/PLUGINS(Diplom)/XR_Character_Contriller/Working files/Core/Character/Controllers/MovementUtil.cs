using UnityEngine;

public static class MovementUtil{
    
    [Tooltip("Ниже этой скорости (м/с) горизонталь полностью гасится.")]
    public static float stopSpeed = 0.1f;
    [Header("Coasting / Braking")]
    [Tooltip("Торможение при отпущенных кнопках на высокой скорости, м/с². Меньше = дольше инерция.")]
    public static float coastDecel = 16.65f;
    [Tooltip("Торможение на низкой скорости (ходьба), м/с².")]
    public static float lowSpeedDecel = 3f;
            
    
    public static void StopMovement(ref Rigidbody rb, SpeedStruct _speed, RunTimeConfigurator runtime, MovementIntent intent, float dt, bool strafeMode = false, float brakingMultiplier = 1f)
    {
        var _walkSpeed = runtime.characterConfig.maxWalkSpeed;
        // В FPS-режиме боковые оси — это стрейфы (тоже газ), в рулевой модели — только поворот.
        bool hasRunGas = intent.moveRun.z > 0.01f || (strafeMode && Mathf.Abs(intent.moveRun.x) > 0.01f);
        bool hasWalkGas = intent.moveWalk.z > 0.01f || (strafeMode && Mathf.Abs(intent.moveWalk.x) > 0.01f);
        bool hasReverseInput = intent.moveRun.z < -0.01f || intent.moveWalk.z < -0.01f;

        // Газ и активный реверс сами управляют скоростью — не мешаем им.
        if (hasRunGas || hasWalkGas || hasReverseInput) return;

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

        bool isSteeringCoast = !isWalkRange &&
            (Mathf.Abs(intent.moveRun.x) > 0.01f || Mathf.Abs(intent.moveWalk.x) > 0.01f);
        float coast = isSteeringCoast
            ? coastDecel * runtime.characterConfig.steeringCoastDecelMultiplier
            : coastDecel;

        float decel = (isWalkRange ? lowSpeedDecel : coast) * Mathf.Max(0f, brakingMultiplier);

        // Не даём торможению развернуть объект за один кадр
        decel = Mathf.Min(decel, speed / dt);

        Vector3 dir = hor / speed;

        // ForceMode.Force: сила = масса × ускорение, поэтому торможение
        // одинаково по ускорению для любой массы (как трение)
        rb.AddForce(-dir * (decel * rb.mass), ForceMode.Force);
    }
}