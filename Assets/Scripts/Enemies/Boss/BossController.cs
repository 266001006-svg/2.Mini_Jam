using System;
using System.Collections.Generic;
using MiniJam.Combat;
using MiniJam.Enemies.Robot;
using UnityEngine;

namespace MiniJam.Enemies.Boss
{
    public enum BossState
    {
        Idle,
        Reposition,
        LaserTelegraph,
        LaserFiring,
        DashWindup,
        Dashing,
        DashRecover,
        Dead
    }

    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class BossController : MonoBehaviour, IDamageable
    {
        [Header("Configuration")]
        [SerializeField] private BossConfig config;

        [Header("Target & Layers")]
        [SerializeField] private Transform targetOverride;
        [SerializeField] private string targetTag = "Player";
        [SerializeField] private LayerMask targetLayer = ~0;
        [SerializeField] private LayerMask obstacleLayer = ~0;

        [Header("Optional Art / Rig Hooks")]
        [Tooltip("Optional child transform marking the boss eye laser emitter. If empty, config.eyeFirePointOffset is used.")]
        [SerializeField] private Transform eyeFirePoint;

        private const int BufferSize = 16;
        private const float TargetScanInterval = 0.25f;

        private Rigidbody2D _rb;
        private Collider2D _selfCollider;
        private ContactFilter2D _targetFilter;
        private ContactFilter2D _rayFilter;
        private ContactFilter2D _groundFilter;

        private readonly Collider2D[] _overlapBuffer = new Collider2D[BufferSize];
        private readonly RaycastHit2D[] _rayBuffer = new RaycastHit2D[BufferSize];
        private readonly HashSet<IDamageable> _dashHitTargets = new HashSet<IDamageable>();

        private Transform _target;
        private IDamageable _targetDamageable;
        private float _currentHealth;
        private float _stateTimer;
        private float _laserCooldownTimer;
        private float _dashCooldownTimer;
        private float _patrolIdleTimer;
        private float _targetScanTimer;
        private float _desiredHorizontalVelocity;
        private bool _hasRuntimeFallbackConfig;

        private Vector2 _laserDirection = Vector2.left;
        private float _laserDamageTickTimer;
        private int _laserConsecutiveTicks;

        public BossState CurrentState { get; private set; } = BossState.Idle;
        public int FacingDirection { get; private set; } = -1;
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => config != null ? config.maxHealth : 1f;
        public bool IsAlive => CurrentState != BossState.Dead && _currentHealth > 0f;
        public float HorizontalSpeed => _rb != null ? Mathf.Abs(_rb.linearVelocity.x) : 0f;
        public BossConfig Config => config;

        public Vector2 CurrentBeamStart { get; private set; }
        public Vector2 CurrentBeamEnd { get; private set; }
        public bool IsLaserTelegraphActive => CurrentState == BossState.LaserTelegraph;
        public bool IsLaserFiringActive => CurrentState == BossState.LaserFiring;
        public bool IsAimLocked { get; private set; }
        public int LaserConsecutiveTicks => _laserConsecutiveTicks;
        public float TelegraphProgress => config != null && config.laserTelegraphDuration > 0f && CurrentState == BossState.LaserTelegraph
            ? Mathf.Clamp01(1f - (_stateTimer / config.laserTelegraphDuration))
            : 0f;

        public event Action<BossState, BossState> OnStateChanged;
        public event Action<int> OnFacingChanged;
        public event Action<DamageInfo> OnLaserDamageTick;
        public event Action OnDashStarted;
        public event Action<GameObject, DamageInfo> OnDashHitTarget;
        public event Action<DamageInfo, float, float> OnDamaged;
        public event Action OnDied;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _selfCollider = GetComponent<Collider2D>();
            _rb.freezeRotation = true;

            if (config == null)
            {
                config = ScriptableObject.CreateInstance<BossConfig>();
                _hasRuntimeFallbackConfig = true;
                Debug.LogWarning($"[{name}] BossConfig is not assigned. Using temporary runtime defaults.", this);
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

            TransitionTo(BossState.Idle);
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
            if (CurrentState == BossState.Dead)
            {
                return;
            }

            float dt = Time.deltaTime;

            if (_laserCooldownTimer > 0f)
            {
                _laserCooldownTimer -= dt;
            }

            if (_dashCooldownTimer > 0f)
            {
                _dashCooldownTimer -= dt;
            }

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
            if (CurrentState == BossState.Dead)
            {
                return;
            }

            _rb.linearVelocity = new Vector2(_desiredHorizontalVelocity, _rb.linearVelocity.y);

            if (CurrentState == BossState.Dashing)
            {
                PerformDashHitCheck();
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

            // Boss resists interruption during active attacks; apply reduced knockback only when idle/repositioning.
            if (CurrentState == BossState.Idle || CurrentState == BossState.Reposition)
            {
                float kbScale = 1f - config.hurtKnockbackResistance;
                _rb.linearVelocity += damageInfo.Knockback * kbScale;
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

            _rayFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = obstacleLayer | targetLayer,
                useTriggers = false
            };

            _groundFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = obstacleLayer,
                useTriggers = false
            };
        }

        private void UpdateStateMachine(float dt)
        {
            switch (CurrentState)
            {
                case BossState.Idle:
                    UpdateIdle(dt);
                    break;
                case BossState.Reposition:
                    UpdateReposition();
                    break;
                case BossState.LaserTelegraph:
                    UpdateLaserTelegraph(dt);
                    break;
                case BossState.LaserFiring:
                    UpdateLaserFiring(dt);
                    break;
                case BossState.DashWindup:
                    UpdateDashWindup(dt);
                    break;
                case BossState.Dashing:
                    UpdateDashing(dt);
                    break;
                case BossState.DashRecover:
                    UpdateDashRecover(dt);
                    break;
            }
        }

        private void UpdateIdle(float dt)
        {
            if (IsTargetInRange(config.detectionRange))
            {
                _patrolIdleTimer = 0f;
                FaceTarget();
                TrySelectNextAction();
                return;
            }

            if (!config.enablePatrol || config.patrolSpeed <= 0f)
            {
                _desiredHorizontalVelocity = 0f;
                return;
            }

            if (_patrolIdleTimer > 0f)
            {
                _desiredHorizontalVelocity = 0f;
                _patrolIdleTimer -= dt;
                if (_patrolIdleTimer <= 0f)
                {
                    SetFacing(-FacingDirection);
                }
                return;
            }

            bool blocked = HasWallAhead(FacingDirection) || (config.stopAtLedges && !HasGroundAhead(FacingDirection));
            if (blocked)
            {
                _desiredHorizontalVelocity = 0f;
                if (config.patrolTurnIdleDuration > 0f)
                {
                    _patrolIdleTimer = config.patrolTurnIdleDuration;
                }
                else
                {
                    SetFacing(-FacingDirection);
                }
                return;
            }

            _desiredHorizontalVelocity = FacingDirection * config.patrolSpeed;
        }

        private void UpdateReposition()
        {
            if (!IsTargetInRange(config.loseTargetRange))
            {
                TransitionTo(BossState.Idle);
                return;
            }

            FaceTarget();

            if (TrySelectNextAction())
            {
                return;
            }

            float dx = _target.position.x - transform.position.x;
            float absX = Mathf.Abs(dx);

            if (absX > config.preferredCombatDistance + 0.6f)
            {
                int moveDir = dx >= 0f ? 1 : -1;
                bool blocked = HasWallAhead(moveDir) || (config.stopAtLedges && !HasGroundAhead(moveDir));
                _desiredHorizontalVelocity = blocked ? 0f : moveDir * config.moveSpeed;
            }
            else
            {
                _desiredHorizontalVelocity = 0f;
            }
        }

        private bool TrySelectNextAction()
        {
            if (_target == null)
            {
                return false;
            }

            float horizontalDist = Mathf.Abs(_target.position.x - transform.position.x);

            // Prioritize eye laser whenever its 5-second cooldown is ready.
            if (_laserCooldownTimer <= 0f)
            {
                FaceTarget();
                _laserDirection = ComputeDesiredLaserDirection();
                TransitionTo(BossState.LaserTelegraph);
                return true;
            }

            // During the laser cooldown window, dash forward to knock the player back.
            if (_dashCooldownTimer <= 0f && horizontalDist <= config.dashTriggerRange)
            {
                FaceTarget();
                TransitionTo(BossState.DashWindup);
                return true;
            }

            if (CurrentState == BossState.Idle)
            {
                TransitionTo(BossState.Reposition);
            }

            return false;
        }

        private void UpdateLaserTelegraph(float dt)
        {
            _desiredHorizontalVelocity = 0f;

            if (!IsTargetInRange(config.loseTargetRange))
            {
                TransitionTo(BossState.Idle);
                return;
            }

            _stateTimer -= dt;
            IsAimLocked = _stateTimer <= config.laserLockOnBeforeFire;

            if (!IsAimLocked)
            {
                FaceTarget();
                Vector2 desiredDir = ComputeDesiredLaserDirection();
                _laserDirection = Vector2.Lerp(_laserDirection, desiredDir, config.laserTrackSpeed * dt).normalized;
            }

            UpdateBeamGeometry(out _);

            if (_stateTimer <= 0f)
            {
                TransitionTo(BossState.LaserFiring);
            }
        }

        private void UpdateLaserFiring(float dt)
        {
            _desiredHorizontalVelocity = 0f;

            if (config.slowTrackWhileFiring && _target != null)
            {
                Vector2 desiredDir = ComputeDesiredLaserDirection();
                _laserDirection = Vector2.Lerp(_laserDirection, desiredDir, config.firingTrackSpeed * dt).normalized;
            }

            UpdateBeamGeometry(out Collider2D hitCollider);

            bool hittingPlayer = hitCollider != null && IsTargetCollider(hitCollider);
            if (hittingPlayer)
            {
                _laserDamageTickTimer -= dt;
                if (_laserDamageTickTimer <= 0f)
                {
                    ApplyLaserTickDamage(hitCollider);
                    _laserDamageTickTimer = config.laserDamageTickInterval;
                }
            }
            else
            {
                // Leaving the beam resets the escalating damage counter back to 5.
                _laserConsecutiveTicks = 0;
                _laserDamageTickTimer = 0f;
            }

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                _laserCooldownTimer = config.laserCooldown;
                TransitionTo(BossState.Reposition);
            }
        }

