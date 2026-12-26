using System;
using System.Collections.Generic;
using MiniJam.Combat;
using UnityEngine;

namespace MiniJam.Enemies.Spider
{
    public enum SpiderState
    {
        Idle,
        Patrol,
        Chase,
        Windup,
        Attack,
        Recover,
        Hurt,
        Dead
    }

    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class SpiderController : MonoBehaviour, IDamageable
    {
        public const string EnemyTag = "enemy2";

        [Header("Configuration")]
        [SerializeField] private SpiderConfig config;

        [Header("Target & Layers")]
        [SerializeField] private Transform targetOverride;
        [SerializeField] private string targetTag = "Player";
        [SerializeField] private LayerMask targetLayer = ~0;
        [SerializeField] private LayerMask groundLayer = ~0;

        [Header("Attack Hitbox (Tagged 'damage')")]
        [SerializeField] private SpiderAttackHitbox attackHitbox;

        private const int BufferSize = 12;
        private const float TargetScanInterval = 0.25f;

        private Rigidbody2D _rb;
        private Collider2D _selfCollider;
        private ContactFilter2D _targetFilter;
        private ContactFilter2D _groundFilter;

        private readonly Collider2D[] _overlapBuffer = new Collider2D[BufferSize];
        private readonly RaycastHit2D[] _rayBuffer = new RaycastHit2D[BufferSize];
        private readonly HashSet<IDamageable> _hitTargetsThisAttack = new HashSet<IDamageable>();

        private Transform _target;
        private IDamageable _targetDamageable;
        private float _currentHealth;
        private float _stateTimer;
        private float _attackCooldownTimer;
        private float _targetScanTimer;
        private float _webbedFrenzyTimer;
        private float _desiredHorizontalVelocity;
        private bool _applyHorizontalDrive = true;
        private bool _hasRuntimeFallbackConfig;

        public SpiderState CurrentState { get; private set; } = SpiderState.Idle;
        public int FacingDirection { get; private set; } = -1;
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => config != null ? config.maxHealth : 1f;
        public bool IsAlive => CurrentState != SpiderState.Dead && _currentHealth > 0f;
        public bool IsWebbedFrenzyActive => _webbedFrenzyTimer > 0f;
        public float HorizontalSpeed => _rb != null ? Mathf.Abs(_rb.linearVelocity.x) : 0f;
        public SpiderConfig Config => config;

        public event Action<SpiderState, SpiderState> OnStateChanged;
        public event Action<int> OnFacingChanged;
        public event Action OnAttackStarted;
        public event Action<GameObject, DamageInfo> OnAttackHitTarget;
        public event Action<DamageInfo, float, float> OnDamaged;
        public event Action OnDied;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _selfCollider = GetComponent<Collider2D>();
            _rb.freezeRotation = true;

            if (config == null)
            {
                config = ScriptableObject.CreateInstance<SpiderConfig>();
                _hasRuntimeFallbackConfig = true;
            }

            _currentHealth = config.maxHealth;
            ConfigureFilters();
            EnsureAttackHitbox();
        }

        private void OnEnable()
        {
            WebCombatEvents.OnTargetWebbed += HandleTargetWebbed;
            if (attackHitbox != null)
            {
                attackHitbox.OnTargetTouched += HandleAttackHitboxTouched;
            }
        }

        private void OnDisable()
        {
            WebCombatEvents.OnTargetWebbed -= HandleTargetWebbed;
            if (attackHitbox != null)
            {
                attackHitbox.OnTargetTouched -= HandleAttackHitboxTouched;
                attackHitbox.SetActiveHitbox(false);
            }
        }

        private void Start()
        {
            if (targetOverride != null)
            {
                SetTarget(targetOverride);
            }
            else
            {
                ScanForTarget();
            }

            TransitionTo(config.enablePatrol ? SpiderState.Patrol : SpiderState.Idle);
        }

        private void OnDestroy()
        {
            if (_hasRuntimeFallbackConfig && config != null)
            {
                Destroy(config);
            }
        }

