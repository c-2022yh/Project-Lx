
using UnityEngine;
using UnityEngine.UI;

public class HealthHUD : MonoBehaviour
{
    private global::ProjectLx.PlayerRuntime.IPlayerHealth playerHealth;

    [SerializeField] private Image healthFill;

    private void Start()
    {
        playerHealth = global::ProjectLx.PlayerRuntime.PlayerServices.Find<global::ProjectLx.PlayerRuntime.IPlayerHealth>();

        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerHealth))
        {
            Debug.LogError("HealthHUD: PlayerHealth를 찾을 수 없습니다.", this);
            return;
        }

        playerHealth.OnHealthChanged += UpdateHealthBar;

        UpdateHealthBar(playerHealth.CurrentHealth, playerHealth.MaxHealth);
    }

    private void OnDestroy()
    {
        if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerHealth))
        {
            playerHealth.OnHealthChanged -= UpdateHealthBar;
        }
    }

    private void UpdateHealthBar(float currentHealth, float maxHealth)
    {
        if (healthFill == null) return;
        

        healthFill.fillAmount = maxHealth > 0 ? (float)currentHealth / maxHealth : 0f;

    }
}