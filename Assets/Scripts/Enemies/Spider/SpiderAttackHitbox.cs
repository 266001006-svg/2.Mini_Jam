using System;
using UnityEngine;

namespace MiniJam.Enemies.Spider
{
    /// <summary>
    /// Trigger hitbox placed on attack child objects tagged "damage".
    /// Activated only during the active attack frames of the enemy.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class SpiderAttackHitbox : MonoBehaviour
    {
        public const string DamageTag = "damage";

        private Collider2D _collider;
        public event Action<Collider2D> OnTargetTouched;

        private void Awake()
        {
            _collider = GetComponent<Collider2D>();
            _collider.isTrigger = true;
            TryApplyDamageTag();
        }

        public void SetActiveHitbox(bool active)
        {
            if (_collider == null)
            {
                _collider = GetComponent<Collider2D>();
            }

            if (_collider != null)
            {
                _collider.enabled = active;
            }

            if (gameObject.activeSelf != active)
            {
                gameObject.SetActive(active);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other != null)
            {
                OnTargetTouched?.Invoke(other);
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (other != null)
            {
                OnTargetTouched?.Invoke(other);
            }
        }

        private void TryApplyDamageTag()
        {
            try
            {
                if (!CompareTag(DamageTag))
                {
                    tag = DamageTag;
                }
            }
            catch (UnityException)
            {
                // Tag will be registered by the Editor builder.
            }
        }
    }
}
