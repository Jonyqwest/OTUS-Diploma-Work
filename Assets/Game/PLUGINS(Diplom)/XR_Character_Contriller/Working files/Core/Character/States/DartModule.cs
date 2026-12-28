using Core.Character.Controllers;
using UnityEngine;

namespace Core.Character.States
{
    /// <summary>
    /// Пригибание включается только режимом ходьбы. Control запускает подкат
    /// на земле и пикирование в полёте; оба действия временно уменьшают капсулу.
    /// Обычная скорость и направление ходьбы от пригибания не меняются.
    /// </summary>
    public sealed class DartModule
    {
        private readonly BallCharacterController controller;
        private readonly Rigidbody rb;
        private readonly Transform cameraAnchor;
        private readonly CapsuleCollider capsule;
        private readonly SphereCollider sphere;
        private readonly Transform ownerRoot;
        private readonly float groundCheckDistance;
        private readonly Collider[] standUpHits = new Collider[16];

        private readonly Vector3 cameraAnchorBasePosition;
        private readonly float capsuleBaseHeight;
        private readonly Vector3 capsuleBaseCenter;

        private bool wasDartHeld;
        private bool isSliding;
        private bool slideAnimationStarted;
        private bool slideEndNotified;
        private float slideElapsed;
        private float slideStartSpeed;
        private Vector3 slideDirection;

        private float crouchBlend;
        private float crouchVelocity;

        public bool IsCrouching { get; private set; }
        public bool IsSliding => isSliding;
        public bool IsLaunching => isSliding && !slideAnimationStarted;
        public float CrouchBlend => crouchBlend;
        public float SlideElapsed => slideElapsed;
        public float SlideDuration => controller.Runtime.characterConfig.dartSlideDuration;
        public float LaunchPitch
        {
            get
            {
                if (!IsLaunching)
                    return 0f;

                BallCharacterConfig config = controller.Runtime.characterConfig;
                float launchDuration = Mathf.Max(0.0001f, config.dartLaunchDuration);
                float progress = Mathf.Clamp01(slideElapsed / launchDuration);
                return Mathf.Lerp(config.dartLaunchLeanAngle, 0f, progress);
            }
        }

        public DartModule(BallCharacterController controller)
        {
            this.controller = controller;
            rb = controller.Rigidbody;
            cameraAnchor = controller.cameraAnchor;

            if (cameraAnchor != null)
                cameraAnchorBasePosition = cameraAnchor.localPosition;

            RigBall rig = controller.GetComponent<RigBall>();
            if (rig != null)
            {
                ownerRoot = rig.Owner;
                if (rig.BallCapsul != null)
                    capsule = rig.BallCapsul.GetComponent<CapsuleCollider>();
            }

            sphere = controller.GetComponent<SphereCollider>();
            groundCheckDistance = sphere != null ? sphere.bounds.extents.y + 0.35f : 0.85f;

            if (capsule != null)
            {
                capsuleBaseHeight = capsule.height;
                capsuleBaseCenter = capsule.center;
            }
        }

        /// <summary>Возвращает true, если Dart сам управляет движением в этом кадре.</summary>
        public bool Tick(ref MovementIntent intent, float dt)
        {
            BallCharacterConfig config = controller.Runtime.characterConfig;
            bool dartPressed = intent.slide && !wasDartHeld;
            wasDartHeld = intent.slide;

            if (controller.CurrentState == BallCharacterController.CharacterState.Flight ||
                !IsGroundedForDart())
            {
                StopGroundModes();
                bool keepCrouched = controller.IsDiving ||
                                    (crouchBlend > 0.01f && HasStandUpBlocker());
                IsCrouching = keepCrouched;
                UpdateHeight(keepCrouched, dt, config);
                return false;
            }

            // На земле подкат доступен с любой скоростью, включая старт с места.
            // В полёте ранняя ветка выше оставляет эту кнопку пикированию.
            if (!isSliding && dartPressed)
                StartSlide(config);

            if (isSliding)
            {
                TickSlide(intent, dt, config);
            }
            else
            {
                IsCrouching = intent.walkMode;
                controller.CurrentState = IsCrouching
                    ? BallCharacterController.CharacterState.Dart
                    : BallCharacterController.CharacterState.Grounded;
            }

            UpdateHeight(IsCrouching || isSliding, dt, config);
            return isSliding;
        }

