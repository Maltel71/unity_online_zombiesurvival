using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;
using System.Collections.Generic;

/// <summary>
/// Attach to the player prefab.
/// Works with manually placed buttons in Canvas_TrainShop.
/// </summary>
public class TrainShopUI : NetworkBehaviour
{
    [System.Serializable]
    public class ShopEntry
    {
        public ShopItemData item;
        public Button buyButton;
        public TextMeshProUGUI costText;   // optional, shows cost
        public TextMeshProUGUI nameText;   // optional, shows display name
    }

    [Header("References")]
    [SerializeField] private GameObject _shopCanvas;

    [Header("Shop Items")]
    [SerializeField] private ShopEntry[] _entries;

    private ResourceManager _resourceManager;
    private PlayerInventory _inventory;

    private readonly Dictionary<string, int> _itemSlots = new();
    private readonly List<ShopItemData> _allItems = new();

    public List<ShopItemData> AllItems => _allItems;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        _resourceManager = GetComponent<ResourceManager>();
        _inventory = GetComponent<PlayerInventory>();

        // Register all items into inventory slots (same order on all clients)
        foreach (var entry in _entries)
        {
            if (entry.item == null) continue;
            int slot = _inventory.RegisterKey(entry.item.itemKey);
            _itemSlots[entry.item.itemKey] = slot;
            _allItems.Add(entry.item);
        }

        if (!IsOwner)
        {
            if (_shopCanvas != null) _shopCanvas.SetActive(false);
            enabled = false;
            return;
        }

        // Wire up buttons and fill static text
        foreach (var entry in _entries)
        {
            if (entry.item == null || entry.buyButton == null) continue;

            if (entry.nameText != null) entry.nameText.text = entry.item.displayName;
            if (entry.costText != null) entry.costText.text = $"Cost: {entry.item.cost}";

            var captured = entry;
            entry.buyButton.onClick.AddListener(() => BuyItem(captured.item));
        }

        if (_shopCanvas != null) _shopCanvas.SetActive(false);
    }

    private void Update()
    {
        if (!IsOwner || _shopCanvas == null || !_shopCanvas.activeSelf) return;
        RefreshButtons();
    }

    private void RefreshButtons()
    {
        var controller = GetComponent<TopDownPlayerController>();
        foreach (var entry in _entries)
        {
            if (entry.item == null || entry.buyButton == null) continue;
            bool canAfford = _resourceManager.Money >= entry.item.cost;
            bool notMaxGrenades = !entry.item.isGrenade || controller == null ||
                                  controller.CurrentGrenades < controller.MaxGrenades;
            entry.buyButton.interactable = canAfford && notMaxGrenades;
        }
    }

    private void BuyItem(ShopItemData item)
    {
        if (_resourceManager.Money < item.cost) return;

        if (item.isGrenade)
        {
            var controller = GetComponent<TopDownPlayerController>();
            if (controller == null) return;
            // Dont buy if already at max
            if (controller.CurrentGrenades >= controller.MaxGrenades) return;
            BuyGrenadeServerRpc(item.cost);
        }
        else
        {
            int slot = _itemSlots[item.itemKey];
            BuyItemServerRpc(slot, item.cost);
        }
    }

    [ServerRpc]
    private void BuyGrenadeServerRpc(int cost)
    {
        if (_resourceManager.Money < cost) return;
        var controller = GetComponent<TopDownPlayerController>();
        if (controller == null || controller.CurrentGrenades >= controller.MaxGrenades) return;
        _resourceManager.AddMoneyServerRpc(-cost);
        controller.AddGrenadesServerRpc(1);
    }

    [ServerRpc]
    private void BuyItemServerRpc(int slot, int cost)
    {
        if (_resourceManager.Money < cost) return;
        _resourceManager.AddMoneyServerRpc(-cost);
        _inventory.AddItemServerRpc(slot, 1);
    }

    public void OpenShop()
    {
        if (_shopCanvas != null) _shopCanvas.SetActive(true);
        RefreshButtons();
    }

    public void CloseShop()
    {
        if (_shopCanvas != null) _shopCanvas.SetActive(false);
    }

    public int GetSlot(string key) => _itemSlots.TryGetValue(key, out int s) ? s : -1;
}