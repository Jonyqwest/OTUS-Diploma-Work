using UnityEngine;

namespace Core.Character.Controllers
{
    /// <summary>
    /// Физика виса и подъёма. Аниматор получает только состояние и боковой ввод;
    /// положение тела всегда задаёт этот модуль, а не Root Motion.
    /// </summary>
    public sealed class LedgeGrabModule
    {
        private enum Phase
        {
            None,
            Snapping,
            Hanging,
            Climbing
        }

        private struct LedgeTarget
        {
            public Vector3 HangPosition;
            public Vector3 TopPosition;
            public Vector3 Outward;
            public Collider WallCollider;
            public Collider TopCollider;
        }

        private readonly BallCharacterController _controller;
        private readonly Rigidbody _body;
        private readonly RigBall _rigBall;
        private readonly RaycastHit[] _wallHits = new RaycastHit[12];
        private readonly RaycastHit[] _topHits = new RaycastHit[12];
        private readonly Collider[] _clearanceHits = new Collider[16];

        private Phase _phase;
        private float _elapsed;
        private float _lostLedgeTime;
        private float _moveInput;
        private Vector3 _snapStart;
        private Vector3 _topPosition;
        private Vector3 _outward;
        private Vector3 _inward;
        private Vector3 _tangent;
        private Vector3 _climbStart;
        private Vector3 _climbTop;
        private Vector3 _climbEnd;
        private Collider _wallCollider;
        private Collider _topCollider;
        private bool _previousKinematic;
        private bool _regrabBlockedUntilRelease;
        private static readonly float[] GrabSearchAngles = { 0f, 25f, -25f, 45f, -45f };
        private bool _previousGravity;
        private CollisionDetectionMode _previousCollisionDetection;

        private LedgeGrabSettings Settings => _controller.LedgeSettings;
        public bool IsHanging => _phase == Phase.Snapping || _phase == Phase.Hanging;
        public bool IsClimbing => _phase == Phase.Climbing;
        public bool IsActive => _phase != Phase.None;
        public float MoveInput => _moveInput;

        public bool IsHeldCollider(Collider collider)
        {
            return IsActive && collider != null &&
                   (collider == _wallCollider || collider == _topCollider);
        }

        public LedgeGrabModule(BallCharacterController controller)
        {
            _controller = controller;
            _body = controller.Rigidbody;
            _rigBall = controller.GetComponent<RigBall>();
        }

        /// <summary>Возвращает true, если обычные бег, прыжок и полёт в этом шаге не нужны.</summary>
        public bool Tick(ref MovementIntent intent, float dt)
        {
            if (IsActive)
            {
                // Сохраняем нажатие до TickActive: из виса оно означает wall-jump,
                // а не обычный прыжок или запрос парения.
                bool jumpPressed = intent.JumpPressedDequeue();
                ConsumeAirActions(ref intent);
                TickActive(ref intent, dt, jumpPressed);
                return true;
            }

            if (!intent.interactHeld)
                _regrabBlockedUntilRelease = false;

            bool interactPressed = intent.ConsumeInteractPressed();
            bool wantsGrab = interactPressed ||
                             (intent.interactHeld && !_regrabBlockedUntilRelease);
            if (Settings == null || !Settings.isEnabled || !wantsGrab ||
                _controller.IsGrounded || _controller.IsSlipping || _controller.IsSliding)
                return false;

            if (!TryFindStickyLedge(intent, out LedgeTarget target))
                return false;

            BeginGrab(target);
            ConsumeAirActions(ref intent);
            return true;
        }

