using UnityEngine;

namespace ParryRivals
{
    [RequireComponent(typeof(CharacterController))]
    public abstract class Fighter : MonoBehaviour
    {
        private CharacterController _controller;
        private Renderer _bodyRenderer;
        private Renderer _swordRenderer;
        private GameObject _parryDisc;
        private Material _bodyMaterial;
        private Material _swordMaterial;
        private Color _baseColor;
        private float _attackCooldownRemaining;
        private float _attackAnimationRemaining;
        private float _parryCooldownRemaining;
        private float _parryWindowRemaining;
        private float _stunRemaining;
        private Vector3 _knockbackVelocity;
        private bool _initialized;

        protected ParryGame Game { get; private set; }
        protected CharacterController Controller => _controller;

        public string DisplayName { get; private set; }
        public ComboTracker Combo { get; } = new ComboTracker();
        public bool IsParrying => _parryWindowRemaining > 0f;
        public bool IsStunned => _stunRemaining > 0f;
        public bool CanAct => Game != null && Game.IsPlaying && !IsStunned;
        public bool IsPlayer { get; private set; }

        public void Initialize(
            ParryGame game,
            string displayName,
            Color color,
            Vector3 position,
            bool isPlayer)
        {
            Game = game;
            DisplayName = displayName;
            IsPlayer = isPlayer;
            _baseColor = color;
            transform.position = position;

            _controller = GetComponent<CharacterController>();
            _controller.height = 2f;
            _controller.radius = 0.45f;
            _controller.center = new Vector3(0f, 1f, 0f);
            _controller.stepOffset = 0.3f;

            BuildVisuals();
            _initialized = true;
        }

        protected virtual void Update()
        {
            if (!_initialized || Game == null)
            {
                return;
            }

            float deltaTime = Game.GetActorDeltaTime(this);
            TickTimers(deltaTime);

            if (_knockbackVelocity.sqrMagnitude > 0.01f)
            {
                _controller.Move(_knockbackVelocity * deltaTime);
                _knockbackVelocity = Vector3.Lerp(
                    _knockbackVelocity,
                    Vector3.zero,
                    8f * deltaTime);
                ClampToArena();
            }

            if (Game.IsPlaying && !IsStunned)
            {
                TickActor(deltaTime);
            }

            UpdateVisuals();
        }

        protected abstract void TickActor(float deltaTime);

        public virtual void NotifyIncomingAttack(Enemy attacker, float windup)
        {
        }

        public bool ReceiveEnemyStrike(Enemy attacker)
        {
            if (!Game.IsPlaying)
            {
                return false;
            }

            if (IsParrying)
            {
                _parryWindowRemaining = 0f;
                Game.RegisterParry(this, attacker);
                return true;
            }

            _stunRemaining = 0.48f;
            Vector3 away = transform.position - attacker.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
            {
                away = -transform.forward;
            }

            _knockbackVelocity = away.normalized * 5f;
            Game.RegisterFighterHit(this);
            return false;
        }

        public void BeginCombo()
        {
            Combo.Begin(GameConfig.ComboWindow);
        }

        public void CancelCombo()
        {
            Combo.Cancel();
        }

        public void RegisterSlash()
        {
            if (Game.IsFocusOwner(this) && Combo.RecordHit(GameConfig.ComboWindow))
            {
                Game.RegisterComboHit(this);
            }
        }

        protected bool TryAttack()
        {
            if (!CanAct || _attackCooldownRemaining > 0f || IsParrying)
            {
                return false;
            }

            _attackCooldownRemaining = GameConfig.AttackCooldown;
            _attackAnimationRemaining = 0.22f;
            Game.ResolveAttack(this);
            return true;
        }

        protected bool TryParry()
        {
            if (!CanAct ||
                Combo.IsActive ||
                _parryCooldownRemaining > 0f ||
                _attackAnimationRemaining > 0f)
            {
                return false;
            }

            _parryCooldownRemaining = GameConfig.ParryCooldown;
            _parryWindowRemaining = GameConfig.ParryWindow;
            return true;
        }

