using MiniJam.Combat;
using UnityEngine;

namespace MiniJam.Enemies.Spider
{
    /// <summary>
    /// Temporarily immobilizes a webbed target for the configured duration (default 2s)
    /// and displays the trap/break web sprite overlay on top of the target.
    /// </summary>
    public class WebSnareEffect : MonoBehaviour
    {
        private const float BreakVisualDuration = 0.25f;

        private Rigidbody2D _rb;
        private IDamageable _damageable;
        private IImmobilizable _immobilizable;
        private RigidbodyConstraints2D _savedConstraints;
        private bool _hasSavedConstraints;
        private Vector3 _lockedPosition;
        private bool _isSnared;
        private float _snareTimer;
        private float _breakTimer;

        private GameObject _overlayObject;
        private SpriteRenderer _overlayRenderer;
        private Sprite _trapSprite;
        private Sprite _breakSprite;

        public bool IsSnared => _isSnared;
        public float RemainingDuration => _isSnared ? Mathf.Max(0f, _snareTimer) : 0f;

        public static WebSnareEffect ApplyTo(
            GameObject target,
            float duration,
            Sprite trapSprite,
            Sprite breakSprite,
            GameObject source)
        {
            if (target == null || duration <= 0f)
            {
                return null;
            }

            WebSnareEffect effect = target.GetComponent<WebSnareEffect>();
            if (effect == null)
            {
                effect = target.AddComponent<WebSnareEffect>();
            }

            effect.BeginSnare(duration, trapSprite, breakSprite, source);
            return effect;
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _damageable = GetComponentInParent<IDamageable>();
            _immobilizable = GetComponentInParent<IImmobilizable>();
        }

        public void BeginSnare(float duration, Sprite trapSprite, Sprite breakSprite, GameObject source)
        {
            _trapSprite = trapSprite;
            _breakSprite = breakSprite;
            _snareTimer = Mathf.Max(_snareTimer, duration);
            _breakTimer = 0f;

            if (_immobilizable != null)
            {
                _immobilizable.ApplyImmobilize(duration, source);
            }

            if (!_isSnared)
            {
                _isSnared = true;
                _lockedPosition = transform.position;

                if (_rb != null)
                {
                    _savedConstraints = _rb.constraints;
                    _hasSavedConstraints = true;
                    _rb.linearVelocity = Vector2.zero;
                    _rb.constraints = _savedConstraints | RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezePositionY;
                }
            }

            EnsureOverlay();
            if (_overlayRenderer != null)
            {
                _overlayRenderer.sprite = _trapSprite;
                _overlayRenderer.color = Color.white;
                _overlayRenderer.enabled = _trapSprite != null;
                _overlayObject.transform.localScale = Vector3.one;
            }
        }

        private void Update()
        {
            if (_isSnared)
            {
                if (_damageable != null && !_damageable.IsAlive)
                {
                    ReleaseSnare(false);
                    return;
                }

                _snareTimer -= Time.deltaTime;

                if (_overlayRenderer != null && _overlayRenderer.enabled)
                {
                    float pulse = 1f + Mathf.Sin(Time.time * 16f) * 0.03f;
                    _overlayObject.transform.localScale = new Vector3(pulse, pulse, 1f);
                }

                if (_snareTimer <= 0f)
                {
                    ReleaseSnare(true);
                }
                return;
            }

            if (_breakTimer > 0f)
            {
                _breakTimer -= Time.deltaTime;
                if (_overlayRenderer != null)
                {
                    float t = Mathf.Clamp01(_breakTimer / BreakVisualDuration);
                    float expand = Mathf.Lerp(1.22f, 1f, t);
                    _overlayObject.transform.localScale = new Vector3(expand, expand, 1f);
                    Color c = Color.white;
                    c.a = t;
                    _overlayRenderer.color = c;
                }

                if (_breakTimer <= 0f && _overlayRenderer != null)
                {
                    _overlayRenderer.enabled = false;
                }
            }
        }

        private void FixedUpdate()
        {
            if (!_isSnared)
            {
                return;
            }

            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
            }
            else if (_immobilizable == null)
            {
                transform.position = _lockedPosition;
            }
        }

        private void OnDisable()
        {
            RestoreConstraints();
        }

        private void OnDestroy()
        {
            RestoreConstraints();
            if (_overlayObject != null)
            {
                Destroy(_overlayObject);
            }
        }

        private void ReleaseSnare(bool playBreakVisual)
        {
            _isSnared = false;
            _snareTimer = 0f;
            RestoreConstraints();

            if (playBreakVisual && _overlayRenderer != null && _breakSprite != null)
            {
                _overlayRenderer.sprite = _breakSprite;
                _overlayRenderer.color = Color.white;
                _overlayRenderer.enabled = true;
                _breakTimer = BreakVisualDuration;
            }
            else if (_overlayRenderer != null)
            {
                _overlayRenderer.enabled = false;
                _breakTimer = 0f;
            }
        }

        private void RestoreConstraints()
        {
            if (_hasSavedConstraints && _rb != null)
            {
                _rb.constraints = _savedConstraints;
                _hasSavedConstraints = false;
            }
        }

        private void EnsureOverlay()
        {
            if (_overlayObject != null)
            {
                return;
            }

            _overlayObject = new GameObject("WebTrapOverlay");
            _overlayObject.transform.SetParent(transform, false);
            Collider2D col = GetComponent<Collider2D>();
            Vector2 centerOffset = col != null ? col.offset : Vector2.zero;
            _overlayObject.transform.localPosition = new Vector3(centerOffset.x, centerOffset.y, -0.05f);
            _overlayRenderer = _overlayObject.AddComponent<SpriteRenderer>();
            _overlayRenderer.sortingOrder = 15;
        }
    }
}
