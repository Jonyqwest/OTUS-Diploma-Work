using System;
using UnityEngine;

namespace Core.Character.Animation
{
    [Serializable]
    public struct MovementEvent
    {
        public float time;
        public AnimationEventType type;
        public int actionId;
    }
}
