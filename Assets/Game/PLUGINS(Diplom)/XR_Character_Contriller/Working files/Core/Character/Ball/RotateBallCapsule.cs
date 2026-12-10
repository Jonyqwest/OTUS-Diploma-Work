using Core.Character.Controllers;
using UnityEngine;

public class RotateBallCapsule : MonoBehaviour
{
    [SerializeField] 
    private BallCharacterController _ballController;

    [Tooltip("Скорость поворота в градусах в секунду")]
    private float _rotateSpeed = KnownVar.CamController.SpeedRotationCapsulFromOrientation;

    private void Awake()
    {
        // Если ссылка не задана в инспекторе, ищем в родителях (в корне PhisicsDriver)
        if (_ballController == null)
            _ballController = GetComponentInParent<BallCharacterController>();

        if (_ballController == null)
            Debug.LogError("[RotateBallCapsule] BallCharacterController не найден ни в инспекторе, ни в родительских объектах!", this);
    }

    private void Update()
    {
        if (_ballController == null) 
            return;

        // 0. Получаем ориентацию движка по направлению движения
        var SpeedDriver = _ballController.SpeedDriver;

// 1. Получаем АКТУАЛЬНУЮ ориентацию шара в каждом кадре
        Vector3 OrientalDirection = _ballController.Orientation;
        Vector3 SpeedDirection = SpeedDriver.speedHorVector;

// 2. Определяем коэффициент смешивания на основе скорости
        float speedMagnitude = SpeedDriver.SpeedHorMagnitude;
        float walkSpeed = _ballController.runtime.characterConfig.maxWalkSpeed;

// Нормализуем скорость относительно скорости шага (0 = стоим, 1 = скорость шага, >1 = бежим)
        float speedRatio = Mathf.Clamp01(speedMagnitude / walkSpeed);

// 3. Плавный переход: при низкой скорости используем Orientation, при высокой - направление скорости
// speedRatio = 0 → полностью OrientalDirection
// speedRatio = 1 → полностью SpeedDirection.normalized
        Vector3 targetDirection = Vector3.Lerp(
            OrientalDirection, 
            SpeedDirection.normalized, 
            speedRatio
        ).normalized;

        ///TTTTTTEST time
        //targetDirection = OrientalDirection;
        // 2. Обнуляем наклон по вертикали, чтобы капсула крутилась только вокруг оси Y
        targetDirection.y = 0f;

        // 3. Защита от нулевого вектора
        if (targetDirection.sqrMagnitude < 0.001f)
            return;

        // 4. Целевое вращение
        Quaternion targetRotation = Quaternion.LookRotation(targetDirection.normalized, Vector3.up);

        // 5. Плавный поворот с учетом скорости _rotateSpeed
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            _rotateSpeed * Time.deltaTime
        );
    }
}