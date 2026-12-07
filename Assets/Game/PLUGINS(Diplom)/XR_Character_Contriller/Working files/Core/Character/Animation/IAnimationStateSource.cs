using UnityEngine;

namespace Core.Character.Animation
{
    public interface IAnimationStateSource
    {
        bool TryGetGrounded(out bool grounded);
        bool TryGetFlying(out bool flying);
        bool TryGetLocomotionDirection(out Vector3 worldDirection);
    }
}
