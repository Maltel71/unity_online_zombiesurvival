using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;
using System.Collections.Generic;

/// <summary>
/// Attach to the player prefab.
/// Manages Canvas_PlayerGUI: shows resources + inventory counts + Place buttons.
/// </summary>
public class PlayerGUI : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject _guiCanvas;

    [Header("Resource Texts")]
    [SerializeField] private TextMeshProUGUI _moneyText;
    [SerializeField] private TextMeshProUGUI _scrapMetalText;
    [SerializeField] private TextMeshProUGUI _cheeseText;
    [SerializeField] private TextMeshProUGUI _grenadeText;
    [SerializeField] private TextMeshProUGUI _reviveText;

    [Header("Inventory Buttons")]
    [Tooltip("One entry per placeable item. Match order to TrainShopUI categories.")]
    [SerializeField] private PlacementButtonEntry[] _placementButtons;

    [System.Serializable]
    public class PlacementButtonEntry
    {
        public string itemKey;
        public Button placeButton;
        public TextMeshProUGUI amountText;
    }

    private ResourceManager _resourceManager;
    private PlayerInventory _inventory;
    private ItemPlacementManager _placementManager;
    private PlayerHealth _playerHealth;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner)
        {
            if (_guiCanvas != null) _guiCanvas.SetActive(false);
            enabled = false;
            return;
        }

        _resourceManager = GetComponent<ResourceManager>();
        _inventory = GetComponent<PlayerInventory>();
        _placementManager = GetComponent<ItemPlacementManager>();
        _playerHealth = GetComponent<PlayerHealth>();

        _inventory.OnInventoryChanged += RefreshInventoryButtons;

        // Wire place buttons
        foreach (var entry in _placementButtons)
        {
            var capturedEntry = entry;
            entry.placeButton?.onClick.AddListener(() => StartPlacement(capturedEntry.itemKey));
        }
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        if (_inventory != null) _inventory.OnInventoryChanged -= RefreshInventoryButtons;
    }

    private void Update()
    {
        if (!IsOwner) return;

        // Hide GUI when dead/downed
        if (_guiCanvas != null && _playerHealth != null)
            _guiCanvas.SetActive(!_playerHealth.IsDead && !_playerHealth.IsDowned);

        RefreshResourceTexts();
        RefreshInventoryButtons();
        UpdateReviveText();
    }

    private void RefreshResourceTexts()
    {
        if (_resourceManager == null) return;
        if (_moneyText != null) _moneyText.text = $"Money: {_resourceManager.Money}";
        if (_scrapMetalText != null) _scrapMetalText.text = $"ScrapMetal: {_resourceManager.ScrapMetal}";
        if (_cheeseText != null) _cheeseText.text = $"Cheese: {_resourceManager.Cheese}";

        if (_grenadeText != null)
        {
            var controller = GetComponent<TopDownPlayerController>();
            if (controller != null)
                _grenadeText.text = $"Grenades: {controller.CurrentGrenades}";
        }
    }

    private void RefreshInventoryButtons()
    {
        if (_inventory == null) return;

        foreach (var entry in _placementButtons)
        {
            int count = _inventory.GetCount(entry.itemKey);
            if (entry.amountText != null) entry.amountText.text = count.ToString();
            if (entry.placeButton != null) entry.placeButton.interactable = count > 0;
        }
    }

    private void UpdateReviveText()
    {
        if (_reviveText == null) return;
        var health = GetComponent<PlayerHealth>();
        if (health != null)
            _reviveText.gameObject.SetActive(health.CanRevive);
    }

    private void StartPlacement(string itemKey)
    {
        if (_placementManager == null) return;
        _placementManager.StartPlacement(itemKey);
    }
}