using UnityEngine;

namespace Core.Character.Spectator
{
    public static class DirectionUtility
    {
        public static Vector3 GetMoveDirection(Vector3 viewDirection, Vector3 control, out float inputMagnitude, bool allowReverse = false)
        {
            Vector3 forward = viewDirection;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;
            forward.Normalize();

            float z = allowReverse ? Mathf.Clamp(control.z, -1f, 1f) : Mathf.Clamp01(control.z);
            Vector3 right = Quaternion.AngleAxis(90f, Vector3.up) * forward;
            Vector3 input = right * control.x + forward * z;
            input.y = 0f;

            float rawMagnitude = input.magnitude;
            inputMagnitude = Mathf.Clamp01(rawMagnitude);
            return rawMagnitude > 0.01f ? input / rawMagnitude : Vector3.zero;
        }
    }
}