        private void StartSlide(BallCharacterConfig config)
        {
            Vector3 horizontalVelocity = controller.SpeedDriver.speedHorVector;
            slideDirection = horizontalVelocity.sqrMagnitude > 0.0001f
                ? horizontalVelocity.normalized
                : controller.Orientation.normalized;
            slideDirection.y = 0f;
            if (slideDirection.sqrMagnitude < 0.0001f)
                slideDirection = Vector3.forward;
            slideDirection.Normalize();

            float entrySpeed = horizontalVelocity.magnitude;
            float duration = Mathf.Max(0.1f, config.dartSlideDuration);
            float acceleration = Mathf.Max(0f, config.acceleration);
            float referenceMaxSpeed = Mathf.Max(entrySpeed, config.maxRunSpeed);
            float referenceDistance;

            // Эталон: обычный разгон до maxRunSpeed, затем движение с этой скоростью.
            // Площадь треугольника скорости подката должна равняться его дистанции.
            if (acceleration > 0.0001f)
            {
                float timeToMax = Mathf.Clamp(
                    (referenceMaxSpeed - entrySpeed) / acceleration,
                    0f,
                    duration);
                referenceDistance = entrySpeed * timeToMax +
                                    0.5f * acceleration * timeToMax * timeToMax +
                                    referenceMaxSpeed * (duration - timeToMax);
            }
            else
            {
                referenceDistance = entrySpeed * duration;
            }

            // Скорость линейно падает до нуля: 0.5 * start * duration = distance.
            slideStartSpeed = 2f * referenceDistance / duration;
            slideElapsed = 0f;
            slideEndNotified = false;
            slideAnimationStarted = config.dartLaunchDuration <= 0f;
            isSliding = true;
            IsCrouching = true;
            controller.CurrentState = BallCharacterController.CharacterState.Slide;
            if (slideAnimationStarted)
                controller.NotifySlideStarted();
        }

        private void TickSlide(MovementIntent intent, float dt, BallCharacterConfig config)
        {
            slideElapsed += dt;
            float duration = Mathf.Max(0.1f, config.dartSlideDuration);
            float progress = Mathf.Clamp01(slideElapsed / duration);
            float speed = Mathf.Lerp(slideStartSpeed, 0f, progress);

            // Физический рывок и сбивание начинаются сразу, а текущая анимация
            // подката — после короткой спринтерской фазы наклона.
            float launchDuration = Mathf.Clamp(config.dartLaunchDuration, 0f, duration);
            if (!slideAnimationStarted && slideElapsed >= launchDuration)
            {
                slideAnimationStarted = true;
                controller.NotifySlideStarted();
            }

            float endRequestTime = Mathf.Max(
                0f,
                duration - Mathf.Max(0f, config.dartSlideEndLeadTime));
            if (!slideEndNotified && slideAnimationStarted && slideElapsed >= endRequestTime)
            {
                slideEndNotified = true;
                controller.NotifySlideEndRequested();
            }

            Vector3 horizontalVelocity = slideDirection * speed;
            rb.linearVelocity = new Vector3(
                horizontalVelocity.x,
                rb.linearVelocity.y,
                horizontalVelocity.z);

            if (progress >= 1f)
            {
                isSliding = false;
                bool blockedByCeiling = crouchBlend > 0.01f && HasStandUpBlocker();
                IsCrouching = intent.walkMode || blockedByCeiling;
                controller.CurrentState = IsCrouching
                    ? BallCharacterController.CharacterState.Dart
                    : BallCharacterController.CharacterState.Grounded;
            }
        }

