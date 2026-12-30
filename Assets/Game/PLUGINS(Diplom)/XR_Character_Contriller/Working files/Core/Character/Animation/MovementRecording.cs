using System;
using System.Collections.Generic;
using UnityEngine;

namespace Core.Character.Animation
{
    [Serializable]
    public class MovementRecording
    {
        public float duration;
        public float sampleInterval = 0.05f;
        public float sampleRateHz = 20f;
        public List<MovementFrame> frames = new List<MovementFrame>();
        public List<MovementEvent> events = new List<MovementEvent>();

        public string ToJson()
        {
            return JsonUtility.ToJson(this);
        }

        public static MovementRecording FromJson(string json)
        {
            return JsonUtility.FromJson<MovementRecording>(json);
        }
    }
}
