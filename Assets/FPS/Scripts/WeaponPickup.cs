using Unity.Netcode;
using UnityEngine;

public class WeaponPickup : NetworkBehaviour
{
    [Header("Weapon Settings")]
    [SerializeField] private string _weaponName = "AK5c_Malte_01";
    [SerializeField] private float _pickupRange = 2f;

    [Header("Visual")]
    [SerializeField] private GameObject _visualMesh;

    private NetworkVariable<bool> _isPickedUp = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private bool _hasAppliedInitialState = false;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        _isPickedUp.OnValueChanged += OnPickupStateChanged;

        // Apply current state for late-joiners
        if (_isPickedUp.Value && !_hasAppliedInitialState)
        {
            _hasAppliedInitialState = true;
            HidePickup();
        }
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        _isPickedUp.OnValueChanged -= OnPickupStateChanged;
    }

    private void OnPickupStateChanged(bool oldValue, bool newValue)
    {
        if (newValue && !_hasAppliedInitialState)
        {
            _hasAppliedInitialState = true;
            HidePickup();
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, _pickupRange);
    }

    public bool CanPickup(Vector3 playerPosition)
    {
        if (_isPickedUp.Value) return false;
        float distance = Vector3.Distance(transform.position, playerPosition);
        return distance <= _pickupRange;
    }

    public string GetWeaponName()
    {
        return _weaponName;
    }

    [ServerRpc(RequireOwnership = false)]
    public void PickupServerRpc()
    {
        if (_isPickedUp.Value) return;

        Debug.Log($"[WEAPON PICKUP] Picking up {_weaponName}");
        _isPickedUp.Value = true;

        // Despawn after short delay to ensure state syncs
        Invoke(nameof(DespawnPickup), 0.2f);
    }

    private void DespawnPickup()
    {
        NetworkObject netObj = GetComponent<NetworkObject>();
        if (netObj != null && netObj.IsSpawned)
        {
            Debug.Log($"[WEAPON PICKUP] Despawning {_weaponName}");
            netObj.Despawn(true);
        }
    }

    private void HidePickup()
    {
        Debug.Log($"[WEAPON PICKUP] Hiding pickup {_weaponName}");

        if (_visualMesh != null)
        {
            _visualMesh.SetActive(false);
        }

        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.enabled = false;
        }
    }
}