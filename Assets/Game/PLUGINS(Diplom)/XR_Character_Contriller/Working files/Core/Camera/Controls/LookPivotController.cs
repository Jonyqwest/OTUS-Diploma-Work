using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Независимый пивот взгляда: всегда показывает мировое направление взгляда,
/// включая повороты XR Origin (snap-turn). Конечная истина о взгляде для всех систем.
/// В VR направление — смесь контроллеров и головы с настраиваемым весом,
/// чтобы контроллерами можно было доруливать.
/// </summary>
public class LookPivotController : MonoBehaviour
{
    [Tooltip("Голова/камера (VR или основная). Если не назначена — берётся Camera.main.")]
    public Transform head;

    [Header("VR Blend")]
    [Tooltip("Вес головы в направлении взгляда (0 = только контроллеры, 1 = только голова).")]
    [Range(0f, 1f)] public float headWeight = 0.2f;
    [Tooltip("Смешивать направление контроллеров с головой в VR.")]
    public bool blendControllers = true;

    public Vector3 Forward => transform.forward;

    private void LateUpdate()
    {
        if (head == null)
        {
            Camera cam = Camera.main;
            if (cam != null)
                head = cam.transform;
            if (head == null)
                return;
        }

        Quaternion orientation = head.rotation;

        // В VR добавляем контроллеры: доруливание руками, как было раньше.
        // Повороты InputDevices локальные (tracking-space), переводим в мир
        // через поворот XR Origin — так учитывается и snap-turn.
        if (blendControllers && DeviceDetectUtility.VrIsAvailable() &&
            TryGetControllerRotation(XRNode.LeftHand, out Quaternion leftLocal) &&
            TryGetControllerRotation(XRNode.RightHand, out Quaternion rightLocal))
        {
            Quaternion originRotation = head.rotation * Quaternion.Inverse(head.localRotation);
            Quaternion leftWorld = originRotation * leftLocal;
            Quaternion rightWorld = originRotation * rightLocal;
            Quaternion controllersAvg = Quaternion.Slerp(leftWorld, rightWorld, 0.5f);
            orientation = Quaternion.Slerp(controllersAvg, head.rotation, headWeight);
        }

        Vector3 forward = orientation * Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            return;

        // Без сглаживания: источник истины о взгляде должен быть мгновенным,
        // в том числе при дискретном snap-turn на 45°.
        transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
    }

    private static bool TryGetControllerRotation(XRNode node, out Quaternion rotation)
    {
        rotation = Quaternion.identity;
        var device = InputDevices.GetDeviceAtXRNode(node);
        if (!device.isValid)
            return false;
        return device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation);
    }
}
