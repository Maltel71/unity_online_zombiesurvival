using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

/// <summary>
/// Attached to the player prefab. Stores bought item counts synced over the network.
/// Items are identified by a string key matching ShopItemData.itemKey.
/// </summary>
public class PlayerInventory : NetworkBehaviour
{
    // We use a simple parallel NetworkList approach: keys + counts kept in sync by index.
    // Since NetworkList doesn't support Dictionary, we sync counts per fixed item slot.
    // Slots are registered at runtime from the shop; index = insertion order.

    // Max distinct item types across all categories
    private const int MaxSlots = 32;

    private NetworkList<int> _counts;

    // Local mapping: itemKey -> slot index (populated by TrainShopUI on owner)
    private readonly Dictionary<string, int> _keyToSlot = new();
    private readonly List<string> _slotToKey = new();

    public event System.Action OnInventoryChanged;

    private void Awake()
    {
        _counts = new NetworkList<int>(
            new int[MaxSlots],
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        _counts.OnListChanged += _ => OnInventoryChanged?.Invoke();
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        _counts.OnListChanged -= _ => OnInventoryChanged?.Invoke();
    }

    /// <summary>Register an item key to a slot index. Must be called in same order on all clients.</summary>
    public int RegisterKey(string key)
    {
        if (_keyToSlot.TryGetValue(key, out int existing))
            return existing;

        int slot = _slotToKey.Count;
        _keyToSlot[key] = slot;
        _slotToKey.Add(key);
        return slot;
    }

    public int GetCount(string key)
    {
        if (!_keyToSlot.TryGetValue(key, out int slot)) return 0;
        return slot < _counts.Count ? _counts[slot] : 0;
    }

    public int GetCount(int slot) => slot < _counts.Count ? _counts[slot] : 0;

    [ServerRpc(RequireOwnership = false)]
    public void AddItemServerRpc(int slot, int amount)
    {
        if (slot < 0 || slot >= _counts.Count) return;
        _counts[slot] += amount;
    }

    // Called server-side directly when placing (no ownership required)
    public void RemoveItem(int slot, int amount = 1)
    {
        if (!IsServer) return;
        if (slot < 0 || slot >= _counts.Count) return;
        _counts[slot] = Mathf.Max(0, _counts[slot] - amount);
    }
}