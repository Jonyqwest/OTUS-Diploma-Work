using Core.Character.Controllers;
using UnityEngine;

namespace TwinWings.Race
{
   // Физическое выбегание после финиша БЕЗ вызова ControllerFacade.Unpossess().
   // Важно: штатный OnUnpossessed() контроллера обнуляет linearVelocity (поэтому сфера раньше «вкапывалась» на месте).
   // Здесь мы лишь ставим на паузу компоненты InputRouter и BallCharacterController (enabled=false — их FixedUpdate не идёт),
   // не трогая currentTarget роутера и не вызывая OnUnpossessed. Сфера летит/катится на своём Rigidbody с мягким трением выбегания.
   public sealed class PlayerPostFinishCoast
   {
      private readonly Rigidbody _body;
      private readonly BallCharacterController _ball;
      private readonly InputRouter _router;
      private readonly float _originalDrag;

      public bool IsCoasting { get; private set; }

      public PlayerPostFinishCoast(Rigidbody body)
      {
         _body = body;
         if (_body != null)
         {
            _ball = _body.GetComponent<BallCharacterController>();
            if (_ball == null)
               _ball = _body.GetComponentInParent<BallCharacterController>();
            _router = _body.GetComponent<InputRouter>();
            if (_router == null)
               _router = _body.GetComponentInParent<InputRouter>();
            _originalDrag = _body.linearDamping;
         }
      }

      public void BeginCoast()
      {
         if (_body == null)
            return;

         IsCoasting = true;
         // ВАЖНО: не вызываем SetTarget(null) и не вызываем OnUnpossessed — скорость Rigidbody сохраняется полностью.
         if (_router != null)
            _router.enabled = false;
         if (_ball != null)
            _ball.enabled = false;

         _body.linearDamping = 0f; // трением управляем сами (мягко и предсказуемо и на земле, и в полёте)
      }

      public void TickFixed(float fixedDeltaTime, float dragPerSecond)
      {
         if (!IsCoasting || _body == null || fixedDeltaTime <= 0f)
            return;

         Vector3 velocity = _body.linearVelocity;
         Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
         float keepFactor = Mathf.Exp(-Mathf.Max(0.1f, dragPerSecond) * fixedDeltaTime);
         Vector3 nextHorizontal = horizontal * keepFactor;
         if (nextHorizontal.magnitude < 0.03f)
            nextHorizontal = Vector3.zero;

         _body.linearVelocity = new Vector3(nextHorizontal.x, velocity.y, nextHorizontal.z);
      }

      public void RestoreDrive()
      {
         if (_body != null)
            _body.linearDamping = _originalDrag;

         if (_router != null)
            _router.enabled = true;
         if (_ball != null)
            _ball.enabled = true;

         IsCoasting = false;
      }
   }
}
