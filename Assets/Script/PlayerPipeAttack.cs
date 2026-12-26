using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniJam.Parkour
{
    public interface IDamageable
    {
        void TakeDamage(int amount);
    }

    public class PlayerPipeAttack : MonoBehaviour
    {
        private static readonly string[] DamageMethodNames =
        {
            "TakeDamage",
            "ApplyDamage",
            "ReceiveDamage",
            "Hit",
            "Damage"
        };

        private static readonly string[] HealthMemberNames =
        {
            "currentHealth",
            "CurrentHealth",
            "health",
            "Health",
            "hp",
            "HP",
            "can",
            "Can"
        };

        [Header("Input")]
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private string actionMapName = "Player";
        [SerializeField] private string attackActionName = "PipeAttack";

        [Header("Attack Stats")]
        [SerializeField] private int attackDamage = 10;
        [SerializeField] private float attackReach = 1.65f;
        [SerializeField] private float attackRadius = 1.25f;
        [SerializeField] private Vector2 attackOffset = new Vector2(0f, 0.05f);
        [SerializeField] private float attackCooldown = 0.48f;
        [SerializeField] private Vector2 hitKnockback = new Vector2(8.5f, 3.8f);
        [SerializeField] private bool applyDirectKnockback = true;
        [SerializeField] private float transformKnockbackDistance = 1.6f;
        [SerializeField] private float transformKnockbackDuration = 0.14f;
        [SerializeField] private LayerMask knockbackWallMask = 1 << 6;

        [Header("Target Tags")]
        [SerializeField] private string enemyTag = "Enemy";
        [SerializeField] private string bossTag = "boss";
        [SerializeField] private LayerMask targetLayers = ~0;

        [Header("Pipe Swing Visual")]
        [SerializeField] private Transform handPivot;
        [SerializeField] private SpriteRenderer pipeRenderer;
        [SerializeField] private float restAngle = -22f;
        [SerializeField] private float windupAngle = 55f;
        [SerializeField] private float swingEndAngle = -95f;
        [SerializeField] private float windupDuration = 0.05f;
        [SerializeField] private float strikeDuration = 0.11f;
        [SerializeField] private float recoveryDuration = 0.14f;
        [SerializeField] private Color swingFlashColor = new Color(1f, 0.95f, 0.65f, 1f);

        private PlayerParkourController controller;
        private PlayerHealth playerHealth;
        private InputAction attackAction;
        private Color basePipeColor = Color.white;
        private float cooldownTimer;
        private bool isAttacking;

        public int AttackDamage => attackDamage;
        public bool IsAttacking => isAttacking;

        public event Action OnAttackStarted;
        public event Action<GameObject, int> OnHitTarget;

        private void Awake()
        {
            controller = GetComponent<PlayerParkourController>();
            playerHealth = GetComponent<PlayerHealth>();

            if (handPivot == null)
            {
                handPivot = transform.Find("Visual/HandPivot");
            }

            if (pipeRenderer == null && handPivot != null)
            {
                pipeRenderer = handPivot.GetComponentInChildren<SpriteRenderer>();
            }

            if (pipeRenderer != null)
            {
                basePipeColor = pipeRenderer.color;
            }
        }

        private void OnEnable()
        {
            InputActionAsset asset = inputActions != null ? inputActions : InputSystem.actions;
            if (asset == null) return;

            InputActionMap map = asset.FindActionMap(actionMapName, throwIfNotFound: false);
            if (map == null) return;

            attackAction = map.FindAction(attackActionName, throwIfNotFound: false);
            map.Enable();

            if (attackAction != null)
            {
                attackAction.performed += HandleAttackPerformed;
            }
        }

        private void OnDisable()
        {
            if (attackAction != null)
            {
                attackAction.performed -= HandleAttackPerformed;
            }
        }

        private void Update()
        {
            if (cooldownTimer > 0f)
            {
                cooldownTimer -= Time.deltaTime;
            }

            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                TryPerformAttack();
            }
        }

        private void HandleAttackPerformed(InputAction.CallbackContext ctx)
        {
            TryPerformAttack();
        }

        public bool TryPerformAttack()
        {
            if (isAttacking || cooldownTimer > 0f)
            {
                return false;
            }

            if (playerHealth != null && playerHealth.IsDead)
            {
                return false;
            }

            StartCoroutine(SwingRoutine());
            return true;
        }

        private IEnumerator SwingRoutine()
        {
            isAttacking = true;
            cooldownTimer = attackCooldown;
            OnAttackStarted?.Invoke();

            if (pipeRenderer != null)
            {
                pipeRenderer.color = swingFlashColor;
            }

            // Windup
            yield return RotateHand(restAngle, windupAngle, windupDuration);

            // Active swing + hit detection
            HashSet<GameObject> hitTargets = new HashSet<GameObject>();
            float elapsed = 0f;
            float duration = Mathf.Max(0.01f, strikeDuration);
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                SetHandAngle(Mathf.Lerp(windupAngle, swingEndAngle, t));
                DetectAndDamageTargets(hitTargets);
                yield return null;
            }

            DetectAndDamageTargets(hitTargets);

            if (pipeRenderer != null)
            {
                pipeRenderer.color = basePipeColor;
            }

            // Recovery back to rest
            yield return RotateHand(swingEndAngle, restAngle, recoveryDuration);
            SetHandAngle(restAngle);

            isAttacking = false;
        }

        private IEnumerator RotateHand(float fromAngle, float toAngle, float duration)
        {
            if (handPivot == null || duration <= 0f)
            {
                SetHandAngle(toAngle);
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                SetHandAngle(Mathf.Lerp(fromAngle, toAngle, t));
                yield return null;
            }

            SetHandAngle(toAngle);
        }

        private void SetHandAngle(float zAngle)
        {
            if (handPivot != null)
            {
                handPivot.localRotation = Quaternion.Euler(0f, 0f, zAngle);
            }
        }

        private void DetectAndDamageTargets(HashSet<GameObject> alreadyHit)
        {
            int dir = controller != null ? controller.FacingDirection : 1;
            Vector2 center = (Vector2)transform.position + new Vector2(dir * attackReach + attackOffset.x, attackOffset.y);

            Collider2D[] hits = Physics2D.OverlapCircleAll(center, attackRadius, targetLayers);
            foreach (Collider2D col in hits)
            {
                if (col == null || col.transform.IsChildOf(transform) || col.gameObject == gameObject)
                {
                    continue;
                }

                GameObject target = FindTaggedEnemyOrBoss(col.transform);
                if (target == null || !alreadyHit.Add(target))
                {
                    continue;
                }

                int knockDir = target.transform.position.x >= transform.position.x ? 1 : -1;
                if (Mathf.Abs(target.transform.position.x - transform.position.x) < 0.05f)
                {
                    knockDir = dir;
                }

                Vector2 kb = new Vector2(knockDir * hitKnockback.x, hitKnockback.y);
                bool customKnockbackHandled = ApplyDamageToTarget(col.gameObject, target, attackDamage, kb);
                if (applyDirectKnockback && !customKnockbackHandled)
                {
                    ApplyPhysicalKnockback(target, knockDir, kb);
                }

                OnHitTarget?.Invoke(target, attackDamage);
            }
        }

        private void ApplyPhysicalKnockback(GameObject target, int knockDir, Vector2 kb)
        {
            if (target == null) return;

            Rigidbody2D targetRb = target.GetComponent<Rigidbody2D>();
            if (targetRb == null) targetRb = target.GetComponentInParent<Rigidbody2D>();
            if (targetRb == null) targetRb = target.GetComponentInChildren<Rigidbody2D>();

            if (targetRb != null && targetRb.bodyType == RigidbodyType2D.Dynamic)
            {
                targetRb.linearVelocity = new Vector2(kb.x, Mathf.Max(targetRb.linearVelocity.y, kb.y));
                return;
            }

            StartCoroutine(PushTransformRoutine(target.transform, knockDir));
        }

        private IEnumerator PushTransformRoutine(Transform targetTransform, int knockDir)
        {
            float elapsed = 0f;
            float duration = Mathf.Max(0.02f, transformKnockbackDuration);
            float prevProgress = 0f;

            while (elapsed < duration && targetTransform != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                // Ease-out quad for snappy knockback feel
                float eased = 1f - (1f - t) * (1f - t);
                float step = (eased - prevProgress) * transformKnockbackDistance;
                prevProgress = eased;

                if (step > 0f)
                {
                    RaycastHit2D wallHit = Physics2D.Raycast(targetTransform.position, Vector2.right * knockDir, step + 0.45f, knockbackWallMask);
                    if (wallHit.collider != null)
                    {
                        yield break;
                    }

                    targetTransform.position += new Vector3(knockDir * step, 0f, 0f);
                }

                yield return null;
            }
        }

        private GameObject FindTaggedEnemyOrBoss(Transform hitTransform)
        {
            Transform current = hitTransform;
            while (current != null)
            {
                string t = current.tag;
                if (MatchesTag(t, enemyTag) || MatchesTag(t, bossTag))
                {
                    return current.gameObject;
                }
                current = current.parent;
            }

            return null;
        }

        private static bool MatchesTag(string actual, string expected)
        {
            if (string.IsNullOrEmpty(actual) || string.IsNullOrEmpty(expected))
            {
                return false;
            }

            return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        }

        private static bool ApplyDamageToTarget(GameObject hitObj, GameObject taggedObj, int amount, Vector2 knockback)
        {
            if (TryInvokeDamageOnObject(hitObj, amount, knockback, out bool handledKb)) return handledKb;
            if (taggedObj != hitObj && TryInvokeDamageOnObject(taggedObj, amount, knockback, out handledKb)) return handledKb;
            if (taggedObj.transform.parent != null && TryInvokeDamageOnObject(taggedObj.transform.parent.gameObject, amount, knockback, out handledKb)) return handledKb;

            if (TrySubtractHealthMember(hitObj, amount)) return false;
            if (taggedObj != hitObj && TrySubtractHealthMember(taggedObj, amount)) return false;
            if (taggedObj.transform.parent != null)
            {
                TrySubtractHealthMember(taggedObj.transform.parent.gameObject, amount);
            }

            return false;
        }

        private static bool TryInvokeDamageOnObject(GameObject go, int amount, Vector2 knockback, out bool handledKnockback)
        {
            handledKnockback = false;
            if (go == null) return false;

            IDamageable damageable = go.GetComponent<IDamageable>();
            if (damageable != null)
            {
                damageable.TakeDamage(amount);
                return true;
            }

            MonoBehaviour[] behaviours = go.GetComponents<MonoBehaviour>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            foreach (MonoBehaviour mb in behaviours)
            {
                if (mb == null) continue;
                Type type = mb.GetType();

                foreach (string methodName in DamageMethodNames)
                {
                    MethodInfo[] methods = type.GetMethods(flags);
                    foreach (MethodInfo m in methods)
                    {
                        if (!string.Equals(m.Name, methodName, StringComparison.Ordinal))
                        {
                            continue;
                        }

                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length == 0) continue;

                        if (ps.Length == 1)
                        {
                            if (ps[0].ParameterType == typeof(int))
                            {
                                m.Invoke(mb, new object[] { amount });
                                return true;
                            }
                            if (ps[0].ParameterType == typeof(float))
                            {
                                m.Invoke(mb, new object[] { (float)amount });
                                return true;
                            }
                        }
                        else if (ps.Length == 2)
                        {
                            bool firstInt = ps[0].ParameterType == typeof(int);
                            bool firstFloat = ps[0].ParameterType == typeof(float);
                            if (!firstInt && !firstFloat) continue;

                            object firstArg = firstInt ? (object)amount : (float)amount;

                            if (ps[1].ParameterType == typeof(Vector2))
                            {
                                m.Invoke(mb, new object[] { firstArg, knockback });
                                handledKnockback = true;
                                return true;
                            }
                            if (ps[1].HasDefaultValue)
                            {
                                m.Invoke(mb, new object[] { firstArg, ps[1].DefaultValue });
                                return true;
                            }
                        }
                    }
                }
            }

            return false;
        }

        private static bool TrySubtractHealthMember(GameObject go, int amount)
        {
            if (go == null) return false;

            MonoBehaviour[] behaviours = go.GetComponents<MonoBehaviour>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            foreach (MonoBehaviour mb in behaviours)
            {
                if (mb == null) continue;
                Type type = mb.GetType();

                foreach (string memberName in HealthMemberNames)
                {
                    PropertyInfo prop = type.GetProperty(memberName, flags);
                    if (prop != null && prop.CanRead && prop.CanWrite)
                    {
                        if (prop.PropertyType == typeof(int))
                        {
                            int cur = (int)prop.GetValue(mb);
                            prop.SetValue(mb, Mathf.Max(0, cur - amount));
                            return true;
                        }
                        if (prop.PropertyType == typeof(float))
                        {
                            float cur = (float)prop.GetValue(mb);
                            prop.SetValue(mb, Mathf.Max(0f, cur - amount));
                            return true;
                        }
                    }

                    FieldInfo field = type.GetField(memberName, flags);
                    if (field != null)
                    {
                        if (field.FieldType == typeof(int))
                        {
                            int cur = (int)field.GetValue(mb);
                            field.SetValue(mb, Mathf.Max(0, cur - amount));
                            return true;
                        }
                        if (field.FieldType == typeof(float))
                        {
                            float cur = (float)field.GetValue(mb);
                            field.SetValue(mb, Mathf.Max(0f, cur - amount));
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private void OnDrawGizmosSelected()
        {
            int dir = controller != null ? controller.FacingDirection : 1;
            Vector3 center = transform.position + new Vector3(dir * attackReach + attackOffset.x, attackOffset.y, 0f);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(center, attackRadius);
        }
    }
}
