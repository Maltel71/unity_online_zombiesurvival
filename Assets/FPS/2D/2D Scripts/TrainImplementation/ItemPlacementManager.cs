using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

/// <summary>
/// Replaces TurretPlacementManager.
/// Handles placing any inventory item (turrets, mines, fertilizer, etc.) from Canvas_PlayerGUI.
/// Left click = place, Right click = cancel.
/// </summary>
public class ItemPlacementManager : NetworkBehaviour
{
    [Header("Placement Audio")]
    [SerializeField] private AudioClip _placementSound;
    [SerializeField] private AudioSource _audioSource;
    [SerializeField][Range(0f, 1f)] private float _placementSoundVolume = 0.5f;

    private Camera _playerCamera;
    private PlayerInventory _inventory;
    private TrainShopUI _shopUI;

    private GameObject _currentGhost;
    private ShopItemData _activeItem;
    private bool _placedThisFrame;

    public bool IsPlacing => _activeItem != null || _placedThisFrame;
    private int _activeSlot = -1;

    private InputAction _leftClickAction;
    private InputAction _rightClickAction;

    private void Awake()
    {
        _playerCamera = GetComponentInChildren<Camera>();

        if (_audioSource == null)
            _audioSource = gameObject.AddComponent<AudioSource>();

        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 0f;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner) { enabled = false; return; }

        _inventory = GetComponent<PlayerInventory>();
        _shopUI = GetComponent<TrainShopUI>();

        _leftClickAction = InputSystem.actions.FindAction("Fire");
        _rightClickAction = InputSystem.actions.FindAction("Shove");
    }

    private void Update()
    {
        if (!IsOwner || _activeItem == null) return;

        UpdateGhostPosition();

        // Ignore clicks on UI elements (prevents buy button from also placing)
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            return;

        if (_leftClickAction != null && _leftClickAction.WasPressedThisFrame())
        {
            // Block placement if item requires grazing area and mouse is outside
            if (_activeItem != null && _activeItem.requiresGrazingArea &&
                !IsInsideGrazingArea(_currentGhost != null ? _currentGhost.transform.position : GetMouseWorldPos()))
                return;

            PlaceItem();
        }

        if (_rightClickAction != null && _rightClickAction.WasPressedThisFrame())
        {
            StartCoroutine(BlockShootingCooldown());
            CancelPlacement();
        }
    }

    public void StartPlacement(string itemKey)
    {
        if (!IsOwner) return;

        // Find item data via TrainShopUI
        ShopItemData item = _shopUI?.AllItems.Find(i => i.itemKey == itemKey);
        if (item == null) { Debug.LogWarning($"[PLACEMENT] Item key '{itemKey}' not found."); return; }

        int slot = _inventory.RegisterKey(itemKey);
        if (_inventory.GetCount(slot) <= 0) return;

        _activeItem = item;
        _activeSlot = slot;

        CancelGhost();
        if (item.ghostPrefab != null)
            _currentGhost = Instantiate(item.ghostPrefab);
    }

    private void UpdateGhostPosition()
    {
        if (_currentGhost == null || _playerCamera == null) return;
        Vector3 mousePos = _playerCamera.ScreenToWorldPoint(Input.mousePosition);
        mousePos.z = 0;
        _currentGhost.transform.position = mousePos;

        // Tint ghost based on placement validity
        if (_activeItem != null && _activeItem.requiresGrazingArea)
        {
            bool valid = IsInsideGrazingArea(mousePos);
            SetGhostTint(valid ? Color.green : Color.red);
        }
    }

    private bool IsInsideGrazingArea(Vector3 position)
    {
        var areas = FindObjectsByType<GrazingArea>(FindObjectsSortMode.None);
        foreach (var area in areas)
        {
            var col = area.GetComponent<CircleCollider2D>();
            if (col == null) continue;
            float dist = Vector2.Distance(position, area.transform.position);
            if (dist <= col.radius * area.transform.lossyScale.x)
                return true;
        }
        return false;
    }

    private void SetGhostTint(Color color)
    {
        if (_currentGhost == null) return;
        foreach (var sr in _currentGhost.GetComponentsInChildren<SpriteRenderer>())
            sr.color = color;
    }

    private void PlaceItem()
    {
        StartCoroutine(BlockShootingCooldown());
        Vector3 pos = _currentGhost != null
            ? _currentGhost.transform.position
            : GetMouseWorldPos();

        _audioSource?.PlayOneShot(_placementSound, _placementSoundVolume);

        PlaceItemServerRpc(_activeSlot, pos);
        CancelPlacement();
    }

    [ServerRpc]
    private void PlaceItemServerRpc(int slot, Vector3 position)
    {
        if (_inventory.GetCount(slot) <= 0) return;

        _inventory.RemoveItem(slot);

        // Find item data on server via slot index
        ShopItemData item = GetItemBySlot(slot);
        if (item?.placePrefab == null) return;

        GameObject placed = Instantiate(item.placePrefab, position, Quaternion.identity);
        var netObj = placed.GetComponent<NetworkObject>();
        netObj?.Spawn();

        PlayPlacementSoundClientRpc(new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIdsNativeArray = GetOtherClients()
            }
        });
    }

    [ClientRpc]
    private void PlayPlacementSoundClientRpc(ClientRpcParams _ = default)
        => _audioSource?.PlayOneShot(_placementSound, _placementSoundVolume);

    private ShopItemData GetItemBySlot(int slot)
    {
        var allItems = GetComponent<TrainShopUI>()?.AllItems;
        if (allItems == null || slot >= allItems.Count) return null;
        return allItems[slot];
    }

    private System.Collections.IEnumerator BlockShootingCooldown()
    {
        _placedThisFrame = true;
        yield return new WaitForSeconds(0.3f);
        _placedThisFrame = false;
    }

    public void CancelPlacement()
    {
        _activeItem = null;
        _activeSlot = -1;
        CancelGhost();
    }

    private void CancelGhost()
    {
        if (_currentGhost != null) Destroy(_currentGhost);
        _currentGhost = null;
    }

    private Vector3 GetMouseWorldPos()
    {
        if (_playerCamera == null) return Vector3.zero;
        Vector3 p = _playerCamera.ScreenToWorldPoint(Input.mousePosition);
        p.z = 0;
        return p;
    }

    private Unity.Collections.NativeArray<ulong> GetOtherClients()
    {
        var ids = NetworkManager.Singleton.ConnectedClientsIds;
        var list = new System.Collections.Generic.List<ulong>();
        foreach (var id in ids)
            if (id != OwnerClientId) list.Add(id);

        var arr = new Unity.Collections.NativeArray<ulong>(list.Count, Unity.Collections.Allocator.Temp);
        for (int i = 0; i < list.Count; i++) arr[i] = list[i];
        return arr;
    }
}