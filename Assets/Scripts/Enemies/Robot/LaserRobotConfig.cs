using UnityEngine;

namespace MiniJam.Enemies.Robot
{
    [CreateAssetMenu(fileName = "LaserRobotConfig", menuName = "MiniJam/Enemies/Laser Robot Config")]
    public class LaserRobotConfig : ScriptableObject
    {
        [Header("Health & Hit Reaction")]
        [Min(1f)] public float maxHealth = 45f;
        [Min(0f)] public float hurtStunDuration = 0.2f;
        [Range(0f, 1f)] public float hurtKnockbackResistance = 0.4f;
        [Min(0f)] public float destroyDelayOnDeath = 1.2f;

        [Header("Detection & Positioning")]
        [Min(1f)] public float detectionRange = 14f;
        [Min(1f)] public float loseTargetRange = 16.5f;
        public bool enablePatrol = true;
        [Min(0f)] public float patrolSpeed = 2.0f;
        [Min(0f)] public float patrolTurnIdleDuration = 0.7f;
        public bool stopAtLedges = true;
        public Vector2 ledgeCheckOffset = new Vector2(0.5f, -0.45f);
        [Min(0.1f)] public float ledgeCheckDistance = 0.85f;
        public Vector2 wallCheckOffset = new Vector2(0.45f, 0f);
        [Min(0.05f)] public float wallCheckDistance = 0.25f;
        public bool followAlly = false;
        [Min(0f)] public float allyFollowSpeed = 2.5f;
        [Min(1f)] public float distanceBehindAlly = 3.5f;

        [Header("Telegraph (Red Aim Line)")]
        [Min(0.1f)] public float telegraphDuration = 3.0f;
        [Min(0f)] public float lockOnTimeBeforeFire = 0.55f;
        public bool aimAtTarget = true;
        [Min(0.5f)] public float aimTrackSpeed = 7.5f;
        public bool reAimBetweenShots = false;

        [Header("Laser Burst")]
        [Min(1)] public int shotCount = 4;
        [Min(0.05f)] public float shotInterval = 0.5f;
        [Min(0f)] public float laserDamage = 5f;
        [Range(0f, 1f)] public float critChance = 0.2f;
        [Min(0f)] public float critLaserDamage = 15f;
        public Vector2 laserKnockback = new Vector2(2.5f, 1.0f);
        [Min(1f)] public float laserMaxDistance = 18f;
        [Min(0.02f)] public float beamVisualDuration = 0.14f;
        [Min(0f)] public float attackCooldown = 2.0f;
        public Vector2 firePointOffset = new Vector2(0.55f, 0.25f);

        [Header("Audio")]
        public AudioClip laserFireSfx;
        [Range(0f, 1f)] public float laserFireSfxVolume = 0.85f;
        [Range(0f, 0.25f)] public float laserFireSfxPitchVariance = 0.06f;

        private void OnValidate()
        {
            if (loseTargetRange < detectionRange)
            {
                loseTargetRange = detectionRange;
            }

            if (lockOnTimeBeforeFire > telegraphDuration)
            {
                lockOnTimeBeforeFire = telegraphDuration;
            }
        }
    }
}
