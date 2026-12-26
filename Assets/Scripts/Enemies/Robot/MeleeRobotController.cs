using System;
using System.Collections.Generic;
using MiniJam.Combat;
using UnityEngine;

namespace MiniJam.Enemies.Robot
{
    public enum RobotState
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
    public class MeleeRobotController : MonoBehaviour, IDamageable
    {
        [Header("Configuration")]
        [SerializeField] private MeleeRobotConfig config;

        [Header("Target & Layers")]
        [SerializeField] private Transform targetOverride;
        [SerializeField] private string targetTag = "Player";
        [SerializeField] private LayerMask targetLayer = ~0;
        [SerializeField] private LayerMask groundLayer = ~0;

        [Header("Optional Art / Rig Hooks")]
        [Tooltip("Optional child transform marking the fist/punch origin. If left empty, config.punchHitboxOffset is used.")]
        [SerializeField] private Transform punchOrigin;
        [Tooltip("Enable once a real Animator clip invokes AnimationEvent_PunchHit on the impact frame.")]
        [SerializeField] private bool useAnimationEventForHit = false;

        private const int BufferSize = 12;
        private const float TargetScanInterval = 0.25f;

        private Rigidbody2D _rb;
        private Collider2D _selfCollider;
        private ContactFilter2D _targetFilter;
        private ContactFilter2D _groundFilter;

        private readonly Collider2D[] _overlapBuffer = new Collider2D[BufferSize];
        private readonly RaycastHit2D[] _rayBuffer = new RaycastHit2D[BufferSize];
        private readonly HashSet<IDamageable> _hitTargetsThisSwing = new HashSet<IDamageable>();

        private Transform _target;
        private IDamageable _targetDamageable;
        private float _currentHealth;
        private float _stateTimer;
        private float _attackCooldownTimer;
        private float _targetScanTimer;
        private float _desiredHorizontalVelocity;
        private bool _applyHorizontalDrive = true;
        private bool _hasRuntimeFallbackConfig;
        private int _comboHitsRemaining;

        public RobotState CurrentState { get; private set; } = RobotState.Idle;
        public int FacingDirection { get; private set; } = 1;
        public int CurrentComboStep { get; private set; }
        public int UpcomingComboStep => CurrentState == RobotState.Windup ? CurrentComboStep + 1 : CurrentComboStep;
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => config != null ? config.maxHealth : 1f;
        public bool IsAlive => CurrentState != RobotState.Dead && _currentHealth > 0f;
        public float HorizontalSpeed => _rb != null ? Mathf.Abs(_rb.linearVelocity.x) : 0f;
        public MeleeRobotConfig Config => config;

        public event Action<RobotState, RobotState> OnStateChanged;
        public event Action<int> OnFacingChanged;
        public event Action OnWindupStarted;
        public event Action OnPunchExecuted;
        public event Action<GameObject, DamageInfo> OnPunchHitTarget;
        public event Action<DamageInfo, float, float> OnDamaged;
        public event Action OnDied;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _selfCollider = GetComponent<Collider2D>();
            _rb.freezeRotation = true;

            if (config == null)
            {
                config = ScriptableObject.CreateInstance<MeleeRobotConfig>();
                _hasRuntimeFallbackConfig = true;
                Debug.LogWarning($"[{name}] MeleeRobotConfig is not assigned. Using temporary runtime defaults.", this);
            }

            _currentHealth = config.maxHealth;
            ConfigureFilters();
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

            TransitionTo(config.enablePatrol ? RobotState.Patrol : RobotState.Idle);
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
            if (CurrentState == RobotState.Dead)
            {
                return;
            }

            if (_attackCooldownTimer > 0f)
            {
                _attackCooldownTimer -= Time.deltaTime;
            }

            if (targetOverride != null && _target != targetOverride)
            {
                SetTarget(targetOverride);
            }

            if (_target == null || (_targetDamageable != null && !_targetDamageable.IsAlive))
            {
                _targetScanTimer -= Time.deltaTime;
                if (_targetScanTimer <= 0f)
                {
                    _targetScanTimer = TargetScanInterval;
                    ScanForTarget();
                }
            }

            UpdateStateMachine(Time.deltaTime);
        }

