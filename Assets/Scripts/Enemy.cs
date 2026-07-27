using UnityEngine;

namespace ParryRivals
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class Enemy : MonoBehaviour
    {
        private enum State
        {
            Chase,
            Windup,
            Recovery,
            Staggered,
            Dead
        }

        private ParryGame _game;
        private CharacterController _controller;
        private Fighter _target;
        private Renderer _bodyRenderer;
        private Material _bodyMaterial;
        private Color _baseColor;
        private State _state;
        private float _stateTimer;
        private float _attackDelay;
        private float _windupDuration;
        private bool _initialized;

        public bool IsAlive => _initialized && _state != State.Dead;

        public void Initialize(ParryGame game, Vector3 position, int variant)
        {
            _game = game;
            transform.position = position;
            _controller = GetComponent<CharacterController>();
            _controller.height = 1.8f;
            _controller.radius = 0.42f;
            _controller.center = new Vector3(0f, 0.9f, 0f);
            _controller.stepOffset = 0.25f;

            _baseColor = Color.Lerp(
                new Color(0.47f, 0.12f, 0.18f),
                new Color(0.73f, 0.18f, 0.14f),
                (variant % 4) / 3f);
            BuildVisuals(variant);

            _state = State.Chase;
            _attackDelay = Random.Range(0.45f, 1.4f);
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized || !_game.IsPlaying || _state == State.Dead)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            _attackDelay = Mathf.Max(0f, _attackDelay - deltaTime);

            if (_target == null)
            {
                _target = _game.FindNearestFighter(transform.position);
            }

            if (_target == null)
            {
                return;
            }

            switch (_state)
            {
                case State.Chase:
                    TickChase(deltaTime);
                    break;
                case State.Windup:
                    TickWindup(deltaTime);
                    break;
                case State.Recovery:
                    TickRecovery(deltaTime);
                    break;
                case State.Staggered:
                    TickStaggered(deltaTime);
                    break;
            }

            ClampToArena();
        }

        public void OnParried()
        {
            if (!IsAlive)
            {
                return;
            }

            _state = State.Staggered;
            _stateTimer = 0.9f;
            SetColor(new Color(0.15f, 0.9f, 1f));
        }

        public void Kill(Fighter attacker)
        {
            if (!IsAlive)
            {
                return;
            }

            _state = State.Dead;
            _controller.enabled = false;
            attacker.RegisterSlash();
            _game.EnemyDefeated(this, attacker);
            Destroy(gameObject);
        }

        private void TickChase(float deltaTime)
        {
            Fighter nearest = _game.FindNearestFighter(transform.position);
            if (nearest != null)
            {
                _target = nearest;
            }

            Vector3 toTarget = _target.transform.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            Vector3 direction = toTarget.sqrMagnitude > 0.001f
                ? toTarget.normalized
                : transform.forward;

            Face(direction, deltaTime);
            SetColor(_baseColor);

            if (distance > 1.9f)
            {
                _controller.Move(direction * (2.75f * deltaTime));
                return;
            }

            if (_attackDelay <= 0f)
            {
                BeginWindup();
            }
        }

        private void BeginWindup()
        {
            _state = State.Windup;
            _windupDuration = Random.Range(0.72f, 0.92f);
            _stateTimer = _windupDuration;
            _target.NotifyIncomingAttack(this, _windupDuration);
        }

        private void TickWindup(float deltaTime)
        {
            Vector3 toTarget = _target.transform.position - transform.position;
            toTarget.y = 0f;
            Face(toTarget, deltaTime);

            _stateTimer -= deltaTime;
            float progress = 1f - Mathf.Clamp01(_stateTimer / _windupDuration);
            SetColor(Color.Lerp(new Color(1f, 0.75f, 0.08f), Color.red, progress));

            if (_stateTimer > 0f)
            {
                return;
            }

            if (toTarget.magnitude <= 2.55f)
            {
                bool parried = _target.ReceiveEnemyStrike(this);
                if (parried)
                {
                    return;
                }
            }

            _state = State.Recovery;
            _stateTimer = Random.Range(0.55f, 0.9f);
            SetColor(new Color(0.28f, 0.12f, 0.14f));
        }

        private void TickRecovery(float deltaTime)
        {
            _stateTimer -= deltaTime;
            if (_stateTimer > 0f)
            {
                return;
            }

            _state = State.Chase;
            _attackDelay = Random.Range(0.4f, 1.1f);
            SetColor(_baseColor);
        }

        private void TickStaggered(float deltaTime)
        {
            _stateTimer -= deltaTime;
            transform.Rotate(Vector3.up, 180f * deltaTime, Space.World);
            if (_stateTimer > 0f)
            {
                return;
            }

            _state = State.Chase;
            _attackDelay = Random.Range(0.5f, 1f);
            SetColor(_baseColor);
        }

        private void Face(Vector3 direction, float deltaTime)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f)
            {
                return;
            }

            Quaternion rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                rotation,
                Mathf.Clamp01(8f * deltaTime));
        }

        private void BuildVisuals(int variant)
        {
            GameObject body = ParryGame.CreateVisualPrimitive(
                PrimitiveType.Capsule,
                "EnemyBody",
                transform,
                new Vector3(0f, 0.9f, 0f),
                new Vector3(0.65f, 0.85f + ((variant % 3) * 0.06f), 0.65f));
            _bodyRenderer = body.GetComponent<Renderer>();
            _bodyMaterial = _game.CreateMaterial(_baseColor, 0.08f, 0.55f);
            _bodyRenderer.sharedMaterial = _bodyMaterial;

            GameObject eye = ParryGame.CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Eye",
                transform,
                new Vector3(0f, 1.25f, 0.38f),
                new Vector3(0.36f, 0.1f, 0.08f));
            eye.GetComponent<Renderer>().sharedMaterial =
                _game.CreateMaterial(new Color(1f, 0.85f, 0.2f), 0.3f, 0.4f);

            GameObject claw = ParryGame.CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Claw",
                transform,
                new Vector3(0.55f, 0.8f, 0.4f),
                new Vector3(0.12f, 0.12f, 0.85f));
            claw.GetComponent<Renderer>().sharedMaterial =
                _game.CreateMaterial(new Color(0.12f, 0.12f, 0.14f), 0.65f, 0.25f);
        }

        private void SetColor(Color color)
        {
            if (_bodyMaterial != null)
            {
                _bodyMaterial.color = color;
            }
        }

        private void ClampToArena()
        {
            Vector3 position = transform.position;
            position.y = 0f;
            Vector2 flat = new Vector2(position.x, position.z);
            if (flat.magnitude > GameConfig.FighterBoundaryRadius)
            {
                flat = flat.normalized * GameConfig.FighterBoundaryRadius;
                position.x = flat.x;
                position.z = flat.y;
            }

            transform.position = position;
        }
    }
}
