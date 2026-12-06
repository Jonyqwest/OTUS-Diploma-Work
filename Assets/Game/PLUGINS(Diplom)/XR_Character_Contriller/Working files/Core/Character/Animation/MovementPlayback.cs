using UnityEngine;

namespace Core.Character.Animation
{
    public class MovementPlayback : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform _target;
        [SerializeField] private AvatarAnimationBridge _bridge;

        [Header("Playback")]
        [SerializeField] private bool _loop = false;
        [SerializeField] private float _speedMultiplier = 1f;

        public bool IsPlaying => _isPlaying;
        public MovementRecording Recording => _recording;

        private MovementRecording _recording;
        private bool _isPlaying;
        private float _time;
        private int _eventIndex;

        private void Awake()
        {
            if (_bridge == null)
                _bridge = GetComponent<AvatarAnimationBridge>();

            if (_bridge == null)
                _bridge = GetComponentInChildren<AvatarAnimationBridge>(true);

            if (_target == null)
                _target = _bridge != null ? _bridge.transform : transform;
        }

        public void Play(MovementRecording recording)
        {
            if (recording == null || recording.frames == null || recording.frames.Count == 0)
                return;

            _recording = recording;
            _time = 0f;
            _eventIndex = 0;
            _isPlaying = true;

            if (_bridge != null)
                _bridge.AutoDetectJumpLand = false;

            ApplyAt(0f);
        }

        public void Stop()
        {
            _isPlaying = false;
        }

        public void SetRecording(MovementRecording recording)
        {
            _recording = recording;
        }

        public void SetBridge(AvatarAnimationBridge bridge)
        {
            _bridge = bridge;
        }

        public void SetTarget(Transform target)
        {
            _target = target;
        }

        private void Update()
        {
            if (!_isPlaying || _recording == null || _recording.frames.Count == 0)
                return;

            _time += Time.deltaTime * Mathf.Max(0f, _speedMultiplier);

            DispatchEvents();

            float duration = _recording.duration > 0f
                ? _recording.duration
                : _recording.frames[_recording.frames.Count - 1].time;

            if (duration > 0f && _time >= duration)
            {
                if (_loop)
                {
                    _time = 0f;
                    _eventIndex = 0;
                }
                else
                {
                    ApplyAt(duration);
                    _isPlaying = false;
                    return;
                }
            }

            ApplyAt(_time);
        }

        private void DispatchEvents()
        {
            if (_bridge == null || _recording.events == null)
                return;

            while (_eventIndex < _recording.events.Count && _recording.events[_eventIndex].time <= _time)
            {
                MovementEvent movementEvent = _recording.events[_eventIndex];
                _eventIndex++;
                _bridge.PushEvent(movementEvent.type, movementEvent.actionId);
            }
        }

        private void ApplyAt(float time)
        {
            if (_target == null || _recording.frames.Count == 0)
                return;

            var frames = _recording.frames;

            if (frames.Count == 1)
            {
                _target.SetPositionAndRotation(frames[0].position, frames[0].rotation);
                return;
            }

            int index = 0;
            while (index < frames.Count - 1 && frames[index + 1].time <= time)
                index++;

            MovementFrame from = frames[index];
            MovementFrame to = frames[Mathf.Min(index + 1, frames.Count - 1)];

            float span = to.time - from.time;
            float t = span > 0.0001f ? Mathf.Clamp01((time - from.time) / span) : 1f;

            _target.SetPositionAndRotation(
                Vector3.Lerp(from.position, to.position, t),
                Quaternion.Slerp(from.rotation, to.rotation, t));
        }
    }
}