        private void FixedUpdate()
        {
            if (CurrentState == RobotState.Dead)
            {
                return;
            }

            if (_applyHorizontalDrive)
            {
                _rb.linearVelocity = new Vector2(_desiredHorizontalVelocity, _rb.linearVelocity.y);
            }
            else if (CurrentState == RobotState.Hurt)
            {
                float dampedX = Mathf.MoveTowards(_rb.linearVelocity.x, 0f, 18f * Time.fixedDeltaTime);
                _rb.linearVelocity = new Vector2(dampedX, _rb.linearVelocity.y);
            }

            if (CurrentState == RobotState.Attack && !useAnimationEventForHit)
            {
                PerformPunchHitCheck();
            }
        }

        public void SetConfig(MeleeRobotConfig newConfig)
        {
            if (newConfig == null)
            {
                return;
            }

            if (_hasRuntimeFallbackConfig && config != null)
            {
                Destroy(config);
                _hasRuntimeFallbackConfig = false;
            }

            config = newConfig;
            _currentHealth = Mathf.Clamp(_currentHealth, 1f, config.maxHealth);
        }

        public void SetTarget(Transform newTarget)
        {
            _target = newTarget;
            _targetDamageable = newTarget != null ? newTarget.GetComponentInParent<IDamageable>() : null;
        }

        public void TriggerPunchHitboxFromAnimation()
        {
            if (CurrentState == RobotState.Attack || CurrentState == RobotState.Windup)
            {
                PerformPunchHitCheck();
            }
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
                TransitionTo(RobotState.Hurt);
                float knockbackScale = 1f - config.hurtKnockbackResistance;
                _rb.linearVelocity = damageInfo.Knockback * knockbackScale;
            }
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

        private void UpdateStateMachine(float dt)
        {
            switch (CurrentState)
            {
                case RobotState.Idle:
                    UpdateIdle(dt);
                    break;
                case RobotState.Patrol:
                    UpdatePatrol();
                    break;
                case RobotState.Chase:
                    UpdateChase();
                    break;
                case RobotState.Windup:
                    UpdateWindup(dt);
                    break;
                case RobotState.Attack:
                    UpdateAttack(dt);
                    break;
                case RobotState.Recover:
                    UpdateRecover(dt);
                    break;
                case RobotState.Hurt:
                    UpdateHurt(dt);
                    break;
            }
        }

        private void UpdateIdle(float dt)
        {
            _desiredHorizontalVelocity = 0f;

            if (CanDetectTarget())
            {
                TransitionTo(RobotState.Chase);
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
                TransitionTo(RobotState.Patrol);
            }
        }

