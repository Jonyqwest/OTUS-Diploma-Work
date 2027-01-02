using UnityEngine;

namespace Game.Clouds
{
    /// <summary>
    /// Дополняет LODGroup: отключённые LOD-уровни не только не рисуются,
    /// но и не эмитят/не симулируют частицы. Работает вместе со штатным переключением LODGroup.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LODGroup))]
    public sealed class ParticleLodCpuSaver : MonoBehaviour
    {
        [SerializeField] private LODGroup lodGroup;
        [SerializeField] private float checkInterval = 0.1f;
        [SerializeField] private float[] emissionMultipliers = { 1f, 0.65f, 0.4f, 0.2f };

        [Header("Distance Emission")]
        [SerializeField] private bool useDistanceEmission = true;
        [SerializeField] private float fullEmissionDistance = 20f;
        [SerializeField] private float zeroEmissionDistance = 80f;
        [SerializeField] private AnimationCurve distanceResponse = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 1f), new Keyframe(1f, 1f, 1f, 0f));

        private sealed class SystemState
        {
            public ParticleSystem system;
            public float baseRateMultiplier;
        }

        private SystemState[][] _levels;
        private float _nextCheckTime;
        private int _appliedMask = -1;
        private float _lastDistanceFactor = -1f;
        private Camera _camera;

        private void Awake()
        {
            InitializeLevels();
        }

        private void OnEnable()
        {
            if (_levels == null)
                InitializeLevels();
            _appliedMask = -1;
            ApplyActiveLevels(FindActiveMask());
        }

        private void Update()
        {
            if (_levels == null || Time.time < _nextCheckTime)
                return;
            _nextCheckTime = Time.time + Mathf.Max(0.05f, checkInterval);
            int activeMask = FindActiveMask();
            float distanceFactor = GetDistanceEmissionFactor();
            if (activeMask != _appliedMask || Mathf.Abs(distanceFactor - _lastDistanceFactor) > 0.005f)
                ApplyActiveLevels(activeMask);
        }

        private void OnDisable()
        {
            // Восстанавливаем исходные параметры, если компонент временно отключили.
            if (_levels == null)
                return;
            for (int i = 0; i < _levels.Length; i++)
            {
                for (int j = 0; j < _levels[i].Length; j++)
                {
                    SystemState state = _levels[i][j];
                    if (state.system == null)
                        continue;
                    ParticleSystem.EmissionModule emission = state.system.emission;
                    emission.rateOverTimeMultiplier = state.baseRateMultiplier;
                    emission.enabled = true;
                    if (!state.system.isPlaying)
                        state.system.Play();
                }
            }
            _appliedMask = -1;
        }

        private void InitializeLevels()
        {
            if (lodGroup == null)
                lodGroup = GetComponent<LODGroup>();
            if (lodGroup == null)
            {
                _levels = new SystemState[0][];
                return;
            }

            LOD[] lods = lodGroup.GetLODs();
            _levels = new SystemState[lods.Length][];
            for (int i = 0; i < lods.Length; i++)
            {
                var states = new System.Collections.Generic.List<SystemState>();
                Renderer[] renderers = lods[i].renderers;
                for (int r = 0; r < renderers.Length; r++)
                {
                    if (renderers[r] == null)
                        continue;
                    ParticleSystem ps = renderers[r].GetComponent<ParticleSystem>();
                    if (ps == null)
                        continue;
                    bool alreadyAdded = false;
                    for (int s = 0; s < states.Count; s++)
                        if (states[s].system == ps) alreadyAdded = true;
                    if (alreadyAdded)
                        continue;

                    states.Add(new SystemState
                    {
                        system = ps,
                        baseRateMultiplier = ps.emission.rateOverTimeMultiplier
                    });
                }
                _levels[i] = states.ToArray();
            }
        }

        private int FindActiveMask()
        {
            if (lodGroup == null)
                return 0;
            LOD[] lods = lodGroup.GetLODs();
            int mask = 0;
            for (int i = 0; i < lods.Length; i++)
            {
                Renderer[] renderers = lods[i].renderers;
                for (int r = 0; r < renderers.Length; r++)
                {
                    if (renderers[r] != null && renderers[r].enabled)
                    {
                        mask |= 1 << i;
                        break;
                    }
                }
            }
            return mask;
        }

        private float GetDistanceEmissionFactor()
        {
            if (!useDistanceEmission)
                return 1f;

            if (_camera == null || !_camera.isActiveAndEnabled)
                _camera = Camera.main;
            if (_camera == null)
                return 1f;

            float fullDistance = Mathf.Max(0f, fullEmissionDistance);
            float zeroDistance = Mathf.Max(fullDistance + 0.01f, zeroEmissionDistance);
            float distance = Vector3.Distance(_camera.transform.position, transform.position);
            float normalized = Mathf.InverseLerp(zeroDistance, fullDistance, distance);
            float curved = distanceResponse != null
                ? distanceResponse.Evaluate(normalized)
                : normalized;
            return Mathf.Clamp01(curved);
        }

        private void ApplyActiveLevels(int activeMask)
        {
            _appliedMask = activeMask;
            float distanceFactor = GetDistanceEmissionFactor();
            _lastDistanceFactor = distanceFactor;

            for (int i = 0; i < _levels.Length; i++)
            {
                bool active = (activeMask & (1 << i)) != 0;
                float lodMultiplier = emissionMultipliers != null && emissionMultipliers.Length > 0
                    ? emissionMultipliers[Mathf.Min(i, emissionMultipliers.Length - 1)]
                    : 1f;
                float multiplier = lodMultiplier * distanceFactor;

                for (int j = 0; j < _levels[i].Length; j++)
                {
                    SystemState state = _levels[i][j];
                    if (state.system == null)
                        continue;

                    ParticleSystem.EmissionModule emission = state.system.emission;
                    if (active)
                    {
                        emission.enabled = true;
                        emission.rateOverTimeMultiplier = state.baseRateMultiplier * Mathf.Clamp01(multiplier);
                        if (!state.system.isPlaying)
                            state.system.Play();
                    }
                    else
                    {
                        // Рендерером продолжает управлять LODGroup; здесь останавливаем CPU-работу.
                        emission.enabled = false;
                        state.system.Pause();
                    }
                }
            }
        }
    }
}
