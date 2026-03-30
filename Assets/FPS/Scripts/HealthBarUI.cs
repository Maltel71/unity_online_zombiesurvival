using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;

public class HealthBarUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image _healthBarFill;
    [SerializeField] private Canvas _healthCanvas;

    [Header("Settings")]
    [SerializeField] private int _maxHealth = 100;

    private FPSPlayerController _playerController;

    private void Start()
    {
        _playerController = GetComponentInParent<FPSPlayerController>();

        if (_playerController == null)
        {
            Debug.LogError("HealthBarUI: FPSPlayerController not found in parent!");
            return;
        }

        // Only show health bar for the local player
        if (_healthCanvas != null && _playerController.TryGetComponent<NetworkBehaviour>(out var netBehaviour))
        {
            _healthCanvas.enabled = netBehaviour.IsOwner;
        }

        // Subscribe to health changes
        var healthNetworkVar = _playerController.GetHealthNetworkVariable();
        if (healthNetworkVar != null)
        {
            healthNetworkVar.OnValueChanged += OnHealthChanged;
            UpdateHealthBar(healthNetworkVar.Value);
        }
    }

    private void OnDestroy()
    {
        if (_playerController != null)
        {
            var healthNetworkVar = _playerController.GetHealthNetworkVariable();
            if (healthNetworkVar != null)
            {
                healthNetworkVar.OnValueChanged -= OnHealthChanged;
            }
        }
    }

    private void OnHealthChanged(int oldHealth, int newHealth)
    {
        UpdateHealthBar(newHealth);
    }

    private void UpdateHealthBar(int currentHealth)
    {
        if (_healthBarFill != null)
        {
            float fillAmount = Mathf.Clamp01((float)currentHealth / (float)_maxHealth);
            _healthBarFill.fillAmount = fillAmount;
        }
    }
}