        private void TickActive(ref MovementIntent intent, float dt, bool jumpPressed)
        {
            if (Settings == null)
            {
                Release(false);
                return;
            }

            bool interactPressed = intent.ConsumeInteractPressed();
            if (_phase == Phase.Climbing)
            {
                TickClimb(dt);
                return;
            }

            // ПК: повторное нажатие E отцепляет, отпускание клавиши — нет.
            // VR: вис продолжается, пока зажат хотя бы один grip.
            bool shouldRelease = intent.interactHoldToMaintain
                ? !intent.interactHeld
                : interactPressed;
            if (shouldRelease)
            {
                Release(false);
                return;
            }

            Vector3 control = intent.moveRun.sqrMagnitude > 0.0001f
                ? intent.moveRun
                : intent.moveWalk;

            // «Вперёд» всегда означает попытку подъёма. Wall-jump запускается
            // только без команды вперёд, чтобы W + Space не отбрасывало от края.
            if (control.z > 0.35f && TryBeginClimb())
                return;

            if (jumpPressed && control.z <= 0.35f)
            {
                BeginWallJump();
                return;
            }

            _elapsed += dt;
            if (_phase == Phase.Snapping)
            {
                float duration = Mathf.Max(0f, Settings.grabSnapDuration);
                float t = duration <= 0f ? 1f : Mathf.Clamp01(_elapsed / duration);
                _body.MovePosition(Vector3.Lerp(_snapStart, _topPosition +
                    _outward * Settings.hangWallOffset + Vector3.down * Settings.hangBodyDrop,
                    Smooth01(t)));
                if (t >= 1f)
                {
                    _phase = Phase.Hanging;
                    _elapsed = 0f;
                }
                _moveInput = 0f;
                return;
            }

            if (control.z > 0.35f)
            {
                // Низкий потолок или отсутствие площадки впереди не должны
                // одновременно запускать боковое перемещение по W + A/D.
                _moveInput = 0f;
                return;
            }

            _moveInput = Mathf.Clamp(control.x, -1f, 1f);
            Vector3 desiredPosition = _body.position;
            if (Mathf.Abs(_moveInput) > 0.01f)
                desiredPosition += _tangent * (_moveInput * Settings.shimmySpeed * dt);

            float heldWallDistance = Settings.grabDistance + Settings.hangWallOffset;
            if (TryFindLedge(desiredPosition, _inward, heldWallDistance, out LedgeTarget target))
            {
                ApplyTarget(target);
                _lostLedgeTime = 0f;
                _body.MovePosition(target.HangPosition);
            }
            else
            {
                // Доезжаем до конца плиты и останавливаемся, не отрываясь из-за
                // одиночного пропущенного луча на стыке коллайдеров.
                _moveInput = 0f;
                _lostLedgeTime += dt;
                if (_lostLedgeTime > 0.15f)
                    Release(false);
            }
        }

        private void BeginWallJump()
        {
            Vector3 outward = _outward.normalized;
            Release(false);

            _controller.Orientation = outward;
            Vector3 velocity = outward * Settings.wallJumpOutSpeed +
                               Vector3.up * (_controller.Runtime.characterConfig.jumpForce *
                                             Settings.wallJumpUpMultiplier);
            _controller.JumpControl.StartWallJump(velocity);
        }

        private void BeginGrab(LedgeTarget target)
        {
            if (_controller.IsFlying)
                _controller.FlyControll.Exit();
            _controller.FlyControll.ResetTransient();
            _controller.DartControl?.Reset();

            _previousKinematic = _body.isKinematic;
            _previousGravity = _body.useGravity;
            _previousCollisionDetection = _body.collisionDetectionMode;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.useGravity = false;
            _body.isKinematic = true;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            ApplyTarget(target);
            _snapStart = _body.position;
            _phase = Phase.Snapping;
            _elapsed = 0f;
            _lostLedgeTime = 0f;
            _moveInput = 0f;
            _controller.CurrentState = BallCharacterController.CharacterState.LedgeGrab;
            SetFacing();
        }

        private void ApplyTarget(LedgeTarget target)
        {
            _topPosition = target.TopPosition;
            _outward = target.Outward;
            _wallCollider = target.WallCollider;
            _topCollider = target.TopCollider;
            _inward = -_outward;
            _tangent = Vector3.Cross(Vector3.up, _inward).normalized;
            SetFacing();
        }

        private void SetFacing()
        {
            if (_inward.sqrMagnitude > 0.0001f)
                _controller.Orientation = _inward;
        }

        private bool TryBeginClimb()
        {
            Vector3 end = _topPosition + Vector3.up * Settings.landingBodyHeight +
                          _inward * Settings.climbForwardDistance;
            if (!HasLandingSurface(end) || !HasBodyClearance(end, Settings.clearanceHeight))
                return false;

            _climbStart = _body.position;
            _climbTop = _topPosition + Vector3.up * Settings.landingBodyHeight +
                        _outward * Settings.hangWallOffset;
            _climbEnd = end;
            _elapsed = 0f;
            _moveInput = 0f;
            _phase = Phase.Climbing;
            _controller.CurrentState = BallCharacterController.CharacterState.LedgeClimb;
            return true;
        }