        private void Update()
        {
            if (CurrentState == SpiderState.Dead)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_attackCooldownTimer > 0f) _attackCooldownTimer -= dt;
            if (_webbedFrenzyTimer > 0f) _webbedFrenzyTimer -= dt;

            if (targetOverride != null && _target != targetOverride)
            {
                SetTarget(targetOverride);
            }

            if (_target == null || (_targetDamageable != null && !_targetDamageable.IsAlive))
            {
                _targetScanTimer -= dt;
                if (_targetScanTimer <= 0f)
                {
                    _targetScanTimer = TargetScanInterval;
                    ScanForTarget();
                }
            }

            UpdateStateMachine(dt);
        }

        private void FixedUpdate()
        {
            if (CurrentState == SpiderState.Dead)
            {
                return;
            }

            if (_applyHorizontalDrive)
            {
                _rb.linearVelocity = new Vector2(_desiredHorizontalVelocity, _rb.linearVelocity.y);
            }
            else if (CurrentState == SpiderState.Hurt)
            {
                float dampedX = Mathf.MoveTowards(_rb.linearVelocity.x, 0f, 18f * Time.fixedDeltaTime);
                _rb.linearVelocity = new Vector2(dampedX, _rb.linearVelocity.y);
            }
        }

        public void SetTarget(Transform newTarget)
        {
            _target = newTarget;
            _targetDamageable = newTarget != null ? newTarget.GetComponentInParent<IDamageable>() : null;
        }

        public void Damage(DamageInfo damageInfo)
        {
            if (!IsAlive || damageInfo.Amount <= 0f)
            {
                return;
            }

            _currentHealth = Mathf.Max(0f, _currentHealth - damageInfo.Amount);
            OnDamaged?.Invoke(damageInfo, _currentHealth, config.maxHealth);

            if (_currentHealth <= 0f)
            {
                Die();
                return;
            }

            if (config.hurtStunDuration > 0f)
            {
                TransitionTo(SpiderState.Hurt);
                float kbScale = 1f - config.hurtKnockbackResistance;
                _rb.linearVelocity = damageInfo.Knockback * kbScale;
            }
        }

        private void HandleTargetWebbed(Transform webbedTarget, float duration)
        {
            if (!IsAlive || webbedTarget == null)
            {
                return;
            }

            float sqrDist = ((Vector2)webbedTarget.position - (Vector2)transform.position).sqrMagnitude;
            if (sqrDist > config.webbedAlertRange * config.webbedAlertRange)
            {
                return;
            }

            SetTarget(webbedTarget);
            _webbedFrenzyTimer = Mathf.Max(_webbedFrenzyTimer, duration + 1.5f);

            if (CurrentState == SpiderState.Idle || CurrentState == SpiderState.Patrol)
            {
                TransitionTo(SpiderState.Chase);
            }
        }

        private void HandleAttackHitboxTouched(Collider2D hit)
        {
            if (CurrentState != SpiderState.Attack || hit == null)
            {
                return;
            }

            if (hit == _selfCollider || hit.transform.IsChildOf(transform) || IsAllyCollider(hit))
            {
                return;
            }

            if (!string.IsNullOrEmpty(targetTag) && !HasMatchingTag(hit.transform, targetTag))
            {
                return;
            }

            IDamageable damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable == null || !damageable.IsAlive || !_hitTargetsThisAttack.Add(damageable))
            {
                return;
            }

            Vector2 kb = new Vector2(config.attackKnockback.x * FacingDirection, config.attackKnockback.y);
            GameObject damageSource = attackHitbox != null ? attackHitbox.gameObject : gameObject;
            DamageInfo info = new DamageInfo(config.attackDamage, kb, hit.transform.position, damageSource, false);
            damageable.Damage(info);
            OnAttackHitTarget?.Invoke(hit.gameObject, info);
        }

        private void ConfigureFilters()
        {
            _targetFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = targetLayer,
                useTriggers = true
            };

            _groundFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = groundLayer,
                useTriggers = false
            };
        }

        private void EnsureAttackHitbox()
        {
            if (attackHitbox == null)
            {
                attackHitbox = GetComponentInChildren<SpiderAttackHitbox>(true);
            }

            if (attackHitbox == null)
            {
                GameObject hitboxObj = new GameObject("AttackHitbox");
                hitboxObj.transform.SetParent(transform, false);
                CircleCollider2D col = hitboxObj.AddComponent<CircleCollider2D>();
                col.radius = config.attackHitboxRadius;
                col.isTrigger = true;
                attackHitbox = hitboxObj.AddComponent<SpiderAttackHitbox>();
            }

            PositionAttackHitbox();
            attackHitbox.SetActiveHitbox(false);
        }

        private void PositionAttackHitbox()
        {
            if (attackHitbox == null)
            {
                return;
            }

            attackHitbox.transform.localPosition = new Vector3(
                config.attackHitboxOffset.x * FacingDirection,
                config.attackHitboxOffset.y,
                0f);
        }

        private void UpdateStateMachine(float dt)
        {
            switch (CurrentState)
            {
                case SpiderState.Idle:
                    UpdateIdle(dt);
                    break;
                case SpiderState.Patrol:
                    UpdatePatrol();
                    break;
                case SpiderState.Chase:
                    UpdateChase();
                    break;
                case SpiderState.Windup:
                    UpdateWindup(dt);
                    break;
                case SpiderState.Attack:
                    UpdateAttack(dt);
                    break;
                case SpiderState.Recover:
                    UpdateRecover(dt);
                    break;
                case SpiderState.Hurt:
                    UpdateHurt(dt);
                    break;
            }
        }

        private void UpdateIdle(float dt)
        {
            _desiredHorizontalVelocity = 0f;

            if (CanDetectTarget())
            {
                TransitionTo(SpiderState.Chase);
                return;
            }

            if (!config.enablePatrol)
            {
                return;
            }

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                SetFacing(-FacingDirection);
                TransitionTo(SpiderState.Patrol);
            }
        }

        private void UpdatePatrol()
        {
            if (CanDetectTarget())
            {
                TransitionTo(SpiderState.Chase);
                return;
            }

            bool blocked = HasWallAhead(FacingDirection) || (config.stopAtLedges && !HasGroundAhead(FacingDirection));
            if (blocked)
            {
                _desiredHorizontalVelocity = 0f;
                if (config.patrolTurnIdleDuration > 0f)
                {
                    TransitionTo(SpiderState.Idle);
                }
                else
                {
                    SetFacing(-FacingDirection);
                }
                return;
            }

            _desiredHorizontalVelocity = FacingDirection * config.patrolSpeed;
        }

        private void UpdateChase()
        {
            if (!IsTargetValidForChase())
            {
                TransitionTo(config.enablePatrol ? SpiderState.Patrol : SpiderState.Idle);
                return;
            }

            Vector2 toTarget = (Vector2)_target.position - (Vector2)transform.position;
            float absX = Mathf.Abs(toTarget.x);
            float absY = Mathf.Abs(toTarget.y);

            if (absX > 0.1f)
            {
                SetFacing(toTarget.x >= 0f ? 1 : -1);
            }

            if (absX <= config.attackRange && absY <= 1.35f)
            {
                _desiredHorizontalVelocity = 0f;
                if (_attackCooldownTimer <= 0f)
                {
                    TransitionTo(SpiderState.Windup);
                }
                return;
            }

            bool blocked = HasWallAhead(FacingDirection) || (config.stopAtLedges && !HasGroundAhead(FacingDirection));
            if (blocked)
            {
                _desiredHorizontalVelocity = 0f;
                return;
            }

            float speed = IsWebbedFrenzyActive ? config.webbedTargetChaseSpeed : config.chaseSpeed;
            _desiredHorizontalVelocity = FacingDirection * speed;
        }

        private void UpdateWindup(float dt)
        {
            _desiredHorizontalVelocity = 0f;
            _stateTimer -= dt;

            if (_stateTimer <= 0f)
            {
                TransitionTo(SpiderState.Attack);
            }
        }

        private void UpdateAttack(float dt)
        {
            bool canLunge = !HasWallAhead(FacingDirection) && (!config.stopAtLedges || HasGroundAhead(FacingDirection));
            _desiredHorizontalVelocity = canLunge ? FacingDirection * config.attackLungeSpeed : 0f;

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                TransitionTo(SpiderState.Recover);
            }
        }

        private void UpdateRecover(float dt)
        {
            _desiredHorizontalVelocity = 0f;
            _stateTimer -= dt;

            if (_stateTimer <= 0f)
            {
                if (IsTargetValidForChase())
                {
                    TransitionTo(SpiderState.Chase);
                }
                else
                {
                    TransitionTo(config.enablePatrol ? SpiderState.Patrol : SpiderState.Idle);
                }
            }
        }

        private void UpdateHurt(float dt)
        {
            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                if (IsTargetValidForChase())
                {
                    TransitionTo(SpiderState.Chase);
                }
                else
                {
                    TransitionTo(config.enablePatrol ? SpiderState.Patrol : SpiderState.Idle);
                }
            }
        }

        private void TransitionTo(SpiderState nextState)
        {
            SpiderState previous = CurrentState;
            CurrentState = nextState;
            _applyHorizontalDrive = nextState != SpiderState.Hurt && nextState != SpiderState.Dead;

            if (attackHitbox != null && nextState != SpiderState.Attack)
            {
                attackHitbox.SetActiveHitbox(false);
            }

            switch (nextState)
            {
                case SpiderState.Idle:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.patrolTurnIdleDuration;
                    break;
                case SpiderState.Patrol:
                    break;
                case SpiderState.Chase:
                    break;
                case SpiderState.Windup:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.windupDuration;
                    OnAttackStarted?.Invoke();
                    break;
                case SpiderState.Attack:
                    _hitTargetsThisAttack.Clear();
                    _stateTimer = config.activeDuration;
                    PositionAttackHitbox();
                    if (attackHitbox != null)
                    {
                        attackHitbox.SetActiveHitbox(true);
                    }
                    break;
                case SpiderState.Recover:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.recoveryDuration;
                    _attackCooldownTimer = config.attackCooldown;
                    break;
                case SpiderState.Hurt:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.hurtStunDuration;
                    break;
                case SpiderState.Dead:
                    _desiredHorizontalVelocity = 0f;
                    break;
            }

            if (previous != nextState)
            {
                OnStateChanged?.Invoke(previous, nextState);
            }
        }

        private void ScanForTarget()
        {
            Vector2 origin = transform.position;
            float scanRange = IsWebbedFrenzyActive ? config.webbedAlertRange : config.loseTargetRange;
            int hitCount = Physics2D.OverlapCircle(origin, scanRange, _targetFilter, _overlapBuffer);

            Transform closest = null;
            float bestSqrDist = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = _overlapBuffer[i];
                if (col == null || col == _selfCollider || col.transform.IsChildOf(transform) || IsAllyCollider(col))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(targetTag) && !HasMatchingTag(col.transform, targetTag))
                {
                    continue;
                }

                IDamageable damageable = col.GetComponentInParent<IDamageable>();
                if (damageable != null && !damageable.IsAlive)
                {
                    continue;
                }

                float sqrDist = ((Vector2)col.transform.position - origin).sqrMagnitude;
                if (sqrDist < bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    closest = col.attachedRigidbody != null ? col.attachedRigidbody.transform : col.transform;
                }
            }

            if (closest != null)
            {
                SetTarget(closest);
            }
        }

        private bool CanDetectTarget()
        {
            if (_target == null || (_targetDamageable != null && !_targetDamageable.IsAlive))
            {
                return false;
            }

            Vector2 delta = (Vector2)_target.position - (Vector2)transform.position;
            if (Mathf.Abs(delta.y) > config.maxVerticalChaseDelta)
            {
                return false;
            }

            float range = IsWebbedFrenzyActive ? config.webbedAlertRange : config.detectionRange;
            return delta.sqrMagnitude <= range * range;
        }

        private bool IsTargetValidForChase()
        {
            if (_target == null || (_targetDamageable != null && !_targetDamageable.IsAlive))
            {
                return false;
            }

            Vector2 delta = (Vector2)_target.position - (Vector2)transform.position;
            if (Mathf.Abs(delta.y) > config.maxVerticalChaseDelta)
            {
                return false;
            }

            float maxRange = IsWebbedFrenzyActive ? config.webbedAlertRange : config.loseTargetRange;
            return delta.sqrMagnitude <= maxRange * maxRange;
        }

        private bool HasGroundAhead(int direction)
        {
            Vector2 origin = (Vector2)transform.position + new Vector2(config.ledgeCheckOffset.x * direction, config.ledgeCheckOffset.y);
            int hits = Physics2D.Raycast(origin, Vector2.down, _groundFilter, _rayBuffer, config.ledgeCheckDistance);
            for (int i = 0; i < hits; i++)
            {
                if (IsEnvironmentCollider(_rayBuffer[i].collider))
                {
                    return true;
                }
            }

            return false;
        }

        private bool HasWallAhead(int direction)
        {
            Vector2 origin = (Vector2)transform.position + new Vector2(config.wallCheckOffset.x * direction, config.wallCheckOffset.y);
            Vector2 dir = direction >= 0 ? Vector2.right : Vector2.left;
            int hits = Physics2D.Raycast(origin, dir, _groundFilter, _rayBuffer, config.wallCheckDistance);
            for (int i = 0; i < hits; i++)
            {
                if (IsEnvironmentCollider(_rayBuffer[i].collider))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsEnvironmentCollider(Collider2D col)
        {
            if (col == null || col == _selfCollider || col.isTrigger || col.transform.IsChildOf(transform))
            {
                return false;
            }

            if (IsAllyCollider(col))
            {
                return false;
            }

            if (_target != null && (col.transform == _target || col.transform.IsChildOf(_target)))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(targetTag) && HasMatchingTag(col.transform, targetTag))
            {
                return false;
            }

            return true;
        }

        private static bool IsAllyCollider(Collider2D col)
        {
            return col.GetComponentInParent<SpiderController>() != null ||
                   col.GetComponentInParent<SpiderHumanoidController>() != null;
        }

        private static bool HasMatchingTag(Transform tr, string tagName)
        {
            Transform current = tr;
            while (current != null)
            {
                if (current.CompareTag(tagName))
                {
                    return true;
                }

                current = current.parent;
            }

            return false;
        }

        private void SetFacing(int direction)
        {
            int normalized = direction >= 0 ? 1 : -1;
            if (FacingDirection == normalized)
            {
                return;
            }

            FacingDirection = normalized;
            PositionAttackHitbox();
            OnFacingChanged?.Invoke(FacingDirection);
        }

        private void Die()
        {
            TransitionTo(SpiderState.Dead);
            _rb.linearVelocity = Vector2.zero;
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _selfCollider.enabled = false;
            if (attackHitbox != null)
            {
                attackHitbox.SetActiveHitbox(false);
            }

            OnDied?.Invoke();

            if (config.destroyDelayOnDeath > 0f)
            {
                Destroy(gameObject, config.destroyDelayOnDeath);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (config == null)
            {
                return;
            }

            int dir = Application.isPlaying ? FacingDirection : -1;
            Gizmos.color = new Color(0.55f, 1f, 0.35f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, config.detectionRange);

            Gizmos.color = new Color(1f, 0.25f, 0.25f, 0.85f);
            Vector2 hitPos = (Vector2)transform.position + new Vector2(config.attackHitboxOffset.x * dir, config.attackHitboxOffset.y);
            Gizmos.DrawWireSphere(hitPos, config.attackHitboxRadius);
        }
    }
}
