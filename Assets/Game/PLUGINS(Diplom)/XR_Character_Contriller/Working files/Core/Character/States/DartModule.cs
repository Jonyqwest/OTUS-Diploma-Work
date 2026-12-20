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

        private readonly Vector3 cameraAnchorBasePosition;
        private readonly float capsuleBaseHeight;
        private readonly Vector3 capsuleBaseCenter;

        private bool wasDartHeld;
        private bool isSliding;
        private float slideElapsed;
        private float slideStartSpeed;
        private Vector3 slideDirection;

        private float crouchBlend;
        private float crouchVelocity;

        public bool IsCrouching { get; private set; }
        public bool IsSliding => isSliding;
        public float CrouchBlend => crouchBlend;

        public DartModule(BallCharacterController controller)
        {
            this.controller = controller;
            rb = controller.Rigidbody;
            cameraAnchor = controller.cameraAnchor;

            if (cameraAnchor != null)
                cameraAnchorBasePosition = cameraAnchor.localPosition;

            RigBall rig = controller.GetComponent<RigBall>();
            if (rig != null && rig.BallCapsul != null)
                capsule = rig.BallCapsul.GetComponent<CapsuleCollider>();

            if (capsule != null)
            {
                capsuleBaseHeight = capsule.height;
                capsuleBaseCenter = capsule.center;
            }
        }

        /// <summary>Возвращает true, если Dart сам управляет движением в этом кадре.</summary>
        public bool Tick(MovementIntent intent, float dt)
        {
            BallCharacterConfig config = controller.Runtime.characterConfig;
            bool dartPressed = intent.slide && !wasDartHeld;
            wasDartHeld = intent.slide;

            if (controller.CurrentState == BallCharacterController.CharacterState.Flight ||
                !controller.IsGrounded)
            {
                StopGroundModes();
                UpdateHeight(false, dt, config);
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
                IsCrouching = intent.slide;
                controller.CurrentState = IsCrouching
                    ? BallCharacterController.CharacterState.Dart
                    : BallCharacterController.CharacterState.Grounded;
            }

            UpdateHeight(IsCrouching || isSliding, dt, config);

            if (isSliding)
                return true;

            if (!IsCrouching)
                return false;

            TickCrouch(intent, dt, config);
            return true;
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
            isSliding = true;
            IsCrouching = true;
            controller.CurrentState = BallCharacterController.CharacterState.Slide;
        }

        private void TickSlide(MovementIntent intent, float dt, BallCharacterConfig config)
        {
            slideElapsed += dt;
            float duration = Mathf.Max(0.1f, config.dartSlideDuration);
            float progress = Mathf.Clamp01(slideElapsed / duration);
            float speed = Mathf.Lerp(slideStartSpeed, config.maxWalkSpeed, progress);

            Vector3 horizontalVelocity = slideDirection * speed;
            rb.linearVelocity = new Vector3(
                horizontalVelocity.x,
                rb.linearVelocity.y,
                horizontalVelocity.z);

            if (progress >= 1f)
            {
                isSliding = false;
                IsCrouching = intent.slide;
                controller.CurrentState = IsCrouching
                    ? BallCharacterController.CharacterState.Dart
                    : BallCharacterController.CharacterState.Grounded;
            }
        }

        private void TickCrouch(MovementIntent intent, float dt, BallCharacterConfig config)
        {
            Vector3 control = intent.moveRun.sqrMagnitude > 0.0001f
                ? intent.moveRun
                : intent.moveWalk;
            control.y = 0f;

            Vector3 direction;
            if (controller.IsFirstPerson || intent.walkMode)
            {
                direction = Quaternion.LookRotation(controller.Orientation) * control;
            }
            else
            {
                direction = controller.Orientation.normalized * Mathf.Clamp(control.z, -1f, 1f);
            }

            direction.y = 0f;
            float inputMagnitude = Mathf.Clamp01(direction.magnitude);
            if (direction.sqrMagnitude > 1f)
                direction.Normalize();

            float crouchSpeed = config.maxWalkSpeed * config.dartCrouchSpeedMultiplier;
            Vector3 targetVelocity = direction * (crouchSpeed * inputMagnitude);
            Vector3 currentVelocity = controller.SpeedDriver.speedHorVector;
            Vector3 newVelocity = Vector3.MoveTowards(
                currentVelocity,
                targetVelocity,
                config.acceleration * dt);

            rb.linearVelocity = new Vector3(newVelocity.x, rb.linearVelocity.y, newVelocity.z);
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
            isSliding = false;
            IsCrouching = false;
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
