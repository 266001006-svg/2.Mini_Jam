using System;
using System.Collections.Generic;
using MiniJam.Combat;
using UnityEngine;

namespace MiniJam.Enemies.Spider
{
    public enum SpiderHumanoidState
    {
        Idle,
        Patrol,
        Retreat,
        Windup,
        CastWeb,
        Cooldown,
        Hurt,
        Dead
    }

    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class SpiderHumanoidController : MonoBehaviour, IDamageable
    {
        public const string EnemyTag = "enemy2";

        [Header("Configuration")]
        [SerializeField] private SpiderHumanoidConfig config;

        [Header("Target & Layers")]
        [SerializeField] private Transform targetOverride;
        [SerializeField] private string targetTag = "Player";
        [SerializeField] private LayerMask targetLayer = ~0;
        [SerializeField] private LayerMask obstacleLayer = ~0;

        [Header("Web Projectile")]
        [SerializeField] private WebProjectile webProjectilePrefab;
        [SerializeField] private Transform firePoint;
        [SerializeField] private Sprite webBallSprite;
        [SerializeField] private Sprite webTrapSprite;
        [SerializeField] private Sprite webBreakSprite;

        private const int BufferSize = 16;
        private const int InitialPoolCount = 3;
        private const float TargetScanInterval = 0.25f;

        private Rigidbody2D _rb;
        private Collider2D _selfCollider;
        private ContactFilter2D _targetFilter;
        private ContactFilter2D _groundFilter;

        private readonly Collider2D[] _overlapBuffer = new Collider2D[BufferSize];
        private readonly RaycastHit2D[] _rayBuffer = new RaycastHit2D[BufferSize];
        private readonly Queue<WebProjectile> _projectilePool = new Queue<WebProjectile>();
        private readonly List<WebProjectile> _ownedProjectiles = new List<WebProjectile>();

        private Transform _target;
        private IDamageable _targetDamageable;
        private float _currentHealth;
        private float _stateTimer;
        private float _attackCooldownTimer;
        private float _patrolIdleTimer;
        private float _targetScanTimer;
        private float _desiredHorizontalVelocity;
        private bool _hasRuntimeFallbackConfig;
        private bool _webFiredThisCast;

        public SpiderHumanoidState CurrentState { get; private set; } = SpiderHumanoidState.Idle;
        public int FacingDirection { get; private set; } = -1;
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => config != null ? config.maxHealth : 1f;
        public bool IsAlive => CurrentState != SpiderHumanoidState.Dead && _currentHealth > 0f;
        public float HorizontalSpeed => _rb != null ? Mathf.Abs(_rb.linearVelocity.x) : 0f;
        public SpiderHumanoidConfig Config => config;

        public event Action<SpiderHumanoidState, SpiderHumanoidState> OnStateChanged;
        public event Action<int> OnFacingChanged;
        public event Action OnWindupStarted;
        public event Action<Vector2, Vector2> OnWebCast;
        public event Action<DamageInfo, float, float> OnDamaged;
        public event Action OnDied;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _selfCollider = GetComponent<Collider2D>();
            _rb.freezeRotation = true;

            if (config == null)
            {
                config = ScriptableObject.CreateInstance<SpiderHumanoidConfig>();
                _hasRuntimeFallbackConfig = true;
            }

            _currentHealth = config.maxHealth;
            ConfigureFilters();
            WarmProjectilePool();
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

            TransitionTo(config.enablePatrol ? SpiderHumanoidState.Patrol : SpiderHumanoidState.Idle);
        }

        private void OnDestroy()
        {
            if (_hasRuntimeFallbackConfig && config != null)
            {
                Destroy(config);
            }

            for (int i = 0; i < _ownedProjectiles.Count; i++)
            {
                if (_ownedProjectiles[i] != null && !_ownedProjectiles[i].gameObject.activeInHierarchy)
                {
                    Destroy(_ownedProjectiles[i].gameObject);
                }
            }
        }

