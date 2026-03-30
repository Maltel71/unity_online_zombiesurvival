using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;

public class TurretPlacementUI : MonoBehaviour // Changed from NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Button _turretButton;
    [SerializeField] private TextMeshProUGUI _costText;

    private ResourceManager _resourceManager;
    private TurretPlacementManager _placementManager;

    private void Start()
    {
        if (_turretButton != null)
        {
            _turretButton.onClick.AddListener(OnTurretButtonClicked);
        }
    }

    private void Update()
    {
        // Find local player's managers if not found yet
        if (_resourceManager == null || _placementManager == null)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClient != null)
            {
                var localPlayer = NetworkManager.Singleton.LocalClient.PlayerObject;
                if (localPlayer != null)
                {
                    _resourceManager = localPlayer.GetComponent<ResourceManager>();
                    _placementManager = localPlayer.GetComponent<TurretPlacementManager>();
                }
            }
        }

        // Update button state and cost text
        if (_turretButton != null && _resourceManager != null && _placementManager != null)
        {
            int turretCost = _placementManager.TurretCost;
            _turretButton.interactable = _resourceManager.ScrapMetal >= turretCost;

            if (_costText != null)
            {
                _costText.text = $"Turret ({turretCost})";
            }
        }
    }

    private void OnTurretButtonClicked()
    {
        if (_placementManager != null)
        {
            _placementManager.StartPlacementMode();
        }
    }
}