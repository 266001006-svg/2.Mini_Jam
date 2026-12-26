using MiniJam.Combat;
using UnityEngine;

namespace MiniJam.Enemies.Spider
{
    public class SpiderHumanoidVisuals : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SpiderHumanoidController controller;
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer bodyRenderer;

        [Header("Web Cast VFX")]
        [SerializeField] private SpriteRenderer webCastVfxRenderer;
        [SerializeField] private Sprite webCastSprite;
        [SerializeField] private Vector2 webCastOffset = new Vector2(0.75f, 1.05f);
        [Min(0.05f)] [SerializeField] private float webCastVfxDuration = 0.22f;

        [Header("State Feedback")]
        [SerializeField] private Color hurtTintColor = new Color(1f, 0.55f, 0.55f, 1f);

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int FacingHash = Animator.StringToHash("Facing");
        private static readonly int IsDeadHash = Animator.StringToHash("IsDead");
        private static readonly int AttackTriggerHash = Animator.StringToHash("Attack");
        private static readonly int HurtTriggerHash = Animator.StringToHash("Hurt");

        private float _hurtFlashTimer;
        private float _castVfxTimer;

        private bool _hasSpeedParam;
        private bool _hasFacingParam;
        private bool _hasIsDeadParam;
        private bool _hasAttackParam;
        private bool _hasHurtParam;

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponentInParent<SpiderHumanoidController>();
            }

            if (webCastVfxRenderer != null)
            {
                webCastVfxRenderer.enabled = false;
            }

            CacheAnimatorParameters();
        }

        private void OnEnable()
        {
            if (controller == null)
            {
                return;
            }

            controller.OnFacingChanged += HandleFacingChanged;
            controller.OnWindupStarted += HandleWindupStarted;
            controller.OnWebCast += HandleWebCast;
            controller.OnDamaged += HandleDamaged;
            controller.OnDied += HandleDied;

            SyncFacing();
        }

        private void OnDisable()
        {
            if (controller == null)
            {
                return;
            }

            controller.OnFacingChanged -= HandleFacingChanged;
            controller.OnWindupStarted -= HandleWindupStarted;
            controller.OnWebCast -= HandleWebCast;
            controller.OnDamaged -= HandleDamaged;
            controller.OnDied -= HandleDied;
        }

        private void Update()
        {
            if (controller == null)
            {
                return;
            }

            float dt = Time.deltaTime;

            if (animator != null)
            {
                if (_hasSpeedParam) animator.SetFloat(SpeedHash, controller.HorizontalSpeed);
                if (_hasFacingParam) animator.SetInteger(FacingHash, controller.FacingDirection);
            }

            if (_hurtFlashTimer > 0f)
            {
                _hurtFlashTimer -= dt;
                if (_hurtFlashTimer <= 0f && bodyRenderer != null)
                {
                    bodyRenderer.color = Color.white;
                }
            }

            if (_castVfxTimer > 0f)
            {
                _castVfxTimer -= dt;
                if (webCastVfxRenderer != null)
                {
                    float t = Mathf.Clamp01(_castVfxTimer / webCastVfxDuration);
                    Color c = Color.white;
                    c.a = t;
                    webCastVfxRenderer.color = c;
                    if (_castVfxTimer <= 0f)
                    {
                        webCastVfxRenderer.enabled = false;
                    }
                }
            }
        }

        private void HandleFacingChanged(int facing)
        {
            SyncFacing();
        }

        private void HandleWindupStarted()
        {
            if (animator != null && _hasAttackParam)
            {
                animator.SetTrigger(AttackTriggerHash);
            }
        }

        private void HandleWebCast(Vector2 origin, Vector2 direction)
        {
            if (webCastVfxRenderer == null || webCastSprite == null)
            {
                return;
            }

            int dir = controller.FacingDirection;
            webCastVfxRenderer.sprite = webCastSprite;
            webCastVfxRenderer.flipX = dir < 0;
            webCastVfxRenderer.color = Color.white;
            webCastVfxRenderer.transform.localPosition = new Vector3(webCastOffset.x * dir, webCastOffset.y, -0.05f);
            float angle = Mathf.Atan2(direction.y, Mathf.Abs(direction.x)) * Mathf.Rad2Deg * dir;
            webCastVfxRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            webCastVfxRenderer.enabled = true;
            _castVfxTimer = webCastVfxDuration;
        }

        private void HandleDamaged(DamageInfo info, float currentHp, float maxHp)
        {
            _hurtFlashTimer = 0.12f;
            if (bodyRenderer != null && controller.IsAlive)
            {
                bodyRenderer.color = hurtTintColor;
            }

            if (animator != null && _hasHurtParam && controller.IsAlive)
            {
                animator.SetTrigger(HurtTriggerHash);
            }
        }

        private void HandleDied()
        {
            _castVfxTimer = 0f;
            if (webCastVfxRenderer != null)
            {
                webCastVfxRenderer.enabled = false;
            }

            if (bodyRenderer != null)
            {
                bodyRenderer.color = Color.white;
            }

            if (animator != null && _hasIsDeadParam)
            {
                animator.SetBool(IsDeadHash, true);
            }
        }

        private void SyncFacing()
        {
            if (animator != null && _hasFacingParam && controller != null)
            {
                animator.SetInteger(FacingHash, controller.FacingDirection);
            }
        }

        private void CacheAnimatorParameters()
        {
            if (animator == null)
            {
                return;
            }

            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.nameHash == SpeedHash) _hasSpeedParam = true;
                else if (p.nameHash == FacingHash) _hasFacingParam = true;
                else if (p.nameHash == IsDeadHash) _hasIsDeadParam = true;
                else if (p.nameHash == AttackTriggerHash) _hasAttackParam = true;
                else if (p.nameHash == HurtTriggerHash) _hasHurtParam = true;
            }
        }
    }
}
