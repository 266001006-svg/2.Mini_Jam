using UnityEngine;

namespace MiniJam.Combat
{
    public readonly struct DamageInfo
    {
        public float Amount { get; }
        public Vector2 Knockback { get; }
        public Vector2 HitPoint { get; }
        public GameObject Source { get; }
        public bool IsCritical { get; }

        public DamageInfo(float amount, Vector2 knockback, Vector2 hitPoint, GameObject source, bool isCritical = false)
        {
            Amount = amount;
            Knockback = knockback;
            HitPoint = hitPoint;
            Source = source;
            IsCritical = isCritical;
        }
    }

    public interface IDamageable
    {
        bool IsAlive { get; }
        void Damage(DamageInfo damageInfo);
    }
}