        private void UpdatePatrol()
        {
            if (CanDetectTarget())
            {
                TransitionTo(RobotState.Chase);
                return;
            }

            bool blockedByWall = HasWallAhead(FacingDirection);
            bool atLedge = config.stopAtLedges && !HasGroundAhead(FacingDirection);

            if (blockedByWall || atLedge)
            {
                _desiredHorizontalVelocity = 0f;
                if (config.patrolTurnIdleDuration > 0f)
                {
                    TransitionTo(RobotState.Idle);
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
                TransitionTo(config.enablePatrol ? RobotState.Patrol : RobotState.Idle);
                return;
            }

            Vector2 toTarget = (Vector2)_target.position - (Vector2)transform.position;
            float absX = Mathf.Abs(toTarget.x);
            float absY = Mathf.Abs(toTarget.y);

            if (absX > 0.1f)
            {
                SetFacing(toTarget.x >= 0f ? 1 : -1);
            }

            float maxPunchVertical = Mathf.Max(1.35f, config.punchHitboxRadius * 2f);
            if (absX <= config.attackRange && absY <= maxPunchVertical)
            {
                _desiredHorizontalVelocity = 0f;
                if (_attackCooldownTimer <= 0f)
                {
                    StartComboSequence();
                }
                return;
            }

            bool blockedByWall = HasWallAhead(FacingDirection);
            bool atLedge = config.stopAtLedges && !HasGroundAhead(FacingDirection);

            if (blockedByWall || atLedge)
            {
                _desiredHorizontalVelocity = 0f;
                return;
            }

            _desiredHorizontalVelocity = FacingDirection * config.chaseSpeed;
        }

        private void UpdateWindup(float dt)
        {
            _desiredHorizontalVelocity = 0f;
            _stateTimer -= dt;

            if (_stateTimer <= 0f)
            {
                TransitionTo(RobotState.Attack);
            }
        }

        private void UpdateAttack(float dt)
        {
            bool canLunge = !HasWallAhead(FacingDirection) && (!config.stopAtLedges || HasGroundAhead(FacingDirection));
            _desiredHorizontalVelocity = canLunge ? FacingDirection * config.punchLungeSpeed : 0f;

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                bool targetStillAlive = _target != null && (_targetDamageable == null || _targetDamageable.IsAlive);
                if (_comboHitsRemaining > 0 && targetStillAlive)
                {
                    if (config.turnBetweenComboHits)
                    {
                        float dx = _target.position.x - transform.position.x;
                        if (Mathf.Abs(dx) > 0.1f)
                        {
                            SetFacing(dx >= 0f ? 1 : -1);
                        }
                    }

                    TransitionTo(RobotState.Windup);
                    _stateTimer = config.comboFollowupWindup;
                }
                else
                {
                    TransitionTo(RobotState.Recover);
                }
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
                    TransitionTo(RobotState.Chase);
                }
                else
                {
                    TransitionTo(config.enablePatrol ? RobotState.Patrol : RobotState.Idle);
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
                    TransitionTo(RobotState.Chase);
                }
                else
                {
                    TransitionTo(config.enablePatrol ? RobotState.Patrol : RobotState.Idle);
                }
            }
        }

        private void StartComboSequence()
        {
            _comboHitsRemaining = Mathf.Max(1, config.comboHitCount);
            CurrentComboStep = 0;
            TransitionTo(RobotState.Windup);
        }

        private void TransitionTo(RobotState nextState)
        {
            RobotState previous = CurrentState;
            CurrentState = nextState;
            _applyHorizontalDrive = nextState != RobotState.Hurt && nextState != RobotState.Dead;

            switch (nextState)
            {
                case RobotState.Idle:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.patrolTurnIdleDuration;
                    _comboHitsRemaining = 0;
                    CurrentComboStep = 0;
                    break;
                case RobotState.Patrol:
                    _comboHitsRemaining = 0;
                    CurrentComboStep = 0;
                    break;
                case RobotState.Chase:
                    _comboHitsRemaining = 0;
                    CurrentComboStep = 0;
                    break;
                case RobotState.Windup:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.windupDuration;
                    OnWindupStarted?.Invoke();
                    break;
                case RobotState.Attack:
                    _hitTargetsThisSwing.Clear();
                    CurrentComboStep++;
                    _comboHitsRemaining = Mathf.Max(0, _comboHitsRemaining - 1);
                    _stateTimer = config.activeDuration;
                    OnPunchExecuted?.Invoke();
                    break;
                case RobotState.Recover:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.recoveryDuration;
                    _attackCooldownTimer = config.attackCooldown;
                    _comboHitsRemaining = 0;
                    CurrentComboStep = 0;
                    break;
                case RobotState.Hurt:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.hurtStunDuration;
                    _comboHitsRemaining = 0;
                    CurrentComboStep = 0;
                    break;
                case RobotState.Dead:
                    _desiredHorizontalVelocity = 0f;
                    _comboHitsRemaining = 0;
                    CurrentComboStep = 0;
                    break;
            }

            if (previous != nextState)
            {
                OnStateChanged?.Invoke(previous, nextState);
            }
        }

        private void PerformPunchHitCheck()
        {
            Vector2 hitCenter = GetPunchWorldPosition();
            int hitCount = Physics2D.OverlapCircle(hitCenter, config.punchHitboxRadius, _targetFilter, _overlapBuffer);

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = _overlapBuffer[i];
                if (hit == null || hit == _selfCollider || hit.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(targetTag) && !HasMatchingTag(hit.transform, targetTag))
                {
                    continue;
                }

                IDamageable damageable = hit.GetComponentInParent<IDamageable>();
                if (damageable == null || !damageable.IsAlive || !_hitTargetsThisSwing.Add(damageable))
                {
                    continue;
                }

                bool isFinisher = _comboHitsRemaining <= 0;
                Vector2 rawKnockback = isFinisher ? config.punchKnockback : config.comboPunchKnockback;
                Vector2 knockback = new Vector2(rawKnockback.x * FacingDirection, rawKnockback.y);
                bool isCritical = config.critChance > 0f && UnityEngine.Random.value < config.critChance;
                float finalDamage = isCritical ? config.critPunchDamage : config.punchDamage;
                DamageInfo info = new DamageInfo(finalDamage, knockback, hitCenter, gameObject, isCritical);
                damageable.Damage(info);
                OnPunchHitTarget?.Invoke(hit.gameObject, info);
            }
        }

        private void ScanForTarget()
        {
            Vector2 origin = transform.position;
            int hitCount = Physics2D.OverlapCircle(origin, config.loseTargetRange, _targetFilter, _overlapBuffer);

            Transform closest = null;
            float bestSqrDist = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D candidate = _overlapBuffer[i];
                if (candidate == null || candidate == _selfCollider || candidate.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(targetTag) && !HasMatchingTag(candidate.transform, targetTag))
                {
                    continue;
                }

                IDamageable damageable = candidate.GetComponentInParent<IDamageable>();
                if (damageable != null && !damageable.IsAlive)
                {
                    continue;
                }

                float sqrDist = ((Vector2)candidate.transform.position - origin).sqrMagnitude;
                if (sqrDist < bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    closest = candidate.attachedRigidbody != null ? candidate.attachedRigidbody.transform : candidate.transform;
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

            if (delta.sqrMagnitude > config.detectionRange * config.detectionRange)
            {
                return false;
            }

            return !config.requireLineOfSight || HasLineOfSightToTarget();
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

            return delta.sqrMagnitude <= config.loseTargetRange * config.loseTargetRange;
        }

        private bool HasLineOfSightToTarget()
        {
            Vector2 origin = transform.position;
            Vector2 toTarget = (Vector2)_target.position - origin;
            float distance = toTarget.magnitude;
            if (distance <= 0.05f)
            {
                return true;
            }

            int hits = Physics2D.Raycast(origin, toTarget / distance, _groundFilter, _rayBuffer, distance);
            for (int i = 0; i < hits; i++)
            {
                Collider2D col = _rayBuffer[i].collider;
                if (IsEnvironmentCollider(col))
                {
                    return false;
                }
            }

            return true;
        }

        private bool HasGroundAhead(int direction)
        {
            Vector2 origin = GetLedgeCheckOrigin(direction);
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
            Vector2 origin = GetWallCheckOrigin(direction);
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

        // Ignore self and target colliders so platform checks work even before custom Unity Layers are configured.
        private bool IsEnvironmentCollider(Collider2D col)
        {
            if (col == null || col == _selfCollider || col.isTrigger || col.transform.IsChildOf(transform))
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
            OnFacingChanged?.Invoke(FacingDirection);
        }

        private void Die()
        {
            TransitionTo(RobotState.Dead);
            _rb.linearVelocity = Vector2.zero;
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _selfCollider.enabled = false;

            OnDied?.Invoke();

            if (config.destroyDelayOnDeath > 0f)
            {
                Destroy(gameObject, config.destroyDelayOnDeath);
            }
        }

        public Vector2 GetPunchWorldPosition()
        {
            if (punchOrigin != null)
            {
                return punchOrigin.position;
            }

            Vector2 offset = config != null ? config.punchHitboxOffset : new Vector2(0.85f, 0.05f);
            return (Vector2)transform.position + new Vector2(offset.x * FacingDirection, offset.y);
        }

        private Vector2 GetLedgeCheckOrigin(int direction)
        {
            Vector2 offset = config != null ? config.ledgeCheckOffset : new Vector2(0.55f, -0.45f);
            return (Vector2)transform.position + new Vector2(offset.x * direction, offset.y);
        }

        private Vector2 GetWallCheckOrigin(int direction)
        {
            Vector2 offset = config != null ? config.wallCheckOffset : new Vector2(0.5f, 0f);
            return (Vector2)transform.position + new Vector2(offset.x * direction, offset.y);
        }

        private void OnDrawGizmosSelected()
        {
            if (config == null)
            {
                return;
            }

            int dir = Application.isPlaying ? FacingDirection : 1;

            Gizmos.color = new Color(1f, 0.92f, 0.2f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, config.detectionRange);

            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.7f);
            Gizmos.DrawWireSphere(transform.position, config.attackRange);

            Gizmos.color = new Color(0.95f, 0.2f, 0.2f, 0.85f);
            Vector2 punchPos = punchOrigin != null
                ? (Vector2)punchOrigin.position
                : (Vector2)transform.position + new Vector2(config.punchHitboxOffset.x * dir, config.punchHitboxOffset.y);
            Gizmos.DrawWireSphere(punchPos, config.punchHitboxRadius);

            Gizmos.color = Color.cyan;
            Vector2 ledgeStart = GetLedgeCheckOrigin(dir);
            Gizmos.DrawLine(ledgeStart, ledgeStart + Vector2.down * config.ledgeCheckDistance);

            Gizmos.color = Color.blue;
            Vector2 wallStart = GetWallCheckOrigin(dir);
            Gizmos.DrawLine(wallStart, wallStart + Vector2.right * (dir * config.wallCheckDistance));
        }
    }
}