        private void ApplyLaserTickDamage(Collider2D hitCollider)
        {
            IDamageable damageable = hitCollider.GetComponentInParent<IDamageable>();
            if (damageable == null || !damageable.IsAlive)
            {
                return;
            }

            float tickDamage = config.laserBaseDamage + (_laserConsecutiveTicks * config.laserDamageIncrement);
            _laserConsecutiveTicks++;

            float dirX = _laserDirection.x >= 0f ? 1f : -1f;
            Vector2 kb = new Vector2(config.laserTickKnockback.x * dirX, config.laserTickKnockback.y);
            DamageInfo info = new DamageInfo(tickDamage, kb, CurrentBeamEnd, gameObject, _laserConsecutiveTicks >= 3);
            damageable.Damage(info);
            OnLaserDamageTick?.Invoke(info);
        }

        private void UpdateDashWindup(float dt)
        {
            _desiredHorizontalVelocity = 0f;
            FaceTarget();
            _stateTimer -= dt;

            if (_stateTimer <= 0f)
            {
                TransitionTo(BossState.Dashing);
            }
        }

        private void UpdateDashing(float dt)
        {
            bool hitWall = HasWallAhead(FacingDirection);
            bool hitLedge = config.stopAtLedges && !HasGroundAhead(FacingDirection);

            if (hitWall || hitLedge)
            {
                _desiredHorizontalVelocity = 0f;
                TransitionTo(BossState.DashRecover);
                return;
            }

            _desiredHorizontalVelocity = FacingDirection * config.dashSpeed;
            _stateTimer -= dt;

            if (_stateTimer <= 0f)
            {
                TransitionTo(BossState.DashRecover);
            }
        }

