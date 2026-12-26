using MiniJam.Combat;
using UnityEngine;

namespace MiniJam.Enemies.Spider
{
    public class SpiderVisuals : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SpiderController controller;
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer bodyRenderer;

        [Header("State Feedback")]
        [SerializeField] private Color hurtTintColor = new Color(1f, 0.55f, 0.55f, 1f);

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int FacingHash = Animator.StringToHash("Facing");
        private static readonly int IsDeadHash = Animator.StringToHash("IsDead");
        private static readonly int AttackTriggerHash = Animator.StringToHash("Attack");
        private static readonly int HurtTriggerHash = Animator.StringToHash("Hurt");

        private float _hurtFlashTimer;
        private bool _hasSpeedParam;
        private bool _hasFacingParam;
        private bool _hasIsDeadParam;
        private bool _hasAttackParam;
        private bool _hasHurtParam;

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponentInParent<SpiderController>();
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
            controller.OnAttackStarted += HandleAttackStarted;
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
            controller.OnAttackStarted -= HandleAttackStarted;
            controller.OnDamaged -= HandleDamaged;
            controller.OnDied -= HandleDied;
        }

        private void Update()
        {
            if (controller == null)
            {
                return;
            }

            if (animator != null)
            {
                if (_hasSpeedParam) animator.SetFloat(SpeedHash, controller.HorizontalSpeed);
                if (_hasFacingParam) animator.SetInteger(FacingHash, controller.FacingDirection);
            }

            if (_hurtFlashTimer > 0f)
            {
                _hurtFlashTimer -= Time.deltaTime;
                if (_hurtFlashTimer <= 0f && bodyRenderer != null)
                {
                    bodyRenderer.color = Color.white;
                }
            }
        }

        private void HandleFacingChanged(int facing)
        {
            SyncFacing();
        }

        private void HandleAttackStarted()
        {
            if (animator != null && _hasAttackParam)
            {
                animator.SetTrigger(AttackTriggerHash);
            }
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
