using System;
using MiniJam.Combat;
using UnityEngine;

namespace MiniJam.Enemies.Robot
{
    public enum LaserRobotState
    {
        Idle,
        Telegraph,
        Firing,
        Cooldown,
        Hurt,
        Dead
    }

    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class LaserRobotController : MonoBehaviour, IDamageable
    {
        [Header("Configuration")]
        [SerializeField] private LaserRobotConfig config;

        [Header("Target & Ally")]
        [SerializeField] private Transform targetOverride;
        [SerializeField] private Transform frontAlly;
        [SerializeField] private string targetTag = "Player";
        [SerializeField] private LayerMask targetLayer = ~0;
        [SerializeField] private LayerMask obstacleLayer = ~0;

        [Header("Optional Art / Rig Hooks")]
        [Tooltip("Optional child transform marking the laser emitter lens. If empty, config.firePointOffset is used.")]
        [SerializeField] private Transform firePoint;

        private const int BufferSize = 16;
        private const float TargetScanInterval = 0.25f;

        private Rigidbody2D _rb;
        private Collider2D _selfCollider;
        private ContactFilter2D _targetFilter;
        private ContactFilter2D _rayFilter;
        private ContactFilter2D _groundFilter;

        private readonly Collider2D[] _overlapBuffer = new Collider2D[BufferSize];
        private readonly RaycastHit2D[] _rayBuffer = new RaycastHit2D[BufferSize];

        private Transform _target;
        private IDamageable _targetDamageable;
        private float _currentHealth;
        private float _stateTimer;
        private float _shotIntervalTimer;
        private float _patrolIdleTimer;
        private float _targetScanTimer;
        private float _desiredHorizontalVelocity;
        private int _shotsRemaining;
        private int _shotsFiredInBurst;
        private Vector2 _aimDirection = Vector2.left;
        private bool _hasRuntimeFallbackConfig;

        public LaserRobotState CurrentState { get; private set; } = LaserRobotState.Idle;
        public int FacingDirection { get; private set; } = -1;
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => config != null ? config.maxHealth : 1f;
        public bool IsAlive => CurrentState != LaserRobotState.Dead && _currentHealth > 0f;
        public float HorizontalSpeed => _rb != null ? Mathf.Abs(_rb.linearVelocity.x) : 0f;
        public LaserRobotConfig Config => config;

        public Vector2 CurrentBeamStart { get; private set; }
        public Vector2 CurrentBeamEnd { get; private set; }
        public bool LastShotWasCritical { get; private set; }
        public bool IsTelegraphActive => CurrentState == LaserRobotState.Telegraph || CurrentState == LaserRobotState.Firing;
        public bool IsAimLocked { get; private set; }
        public float TelegraphProgress => config != null && config.telegraphDuration > 0f && CurrentState == LaserRobotState.Telegraph
            ? Mathf.Clamp01(1f - (_stateTimer / config.telegraphDuration))
            : (CurrentState == LaserRobotState.Firing ? 1f : 0f);

        public event Action<LaserRobotState, LaserRobotState> OnStateChanged;
        public event Action<int> OnFacingChanged;
        public event Action<Vector2, Vector2, int> OnLaserFired;
        public event Action<GameObject, DamageInfo> OnLaserHitTarget;
        public event Action<DamageInfo, float, float> OnDamaged;
        public event Action OnDied;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _selfCollider = GetComponent<Collider2D>();
            _rb.freezeRotation = true;

            if (config == null)
            {
                config = ScriptableObject.CreateInstance<LaserRobotConfig>();
                _hasRuntimeFallbackConfig = true;
                Debug.LogWarning($"[{name}] LaserRobotConfig is not assigned. Using temporary runtime defaults.", this);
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

            TransitionTo(LaserRobotState.Idle);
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
            if (CurrentState == LaserRobotState.Dead)
            {
                return;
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
            if (CurrentState == LaserRobotState.Dead)
            {
                return;
            }

            if (CurrentState == LaserRobotState.Hurt)
            {
                float dampedX = Mathf.MoveTowards(_rb.linearVelocity.x, 0f, 18f * Time.fixedDeltaTime);
                _rb.linearVelocity = new Vector2(dampedX, _rb.linearVelocity.y);
            }
            else
            {
                _rb.linearVelocity = new Vector2(_desiredHorizontalVelocity, _rb.linearVelocity.y);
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
                TransitionTo(LaserRobotState.Hurt);
                float kbScale = 1f - config.hurtKnockbackResistance;
                _rb.linearVelocity = damageInfo.Knockback * kbScale;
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
                case LaserRobotState.Idle:
                    UpdateIdle(dt);
                    break;
                case LaserRobotState.Telegraph:
                    UpdateTelegraph(dt);
                    break;
                case LaserRobotState.Firing:
                    UpdateFiring(dt);
                    break;
                case LaserRobotState.Cooldown:
                    UpdateCooldown(dt);
                    break;
                case LaserRobotState.Hurt:
                    UpdateHurt(dt);
                    break;
            }
        }

        private void UpdateIdle(float dt)
        {
            if (config.followAlly && frontAlly != null)
            {
                UpdateAllyPositioning();
            }
            else
            {
                UpdatePatrolMovement(dt);
            }

            if (!IsTargetInRange(config.detectionRange))
            {
                return;
            }

            FaceTarget();
            _aimDirection = ComputeDesiredAimDirection();
            TransitionTo(LaserRobotState.Telegraph);
        }

        private void UpdateTelegraph(float dt)
        {
            _desiredHorizontalVelocity = 0f;

            if (!IsTargetInRange(config.loseTargetRange))
            {
                TransitionTo(LaserRobotState.Idle);
                return;
            }

            _stateTimer -= dt;
            IsAimLocked = _stateTimer <= config.lockOnTimeBeforeFire;

            if (!IsAimLocked)
            {
                FaceTarget();
                Vector2 desiredDir = ComputeDesiredAimDirection();
                _aimDirection = Vector2.Lerp(_aimDirection, desiredDir, config.aimTrackSpeed * dt).normalized;
            }

            UpdateBeamPreview();

            if (_stateTimer <= 0f)
            {
                TransitionTo(LaserRobotState.Firing);
            }
        }

        private void UpdateFiring(float dt)
        {
            _desiredHorizontalVelocity = 0f;

            if (config.reAimBetweenShots && _target != null)
            {
                FaceTarget();
                _aimDirection = ComputeDesiredAimDirection();
            }

            UpdateBeamPreview();

            _shotIntervalTimer -= dt;
            if (_shotIntervalTimer > 0f)
            {
                return;
            }

            FireSingleLaser();
            _shotsRemaining--;
            _shotsFiredInBurst++;

            if (_shotsRemaining <= 0)
            {
                TransitionTo(LaserRobotState.Cooldown);
            }
            else
            {
                _shotIntervalTimer = config.shotInterval;
            }
        }

        private void UpdateCooldown(float dt)
        {
            if (config.followAlly && frontAlly != null)
            {
                UpdateAllyPositioning();
            }
            else
            {
                UpdatePatrolMovement(dt);
            }

            _stateTimer -= dt;

            if (_stateTimer <= 0f)
            {
                TransitionTo(LaserRobotState.Idle);
            }
        }

        private void UpdateHurt(float dt)
        {
            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                TransitionTo(LaserRobotState.Cooldown);
            }
        }

        private void TransitionTo(LaserRobotState nextState)
        {
            LaserRobotState previous = CurrentState;
            CurrentState = nextState;

            switch (nextState)
            {
                case LaserRobotState.Idle:
                    IsAimLocked = false;
                    break;
                case LaserRobotState.Telegraph:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.telegraphDuration;
                    IsAimLocked = false;
                    UpdateBeamPreview();
                    break;
                case LaserRobotState.Firing:
                    _desiredHorizontalVelocity = 0f;
                    IsAimLocked = !config.reAimBetweenShots;
                    _shotsRemaining = Mathf.Max(1, config.shotCount);
                    _shotsFiredInBurst = 0;
                    _shotIntervalTimer = 0f;
                    break;
                case LaserRobotState.Cooldown:
                    IsAimLocked = false;
                    _stateTimer = config.attackCooldown;
                    break;
                case LaserRobotState.Hurt:
                    _desiredHorizontalVelocity = 0f;
                    IsAimLocked = false;
                    _stateTimer = config.hurtStunDuration;
                    break;
                case LaserRobotState.Dead:
                    _desiredHorizontalVelocity = 0f;
                    IsAimLocked = false;
                    break;
            }

            if (previous != nextState)
            {
                OnStateChanged?.Invoke(previous, nextState);
            }
        }

        private void UpdatePatrolMovement(float dt)
        {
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

            bool blockedByWall = HasWallAhead(FacingDirection);
            bool atLedge = config.stopAtLedges && !HasGroundAhead(FacingDirection);

            if (blockedByWall || atLedge)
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

            if (IsAlliedRobotCollider(col) || IsTargetCollider(col))
            {
                return false;
            }

            return true;
        }

        private void UpdateAllyPositioning()
        {
            if (!config.followAlly || frontAlly == null)
            {
                _desiredHorizontalVelocity = 0f;
                return;
            }

            int behindDir = _target != null
                ? (frontAlly.position.x >= _target.position.x ? 1 : -1)
                : 1;

            float desiredX = frontAlly.position.x + behindDir * config.distanceBehindAlly;
            float deltaX = desiredX - transform.position.x;

            if (Mathf.Abs(deltaX) > 0.35f)
            {
                _desiredHorizontalVelocity = Mathf.Sign(deltaX) * config.allyFollowSpeed;
                SetFacing(deltaX >= 0f ? 1 : -1);
            }
            else
            {
                _desiredHorizontalVelocity = 0f;
                if (_target != null)
                {
                    FaceTarget();
                }
            }
        }

        public void RefreshBeamPreview()
        {
            if (IsTelegraphActive)
            {
                UpdateBeamPreview();
            }
        }

        private void UpdateBeamPreview()
        {
            Vector2 start = GetFireOrigin();
            CurrentBeamStart = start;
            CurrentBeamEnd = CastLaser(start, _aimDirection, out _);
        }

        private void FireSingleLaser()
        {
            Vector2 start = GetFireOrigin();
            Vector2 end = CastLaser(start, _aimDirection, out Collider2D hitCollider);
            bool isCritical = config.critChance > 0f && UnityEngine.Random.value < config.critChance;
            LastShotWasCritical = isCritical;

            CurrentBeamStart = start;
            CurrentBeamEnd = end;

            if (hitCollider != null && IsTargetCollider(hitCollider))
            {
                IDamageable damageable = hitCollider.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable.IsAlive)
                {
                    float dirX = _aimDirection.x >= 0f ? 1f : -1f;
                    Vector2 kb = new Vector2(config.laserKnockback.x * dirX, config.laserKnockback.y);
                    float finalDamage = isCritical ? config.critLaserDamage : config.laserDamage;
                    DamageInfo info = new DamageInfo(finalDamage, kb, end, gameObject, isCritical);
                    damageable.Damage(info);
                    OnLaserHitTarget?.Invoke(hitCollider.gameObject, info);
                }
            }

            OnLaserFired?.Invoke(start, end, _shotsFiredInBurst + 1);
        }

