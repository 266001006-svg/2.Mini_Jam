using UnityEngine;

namespace MiniJam.Enemies.Robot
{
    [CreateAssetMenu(fileName = "MeleeRobotConfig", menuName = "MiniJam/Enemies/Melee Robot Config")]
    public class MeleeRobotConfig : ScriptableObject
    {
        [Header("Health & Hit Reaction")]
        [Min(1f)] public float maxHealth = 60f;
        [Min(0f)] public float hurtStunDuration = 0.2f;
        [Range(0f, 1f)] public float hurtKnockbackResistance = 0.25f;
        [Min(0f)] public float destroyDelayOnDeath = 1.2f;

        [Header("Movement & Patrol")]
        public bool enablePatrol = true;
        [Min(0f)] public float patrolSpeed = 2.2f;
        [Min(0f)] public float chaseSpeed = 4.0f;
        [Min(0f)] public float patrolTurnIdleDuration = 0.6f;

        [Header("Platform Awareness")]
        public bool stopAtLedges = true;
        public Vector2 ledgeCheckOffset = new Vector2(0.55f, -0.45f);
        [Min(0.1f)] public float ledgeCheckDistance = 0.85f;
        public Vector2 wallCheckOffset = new Vector2(0.5f, 0f);
        [Min(0.05f)] public float wallCheckDistance = 0.25f;

        [Header("Target Detection")]
        [Min(0.5f)] public float detectionRange = 7.0f;
        [Min(0.5f)] public float loseTargetRange = 10.5f;
        [Min(0.5f)] public float maxVerticalChaseDelta = 3.0f;
        public bool requireLineOfSight = false;

        [Header("Melee Punch")]
        [Min(0.3f)] public float attackRange = 1.45f;
        public Vector2 punchHitboxOffset = new Vector2(0.85f, 0.05f);
        [Min(0.1f)] public float punchHitboxRadius = 0.65f;
        [Min(0f)] public float punchDamage = 5f;
        [Range(0f, 1f)] public float critChance = 0.2f;
        [Min(0f)] public float critPunchDamage = 15f;
        [Min(1)] public int comboHitCount = 3;
        [Min(0.03f)] public float comboFollowupWindup = 0.14f;
        public Vector2 comboPunchKnockback = new Vector2(1.2f, 0.4f);
        public Vector2 punchKnockback = new Vector2(6.5f, 2.5f);
        public bool turnBetweenComboHits = true;
        [Min(0.05f)] public float windupDuration = 0.35f;
        [Min(0.02f)] public float activeDuration = 0.11f;
        [Min(0f)] public float recoveryDuration = 0.4f;
        [Min(0f)] public float attackCooldown = 0.9f;
        [Min(0f)] public float punchLungeSpeed = 2.6f;

        [Header("Audio")]
        public AudioClip punchSfx;
        [Range(0f, 1f)] public float punchSfxVolume = 0.85f;
        [Range(0f, 0.25f)] public float punchSfxPitchVariance = 0.08f;

        private void OnValidate()
        {
            if (loseTargetRange < detectionRange)
            {
                loseTargetRange = detectionRange;
            }

            if (attackRange > detectionRange)
            {
                attackRange = detectionRange;
            }
        }
    }
}
