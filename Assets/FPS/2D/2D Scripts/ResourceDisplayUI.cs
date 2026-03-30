using UnityEngine;
using TMPro;
using Unity.Netcode;
using UnityEngine.UI;

public class ResourceDisplayUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI _scrapMetalText;
    [SerializeField] private TextMeshProUGUI _cheeseText;
    [SerializeField] private TextMeshProUGUI _grenadeText;

    private ResourceManager _resourceManager;
    private TopDownPlayerController _playerController;
    private Canvas _playerGUICanvas;

    private void Start()
    {
        _playerGUICanvas = GetComponent<Canvas>();
    }

    private void Update()
    {
        if (_resourceManager == null || _playerController == null)
        {
            if (NetworkManager.Singleton?.LocalClient?.PlayerObject is { } localPlayer)
            {
                _resourceManager = localPlayer.GetComponent<ResourceManager>();
                _playerController = localPlayer.GetComponent<TopDownPlayerController>();
            }
        }

        if (_playerGUICanvas != null)
        {
            var playerHealth = NetworkManager.Singleton?.LocalClient?.PlayerObject?.GetComponent<PlayerHealth>();
            bool isAlive = playerHealth != null && !playerHealth.IsDead && !playerHealth.IsDowned;
            _playerGUICanvas.enabled = isAlive;
        }

        if (_scrapMetalText != null && _resourceManager != null)
            _scrapMetalText.text = $"ScrapMetal: {_resourceManager.ScrapMetal}";

        if (_cheeseText != null && _resourceManager != null)
            _cheeseText.text = $"Cheese: {_resourceManager.Cheese}";

        if (_grenadeText != null && _playerController != null)
            _grenadeText.text = $"Grenades: {_playerController.CurrentGrenades}";
    }
}