        private void Update()
        {
            if (CurrentState == SpiderHumanoidState.Dead)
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
            if (CurrentState == SpiderHumanoidState.Dead)
            {
                return;
            }

            if (CurrentState == SpiderHumanoidState.Hurt)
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
                TransitionTo(SpiderHumanoidState.Hurt);
                float kbScale = 1f - config.hurtKnockbackResistance;
                _rb.linearVelocity = damageInfo.Knockback * kbScale;
            }
        }

        public Vector2 GetFireOrigin()
        {
            if (firePoint != null)
            {
                return firePoint.position;
            }

            Vector2 offset = config != null ? config.firePointOffset : new Vector2(0.68f, 0.22f);
            return (Vector2)transform.position + new Vector2(offset.x * FacingDirection, offset.y);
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
                layerMask = obstacleLayer,
                useTriggers = false
            };
        }

        private void WarmProjectilePool()
        {
            for (int i = 0; i < InitialPoolCount; i++)
            {
                WebProjectile proj = CreateProjectileInstance();
                proj.gameObject.SetActive(false);
                _projectilePool.Enqueue(proj);
            }
        }

        private WebProjectile CreateProjectileInstance()
        {
            WebProjectile proj;
            if (webProjectilePrefab != null)
            {
                proj = Instantiate(webProjectilePrefab);
            }
            else
            {
                GameObject go = new GameObject("WebProjectile_Runtime");
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 10;
                CircleCollider2D col = go.AddComponent<CircleCollider2D>();
                col.radius = 0.28f;
                col.isTrigger = true;
                proj = go.AddComponent<WebProjectile>();
            }

            _ownedProjectiles.Add(proj);
            return proj;
        }

        private void ReturnProjectileToPool(WebProjectile proj)
        {
            if (proj == null)
            {
                return;
            }

            if (this == null || !gameObject)
            {
                Destroy(proj.gameObject);
                return;
            }

            _projectilePool.Enqueue(proj);
        }

        private void UpdateStateMachine(float dt)
        {
            switch (CurrentState)
            {
                case SpiderHumanoidState.Idle:
                    UpdateIdle(dt);
                    break;
                case SpiderHumanoidState.Patrol:
                    UpdatePatrol();
                    break;
                case SpiderHumanoidState.Retreat:
                    UpdateRetreat();
                    break;
                case SpiderHumanoidState.Windup:
                    UpdateWindup(dt);
                    break;
                case SpiderHumanoidState.CastWeb:
                    UpdateCastWeb(dt);
                    break;
                case SpiderHumanoidState.Cooldown:
                    UpdateCooldown(dt);
                    break;
                case SpiderHumanoidState.Hurt:
                    UpdateHurt(dt);
                    break;
            }
        }

        private void UpdateIdle(float dt)
        {
            _desiredHorizontalVelocity = 0f;

            if (TryReactToTarget())
            {
                return;
            }

            if (!config.enablePatrol)
            {
                return;
            }

            _patrolIdleTimer -= dt;
            if (_patrolIdleTimer <= 0f)
            {
                SetFacing(-FacingDirection);
                TransitionTo(SpiderHumanoidState.Patrol);
            }
        }

        private void UpdatePatrol()
        {
            if (TryReactToTarget())
            {
                return;
            }

            bool blockedByWall = HasWallAhead(FacingDirection);
            bool atLedge = config.stopAtLedges && !HasGroundAhead(FacingDirection);

            if (blockedByWall || atLedge)
            {
                _desiredHorizontalVelocity = 0f;
                if (config.patrolTurnIdleDuration > 0f)
                {
                    TransitionTo(SpiderHumanoidState.Idle);
                }
                else
                {
                    SetFacing(-FacingDirection);
                }
                return;
            }

            _desiredHorizontalVelocity = FacingDirection * config.patrolSpeed;
        }

        private void UpdateRetreat()
        {
            if (!IsTargetInRange(config.loseTargetRange))
            {
                TransitionTo(config.enablePatrol ? SpiderHumanoidState.Patrol : SpiderHumanoidState.Idle);
                return;
            }

            float dx = _target.position.x - transform.position.x;
            float absX = Mathf.Abs(dx);

            if (_attackCooldownTimer <= 0f)
            {
                FaceTarget();
                TransitionTo(SpiderHumanoidState.Windup);
                return;
            }

            if (absX >= config.preferredMinDistance)
            {
                FaceTarget();
                TransitionTo(SpiderHumanoidState.Cooldown);
                return;
            }

            int awayDir = dx >= 0f ? -1 : 1;
            SetFacing(awayDir);

            bool blocked = HasWallAhead(awayDir) || (config.stopAtLedges && !HasGroundAhead(awayDir));
            if (blocked)
            {
                _desiredHorizontalVelocity = 0f;
                FaceTarget();
                TransitionTo(SpiderHumanoidState.Cooldown);
                return;
            }

            _desiredHorizontalVelocity = awayDir * config.retreatSpeed;
        }

        private void UpdateWindup(float dt)
        {
            _desiredHorizontalVelocity = 0f;
            FaceTarget();
            _stateTimer -= dt;

            if (_stateTimer <= 0f)
            {
                TransitionTo(SpiderHumanoidState.CastWeb);
            }
        }

        private void UpdateCastWeb(float dt)
        {
            _desiredHorizontalVelocity = 0f;

            if (!_webFiredThisCast)
            {
                _webFiredThisCast = true;
                FireWebProjectile();
            }

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                TransitionTo(SpiderHumanoidState.Cooldown);
            }
        }

        private void UpdateCooldown(float dt)
        {
            _desiredHorizontalVelocity = 0f;
            _stateTimer -= dt;

            if (IsTargetInRange(config.preferredMinDistance * 0.85f) && _attackCooldownTimer > 0.35f)
            {
                TransitionTo(SpiderHumanoidState.Retreat);
                return;
            }

            if (IsTargetInRange(config.loseTargetRange))
            {
                FaceTarget();
            }

            if (_stateTimer <= 0f)
            {
                if (IsTargetInRange(config.detectionRange))
                {
                    FaceTarget();
                    TransitionTo(SpiderHumanoidState.Windup);
                }
                else
                {
                    TransitionTo(config.enablePatrol ? SpiderHumanoidState.Patrol : SpiderHumanoidState.Idle);
                }
            }
        }

        private void UpdateHurt(float dt)
        {
            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                TransitionTo(SpiderHumanoidState.Cooldown);
            }
        }

        private bool TryReactToTarget()
        {
            if (!IsTargetInRange(config.detectionRange))
            {
                return false;
            }

            FaceTarget();

            if (_attackCooldownTimer <= 0f)
            {
                TransitionTo(SpiderHumanoidState.Windup);
                return true;
            }

            float absX = Mathf.Abs(_target.position.x - transform.position.x);
            if (absX < config.preferredMinDistance)
            {
                TransitionTo(SpiderHumanoidState.Retreat);
                return true;
            }

            return false;
        }

        private void TransitionTo(SpiderHumanoidState nextState)
        {
            SpiderHumanoidState previous = CurrentState;
            CurrentState = nextState;

            switch (nextState)
            {
                case SpiderHumanoidState.Idle:
                    _desiredHorizontalVelocity = 0f;
                    _patrolIdleTimer = config.patrolTurnIdleDuration;
                    break;
                case SpiderHumanoidState.Patrol:
                    break;
                case SpiderHumanoidState.Retreat:
                    break;
                case SpiderHumanoidState.Windup:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.windupDuration;
                    OnWindupStarted?.Invoke();
                    break;
                case SpiderHumanoidState.CastWeb:
                    _desiredHorizontalVelocity = 0f;
                    _webFiredThisCast = false;
                    _stateTimer = config.castDuration;
                    _attackCooldownTimer = config.attackCooldown;
                    break;
                case SpiderHumanoidState.Cooldown:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = Mathf.Max(0.25f, _attackCooldownTimer);
                    break;
                case SpiderHumanoidState.Hurt:
                    _desiredHorizontalVelocity = 0f;
                    _stateTimer = config.hurtStunDuration;
                    break;
                case SpiderHumanoidState.Dead:
                    _desiredHorizontalVelocity = 0f;
                    break;
            }

            if (previous != nextState)
            {
                OnStateChanged?.Invoke(previous, nextState);
            }
        }

        private void FireWebProjectile()
        {
            Vector2 origin = GetFireOrigin();
            Vector2 dir = ComputeAimDirection(origin);

            WebProjectile proj = _projectilePool.Count > 0 ? _projectilePool.Dequeue() : CreateProjectileInstance();
            proj.Launch(
                origin,
                dir,
                config.webSpeed,
                config.webDamage,
                config.webSnareDuration,
                config.webMaxLifetime,
                gameObject,
                targetTag,
                obstacleLayer,
                webBallSprite,
                webTrapSprite,
                webBreakSprite,
                ReturnProjectileToPool);

            OnWebCast?.Invoke(origin, dir);
        }

        private Vector2 ComputeAimDirection(Vector2 origin)
        {
            if (config.aimAtTarget && _target != null)
            {
                Vector2 delta = (Vector2)_target.position - origin;
                if (delta.sqrMagnitude > 0.01f)
                {
                    return delta.normalized;
                }
            }

            return FacingDirection >= 0 ? Vector2.right : Vector2.left;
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

        private bool IsTargetInRange(float range)
        {
            if (_target == null || (_targetDamageable != null && !_targetDamageable.IsAlive))
            {
                return false;
            }

            Vector2 delta = (Vector2)_target.position - (Vector2)transform.position;
            return delta.sqrMagnitude <= range * range;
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
            return col.GetComponentInParent<SpiderHumanoidController>() != null ||
                   col.GetComponentInParent<SpiderController>() != null;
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
            TransitionTo(SpiderHumanoidState.Dead);
            _rb.linearVelocity = Vector2.zero;
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _selfCollider.enabled = false;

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

            Gizmos.color = new Color(0.95f, 0.85f, 0.25f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, config.detectionRange);

            Gizmos.color = new Color(0.85f, 0.95f, 1f, 0.8f);
            Gizmos.DrawWireSphere(GetFireOrigin(), 0.18f);
        }
    }
}
