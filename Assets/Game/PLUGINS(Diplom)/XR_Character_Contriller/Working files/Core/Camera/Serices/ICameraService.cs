using Code.Infrastracture.Services;
using UnityEngine;

namespace Services.CameraService
{
    public enum ActiveDisplayMode
    {
        DesktopMono,
        VirtualReality,
        Stereo3D
    }

    /// <summary>
    /// Глобальная служба вечной камеры (Display Viewport). Живет между сценами
    /// </summary>
    public interface ICameraService : IService
    {
        Camera ActiveCamera { get; }
        ActiveDisplayMode DisplayMode { get; }

        /// <summary>
        /// Прикрепляет глобальную камеру к любому родителю (например к CameraArm контроллера или MenuAnchor).
        /// </summary>
        void AttachTo(Transform parent, bool resetLocalTransform = true);

        /// <summary>
        /// Открепляет камеру в корень сцены.
        /// </summary>
        void Detach();

        /// <summary>
        /// Устанавливает мировую позицию и поворот камеры.
        /// </summary>
        void SetWorldTransform(Vector3 position, Quaternion rotation);
    }
}