        protected void Move(Vector3 direction, float speed, float deltaTime)
        {
            if (direction.sqrMagnitude > 1f)
            {
                direction.Normalize();
            }

            _controller.Move(direction * (speed * deltaTime));
            ClampToArena();
        }

        protected void FaceDirection(Vector3 direction, float turnSpeed, float deltaTime)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f)
            {
                return;
            }

            Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                Mathf.Clamp01(turnSpeed * deltaTime));
        }

        private void TickTimers(float deltaTime)
        {
            _attackCooldownRemaining = Mathf.Max(0f, _attackCooldownRemaining - deltaTime);
            _attackAnimationRemaining = Mathf.Max(0f, _attackAnimationRemaining - deltaTime);
            _parryCooldownRemaining = Mathf.Max(0f, _parryCooldownRemaining - deltaTime);
            _parryWindowRemaining = Mathf.Max(0f, _parryWindowRemaining - deltaTime);
            _stunRemaining = Mathf.Max(0f, _stunRemaining - deltaTime);

            if (Combo.IsActive && Combo.Tick(deltaTime))
            {
                Game.RegisterComboExpired(this);
            }
        }

        private void BuildVisuals()
        {
            GameObject body = ParryGame.CreateVisualPrimitive(
                PrimitiveType.Capsule,
                "Body",
                transform,
                new Vector3(0f, 1f, 0f),
                new Vector3(0.72f, 1f, 0.72f));
            _bodyRenderer = body.GetComponent<Renderer>();
            _bodyMaterial = Game.CreateMaterial(_baseColor, 0.3f, 0.35f);
            _bodyRenderer.sharedMaterial = _bodyMaterial;

            GameObject visor = ParryGame.CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Visor",
                transform,
                new Vector3(0f, 1.45f, 0.43f),
                new Vector3(0.48f, 0.16f, 0.08f));
            visor.GetComponent<Renderer>().sharedMaterial =
                Game.CreateMaterial(new Color(0.04f, 0.08f, 0.12f), 0.7f, 0.2f);

            GameObject sword = ParryGame.CreateVisualPrimitive(
                PrimitiveType.Cube,
                "Sword",
                transform,
                new Vector3(0.68f, 1.05f, 0.52f),
                new Vector3(0.11f, 0.11f, 1.35f));
            _swordRenderer = sword.GetComponent<Renderer>();
            _swordMaterial = Game.CreateMaterial(
                IsPlayer ? new Color(0.45f, 0.95f, 1f) : new Color(1f, 0.52f, 0.2f),
                0.75f,
                0.2f);
            _swordRenderer.sharedMaterial = _swordMaterial;

            _parryDisc = ParryGame.CreateVisualPrimitive(
                PrimitiveType.Cylinder,
                "ParryField",
                transform,
                new Vector3(0f, 0.08f, 0f),
                new Vector3(1.25f, 0.025f, 1.25f));
            _parryDisc.GetComponent<Renderer>().sharedMaterial =
                Game.CreateMaterial(new Color(0.3f, 1f, 1f), 0.15f, 0.65f);
            _parryDisc.SetActive(false);
        }

        private void UpdateVisuals()
        {
            if (_bodyMaterial == null)
            {
                return;
            }

            Color targetColor = _baseColor;
            if (IsStunned)
            {
                targetColor = Color.Lerp(_baseColor, Color.red, 0.7f);
            }
            else if (IsParrying)
            {
                targetColor = Color.Lerp(_baseColor, Color.cyan, 0.65f);
            }
            else if (Game.IsFocusOwner(this))
            {
                targetColor = Color.Lerp(_baseColor, Color.white, 0.35f);
            }

            _bodyMaterial.color = targetColor;
            _parryDisc.SetActive(IsParrying);

            Transform sword = _swordRenderer.transform;
            if (_attackAnimationRemaining > 0f)
            {
                float progress = 1f - (_attackAnimationRemaining / 0.22f);
                float angle = Mathf.Lerp(-55f, 115f, progress);
                sword.localRotation = Quaternion.Euler(0f, angle, 0f);
            }
            else
            {
                sword.localRotation = Quaternion.identity;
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
