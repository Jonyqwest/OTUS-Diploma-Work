using Core.Character.Controllers;
using Core.Character.Events;
using UnityEngine;

namespace Core.Character.Combat
{
    /// <summary>
    /// Небольшой шарик, летящий по прямой. Движение проверяется SphereCast'ом,
    /// поэтому даже на высокой скорости он не пролетает сквозь тонкие цели.
    /// Свои коллайдеры и коллайдеры аватара стрелка игнорируются.
    /// </summary>
    public sealed class StunProjectile : MonoBehaviour
    {
        private const int MaxHits = 16;

        private readonly RaycastHit[] _hits = new RaycastHit[MaxHits];

        private BallCharacterController _source;
        private Transform _ownerRoot;
        private Vector3 _direction;
        private float _speed;
        private float _radius;
        private float _stunDuration;
        private float _remainingLifetime;
        private bool _spent;

        public static StunProjectile Launch(
            BallCharacterController source,
            Vector3 position,
            Vector3 direction,
            float speed,
            float radius,
            float stunDuration,
            float lifetime)
        {
            GameObject projectileObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            projectileObject.name = "Stun Projectile";
            // Физика и триггеры не нужны: столкновения обрабатывает SphereCast.
            Collider ownCollider = projectileObject.GetComponent<Collider>();
            if (ownCollider != null)
                Destroy(ownCollider);

            projectileObject.transform.position = position;
            projectileObject.transform.localScale = Vector3.one * (radius * 2f);

            Renderer renderer = projectileObject.GetComponent<Renderer>();
            if (renderer != null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                    shader = Shader.Find("Unlit/Color");
                Material material = new Material(shader != null ? shader : Shader.Find("Standard"));
                material.color = new Color(1f, 0.75f, 0.15f, 1f);
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            TrailRenderer trail = projectileObject.AddComponent<TrailRenderer>();
            trail.time = 0.09f;
            trail.startWidth = radius * 1.2f;
            trail.endWidth = 0f;
            trail.sharedMaterial = renderer != null ? renderer.sharedMaterial : null;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;

            StunProjectile projectile = projectileObject.AddComponent<StunProjectile>();
            projectile._source = source;
            RigBall rig = source != null ? source.GetComponent<RigBall>() : null;
            projectile._ownerRoot = rig != null ? rig.Owner : null;
            projectile._direction = direction.normalized;
            projectile._speed = speed;
            projectile._radius = radius;
            projectile._stunDuration = stunDuration;
            projectile._remainingLifetime = lifetime;
            return projectile;
        }

        private void Update()
        {
            if (_spent)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            _remainingLifetime -= dt;
            if (_remainingLifetime <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            float step = _speed * dt;
            Vector3 position = transform.position;
            if (TryFindHit(position, step, out RaycastHit hit))
            {
                transform.position = hit.point;
                ApplyStun(hit.collider);
                Destroy(gameObject);
                return;
            }

            transform.position = position + _direction * step;
        }

        private bool TryFindHit(Vector3 position, float distance, out RaycastHit closest)
        {
            closest = default;
            int count = Physics.SphereCastNonAlloc(
                position,
                _radius,
                _direction,
                _hits,
                distance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            float bestDistance = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];
                if (hit.collider == null || IsOwnCollider(hit.collider))
                    continue;
                if (hit.distance >= bestDistance)
                    continue;

                bestDistance = hit.distance;
                closest = hit;
                found = true;
            }
            return found;
        }

        private bool IsOwnCollider(Collider other)
        {
            if (_source == null)
                return false;

            Transform otherTransform = other.transform;
            if (otherTransform.IsChildOf(_source.transform))
                return true;
            return _ownerRoot != null && otherTransform.IsChildOf(_ownerRoot);
        }

        private void ApplyStun(Collider other)
        {
            Vector3 sourcePosition = _source != null ? _source.transform.position : transform.position;

            // Боты гонки и другие дальнобойные цели реализуют IStunnable.
            IStunnable stunnable = other.GetComponentInParent<IStunnable>();
            if (stunnable != null)
            {
                stunnable.ApplyStun(sourcePosition, _stunDuration);
                return;
            }

            // NPC, которых подкат сбивает с ног, получают то же падение и вставание.
            ISlideKnockdownTarget knockdown = other.GetComponentInParent<ISlideKnockdownTarget>();
            if (knockdown != null)
            {
                knockdown.TryTriggerSlideKnockDown(_source);
                return;
            }

            BallCharacterController target = other.GetComponentInParent<BallCharacterController>();
            if (target == null)
            {
                AvatarFacade facade = other.GetComponentInParent<AvatarFacade>();
                if (facade != null)
                    target = facade.Driver as BallCharacterController;
            }

            if (target != null && target != _source && !target.IsSlipping)
                target.TriggerSlip();
        }
    }
}
