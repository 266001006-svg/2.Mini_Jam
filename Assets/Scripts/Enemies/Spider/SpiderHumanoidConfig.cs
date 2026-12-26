using UnityEngine;

namespace MiniJam.Enemies.Spider
{
    [CreateAssetMenu(fileName = "SpiderHumanoidConfig", menuName = "MiniJam/Enemies/Spider Humanoid Config")]
    public class SpiderHumanoidConfig : ScriptableObject
    {
        [Header("Health & Hit Reaction")]
        [Min(1f)] public float maxHealth = 60f;
        [Min(0f)] public float hurtStunDuration = 0.22f;
        [Range(0f, 1f)] public float hurtKnockbackResistance = 0.35f;
        [Min(0f)] public float destroyDelayOnDeath = 1.8f;

        [Header("Detection & Positioning")]
        [Min(1f)] public float detectionRange = 13.0f;
        [Min(1f)] public float loseTargetRange = 16.5f;
        [Min(0f)] public float preferredMinDistance = 4.2f;
        public bool enablePatrol = true;
        [Min(0f)] public float patrolSpeed = 2.0f;
        [Min(0f)] public float retreatSpeed = 2.6f;
        [Min(0f)] public float patrolTurnIdleDuration = 0.65f;

        [Header("Platform Awareness")]
        public bool stopAtLedges = true;
        public Vector2 ledgeCheckOffset = new Vector2(0.5f, -0.45f);
        [Min(0.1f)] public float ledgeCheckDistance = 0.85f;
        public Vector2 wallCheckOffset = new Vector2(0.45f, 0f);
        [Min(0.05f)] public float wallCheckDistance = 0.25f;

        [Header("Ranged Web Attack")]
        [Min(0.05f)] public float windupDuration = 0.24f;
        [Min(0.05f)] public float castDuration = 0.28f;
        [Min(0.2f)] public float attackCooldown = 3.0f;
        [Min(1f)] public float webSpeed = 11.5f;
        [Min(0f)] public float webDamage = 5f;
        [Min(0.1f)] public float webSnareDuration = 2.0f;
        [Min(0.2f)] public float webMaxLifetime = 3.0f;
        public bool aimAtTarget = true;
        public Vector2 firePointOffset = new Vector2(0.68f, 0.22f);

        private void OnValidate()
        {
            if (loseTargetRange < detectionRange)
            {
                loseTargetRange = detectionRange;
            }
        }
    }
}