        private bool IsGroundedForDart()
        {
            if (controller.IsGrounded)
                return true;

            // Контакт со стеной может перезаписать GroundModule.IsGrounded.
            // Для Dart достаточно небольшого независимого луча до пола.
            return Physics.Raycast(
                rb.position,
                Vector3.down,
                groundCheckDistance,
                LayerMask.GetMask("Default"),
                QueryTriggerInteraction.Ignore);
        }

        private bool HasStandUpBlocker()
        {
            if (capsule == null)
                return false;

            // Капсула отключена, поэтому проверяем дополнительный объём
            // от верха базовой сферы до капсулы полного роста.
            Vector3 bottom = sphere != null
                ? sphere.bounds.center + Vector3.up * sphere.bounds.extents.y
                : capsule.transform.TransformPoint(capsuleBaseCenter);
            float standingTopCenter = Mathf.Max(0f, capsuleBaseHeight * 0.5f - capsule.radius);
            Vector3 top = capsule.transform.TransformPoint(
                capsuleBaseCenter + Vector3.up * standingTopCenter);

            if (bottom.y >= top.y || (top - bottom).sqrMagnitude < 0.000001f)
                return false;

            Vector3 scale = capsule.transform.lossyScale;
            float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) * 0.95f;
            int hitCount = Physics.OverlapCapsuleNonAlloc(
                bottom,
                top,
                radius,
                standUpHits,
                ~0,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = standUpHits[i];
                if (hit == null || IsOwnCollider(hit.transform))
                    continue;
                // Вертикальная стена рядом не является потолком и не должна
                // удерживать персонажа в приседе после отпускания кнопки.
                if (hit.bounds.min.y < bottom.y - 0.02f)
                    continue;
                return true;
            }
            return false;
        }

        private bool IsOwnCollider(Transform hitTransform)
        {
            if (hitTransform == controller.transform || hitTransform.IsChildOf(controller.transform))
                return true;
            return ownerRoot != null &&
                   (hitTransform == ownerRoot || hitTransform.IsChildOf(ownerRoot));
        }

        private void UpdateHeight(bool crouched, float dt, BallCharacterConfig config)
        {
            crouchBlend = Mathf.SmoothDamp(
                crouchBlend,
                crouched ? 1f : 0f,
                ref crouchVelocity,
                Mathf.Max(0.01f, config.dartHeightSmoothTime),
                Mathf.Infinity,
                dt);

            if (cameraAnchor != null)
            {
                float parentScaleY = cameraAnchor.parent != null
                    ? Mathf.Max(0.0001f, Mathf.Abs(cameraAnchor.parent.lossyScale.y))
                    : 1f;
                float localDrop = config.dartCameraDrop * crouchBlend / parentScaleY;
                cameraAnchor.localPosition = cameraAnchorBasePosition + Vector3.down * localDrop;
            }

            if (capsule != null)
                capsule.enabled = !crouched;
        }

        private void StopGroundModes()
        {
            bool cancelSlide = isSliding;
            isSliding = false;
            IsCrouching = false;
            if (cancelSlide)
                controller.NotifySlideCancelled();
            if (controller.CurrentState == BallCharacterController.CharacterState.Slide ||
                controller.CurrentState == BallCharacterController.CharacterState.Dart)
            {
                controller.CurrentState = BallCharacterController.CharacterState.Grounded;
            }
        }

        public void Reset()
        {
            wasDartHeld = false;
            StopGroundModes();
            crouchBlend = 0f;
            crouchVelocity = 0f;

            if (cameraAnchor != null)
                cameraAnchor.localPosition = cameraAnchorBasePosition;
            if (capsule != null)
            {
                capsule.height = capsuleBaseHeight;
                capsule.center = capsuleBaseCenter;
                capsule.enabled = true;
            }
        }
    }
}
