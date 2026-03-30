using UnityEngine;

[CreateAssetMenu(fileName = "ShopItem", menuName = "Shop/ShopItemData")]
public class ShopItemData : ScriptableObject
{
    [Tooltip("Unique key used to track inventory slot. Must be unique across ALL items.")]
    public string itemKey;

    public string displayName;
    public int cost = 50;

    [Tooltip("Prefab spawned when placed in the world.")]
    public GameObject placePrefab;

    [Tooltip("Ghost prefab shown while placing. Optional.")]
    public GameObject ghostPrefab;

    [Tooltip("If true, buying adds directly to grenade count instead of inventory.")]
    public bool isGrenade;

    [Tooltip("If true, can only be placed inside a GrazingArea.")]
    public bool requiresGrazingArea;
}