        // Ignore self and allied robots so the backline laser can fire cleanly past the melee robot in front.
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

                if (IsAlliedRobotCollider(col))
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

        private bool IsAlliedRobotCollider(Collider2D col)
        {
            if (frontAlly != null && (col.transform == frontAlly || col.transform.IsChildOf(frontAlly)))
            {
                return true;
            }

            return col.GetComponentInParent<MeleeRobotController>() != null ||
                   col.GetComponentInParent<LaserRobotController>() != null;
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

            Transform current = col.transform;
            while (current != null)
            {
                if (current.CompareTag(targetTag))
                {
                    return true;
                }

                current = current.parent;
            }

            return false;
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
                if (col == null || col == _selfCollider || col.transform.IsChildOf(transform) || IsAlliedRobotCollider(col))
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

        private Vector2 ComputeDesiredAimDirection()
        {
            if (!config.aimAtTarget || _target == null)
            {
                return FacingDirection >= 0 ? Vector2.right : Vector2.left;
            }

            Vector2 start = GetFireOrigin();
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
            TransitionTo(LaserRobotState.Dead);
            _rb.linearVelocity = Vector2.zero;
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _selfCollider.enabled = false;

            OnDied?.Invoke();

            if (config.destroyDelayOnDeath > 0f)
            {
                Destroy(gameObject, config.destroyDelayOnDeath);
            }
        }

        public Vector2 GetFireOrigin()
        {
            if (firePoint != null)
            {
                return firePoint.position;
            }

            Vector2 offset = config != null ? config.firePointOffset : new Vector2(0.55f, 0.25f);
            return (Vector2)transform.position + new Vector2(offset.x * FacingDirection, offset.y);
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

            Gizmos.color = new Color(1f, 0.35f, 0.35f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, config.detectionRange);

            Gizmos.color = Color.red;
            Vector2 origin = GetFireOrigin();
            Vector2 dir = Application.isPlaying ? _aimDirection : (FacingDirection >= 0 ? Vector2.right : Vector2.left);
            Gizmos.DrawLine(origin, origin + dir * config.laserMaxDistance);
        }
    }
}
