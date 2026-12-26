using UnityEngine;

namespace ForestShip
{
    /// <summary>
    /// Subtle ambient breathing pulse for the exit door status indicator or glow sprites.
    /// Safe to leave attached with no target assigned (uses its own SpriteRenderer).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class AmbientGlowPulse : MonoBehaviour
    {
        [SerializeField] private float minAlpha = 0.78f;
        [SerializeField] private float maxAlpha = 1.0f;
        [SerializeField] private float pulseSpeed = 1.6f;
        [SerializeField] private float phaseOffset = 0f;

        private SpriteRenderer _sr;
        private Color _baseColor;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _baseColor = _sr.color;
        }

        private void Update()
        {
            float t = (Mathf.Sin(Time.time * pulseSpeed + phaseOffset) + 1f) * 0.5f;
            Color c = _baseColor;
            c.a = Mathf.Lerp(minAlpha, maxAlpha, t);
            _sr.color = c;
        }
    }
}
