using Core.Character.Controllers;
using UnityEngine;

namespace Core.Character.States
{
    /// <summary>
    /// Падение после поскальзывания и последующий подъём.
    /// Пока состояние активно, обычное движение и прыжки полностью блокируются.
    /// </summary>
    public sealed class SlipControllModule
    {
        private readonly BallCharacterController controller;
        private float elapsed;
        private bool recoveryNotified;

        public bool IsActive { get; private set; }

        public SlipControllModule(BallCharacterController controller)
        {
            this.controller = controller;
        }

        public void Trigger()
        {
            if (IsActive)
                return;

            if (controller.CurrentState == BallCharacterController.CharacterState.Flight)
                controller.FlyControll.Exit();

            controller.DartControl.Reset();
            controller.JumpControl.Reset();
            controller.Rigidbody.linearVelocity = Vector3.zero;
            controller.Rigidbody.angularVelocity = Vector3.zero;
            controller.CurrentState = BallCharacterController.CharacterState.Slipped;

            elapsed = 0f;
            recoveryNotified = false;
            IsActive = true;
            controller.NotifySlipStarted();
        }

        /// <summary>Возвращает true, пока состояние само управляет персонажем.</summary>
        public bool Tick(float dt)
        {
            if (!IsActive)
                return false;

            // Не даём остаточной инерции или склону сместить персонажа во время падения.
            controller.Rigidbody.linearVelocity = Vector3.zero;
            controller.Rigidbody.angularVelocity = Vector3.zero;
            elapsed += dt;

            BallCharacterConfig config = controller.Runtime.characterConfig;
            float fallDuration = Mathf.Max(0f, config.slipFallDuration);
            if (!recoveryNotified && elapsed >= fallDuration)
            {
                recoveryNotified = true;
                controller.NotifySlipRecoveryStarted();
            }

            if (elapsed >= fallDuration + Mathf.Max(0f, config.slipRecoveryDuration))
            {
                IsActive = false;
                controller.CurrentState = BallCharacterController.CharacterState.Grounded;
                return false;
            }

            return true;
        }

        public void Reset()
        {
            IsActive = false;
            elapsed = 0f;
            recoveryNotified = false;
            if (controller.CurrentState == BallCharacterController.CharacterState.Slipped)
                controller.CurrentState = BallCharacterController.CharacterState.Grounded;
        }
    }
}
