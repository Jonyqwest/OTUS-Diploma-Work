using UnityEngine;

/// <summary>
/// Пивот скорости: всегда показывает мировое направление горизонтальной скорости
/// текущего персонажа. Конечная истина о направлении движения для всех систем.
/// Персонаж берём из ControllerFacade.CurrentDriver — он знает, кем управляем.
/// Когда объект стоит, пивот остаётся в последнем направлении движения.
/// </summary>
public class SpeedPivotController : MonoBehaviour
{
    [Tooltip("Фасад контроллера: CurrentDriver содержит скорость текущего персонажа.")]
    [SerializeField] private Core.Character.Controllers.ControllerFacade controllerFacade;

    private void LateUpdate()
    {
        if (controllerFacade == null)
            return;

        Core.Character.Controllers.BallCharacterController character =
            controllerFacade.CurrentDriver as Core.Character.Controllers.BallCharacterController;
        if (character == null)
            return;

        Vector3 forward = character.SpeedDriver.speedHorVector;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            return;

        // Без сглаживания: источник истины о направлении движения мгновенен.
        transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
    }
}
