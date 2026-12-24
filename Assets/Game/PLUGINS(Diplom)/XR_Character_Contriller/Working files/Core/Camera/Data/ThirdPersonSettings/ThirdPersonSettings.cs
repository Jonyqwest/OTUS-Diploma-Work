using UnityEngine;

[CreateAssetMenu(fileName = "ThirdPersonSettings", menuName = "Character/ThirdPersonSettings")]
public class ThirdPersonSettings : ScriptableObject
{
    
    [Header("Как далеко камера")]
    public float Distance = 7f;
    [Header("Как высако камера")]
    public float Height = 2f;
    [Header("Плавность камеры")]
    public float SmoothTime = 1.02f;
    [Tooltip("Плавность позиционного следования в полёте: меньше — камера быстрее догоняет персонажа.")]
    public float FlightSmoothTime = 0.08f;
    [Tooltip("Скорость плавного перехода между земной и полётной плавностью камеры.")]
    public float FlightFollowBlendSpeed = 4f;

    // [Header("Задержка мыши")]
    // public float IdleMouseTimeout = 1.4f;
    [Header("Скорость восстановления")]
    public float ReturnSpeed = .8f;
    [Header("Максимальная скорость возврата взгляда (град/с)")]
    public float PitchReturnSpeed = 35f;
    [Header("Плавность разгона и остановки возврата взгляда (с)")]
    public float PitchReturnSmoothTime = 0.25f;

    [Header("Показать визуально ориентацию камеры")]
    public bool debugShowOrientationTargetShow = false;


    [Header("Скорость поворота ориентации за мышкой")]
    public float followHeadSpeed = 150f;
    [Header("Время поворота ориентации автослежения")]
    public float followAutoLookSpeed = 1.5f;

    [Header("Stability")]
    public float MinAngleToRotate = 0.2f; //чтобы не дрожало
    public float MinDistanceToUseTarget = 0.25f;

}
