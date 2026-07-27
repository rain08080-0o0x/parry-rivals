using UnityEngine;

namespace ParryRivals
{
    public sealed class RivalFighter : Fighter
    {
        private Enemy _target;
        private Enemy _incomingAttacker;
        private float _parryDelay = -1f;
        private float _circleDirection = 1f;
        private float _decisionTimer;

        protected override void TickActor(float deltaTime)
        {
            if (_parryDelay >= 0f)
            {
                _parryDelay -= deltaTime;
                if (_parryDelay <= 0f)
                {
                    _parryDelay = -1f;
                    TryParry();
                }
            }

            if (_target == null || !_target.IsAlive)
            {
                _target = Game.FindNearestEnemy(transform.position);
                _circleDirection = Random.value < 0.5f ? -1f : 1f;
            }

            if (_target == null)
            {
                return;
            }

            Vector3 toTarget = _target.transform.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            Vector3 direction = toTarget.sqrMagnitude > 0.001f
                ? toTarget.normalized
                : transform.forward;

            FaceDirection(direction, 12f, deltaTime);

            if (Combo.IsActive)
            {
                if (distance > 2.05f)
                {
                    Move(direction, GameConfig.RivalMoveSpeed, deltaTime);
                }
                else
                {
                    TryAttack();
                }

                return;
            }

            _decisionTimer -= deltaTime;
            if (distance > 2.25f)
            {
                Move(direction, GameConfig.RivalMoveSpeed * 0.78f, deltaTime);
            }
            else if (_incomingAttacker == null || !_incomingAttacker.IsAlive)
            {
                Vector3 tangent = Vector3.Cross(Vector3.up, direction) * _circleDirection;
                Move(tangent, GameConfig.RivalMoveSpeed * 0.35f, deltaTime);
                if (_decisionTimer <= 0f)
                {
                    _decisionTimer = Random.Range(0.6f, 1.1f);
                    _circleDirection *= -1f;
                }
            }
        }

        public override void NotifyIncomingAttack(Enemy attacker, float windup)
        {
            if (!CanAct || Combo.IsActive || _parryDelay >= 0f)
            {
                return;
            }

            if (Random.value <= 0.66f)
            {
                _incomingAttacker = attacker;
                _parryDelay = Mathf.Max(0.05f, windup - Random.Range(0.14f, 0.25f));
            }
        }
    }
}
