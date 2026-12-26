using MiniJam.Combat;
using UnityEngine;

namespace MiniJam.Enemies.Robot
{
    public class MeleeRobotVisuals : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MeleeRobotController controller;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer bodyRenderer;

        [Header("Directional Sprites (Right / Left / Front Turn)")]
        [SerializeField] private Sprite rightSprite;
        [SerializeField] private Sprite leftSprite;
        [SerializeField] private Sprite frontSprite;
        [Min(0.02f)] [SerializeField] private float turnTransitionDuration = 0.09f;

        [Header("Punch Combo VFX (1: Right Hook, 2: Left Hook, 3: Straight)")]
        [SerializeField] private SpriteRenderer punchVfxRenderer;
        [SerializeField] private Sprite hookVfxSprite;
        [SerializeField] private Sprite straightVfxSprite;
        [SerializeField] private Vector2 hookVfxOffset = new Vector2(0.75f, 1.05f);
        [SerializeField] private Vector2 straightVfxOffset = new Vector2(0.95f, 1.0f);
        [Min(0.05f)] [SerializeField] private float punchVfxDuration = 0.16f;

        [Header("State Feedback")]
        [SerializeField] private Color hurtTintColor = new Color(1f, 0.55f, 0.55f, 1f);
        [SerializeField] private Color deadTintColor = new Color(0.45f, 0.45f, 0.5f, 0.5f);

        [Header("Audio")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip punchSfxOverride;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int IsChasingHash = Animator.StringToHash("IsChasing");
        private static readonly int IsDeadHash = Animator.StringToHash("IsDead");
        private static readonly int FacingHash = Animator.StringToHash("Facing");
        private static readonly int ComboStepHash = Animator.StringToHash("ComboStep");
        private static readonly int AttackTriggerHash = Animator.StringToHash("Attack");
        private static readonly int TurnTriggerHash = Animator.StringToHash("Turn");
        private static readonly int HurtTriggerHash = Animator.StringToHash("Hurt");

        private Vector3 _baseVisualScale = Vector3.one;
        private float _turnTimer;
        private float _hurtFlashTimer;
        private float _vfxTimer;

        private bool _hasSpeedParam;
        private bool _hasIsChasingParam;
        private bool _hasIsDeadParam;
        private bool _hasFacingParam;
        private bool _hasComboStepParam;
        private bool _hasAttackParam;
        private bool _hasTurnParam;
        private bool _hasHurtParam;

        private bool HasActiveAnimator => animator != null && animator.runtimeAnimatorController != null;

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponentInParent<MeleeRobotController>();
            }

            if (visualRoot == null)
            {
                visualRoot = transform;
            }

            _baseVisualScale = new Vector3(
                Mathf.Abs(visualRoot.localScale.x),
                visualRoot.localScale.y,
                visualRoot.localScale.z);

            if (punchVfxRenderer != null)
            {
                punchVfxRenderer.enabled = false;
            }

