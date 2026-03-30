using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class ObjectCarryController : NetworkBehaviour
{
    [Header("Carry Settings")]
    [SerializeField] private float _pickupRange = 3f;
    [SerializeField] private float _carryDistance = 1f;
    [SerializeField] private float _carrySmoothing = 10f;
    [SerializeField] private float _throwForce = 10f;
    [SerializeField] private float _throwTorque = 5f;
    [SerializeField] private LayerMask _carriableLayer = -1;

    [Header("Debug")]
    [SerializeField] private bool _showDebugRays = true;

    private InputAction _pickupAction;
    private InputAction _throwAction;

    private CarriableObject _carriedObject;
    private Camera _playerCamera;
    private WeaponController _weaponController;

    private void Awake()
    {
        _playerCamera = GetComponentInChildren<Camera>();
        _weaponController = GetComponent<WeaponController>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner) return;

        _pickupAction = InputSystem.actions.FindAction("Pickup");
        _throwAction = InputSystem.actions.FindAction("Throw");

        if (_pickupAction != null)
        {
            _pickupAction.Enable();
        }
        else
        {
            Debug.LogError("ObjectCarryController: 'Pickup' input action not found.");
        }

        if (_throwAction != null)
        {
            _throwAction.Enable();
        }
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (!IsOwner) return;

        if (_pickupAction != null && _pickupAction.enabled)
            _pickupAction.Disable();

        if (_throwAction != null && _throwAction.enabled)
            _throwAction.Disable();
    }

    private void Update()
    {
        if (!IsOwner) return;

        HandlePickup();
        HandleThrow();
    }

    private void FixedUpdate()
    {
        if (!IsOwner) return;

        UpdateCarriedObject();
    }

    private void HandlePickup()
    {
        if (_pickupAction == null || !_pickupAction.WasPressedThisFrame()) return;

        if (_carriedObject != null)
        {
            DropObjectServerRpc();
        }
        else
        {
            TryPickupObject();
        }
    }

    private void HandleThrow()
    {
        if (_throwAction == null || !_throwAction.WasPressedThisFrame()) return;

        if (_carriedObject != null)
        {
            ThrowObjectServerRpc(_playerCamera.transform.forward);
        }
    }

    private void TryPickupObject()
    {
        if (_playerCamera == null) return;

        Ray ray = new Ray(_playerCamera.transform.position, _playerCamera.transform.forward);
        RaycastHit hit;

        if (_showDebugRays)
        {
            Debug.DrawRay(ray.origin, ray.direction * _pickupRange, Color.green, 1f);
        }

        if (Physics.Raycast(ray, out hit, _pickupRange, _carriableLayer))
        {
            var carriable = hit.collider.GetComponent<CarriableObject>();
            if (carriable != null && !carriable.IsBeingCarried)
            {
                PickupObjectServerRpc(carriable.NetworkObjectId);
            }
        }
    }

    private void UpdateCarriedObject()
    {
        if (_carriedObject == null || _playerCamera == null) return;

        // Calculate target position in front of camera
        Vector3 targetPosition = _playerCamera.transform.position + _playerCamera.transform.forward * _carryDistance;

        Rigidbody rb = _carriedObject.GetComponent<Rigidbody>();
        if (rb != null)
        {
            // Use spring-based movement for smooth carrying
            Vector3 direction = targetPosition - rb.position;
            Vector3 targetVelocity = direction * _carrySmoothing;

            // Smoothly interpolate to target velocity
            rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, targetVelocity, Time.fixedDeltaTime * 10f);
        }
    }

    [ServerRpc]
    private void PickupObjectServerRpc(ulong objectNetworkId)
    {
        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(objectNetworkId, out NetworkObject netObj))
        {
            var carriable = netObj.GetComponent<CarriableObject>();
            if (carriable != null && !carriable.IsBeingCarried)
            {
                _carriedObject = carriable;
                carriable.StartCarryingServerRpc(OwnerClientId);
                SetCarriedObjectClientRpc(objectNetworkId);

                // Disable weapon when carrying
                if (_weaponController != null)
                {
                    _weaponController.enabled = false;
                }
            }
        }
    }

    [ServerRpc]
    private void DropObjectServerRpc()
    {
        if (_carriedObject != null)
        {
            _carriedObject.StopCarryingServerRpc();
            ClearCarriedObjectClientRpc();
            _carriedObject = null;

            // Re-enable weapon when dropping
            if (_weaponController != null)
            {
                _weaponController.enabled = true;
            }
        }
    }

    [ServerRpc]
    private void ThrowObjectServerRpc(Vector3 direction)
    {
        if (_carriedObject != null)
        {
            _carriedObject.StopCarryingServerRpc();

            Rigidbody rb = _carriedObject.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.AddForce(direction * _throwForce, ForceMode.Impulse);

                // Add random torque like original
                Vector3 randomTorque = new Vector3(
                    Random.Range(-_throwTorque, _throwTorque),
                    Random.Range(-_throwTorque, _throwTorque),
                    Random.Range(-_throwTorque, _throwTorque)
                );
                rb.AddTorque(randomTorque, ForceMode.Impulse);
            }

            ClearCarriedObjectClientRpc();
            _carriedObject = null;

            // Re-enable weapon when throwing
            if (_weaponController != null)
            {
                _weaponController.enabled = true;
            }
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void ForceDropObjectServerRpc()
    {
        if (_carriedObject != null)
        {
            _carriedObject.StopCarryingServerRpc();
            ClearCarriedObjectClientRpc();
            _carriedObject = null;

            // Re-enable weapon when force dropping
            if (_weaponController != null)
            {
                _weaponController.enabled = true;
            }
        }
    }

    [ClientRpc]
    private void SetCarriedObjectClientRpc(ulong objectNetworkId)
    {
        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(objectNetworkId, out NetworkObject netObj))
        {
            _carriedObject = netObj.GetComponent<CarriableObject>();
        }
    }

    [ClientRpc]
    private void ClearCarriedObjectClientRpc()
    {
        _carriedObject = null;
    }

    private void OnDrawGizmos()
    {
        if (_playerCamera != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(_playerCamera.transform.position, _playerCamera.transform.forward * _pickupRange);

            // Draw carry position
            Gizmos.color = Color.cyan;
            Vector3 carryPos = _playerCamera.transform.position + _playerCamera.transform.forward * _carryDistance;
            Gizmos.DrawWireSphere(carryPos, 0.2f);
        }
    }
}