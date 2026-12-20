using Core.Character.Controllers;
using UnityEngine;

namespace Core.Character.States
{
    /// <summary>
    /// Земной Dart: присед по удержанию и двухсекундный подкат по нажатию на бегу.
    /// Средняя скорость подката равна скорости входа, поэтому дистанция не растёт.
    /// </summary>
    public sealed class DartModule
    {
        private readonly BallCharacterController controller;
        private readonly Rigidbody rb;
        private readonly Transform cameraAnchor;
        private readonly CapsuleCollider capsule;
        private readonly Transform ownerRoot;
        private readonly float groundCheckDistance;
        private readonly Collider[] standUpHits = new Collider[16];

        private readonly Vector3 cameraAnchorBasePosition;
        private readonly float capsuleBaseHeight;
        private readonly Vector3 capsuleBaseCenter;

        private bool wasDartHeld;
        private bool isSliding;
        private bool slideEndNotified;
        private float slideElapsed;
        private float slideStartSpeed;
        private Vector3 slideDirection;

        private float crouchBlend;
        private float crouchVelocity;

        public bool IsCrouching { get; private set; }
        public bool IsSliding => isSliding;
        public float CrouchBlend => crouchBlend;
        public float SlideElapsed => slideElapsed;
        public float SlideDuration => controller.Runtime.characterConfig.dartSlideDuration;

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

            SphereCollider sphere = controller.GetComponent<SphereCollider>();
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
                bool keepCrouched = crouchBlend > 0.01f && HasStandUpBlocker();
                StopGroundModes();
                IsCrouching = keepCrouched;
                UpdateHeight(keepCrouched, dt, config);
                return false;
            }

            if (!isSliding && dartPressed &&
                controller.SpeedDriver.SpeedHorMagnitude >= config.dartSlideMinSpeed)
            {
                StartSlide(config);
            }

            if (isSliding)
            {
                TickSlide(intent, dt, config);
            }
            else
            {
                bool blockedByCeiling = !intent.slide && crouchBlend > 0.01f && HasStandUpBlocker();
                IsCrouching = intent.slide || blockedByCeiling;
                controller.CurrentState = IsCrouching
                    ? BallCharacterController.CharacterState.Dart
                    : BallCharacterController.CharacterState.Grounded;
            }

            UpdateHeight(IsCrouching || isSliding, dt, config);

            if (isSliding)
                return true;

            if (!IsCrouching)
                return false;

            PrepareCrouchWalkIntent(ref intent, config);
            return false;
        }

        private void PrepareCrouchWalkIntent(ref MovementIntent intent, BallCharacterConfig config)
        {
            // Крадущееся движение использует обычный контур ходьбы. Половинный
            // ввод даёт половину Max Walk Speed без отдельной физики бега.
            intent.walkMode = true;
            intent.moveWalk = intent.moveRun.sqrMagnitude > 0.0001f
                ? intent.moveRun
                : intent.moveWalk;
            intent.moveWalk *= config.dartCrouchSpeedMultiplier;
            intent.moveRun = Vector3.zero;
        }

        private void StartSlide(BallCharacterConfig config)
        {
            Vector3 horizontalVelocity = controller.SpeedDriver.speedHorVector;
            slideDirection = horizontalVelocity.sqrMagnitude > 0.0001f
                ? horizontalVelocity.normalized
                : controller.Orientation.normalized;
            slideDirection.y = 0f;

            float entrySpeed = horizontalVelocity.magnitude;
            float walkSpeed = config.maxWalkSpeed;

            // (start + walk) / 2 = entry: за то же время проходим ту же дистанцию.
            slideStartSpeed = Mathf.Max(walkSpeed, 2f * entrySpeed - walkSpeed);
            slideElapsed = 0f;
            slideEndNotified = false;
            isSliding = true;
            IsCrouching = true;
            controller.CurrentState = BallCharacterController.CharacterState.Slide;
            controller.NotifySlideStarted();
        }

        private void TickSlide(MovementIntent intent, float dt, BallCharacterConfig config)
        {
            slideElapsed += dt;
            float duration = Mathf.Max(0.1f, config.dartSlideDuration);
            float progress = Mathf.Clamp01(slideElapsed / duration);
            float speed = Mathf.Lerp(slideStartSpeed, config.maxWalkSpeed, progress);

            float endRequestTime = Mathf.Max(
                0f,
                duration - Mathf.Max(0f, config.dartSlideEndLeadTime));
            if (!slideEndNotified && slideElapsed >= endRequestTime)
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
                IsCrouching = intent.slide || blockedByCeiling;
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

            // Проверяем только дополнительный объём между текущей и полной
            // высотой. Пол и сама уменьшенная капсула сюда не попадают.
            float currentTopCenter = Mathf.Max(0f, capsule.height * 0.5f - capsule.radius);
            float standingTopCenter = Mathf.Max(0f, capsuleBaseHeight * 0.5f - capsule.radius);
            Vector3 bottom = capsule.transform.TransformPoint(
                capsule.center + Vector3.up * currentTopCenter);
            Vector3 top = capsule.transform.TransformPoint(
                capsuleBaseCenter + Vector3.up * standingTopCenter);

            if ((top - bottom).sqrMagnitude < 0.000001f)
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
            {
                float height = Mathf.Lerp(
                    capsuleBaseHeight,
                    Mathf.Min(config.dartCrouchCapsuleHeight, capsuleBaseHeight),
                    crouchBlend);
                capsule.height = height;
                capsule.center = capsuleBaseCenter + Vector3.up * ((height - capsuleBaseHeight) * 0.5f);
            }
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
            }
        }
    }
}
