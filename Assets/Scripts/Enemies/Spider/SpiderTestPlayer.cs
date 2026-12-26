using MiniJam.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniJam.Enemies.Spider
{
    /// <summary>
    /// Lightweight playable test target placed in the Spider Test Arena.
    /// Supports A/D movement, Space jump, and F / Left Click attack to test enemy2 hit & death animations.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class SpiderTestPlayer : MonoBehaviour, IDamageable, IImmobilizable
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 6.0f;
        [SerializeField] private float jumpVelocity = 9.5f;

        [Header("Combat Test")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float testAttackDamage = 25f;
        [SerializeField] private float testAttackRadius = 2.6f;

        [Header("Feedback")]
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private Color normalColor = new Color(0.24f, 0.62f, 0.92f, 1f);
        [SerializeField] private Color webbedColor = new Color(0.75f, 0.88f, 0.96f, 1f);
        [SerializeField] private Color hurtColor = new Color(0.96f, 0.35f, 0.35f, 1f);

        private readonly Collider2D[] _hitBuffer = new Collider2D[16];
        private Rigidbody2D _rb;
        private float _currentHealth;
        private float _moveInput;
        private bool _jumpRequested;
        private float _immobilizeTimer;
        private float _hurtFlashTimer;

        public bool IsAlive => _currentHealth > 0f;
        public bool IsImmobilized => _immobilizeTimer > 0f;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.freezeRotation = true;
            _currentHealth = maxHealth;

            if (bodyRenderer == null)
            {
                bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            ApplyVisualColor();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_immobilizeTimer > 0f)
            {
                _immobilizeTimer -= dt;
                if (_immobilizeTimer <= 0f)
                {
                    ApplyVisualColor();
                }
            }

            if (_hurtFlashTimer > 0f)
            {
                _hurtFlashTimer -= dt;
                if (_hurtFlashTimer <= 0f)
                {
                    ApplyVisualColor();
                }
            }

            ReadInput();
        }

        private void FixedUpdate()
        {
            if (IsImmobilized)
            {
                _rb.linearVelocity = Vector2.zero;
                _jumpRequested = false;
                return;
            }

            float vy = _rb.linearVelocity.y;
            if (_jumpRequested && Mathf.Abs(vy) < 0.08f)
            {
                vy = jumpVelocity;
            }
            _jumpRequested = false;

            _rb.linearVelocity = new Vector2(_moveInput * moveSpeed, vy);
        }

        public void ApplyImmobilize(float duration, GameObject source)
        {
            _immobilizeTimer = Mathf.Max(_immobilizeTimer, duration);
            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
            }
            ApplyVisualColor();
        }

        public void Damage(DamageInfo damageInfo)
        {
            if (!IsAlive || damageInfo.Amount <= 0f)
            {
                return;
            }

            _currentHealth = Mathf.Max(0f, _currentHealth - damageInfo.Amount);
            _hurtFlashTimer = 0.16f;
            if (bodyRenderer != null)
            {
                bodyRenderer.color = hurtColor;
            }

            // Auto-heal in the test arena so playtesting never stalls.
            if (_currentHealth <= 0f)
            {
                _currentHealth = maxHealth;
            }
        }

        private void ReadInput()
        {
            _moveInput = 0f;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) _moveInput -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) _moveInput += 1f;
                if (kb.spaceKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) _jumpRequested = true;
                if (kb.fKey.wasPressedThisFrame || kb.kKey.wasPressedThisFrame) PerformTestAttack();
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                PerformTestAttack();
            }
        }

        private void PerformTestAttack()
        {
            ContactFilter2D filter = new ContactFilter2D { useTriggers = true, useLayerMask = false };
            int count = Physics2D.OverlapCircle(transform.position, testAttackRadius, filter, _hitBuffer);
            for (int i = 0; i < count; i++)
            {
                Collider2D col = _hitBuffer[i];
                if (col == null || col.transform.IsChildOf(transform))
                {
                    continue;
                }

                IDamageable damageable = col.GetComponentInParent<IDamageable>();
                if (damageable == null || ReferenceEquals(damageable, this) || !damageable.IsAlive)
                {
                    continue;
                }

                float dirX = col.transform.position.x >= transform.position.x ? 1f : -1f;
                DamageInfo info = new DamageInfo(testAttackDamage, new Vector2(dirX * 4f, 1.5f), col.transform.position, gameObject);
                damageable.Damage(info);
            }
        }

        private void ApplyVisualColor()
        {
            if (bodyRenderer == null)
            {
                return;
            }

            if (_hurtFlashTimer > 0f)
            {
                bodyRenderer.color = hurtColor;
            }
            else if (IsImmobilized)
            {
                bodyRenderer.color = webbedColor;
            }
            else
            {
                bodyRenderer.color = normalColor;
            }
        }
    }
}
