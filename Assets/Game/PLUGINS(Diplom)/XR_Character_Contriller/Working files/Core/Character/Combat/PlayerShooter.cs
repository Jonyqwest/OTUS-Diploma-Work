using Core.Character.Controllers;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Core.Character.Combat
{
    /// <summary>
    /// Стрельба оглушающими шариками от управляемого персонажа на десктопе.
    /// Прицел — центр активной камеры: сначала находим точку прицеливания лучом,
    /// затем выпускаем шарик из головы персонажа именно в эту точку.
    /// </summary>
    public sealed class PlayerShooter : MonoBehaviour
    {
        [Header("Снаряд")]
        [SerializeField, Min(1f)] private float _projectileSpeed = 55f;
        [SerializeField, Min(0.02f)] private float _projectileRadius = 0.14f;
        [SerializeField, Min(0.1f)] private float _stunDuration = 1.6f;
        [SerializeField, Min(0.5f)] private float _projectileLifetime = 4f;
        [SerializeField, Min(0f)] private float _fireInterval = 0.15f;

        [Header("Прицеливание")]
        [SerializeField] private float _aimDistance = 250f;
        [SerializeField] private float _muzzleForwardOffset = 0.55f;

        private BallCharacterController _controller;
        private AimReticle _reticle;
        private Transform _ownerRoot;
        private float _nextFireTime;

        public void Init(BallCharacterController controller)
        {
            _controller = controller;
            RigBall rig = controller != null ? controller.GetComponent<RigBall>() : null;
            _ownerRoot = rig != null ? rig.Owner : null;
            _reticle = AimReticle.Create(transform);
        }

        private void Update()
        {
            bool canAim = _controller != null &&
                          !DeviceDetectUtility.VrIsAvailable() &&
                          UnityEngine.Camera.main != null;
            if (_reticle != null)
                _reticle.SetVisible(canAim);
            if (!canAim)
                return;

            if (!UnityEngine.Input.GetMouseButtonDown(0) || Time.time < _nextFireTime)
                return;

            // Клики по HUD/меню не должны выпускать снаряд.
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            _nextFireTime = Time.time + Mathf.Max(0f, _fireInterval);
            Shoot(UnityEngine.Camera.main);
        }

        private void Shoot(UnityEngine.Camera camera)
        {
            Vector3 muzzle = _controller.CameraTarget != null
                ? _controller.CameraTarget.position
                : transform.position + Vector3.up;

            Ray aimRay = camera.ScreenPointToRay(
                new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f));

            Vector3 aimPoint = muzzle + aimRay.direction * _aimDistance;
            int count = Physics.RaycastNonAlloc(
                aimRay,
                AimHits,
                _aimDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            float bestDistance = float.MaxValue;
            bool found = false;
            Vector3 hitPoint = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = AimHits[i];
                if (hit.collider == null || IsOwnCollider(hit.collider))
                    continue;

                // Препятствие между камерой и спиной персонажа — не цель прицела.
                if (Vector3.Dot(hit.point - muzzle, aimRay.direction) <= 0.1f)
                    continue;
                if (hit.distance >= bestDistance)
                    continue;

                bestDistance = hit.distance;
                hitPoint = hit.point;
                found = true;
            }
            if (found)
                aimPoint = hitPoint;

            Vector3 direction = aimPoint - muzzle;
            if (direction.sqrMagnitude < 0.0001f)
                direction = aimRay.direction;
            direction.Normalize();

            StunProjectile.Launch(
                _controller,
                muzzle + direction * _muzzleForwardOffset,
                direction,
                _projectileSpeed,
                _projectileRadius,
                _stunDuration,
                _projectileLifetime);
        }

        private bool IsOwnCollider(Collider other)
        {
            Transform otherTransform = other.transform;
            if (otherTransform.IsChildOf(_controller.transform))
                return true;
            return _ownerRoot != null && otherTransform.IsChildOf(_ownerRoot);
        }

        private static readonly RaycastHit[] AimHits = new RaycastHit[24];
    }
}