            EnsureSfxSource();
            CacheAnimatorParameters();
        }

        private void OnEnable()
        {
            if (controller == null)
            {
                return;
            }

            controller.OnStateChanged += HandleStateChanged;
            controller.OnFacingChanged += HandleFacingChanged;
            controller.OnWindupStarted += HandleWindupStarted;
            controller.OnPunchExecuted += HandlePunchExecuted;
            controller.OnDamaged += HandleDamaged;
            controller.OnDied += HandleDied;

            ApplyFacing(controller.FacingDirection, false);
            ApplyTint(controller.CurrentState);
        }

        private void OnDisable()
        {
            if (controller == null)
            {
                return;
            }

            controller.OnStateChanged -= HandleStateChanged;
            controller.OnFacingChanged -= HandleFacingChanged;
            controller.OnWindupStarted -= HandleWindupStarted;
            controller.OnPunchExecuted -= HandlePunchExecuted;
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
                if (_hasIsChasingParam) animator.SetBool(IsChasingHash, controller.CurrentState == RobotState.Chase);
                if (_hasFacingParam) animator.SetInteger(FacingHash, controller.FacingDirection);
            }

            if (_hurtFlashTimer > 0f)
            {
                _hurtFlashTimer -= dt;
                if (_hurtFlashTimer <= 0f)
                {
                    ApplyTint(controller.CurrentState);
                }
            }

            if (_turnTimer > 0f)
            {
                _turnTimer -= dt;
                if (_turnTimer <= 0f && !HasActiveAnimator)
                {
                    UpdateDirectionalSprite();
                }
            }

            UpdatePunchVfx(dt);
        }

        /// <summary>
        /// Hook this method from an Animation Event on a punch clip if useAnimationEventForHit is enabled.
        /// </summary>
        public void AnimationEvent_PunchHit()
        {
            if (controller != null)
            {
                controller.TriggerPunchHitboxFromAnimation();
            }
        }

        private void HandleStateChanged(RobotState previous, RobotState current)
        {
            ApplyTint(current);

            if (!HasActiveAnimator && current != RobotState.Windup && current != RobotState.Attack)
            {
                UpdateDirectionalSprite();
            }
        }

        private void HandleFacingChanged(int facingDirection)
        {
            ApplyFacing(facingDirection, true);
        }

        private void HandleWindupStarted()
        {
            int upcomingStep = Mathf.Clamp(controller.UpcomingComboStep, 1, 3);

            if (animator != null)
            {
                if (_hasComboStepParam) animator.SetInteger(ComboStepHash, upcomingStep);
                if (_hasAttackParam) animator.SetTrigger(AttackTriggerHash);
            }
            else if (bodyRenderer != null)
            {
                bodyRenderer.sprite = (upcomingStep == 1 || upcomingStep == 2) && frontSprite != null
                    ? frontSprite
                    : GetFacingSprite();
            }
        }

        private void HandlePunchExecuted()
        {
            int step = Mathf.Clamp(controller.CurrentComboStep, 1, 3);
            if (!HasActiveAnimator)
            {
                UpdateDirectionalSprite();
            }
            SpawnPunchVfx(step);
            PlayPunchSfx();
        }

        private void EnsureSfxSource()
        {
            if (sfxSource == null)
            {
                sfxSource = GetComponent<AudioSource>();
            }

            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
                sfxSource.spatialBlend = 0.75f;
                sfxSource.rolloffMode = AudioRolloffMode.Linear;
                sfxSource.minDistance = 12f;
                sfxSource.maxDistance = 26f;
            }
        }

        private void PlayPunchSfx()
        {
            AudioClip clip = punchSfxOverride != null
                ? punchSfxOverride
                : (controller != null && controller.Config != null ? controller.Config.punchSfx : null);

            if (clip == null)
            {
                return;
            }

            EnsureSfxSource();
            float volume = controller != null && controller.Config != null ? controller.Config.punchSfxVolume : 0.85f;
            float pitchVar = controller != null && controller.Config != null ? controller.Config.punchSfxPitchVariance : 0.08f;

            sfxSource.pitch = pitchVar > 0f ? 1f + Random.Range(-pitchVar, pitchVar) : 1f;
            sfxSource.PlayOneShot(clip, volume);
        }

        private void HandleDamaged(DamageInfo info, float currentHp, float maxHp)
        {
            _hurtFlashTimer = 0.12f;
            if (bodyRenderer != null && controller.IsAlive)
            {
                bodyRenderer.color = hurtTintColor;
            }

            if (animator != null && _hasHurtParam)
            {
                animator.SetTrigger(HurtTriggerHash);
            }
        }

        private void HandleDied()
        {
            if (punchVfxRenderer != null)
            {
                punchVfxRenderer.enabled = false;
            }

            ApplyTint(RobotState.Dead);

            if (animator != null && _hasIsDeadParam)
            {
                animator.SetBool(IsDeadHash, true);
            }
        }

        private void ApplyFacing(int facingDirection, bool playTurnTransition)
        {
            if (visualRoot != null)
            {
                visualRoot.localScale = _baseVisualScale;
            }

            if (HasActiveAnimator)
            {
                if (_hasFacingParam) animator.SetInteger(FacingHash, facingDirection);
                if (playTurnTransition && _hasTurnParam) animator.SetTrigger(TurnTriggerHash);
                return;
            }

            if (playTurnTransition && frontSprite != null && bodyRenderer != null)
            {
                _turnTimer = turnTransitionDuration;
                bodyRenderer.sprite = frontSprite;
            }
            else
            {
                UpdateDirectionalSprite();
            }
        }

        private void UpdateDirectionalSprite()
        {
            if (bodyRenderer == null || controller == null)
            {
                return;
            }

            Sprite target = GetFacingSprite();
            if (target != null)
            {
                bodyRenderer.sprite = target;
            }
        }

        private Sprite GetFacingSprite()
        {
            if (controller.CurrentState == RobotState.Idle && frontSprite != null)
            {
                return frontSprite;
            }

            return controller.FacingDirection >= 0 ? rightSprite : leftSprite;
        }

        private void SpawnPunchVfx(int comboStep)
        {
            if (punchVfxRenderer == null)
            {
                return;
            }

            int dir = controller.FacingDirection;
            bool isStraight = comboStep >= 3;
            Sprite chosen = isStraight ? straightVfxSprite : hookVfxSprite;
            if (chosen == null)
            {
                punchVfxRenderer.enabled = false;
                return;
            }

            punchVfxRenderer.sprite = chosen;
            punchVfxRenderer.flipX = dir < 0;
            punchVfxRenderer.flipY = comboStep == 2;
            punchVfxRenderer.enabled = true;

            Vector2 offset = isStraight ? straightVfxOffset : hookVfxOffset;
            float yAdjust = comboStep == 2 ? -0.1f : (comboStep == 1 ? 0.08f : 0f);
            punchVfxRenderer.transform.localPosition = new Vector3(offset.x * dir, offset.y + yAdjust, -0.05f);
            punchVfxRenderer.transform.localScale = isStraight ? new Vector3(1.15f, 1.0f, 1f) : Vector3.one;
            punchVfxRenderer.color = isStraight ? new Color(1f, 0.78f, 0.25f, 1f) : Color.white;
            _vfxTimer = punchVfxDuration;
        }

        private void UpdatePunchVfx(float dt)
        {
            if (punchVfxRenderer == null || !punchVfxRenderer.enabled)
            {
                return;
            }

            _vfxTimer -= dt;
            if (_vfxTimer <= 0f)
            {
                punchVfxRenderer.enabled = false;
                return;
            }

            float t = Mathf.Clamp01(_vfxTimer / punchVfxDuration);
            Color c = punchVfxRenderer.color;
            c.a = t;
            punchVfxRenderer.color = c;
            punchVfxRenderer.transform.localPosition += Vector3.right * (controller.FacingDirection * 1.6f * dt);
        }

        private void ApplyTint(RobotState state)
        {
            if (bodyRenderer != null)
            {
                bodyRenderer.color = state == RobotState.Dead ? deadTintColor : Color.white;
            }
        }

        private void CacheAnimatorParameters()
        {
            if (animator == null)
            {
                return;
            }

            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.nameHash == SpeedHash) _hasSpeedParam = true;
                else if (param.nameHash == IsChasingHash) _hasIsChasingParam = true;
                else if (param.nameHash == IsDeadHash) _hasIsDeadParam = true;
                else if (param.nameHash == FacingHash) _hasFacingParam = true;
                else if (param.nameHash == ComboStepHash) _hasComboStepParam = true;
                else if (param.nameHash == AttackTriggerHash) _hasAttackParam = true;
                else if (param.nameHash == TurnTriggerHash) _hasTurnParam = true;
                else if (param.nameHash == HurtTriggerHash) _hasHurtParam = true;
            }
        }
    }
}
