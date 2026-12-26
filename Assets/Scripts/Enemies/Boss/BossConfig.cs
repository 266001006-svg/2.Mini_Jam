using UnityEngine;

namespace MiniJam.Enemies.Boss
{
    [CreateAssetMenu(fileName = "BossConfig", menuName = "MiniJam/Enemies/Boss Config")]
    public class BossConfig : ScriptableObject
    {
        [Header("Health & Hit Reaction")]
        [Min(1f)] public float maxHealth = 250f;
        [Min(0f)] public float hurtStunDuration = 0.1f;
        [Range(0f, 1f)] public float hurtKnockbackResistance = 0.85f;
        [Min(0f)] public float destroyDelayOnDeath = 1.5f;

        [Header("Detection & Movement")]
        [Min(2f)] public float detectionRange = 16f;
        [Min(2f)] public float loseTargetRange = 20f;
        public bool enablePatrol = true;
        [Min(0f)] public float patrolSpeed = 2.0f;
        [Min(0f)] public float patrolTurnIdleDuration = 1.2f;
        [Min(0f)] public float moveSpeed = 2.6f;
        [Min(1f)] public float preferredCombatDistance = 3.5f;
        public bool stopAtLedges = true;
        public Vector2 ledgeCheckOffset = new Vector2(0.95f, -0.9f);
        [Min(0.2f)] public float ledgeCheckDistance = 1.1f;
        public Vector2 wallCheckOffset = new Vector2(0.9f, 0f);
        [Min(0.1f)] public float wallCheckDistance = 0.35f;

        [Header("Eye Laser Attack")]
        [Min(0.2f)] public float laserTelegraphDuration = 2.0f;
        [Min(0f)] public float laserLockOnBeforeFire = 0.45f;
        [Min(0.2f)] public float laserFireDuration = 3.0f;
        [Min(0.05f)] public float laserDamageTickInterval = 0.5f;
        [Min(0f)] public float laserBaseDamage = 5f;
        [Min(0f)] public float laserDamageIncrement = 5f;
        public Vector2 laserTickKnockback = new Vector2(1.5f, 0.5f);
        [Min(1f)] public float laserMaxDistance = 20f;
        [Min(0f)] public float laserCooldown = 5.0f;
        public bool aimLaserAtTarget = true;
        [Min(0.5f)] public float laserTrackSpeed = 6.5f;
        public bool slowTrackWhileFiring = false;
        [Min(0f)] public float firingTrackSpeed = 1.2f;
        public Vector2 eyeFirePointOffset = new Vector2(0.55f, 0.55f);

        [Header("Sudden Dash / Charge Knockback")]
        [Min(1f)] public float dashTriggerRange = 9.5f;
        [Min(0.05f)] public float dashWindupDuration = 0.4f;
        [Min(1f)] public float dashSpeed = 14.5f;
        [Min(0.1f)] public float dashDuration = 0.42f;
        [Min(0f)] public float dashRecoverDuration = 0.55f;
        [Min(0.5f)] public float dashCooldown = 3.5f;
        [Min(0f)] public float dashDamage = 10f;
        public Vector2 dashKnockback = new Vector2(14f, 5.5f);
        public Vector2 dashHitboxSize = new Vector2(1.85f, 2.15f);

        [Header("Audio")]
        public AudioClip punchSfx;
        [Range(0f, 1f)] public float punchSfxVolume = 0.95f;
        [Range(0.5f, 1.5f)] public float punchSfxBasePitch = 0.85f;
        [Range(0f, 0.25f)] public float punchSfxPitchVariance = 0.06f;

        private void OnValidate()
        {
            if (loseTargetRange < detectionRange)
            {
                loseTargetRange = detectionRange;
            }

            if (laserLockOnBeforeFire > laserTelegraphDuration)
            {
                laserLockOnBeforeFire = laserTelegraphDuration;
            }
        }
    }
}
