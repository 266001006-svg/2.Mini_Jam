using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniJam.Parkour
{
    public interface IDamageDealer
    {
        int Damage { get; }
    }

    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerHealth : MonoBehaviour
    {
        private static readonly string[] DamageMemberNames =
        {
            "damage",
            "Damage",
            "damageAmount",
            "DamageAmount",
            "punchDamage",
            "PunchDamage",
            "laserDamage",
            "LaserDamage",
            "attackDamage",
            "AttackDamage"
        };

        [Header("Health")]
        [SerializeField] private int maxHealth = 100;
        [SerializeField] private float invulnerabilityDuration = 0.6f;

        [Header("Damage Tag Integration")]
        [SerializeField] private string damageTag = "Damage";
        [SerializeField] private string enemyTag = "Enemy";
        [SerializeField] private string bossTag = "boss";
        [SerializeField] private int defaultDamageTagAmount = 10;
        [SerializeField] private int defaultEnemyDamage = 10;
        [SerializeField] private int defaultBossDamage = 20;
        [SerializeField] private Vector2 contactKnockback = new Vector2(7f, 4f);

        [Header("Respawn & Fall Safety")]
        [SerializeField] private float fallKillY = -12f;
        [SerializeField] private float respawnDelay = 0.65f;
        [SerializeField] private bool allowQuickRestartKey = true;

        [Header("Hit Feedback")]
        [SerializeField] private SpriteRenderer visualRenderer;
        [SerializeField] private Color damageFlashColor = new Color(1f, 0.25f, 0.25f, 1f);

        private Rigidbody2D rb;
        private PlayerParkourController controller;
        private Vector3 spawnPosition;
        private Color baseColor = Color.white;
        private float invulnerabilityTimer;
        private bool isDead;
        private Coroutine flashCoroutine;

        public int MaxHealth => maxHealth;
        public int CurrentHealth { get; private set; }
        public bool IsDead => isDead;
        public bool IsInvulnerable => invulnerabilityTimer > 0f;

        public event Action<int, int> OnHealthChanged;
        public event Action<int> OnDamaged;
        public event Action OnDied;
        public event Action OnRespawned;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            controller = GetComponent<PlayerParkourController>();
            spawnPosition = transform.position;

            if (visualRenderer == null)
            {
                visualRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (visualRenderer != null)
            {
                baseColor = visualRenderer.color;
            }

            CurrentHealth = maxHealth;
        }

        private void Start()
        {
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        private void Update()
        {
            if (invulnerabilityTimer > 0f)
            {
                invulnerabilityTimer -= Time.deltaTime;
            }

            if (allowQuickRestartKey && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                RespawnNow();
                return;
            }

            if (!isDead && transform.position.y < fallKillY)
            {
                RespawnNow();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryHandleDamageCollider(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryHandleDamageCollider(other);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            TryHandleDamageCollider(collision.collider);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            TryHandleDamageCollider(collision.collider);
        }

        private void TryHandleDamageCollider(Collider2D other)
        {
            if (other == null || isDead || IsInvulnerable)
            {
                return;
            }

            GameObject source = FindTaggedDamageSource(other.transform, out int fallbackDamage);
            if (source == null)
            {
                return;
            }

            int amount = ExtractDamageAmount(other.gameObject, source, fallbackDamage);
            float dirX = transform.position.x >= source.transform.position.x ? 1f : -1f;
            Vector2 kb = new Vector2(dirX * contactKnockback.x, contactKnockback.y);

            TakeDamage(amount, kb);
        }

        private GameObject FindTaggedDamageSource(Transform hitTransform, out int fallbackDamage)
        {
            Transform current = hitTransform;
            while (current != null)
            {
                string t = current.tag;
                if (MatchesTag(t, damageTag))
                {
                    fallbackDamage = defaultDamageTagAmount;
                    return current.gameObject;
                }

                if (MatchesTag(t, bossTag))
                {
                    fallbackDamage = defaultBossDamage;
                    return current.gameObject;
                }

                if (MatchesTag(t, enemyTag))
                {
                    fallbackDamage = defaultEnemyDamage;
                    return current.gameObject;
                }

                current = current.parent;
            }

            fallbackDamage = 0;
            return null;
        }

        private static bool MatchesTag(string actualTag, string expectedTag)
        {
            if (string.IsNullOrEmpty(actualTag) || string.IsNullOrEmpty(expectedTag))
            {
                return false;
            }

            return string.Equals(actualTag, expectedTag, StringComparison.OrdinalIgnoreCase);
        }

        private static int ExtractDamageAmount(GameObject hitObject, GameObject taggedSource, int fallback)
        {
            if (TryReadDamageFromObject(hitObject, out int fromHit))
            {
                return fromHit;
            }

            if (taggedSource != hitObject && TryReadDamageFromObject(taggedSource, out int fromSource))
            {
                return fromSource;
            }

            if (taggedSource.transform.parent != null && TryReadDamageFromObject(taggedSource.transform.parent.gameObject, out int fromParent))
            {
                return fromParent;
            }

            return fallback;
        }

        private static bool TryReadDamageFromObject(GameObject go, out int value)
        {
            if (go == null)
            {
                value = 0;
                return false;
            }

            IDamageDealer dealer = go.GetComponent<IDamageDealer>();
            if (dealer != null && dealer.Damage > 0)
            {
                value = dealer.Damage;
                return true;
            }

            MonoBehaviour[] behaviours = go.GetComponents<MonoBehaviour>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            foreach (MonoBehaviour mb in behaviours)
            {
                if (mb == null) continue;
                Type type = mb.GetType();

                foreach (string memberName in DamageMemberNames)
                {
                    PropertyInfo prop = type.GetProperty(memberName, flags);
                    if (prop != null && prop.CanRead && TryConvertNumeric(prop.GetValue(mb), out int propVal) && propVal > 0)
                    {
                        value = propVal;
                        return true;
                    }

                    FieldInfo field = type.GetField(memberName, flags);
                    if (field != null && TryConvertNumeric(field.GetValue(mb), out int fieldVal) && fieldVal > 0)
                    {
                        value = fieldVal;
                        return true;
                    }
                }
            }

            value = 0;
            return false;
        }

        private static bool TryConvertNumeric(object raw, out int result)
        {
            switch (raw)
            {
                case int i:
                    result = i;
                    return true;
                case float f:
                    result = Mathf.RoundToInt(f);
                    return true;
                case double d:
                    result = Mathf.RoundToInt((float)d);
                    return true;
                default:
                    result = 0;
                    return false;
            }
        }

        public void SetSpawnPoint(Vector3 newSpawn)
        {
            spawnPosition = newSpawn;
        }

        public bool TakeDamage(int amount, Vector2 knockback = default)
        {
            if (isDead || IsInvulnerable || amount <= 0)
            {
                return false;
            }

            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            invulnerabilityTimer = invulnerabilityDuration;

            if (knockback.sqrMagnitude > 0.001f)
            {
                if (controller != null)
                {
                    controller.ApplyKnockback(knockback);
                }
                else if (rb != null)
                {
                    rb.linearVelocity = knockback;
                }
            }

            TriggerHitFlash();
            OnDamaged?.Invoke(amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

            if (CurrentHealth <= 0)
            {
                Die();
            }

            return true;
        }

        public void Heal(int amount)
        {
            if (isDead || amount <= 0) return;

            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        public void RespawnNow()
        {
            StopAllCoroutines();
            flashCoroutine = null;
            isDead = false;
            invulnerabilityTimer = 0.25f;
            CurrentHealth = maxHealth;

            transform.position = spawnPosition;
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
            }

            if (controller != null)
            {
                controller.ResetState();
            }

            if (visualRenderer != null)
            {
                visualRenderer.color = baseColor;
            }

            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnRespawned?.Invoke();
        }

        private void Die()
        {
            if (isDead) return;
            isDead = true;
            OnDied?.Invoke();
            StartCoroutine(RespawnRoutine());
        }

        private IEnumerator RespawnRoutine()
        {
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
            }

            yield return new WaitForSeconds(respawnDelay);
            RespawnNow();
        }

        private void TriggerHitFlash()
        {
            if (visualRenderer == null) return;
            if (flashCoroutine != null)
            {
                StopCoroutine(flashCoroutine);
            }
            flashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        private IEnumerator HitFlashRoutine()
        {
            float elapsed = 0f;
            const float blinkInterval = 0.08f;
            bool red = true;

            while (elapsed < invulnerabilityDuration)
            {
                visualRenderer.color = red ? damageFlashColor : baseColor;
                red = !red;
                yield return new WaitForSeconds(blinkInterval);
                elapsed += blinkInterval;
            }

            visualRenderer.color = baseColor;
            flashCoroutine = null;
        }
    }
}
