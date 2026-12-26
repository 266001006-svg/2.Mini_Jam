using UnityEngine;

namespace MiniJam.Enemies.Spider
{
    [CreateAssetMenu(fileName = "SpiderConfig", menuName = "MiniJam/Enemies/Spider Config")]
    public class SpiderConfig : ScriptableObject
    {
        [Header("Health & Hit Reaction")]
        [Min(1f)] public float maxHealth = 35f;
        [Min(0f)] public float hurtStunDuration = 0.18f;
        [Range(0f, 1f)] public float hurtKnockbackResistance = 0.2f;
        [Min(0f)] public float destroyDelayOnDeath = 1.6f;

        [Header("Movement & Aggro")]
        public bool enablePatrol = true;
        [Min(0f)] public float patrolSpeed = 2.2f;
        [Min(0f)] public float chaseSpeed = 4.5f;
        [Min(0f)] public float webbedTargetChaseSpeed = 6.2f;
        [Min(0f)] public float patrolTurnIdleDuration = 0.5f;

        [Header("Platform Awareness")]
        public bool stopAtLedges = true;
        public Vector2 ledgeCheckOffset = new Vector2(0.45f, -0.3f);
        [Min(0.1f)] public float ledgeCheckDistance = 0.75f;
        public Vector2 wallCheckOffset = new Vector2(0.45f, 0f);
        [Min(0.05f)] public float wallCheckDistance = 0.22f;

        [Header("Detection")]
        [Min(0.5f)] public float detectionRange = 8.5f;
        [Min(0.5f)] public float loseTargetRange = 13.0f;
        [Min(1f)] public float webbedAlertRange = 18.0f;
        [Min(0.5f)] public float maxVerticalChaseDelta = 3.5f;

        [Header("Bite / Lunge Attack")]
        [Min(0.3f)] public float attackRange = 1.35f;
        public Vector2 attackHitboxOffset = new Vector2(0.68f, 0.05f);
        [Min(0.1f)] public float attackHitboxRadius = 0.5f;
        [Min(0f)] public float attackDamage = 8f;
        public Vector2 attackKnockback = new Vector2(3.5f, 1.4f);
        [Min(0.05f)] public float windupDuration = 0.20f;
        [Min(0.04f)] public float activeDuration = 0.18f;
        [Min(0f)] public float recoveryDuration = 0.28f;
        [Min(0f)] public float attackCooldown = 0.80f;
        [Min(0f)] public float attackLungeSpeed = 4.2f;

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
