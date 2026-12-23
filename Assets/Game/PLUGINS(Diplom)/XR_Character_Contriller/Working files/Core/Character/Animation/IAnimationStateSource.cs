using UnityEngine;

namespace Core.Character.Animation
{
    /// <summary>Фон выбирается по скорости; особые режимы задаёт только контроллер.</summary>
    public enum AnimationLocomotionMode
    {
        Automatic = 0,
        CrouchMove = 1
    }

    public interface IAnimationStateSource
    {
        AnimationLocomotionMode LocomotionMode { get; }
        bool TryGetGrounded(out bool grounded);
        bool TryGetFlying(out bool flying);
        bool TryGetLocomotionDirection(out Vector3 worldDirection);
    }
}
