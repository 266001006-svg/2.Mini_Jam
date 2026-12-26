using UnityEngine;

namespace MiniJam.Parkour
{
    public class PlayerSpriteAnimator : MonoBehaviour
    {
        private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int IsRunningHash = Animator.StringToHash("IsRunning");
        private static readonly int VelocityYHash = Animator.StringToHash("VelocityY");
        private static readonly int IsDeadHash = Animator.StringToHash("IsDead");
        private static readonly int PipeAttackHash = Animator.StringToHash("PipeAttack");
        private static readonly int PistolAttackHash = Animator.StringToHash("PistolAttack");
        private static readonly int HitHash = Animator.StringToHash("Hit");

        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private PlayerParkourController controller;
        [SerializeField] private PlayerPipeAttack pipeAttack;
        [SerializeField] private PlayerHealth playerHealth;

        [Header("Thresholds")]
        [SerializeField] private float runSpeedThreshold = 0.2f;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (controller == null) controller = GetComponent<PlayerParkourController>();
            if (pipeAttack == null) pipeAttack = GetComponent<PlayerPipeAttack>();
            if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
        }

        private void OnEnable()
        {
            if (pipeAttack != null)
            {
                pipeAttack.OnAttackStarted += HandlePipeAttack;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDamaged += HandleDamaged;
                playerHealth.OnDied += HandleDied;
                playerHealth.OnRespawned += HandleRespawned;
            }
        }

        private void OnDisable()
        {
            if (pipeAttack != null)
            {
                pipeAttack.OnAttackStarted -= HandlePipeAttack;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDamaged -= HandleDamaged;
                playerHealth.OnDied -= HandleDied;
                playerHealth.OnRespawned -= HandleRespawned;
            }
        }

        private void HandlePipeAttack()
        {
            if (animator != null)
            {
                animator.SetTrigger(PipeAttackHash);
            }
        }

        public void TriggerPistolAttack()
        {
            if (animator != null)
            {
                animator.SetTrigger(PistolAttackHash);
            }
        }

        private void HandleDamaged(int amount)
        {
            if (animator != null && (playerHealth == null || !playerHealth.IsDead))
            {
                animator.SetTrigger(HitHash);
            }
        }

        private void HandleDied()
        {
            if (animator != null)
            {
                animator.SetBool(IsDeadHash, true);
            }
        }

        private void HandleRespawned()
        {
            if (animator != null)
            {
                animator.SetBool(IsDeadHash, false);
                animator.ResetTrigger(HitHash);
                animator.ResetTrigger(PipeAttackHash);
                animator.ResetTrigger(PistolAttackHash);
            }
        }

        private void Update()
        {
            if (animator == null || controller == null) return;

            bool isDead = playerHealth != null && playerHealth.IsDead;
            bool isRunning = !isDead && controller.IsGrounded &&
                             (Mathf.Abs(controller.Velocity.x) > runSpeedThreshold || Mathf.Abs(controller.MoveInputX) > 0.1f);

            animator.SetBool(IsDeadHash, isDead);
            animator.SetBool(IsGroundedHash, controller.IsGrounded);
            animator.SetBool(IsRunningHash, isRunning);
            animator.SetFloat(VelocityYHash, controller.Velocity.y);
        }
    }
}
