using System;
using MiniJam.Combat;
using UnityEngine;

namespace MiniJam.Enemies.Spider
{
    /// <summary>
    /// Ranged web projectile fired by SpiderHumanoid. Tagged "damage".
    /// On hitting the player/target, deals damage, immobilizes them for 2 seconds,
    /// and alerts nearby spiders via WebCombatEvents.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class WebProjectile : MonoBehaviour
    {
        public const string DamageTag = "damage";
        private const float BreakFxDuration = 0.2f;

        [Header("Visuals")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite ballSprite;
        [SerializeField] private Sprite trapSprite;
        [SerializeField] private Sprite breakSprite;
        [SerializeField] private float spinSpeed = 360f;

        private Rigidbody2D _rb;
        private CircleCollider2D _collider;
        private GameObject _owner;
        private string _targetTag = "Player";
        private LayerMask _obstacleLayer = ~0;
        private float _damage;
        private float _snareDuration = 2f;
        private float _lifetimeTimer;
        private float _breakFxTimer;
        private bool _hasImpacted;
        private Action<WebProjectile> _returnToPool;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _collider = GetComponent<CircleCollider2D>();
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.gravityScale = 0f;
            _rb.freezeRotation = false;
            _collider.isTrigger = true;

            TryApplyDamageTag();
        }

        public void Launch(
            Vector2 origin,
            Vector2 direction,
            float speed,
            float damage,
            float snareDuration,
            float maxLifetime,
            GameObject owner,
            string targetTag,
            LayerMask obstacleLayer,
            Sprite overrideBallSprite,
            Sprite overrideTrapSprite,
            Sprite overrideBreakSprite,
            Action<WebProjectile> returnToPoolCallback)
        {
            _owner = owner;
            _targetTag = targetTag;
            _obstacleLayer = obstacleLayer;
            _damage = damage;
            _snareDuration = snareDuration;
            _lifetimeTimer = maxLifetime;
            _breakFxTimer = 0f;
            _hasImpacted = false;
            _returnToPool = returnToPoolCallback;

            if (overrideBallSprite != null) ballSprite = overrideBallSprite;
            if (overrideTrapSprite != null) trapSprite = overrideTrapSprite;
            if (overrideBreakSprite != null) breakSprite = overrideBreakSprite;

            TryApplyDamageTag();

            transform.position = new Vector3(origin.x, origin.y, 0f);
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            if (spriteRenderer != null)
            {
                spriteRenderer.sprite = ballSprite;
                spriteRenderer.color = Color.white;
                spriteRenderer.enabled = true;
            }

            _collider.enabled = true;
            gameObject.SetActive(true);

            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            _rb.linearVelocity = dir * speed;
        }

        private void Update()
        {
            if (_hasImpacted)
            {
                _breakFxTimer -= Time.deltaTime;
                if (spriteRenderer != null)
                {
                    Color c = Color.white;
                    c.a = Mathf.Clamp01(_breakFxTimer / BreakFxDuration);
                    spriteRenderer.color = c;
                }

                if (_breakFxTimer <= 0f)
                {
                    FinishProjectile();
                }
                return;
            }

            if (spriteRenderer != null && spinSpeed != 0f)
            {
                spriteRenderer.transform.Rotate(0f, 0f, -spinSpeed * Time.deltaTime);
            }

            _lifetimeTimer -= Time.deltaTime;
            if (_lifetimeTimer <= 0f)
            {
                FinishProjectile();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_hasImpacted || other == null)
            {
                return;
            }

            if (_owner != null && (other.gameObject == _owner || other.transform.IsChildOf(_owner.transform)))
            {
                return;
            }

            if (other.GetComponentInParent<SpiderHumanoidController>() != null ||
                other.GetComponentInParent<SpiderController>() != null)
            {
                return;
            }

            if (IsTargetCollider(other))
            {
                HitTarget(other);
                return;
            }

            if (!other.isTrigger && ((_obstacleLayer.value & (1 << other.gameObject.layer)) != 0))
            {
                PlayBreakAndStop();
            }
        }

        private void HitTarget(Collider2D targetCollider)
        {
            _hasImpacted = true;
            _rb.linearVelocity = Vector2.zero;
            _collider.enabled = false;

            Transform targetRoot = targetCollider.attachedRigidbody != null
                ? targetCollider.attachedRigidbody.transform
                : targetCollider.transform;

            IDamageable damageable = targetCollider.GetComponentInParent<IDamageable>();
            if (damageable != null && damageable.IsAlive && _damage > 0f)
            {
                DamageInfo info = new DamageInfo(_damage, Vector2.zero, transform.position, gameObject, false);
                damageable.Damage(info);
            }

            WebSnareEffect.ApplyTo(targetRoot.gameObject, _snareDuration, trapSprite, breakSprite, _owner);
            WebCombatEvents.RaiseTargetWebbed(targetRoot, _snareDuration);

            FinishProjectile();
        }

        private void PlayBreakAndStop()
        {
            _hasImpacted = true;
            _rb.linearVelocity = Vector2.zero;
            _collider.enabled = false;

            if (spriteRenderer != null && breakSprite != null)
            {
                spriteRenderer.sprite = breakSprite;
                spriteRenderer.transform.localRotation = Quaternion.identity;
                spriteRenderer.color = Color.white;
                _breakFxTimer = BreakFxDuration;
            }
            else
            {
                FinishProjectile();
            }
        }

        private void FinishProjectile()
        {
            _rb.linearVelocity = Vector2.zero;
            _collider.enabled = false;

            if (_returnToPool != null)
            {
                gameObject.SetActive(false);
                _returnToPool.Invoke(this);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private bool IsTargetCollider(Collider2D col)
        {
            if (string.IsNullOrEmpty(_targetTag))
            {
                return col.GetComponentInParent<IDamageable>() != null;
            }

            Transform current = col.transform;
            while (current != null)
            {
                if (current.CompareTag(_targetTag))
                {
                    return true;
                }

                current = current.parent;
            }

            return false;
        }

        private void TryApplyDamageTag()
        {
            try
            {
                if (!CompareTag(DamageTag))
                {
                    tag = DamageTag;
                }
            }
            catch (UnityException)
            {
                // Tag may not be registered yet before Editor setup runs.
            }
        }
    }
}