        private void TickClimb(float dt)
        {
            _elapsed += dt;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.1f, Settings.climbDuration));
            const float raisePart = 0.72f;
            Vector3 position;
            if (t < raisePart)
            {
                // Сначала поднимаемся снаружи стены: диагональ сквозь угол не нужна.
                position = Vector3.Lerp(_climbStart, _climbTop, Smooth01(t / raisePart));
            }
            else
            {
                // Затем переносим корпус над плиту и делаем небольшой шаг вглубь.
                position = Vector3.Lerp(_climbTop, _climbEnd, Smooth01((t - raisePart) / (1f - raisePart)));
            }

            _body.MovePosition(position);
            if (t >= 1f)
            {
                _body.position = _climbEnd;
                Release(true);
            }
        }

        public void Reset() => Release(false);

        private void Release(bool climbed)
        {
            if (_phase == Phase.None)
                return;

            bool wasKinematic = _previousKinematic;
            _body.isKinematic = wasKinematic;
            _body.useGravity = _previousGravity;
            _body.collisionDetectionMode = _previousCollisionDetection;
            if (!wasKinematic)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }
            _controller.Runtime.SetRunMode();

            _phase = Phase.None;
            _elapsed = 0f;
            _lostLedgeTime = 0f;
            _moveInput = 0f;
            _wallCollider = null;
            _topCollider = null;
            _regrabBlockedUntilRelease = true;
            if (climbed)
            {
                _controller.JumpControl.Reset();
                _controller.CurrentState = BallCharacterController.CharacterState.Grounded;
            }
            else
            {
                _controller.CurrentState = BallCharacterController.CharacterState.Jumping;
            }
        }

        private static void ConsumeAirActions(ref MovementIntent intent)
        {
            intent.JumpPressedDequeue();
            intent.WingFlapPressedDequeue();
            intent.flight = false;
        }

        private bool TryFindStickyLedge(MovementIntent intent, out LedgeTarget bestTarget)
        {
            Vector3 forward = intent.viewDirection;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = _controller.Orientation;
            forward.y = 0f;

            bestTarget = default;
            if (forward.sqrMagnitude < 0.0001f)
                return false;
            forward.Normalize();

            bool found = false;
            float bestDistanceSqr = float.MaxValue;
            foreach (float angle in GrabSearchAngles)
            {
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                if (!TryFindLedge(_body.position, direction, Settings.grabDistance, out LedgeTarget candidate))
                    continue;

                float distanceSqr = (candidate.HangPosition - _body.position).sqrMagnitude;
                if (!found || distanceSqr < bestDistanceSqr)
                {
                    found = true;
                    bestDistanceSqr = distanceSqr;
                    bestTarget = candidate;
                }
            }
            return found;
        }

        private bool TryFindLedge(
            Vector3 bodyPosition, Vector3 forward, float wallDistance, out LedgeTarget target)
        {
            target = default;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                return false;
            forward.Normalize();

            // Несколько высот ловят и низкий уступ, и край на уровне рук.
            for (int i = 0; i < 4; i++)
            {
                float height = Mathf.Lerp(
                    Settings.minWallCheckHeight, Settings.maxWallCheckHeight, i / 3f);
                Vector3 origin = bodyPosition + Vector3.up * height;
                DrawRay(origin, forward * wallDistance, Color.yellow);
                if (!TryWall(origin, forward, wallDistance, out RaycastHit wall))
                    continue;

                Vector3 outward = wall.normal;
                outward.y = 0f;
                if (outward.sqrMagnitude < 0.0001f ||
                    Mathf.Abs(wall.normal.y) > 0.35f ||
                    Vector3.Dot(outward.normalized, -forward) < 0.5f)
                    continue;
                outward.Normalize();

                Vector3 topOrigin = wall.point - outward * Settings.topProbeInset;
                topOrigin.y = bodyPosition.y + Settings.maxLedgeHeight + 0.35f;
                float rayLength = Settings.maxLedgeHeight - Settings.minLedgeHeight + 0.75f;
                DrawRay(topOrigin, Vector3.down * rayLength, Color.cyan);
                if (!TryTop(topOrigin, rayLength, bodyPosition.y, out RaycastHit top))
                    continue;

                Vector3 hangPosition = top.point + outward * Settings.hangWallOffset +
                                       Vector3.down * Settings.hangBodyDrop;
                target = new LedgeTarget
                {
                    HangPosition = hangPosition,
                    TopPosition = top.point,
                    Outward = outward,
                    WallCollider = wall.collider,
                    TopCollider = top.collider
                };
                return true;
            }
            return false;
        }

        private bool TryWall(Vector3 origin, Vector3 forward, float wallDistance, out RaycastHit best)
        {
            best = default;
            float nearest = float.MaxValue;
            int count = Physics.RaycastNonAlloc(
                origin, forward, _wallHits, wallDistance,
                Settings.ledgeMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _wallHits[i];
                if (hit.distance >= nearest || IsOwnOrDynamic(hit))
                    continue;
                nearest = hit.distance;
                best = hit;
            }
            return nearest < float.MaxValue;
        }

        private bool TryTop(Vector3 origin, float rayLength, float bodyY, out RaycastHit best)
        {
            best = default;
            float nearest = float.MaxValue;
            int count = Physics.RaycastNonAlloc(
                origin, Vector3.down, _topHits, rayLength,
                Settings.ledgeMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _topHits[i];
                float height = hit.point.y - bodyY;
                if (hit.distance >= nearest || IsOwnOrDynamic(hit) ||
                    height < Settings.minLedgeHeight || height > Settings.maxLedgeHeight ||
                    Vector3.Angle(hit.normal, Vector3.up) > Settings.maxTopSlopeAngle)
                    continue;
                nearest = hit.distance;
                best = hit;
            }
            return nearest < float.MaxValue;
        }

        private bool HasLandingSurface(Vector3 bodyEnd)
        {
            // Раньше луч заканчивался ровно на плоской поверхности (0.55 + 0.25 = 0.8 м),
            // поэтому большие идеально плоские платформы часто не попадали в maxDistance.
            Vector3 origin = new Vector3(bodyEnd.x, _topPosition.y + 1.5f, bodyEnd.z);
            const float rayLength = 3f;
            DrawRay(origin, Vector3.down * rayLength, Color.green);
            int count = Physics.RaycastNonAlloc(
                origin, Vector3.down, _topHits, rayLength,
                Settings.ledgeMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _topHits[i];
                if (!IsOwnOrDynamic(hit) &&
                    Mathf.Abs(hit.point.y - _topPosition.y) <= 0.3f &&
                    Vector3.Angle(hit.normal, Vector3.up) <= Settings.maxTopSlopeAngle)
                    return true;
            }
            return false;
        }

        private bool HasBodyClearance(Vector3 footPosition, float height)
        {
            float radius = Settings.clearanceRadius;
            float safeHeight = Mathf.Max(height, radius * 2f + 0.01f);
            Vector3 bottom = footPosition + Vector3.up * (radius + 0.02f);
            Vector3 top = footPosition + Vector3.up * (safeHeight - radius);
            int count = Physics.OverlapCapsuleNonAlloc(
                bottom, top, radius, _clearanceHits,
                Settings.ledgeMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = _clearanceHits[i];
                if (hit == null || hit == _topCollider || hit.transform.IsChildOf(_controller.transform))
                    continue;
                if (_rigBall != null && _rigBall.Owner != null && hit.transform.IsChildOf(_rigBall.Owner))
                    continue;
                if (hit.attachedRigidbody != null && !hit.attachedRigidbody.isKinematic)
                    continue;
                return false;
            }
            return true;
        }

        private bool IsOwnOrDynamic(RaycastHit hit)
        {
            if (hit.transform.IsChildOf(_controller.transform))
                return true;
            if (_rigBall != null && _rigBall.Owner != null && hit.transform.IsChildOf(_rigBall.Owner))
                return true;
            return hit.rigidbody != null && !hit.rigidbody.isKinematic;
        }

        private void DrawRay(Vector3 origin, Vector3 delta, Color color)
        {
            if (Settings.debugDraw)
                Debug.DrawRay(origin, delta, color);
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
