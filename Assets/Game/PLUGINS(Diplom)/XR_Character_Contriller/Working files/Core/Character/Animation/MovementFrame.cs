using System;
using UnityEngine;

namespace Core.Character.Animation
{
    [Serializable]
    public struct MovementFrame
    {
        public float time;
        public Vector3 position;
        public Quaternion rotation;
    }
}