        private void UpdateDashRecover(float dt)
        {
            _desiredHorizontalVelocity = 0f;
            _stateTimer -= dt;

            if (_stateTimer <= 0f)
            {
                TransitionTo(IsTargetInRange(config.loseTargetRange) ? BossState.Reposition : BossState.Idle);
            }
        }

        private void PerformDashHitCheck()
        {
            int hits = Physics2D.OverlapBox(transform.position, config.dashHitboxSize, 0f, _targetFilter, _overlapBuffer);
            for (int i = 0; i < hits; i++)
            {
                Collider2D col = _overlapBuffer[i];
                if (col == null || col == _selfCollider || col.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (!IsTargetCollider(col))
                {
                    continue;
                }

                IDamageable damageable = col.GetComponentInParent<IDamageable>();
                if (damageable == null || !damageable.IsAlive || !_dashHitTargets.Add(damageable))
                {
                    continue;
                }

                Vector2 kb = new Vector2(config.dashKnockback.x * FacingDirection, config.dashKnockback.y);
                DamageInfo info = new DamageInfo(config.dashDamage, kb, col.transform.position, gameObject, false);
                damageable.Damage(info);
                OnDashHitTarget?.Invoke(col.gameObject, info);
            }
        }

        private void TransitionTo(BossState nextState)
        {
            BossState previous = CurrentState;
            CurrentState = nextState;

            switch (nextState)
            {
                case BossState.Idle:
                case BossState.Reposition:
                    IsAimLocked = false;
                    _laserConsecutiveTicks = 0;
                    _laserDamageTickTimer = 0f;
                    break;
                case BossState.LaserTelegraph:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.laserTelegraphDuration;
                    IsAimLocked = false;
                    _laserConsecutiveTicks = 0;
                    _laserDamageTickTimer = 0f;
                    UpdateBeamGeometry(out _);
                    break;
                case BossState.LaserFiring:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.laserFireDuration;
                    IsAimLocked = !config.slowTrackWhileFiring;
                    _laserConsecutiveTicks = 0;
                    _laserDamageTickTimer = 0f;
                    UpdateBeamGeometry(out _);
                    break;
                case BossState.DashWindup:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.dashWindupDuration;
                    break;
                case BossState.Dashing:
                    _dashHitTargets.Clear();
                    _stateTimer = config.dashDuration;
                    OnDashStarted?.Invoke();
                    break;
                case BossState.DashRecover:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.dashRecoverDuration;
                    _dashCooldownTimer = config.dashCooldown;
                    break;
                case BossState.Dead:
                    _desiredHorizontalVelocity = 0f;
                    IsAimLocked = false;
                    break;
            }

            if (previous != nextState)
            {
                OnStateChanged?.Invoke(previous, nextState);
            }
        }

        public void RefreshBeamPreview()
        {
            if (IsLaserTelegraphActive || IsLaserFiringActive)
            {
                UpdateBeamGeometry(out _);
            }
        }

        private void UpdateBeamGeometry(out Collider2D firstHitCollider)
        {
            Vector2 start = GetEyeFireOrigin();
            CurrentBeamStart = start;
            CurrentBeamEnd = CastLaser(start, _laserDirection, out firstHitCollider);
        }

        private Vector2 CastLaser(Vector2 origin, Vector2 direction, out Collider2D firstBlockingCollider)
        {
            firstBlockingCollider = null;
            int hits = Physics2D.Raycast(origin, direction, _rayFilter, _rayBuffer, config.laserMaxDistance);

            float closestDist = config.laserMaxDistance;
            Vector2 endPoint = origin + direction * config.laserMaxDistance;

            for (int i = 0; i < hits; i++)
            {
                RaycastHit2D hit = _rayBuffer[i];
                Collider2D col = hit.collider;
                if (col == null || col == _selfCollider || col.isTrigger || col.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (IsAlliedMobCollider(col))
                {
                    continue;
                }

                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    endPoint = hit.point;
                    firstBlockingCollider = col;
                }
            }

            return endPoint;
        }

        private bool IsAlliedMobCollider(Collider2D col)
        {
            return col.GetComponentInParent<MeleeRobotController>() != null ||
                   col.GetComponentInParent<LaserRobotController>() != null ||
                   col.GetComponentInParent<BossController>() != null;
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

        private bool IsEnvironmentCollider(Collider2D col)
        {
            if (col == null || col == _selfCollider || col.isTrigger || col.transform.IsChildOf(transform))
            {
                return false;
            }

            if (IsAlliedMobCollider(col) || IsTargetCollider(col))
            {
                return false;
            }

            return true;
        }

        private bool IsTargetCollider(Collider2D col)
        {
            if (_target != null && (col.transform == _target || col.transform.IsChildOf(_target)))
            {
                return true;
            }

            if (string.IsNullOrEmpty(targetTag))
            {
                return col.GetComponentInParent<IDamageable>() != null;
            }

            return HasMatchingTag(col.transform, targetTag);
        }

        private void ScanForTarget()
        {
            Vector2 origin = transform.position;
            int hits = Physics2D.OverlapCircle(origin, config.loseTargetRange, _targetFilter, _overlapBuffer);

            Transform closest = null;
            float bestSqrDist = float.MaxValue;

            for (int i = 0; i < hits; i++)
            {
                Collider2D col = _overlapBuffer[i];
                if (col == null || col == _selfCollider || col.transform.IsChildOf(transform) || IsAlliedMobCollider(col))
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

        private bool IsTargetInRange(float range)
        {
            if (_target == null || (_targetDamageable != null && !_targetDamageable.IsAlive))
            {
                return false;
            }

            Vector2 delta = (Vector2)_target.position - (Vector2)transform.position;
            return delta.sqrMagnitude <= range * range;
        }

        private Vector2 ComputeDesiredLaserDirection()
        {
            if (!config.aimLaserAtTarget || _target == null)
            {
                return FacingDirection >= 0 ? Vector2.right : Vector2.left;
            }

            Vector2 start = GetEyeFireOrigin();
            Vector2 delta = (Vector2)_target.position - start;
            return delta.sqrMagnitude > 0.001f ? delta.normalized : (FacingDirection >= 0 ? Vector2.right : Vector2.left);
        }

        private void FaceTarget()
        {
            if (_target == null)
            {
                return;
            }

            float dx = _target.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.1f)
            {
                SetFacing(dx >= 0f ? 1 : -1);
            }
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
            TransitionTo(BossState.Dead);
            _rb.linearVelocity = Vector2.zero;
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _selfCollider.enabled = false;

            OnDied?.Invoke();

            if (config.destroyDelayOnDeath > 0f)
            {
                Destroy(gameObject, config.destroyDelayOnDeath);
            }
        }

        public Vector2 GetEyeFireOrigin()
        {
            if (eyeFirePoint != null)
            {
                return eyeFirePoint.position;
            }

            Vector2 offset = config != null ? config.eyeFirePointOffset : new Vector2(0.55f, 0.55f);
            return (Vector2)transform.position + new Vector2(offset.x * FacingDirection, offset.y);
        }

        private Vector2 GetLedgeCheckOrigin(int direction)
        {
            Vector2 offset = config != null ? config.ledgeCheckOffset : new Vector2(0.95f, -0.9f);
            return (Vector2)transform.position + new Vector2(offset.x * direction, offset.y);
        }

        private Vector2 GetWallCheckOrigin(int direction)
        {
            Vector2 offset = config != null ? config.wallCheckOffset : new Vector2(0.9f, 0f);
            return (Vector2)transform.position + new Vector2(offset.x * direction, offset.y);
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

        private void OnDrawGizmosSelected()
        {
            if (config == null)
            {
                return;
            }

            int dir = Application.isPlaying ? FacingDirection : -1;

            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, config.detectionRange);

            Gizmos.color = new Color(1f, 0.65f, 0.1f, 0.6f);
            Gizmos.DrawWireCube(transform.position, config.dashHitboxSize);

            Gizmos.color = Color.red;
            Vector2 eyeOrigin = GetEyeFireOrigin();
            Vector2 beamDir = Application.isPlaying ? _laserDirection : (dir >= 0 ? Vector2.right : Vector2.left);
            Gizmos.DrawLine(eyeOrigin, eyeOrigin + beamDir * config.laserMaxDistance);

            Gizmos.color = Color.cyan;
            Vector2 ledgeStart = GetLedgeCheckOrigin(dir);
            Gizmos.DrawLine(ledgeStart, ledgeStart + Vector2.down * config.ledgeCheckDistance);

            Gizmos.color = Color.blue;
            Vector2 wallStart = GetWallCheckOrigin(dir);
            Gizmos.DrawLine(wallStart, wallStart + Vector2.right * (dir * config.wallCheckDistance));
        }
    }
}
