using System.IO;
using UnityEngine;

namespace Core.Character.Animation
{
    public class MovementRecorder : MonoBehaviour
    {
        [Header("Source")]
        [SerializeField] private AvatarAnimationBridge _source;
        [SerializeField] private Transform _recordTarget;

        [Header("Sampling")]
        [SerializeField] private float _sampleInterval = 0.1f;

        [Header("Hotkeys")]
        [SerializeField] private bool _useHotkeys = false;
        [SerializeField] private KeyCode _toggleKey = KeyCode.R;

        public MovementRecording Recording => _recording;
        public bool IsRecording => _isRecording;

        private MovementRecording _recording;
        private bool _isRecording;
        private float _elapsed;
        private float _nextSampleTime;

        private void Awake()
        {
            if (_source == null)
                _source = GetComponent<AvatarAnimationBridge>();

            if (_source == null)
                _source = GetComponentInChildren<AvatarAnimationBridge>(true);

            if (_recordTarget == null)
                _recordTarget = _source != null ? _source.transform : transform;
        }

        private void OnEnable()
        {
            if (_source != null)
                _source.EventRaised += OnSourceEvent;
        }

        private void OnDisable()
        {
            if (_source != null)
                _source.EventRaised -= OnSourceEvent;
        }

        private void Update()
        {
            if (_useHotkeys && UnityEngine.Input.GetKeyDown(_toggleKey))
            {
                if (_isRecording)
                    StopRecording();
                else
                    StartRecording();
            }

            if (!_isRecording)
                return;

            _elapsed += Time.deltaTime;

            if (_elapsed >= _nextSampleTime)
            {
                CaptureFrame();
                while (_nextSampleTime <= _elapsed)
                    _nextSampleTime += Mathf.Max(0.01f, _sampleInterval);
            }
        }

        public void StartRecording()
        {
            float interval = Mathf.Max(0.01f, _sampleInterval);
            _recording = new MovementRecording
            {
                sampleInterval = interval,
                sampleRateHz = 1f / interval
            };
            _elapsed = 0f;
            _nextSampleTime = Mathf.Max(0.01f, _sampleInterval);
            _isRecording = true;
            CaptureFrame();
        }

        public MovementRecording StopRecording()
        {
            _isRecording = false;

            if (_recording != null)
                _recording.duration = _elapsed;

            return _recording;
        }

        private void OnSourceEvent(AnimationEventType type)
        {
            if (!_isRecording || _recording == null)
                return;

            CaptureFrame();
            _recording.events.Add(new MovementEvent
            {
                time = _elapsed,
                type = type
            });
        }

        private void CaptureFrame()
        {
            if (_recording == null || _recordTarget == null)
                return;

            _recording.frames.Add(new MovementFrame
            {
                time = _elapsed,
                position = _recordTarget.position,
                rotation = _recordTarget.rotation
            });
        }

        public void SaveToFile(string path)
        {
            if (_recording == null)
                return;

            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            File.WriteAllText(path, _recording.ToJson());
        }

        public static MovementRecording LoadFromFile(string path)
        {
            if (!File.Exists(path))
                return null;

            return MovementRecording.FromJson(File.ReadAllText(path));
        }
    }
}
