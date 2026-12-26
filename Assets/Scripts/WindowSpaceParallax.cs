using UnityEngine;

namespace ForestShip
{
    /// <summary>
    /// Infinite, seamlessly repeating 2D parallax for the space background behind a window frame.
    /// Automatically tiles the SpriteRenderer 3x horizontally and wraps its offset modulo the
    /// single-tile width so the starfield never runs out during drift or camera movement.
    /// </summary>
    public class WindowSpaceParallax : MonoBehaviour
    {
        [Tooltip("Camera to follow. Leave empty to automatically use Camera.main.")]
        [SerializeField] private Transform targetCamera;

        [Tooltip("0 = locked to world (no parallax). 0.85 = very far away (moves slowly behind window). 1 = locked to camera.")]
        [Range(0f, 1f)]
        [SerializeField] private float parallaxX = 0.85f;

        [Tooltip("Vertical parallax factor. Keep low or 0 for horizontal-only scrolling.")]
        [Range(0f, 1f)]
        [SerializeField] private float parallaxY = 0.25f;

        [Tooltip("Optional constant slow drift in world units/sec (e.g. X = -0.04).")]
        [SerializeField] private Vector2 idleDrift = new Vector2(-0.04f, 0f);

        private SpriteRenderer _sr;
        private float _tileWidth;
        private float _tileHeight;
        private Vector3 _startPos;
        private Vector3 _camStartPos;
        private Vector2 _driftOffset;

        private void Start()
        {
            if (targetCamera == null && Camera.main != null)
            {
                targetCamera = Camera.main.transform;
            }

            _startPos = transform.position;
            if (targetCamera != null)
            {
                _camStartPos = targetCamera.position;
            }

            _sr = GetComponent<SpriteRenderer>();
            if (_sr != null && _sr.sprite != null)
            {
                _tileWidth = _sr.sprite.bounds.size.x;
                _tileHeight = _sr.sprite.bounds.size.y;

                // Tile 3x3 so wrapping X and Y modulo tile size never exposes an empty edge
                // at any camera X or camera Y position.
                _sr.drawMode = SpriteDrawMode.Tiled;
                _sr.size = new Vector2(_tileWidth * 3f, _tileHeight * 3f);
            }
        }

        private void LateUpdate()
        {
            if (targetCamera == null) return;

            _driftOffset += idleDrift * Time.deltaTime;
            Vector3 camDelta = targetCamera.position - _camStartPos;

            float finalX = _startPos.x + camDelta.x * parallaxX + _driftOffset.x;
            float finalY = _startPos.y + camDelta.y * parallaxY + _driftOffset.y;

            if (_tileWidth > 0.001f)
            {
                float relX = finalX - _startPos.x;
                finalX = _startPos.x + Mathf.Repeat(relX, _tileWidth) - _tileWidth * 0.5f;
            }

            if (_tileHeight > 0.001f)
            {
                float relY = finalY - _startPos.y;
                finalY = _startPos.y + Mathf.Repeat(relY, _tileHeight) - _tileHeight * 0.5f;
            }

            transform.position = new Vector3(finalX, finalY, _startPos.z);
        }
    }
}
