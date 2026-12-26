using UnityEngine;
using UnityEngine.UI;

namespace MiniJam.Parkour
{
    public class TestParkourHUD : MonoBehaviour
    {
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerParkourController playerController;
        [SerializeField] private Image healthBarFill;
        [SerializeField] private Text healthText;
        [SerializeField] private Text dashStatusText;

        private void Start()
        {
            if (playerHealth == null)
            {
                playerHealth = FindFirstObjectByType<PlayerHealth>();
            }

            if (playerController == null)
            {
                playerController = FindFirstObjectByType<PlayerParkourController>();
            }

            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged += HandleHealthChanged;
                HandleHealthChanged(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            }
        }

        private void OnDestroy()
        {
            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged -= HandleHealthChanged;
            }
        }

        private void Update()
        {
            if (dashStatusText != null && playerController != null)
            {
                bool ready = playerController.DashCooldownNormalized <= 0.01f;
                dashStatusText.text = ready ? "DASH: HAZIR" : "DASH: DOLUYOR...";
                dashStatusText.color = ready ? new Color(0.45f, 0.95f, 1f, 1f) : new Color(0.75f, 0.75f, 0.75f, 0.85f);
            }
        }

        private void HandleHealthChanged(int current, int max)
        {
            if (healthBarFill != null && max > 0)
            {
                float ratio = Mathf.Clamp01((float)current / max);
                healthBarFill.fillAmount = ratio;
                healthBarFill.color = Color.Lerp(new Color(0.95f, 0.2f, 0.2f), new Color(0.25f, 0.9f, 0.4f), ratio);
            }

            if (healthText != null)
            {
                healthText.text = $"CAN: {current} / {max}";
            }
        }
    }
}
