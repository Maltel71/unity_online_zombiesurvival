using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(Collider), typeof(Rigidbody))]
public class CarriableObject : NetworkBehaviour
{
    [Header("Break Force Settings")]
    [SerializeField] private float _breakForce = 5f;

    [Header("Carry Settings")]
    [SerializeField] private float _linearDamping = 10f;
    [SerializeField] private float _angularDamping = 10f;

    private Rigidbody _rb;
    private Collider _col;

    private NetworkVariable<bool> _isBeingCarried = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<ulong> _carrierClientId = new NetworkVariable<ulong>(ulong.MaxValue,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public bool IsBeingCarried => _isBeingCarried.Value;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _col = GetComponent<Collider>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        _isBeingCarried.OnValueChanged += OnCarryStateChanged;
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        _isBeingCarried.OnValueChanged -= OnCarryStateChanged;
    }

    [ServerRpc(RequireOwnership = false)]
    public void StartCarryingServerRpc(ulong carrierClientId)
    {
        _isBeingCarried.Value = true;
        _carrierClientId.Value = carrierClientId;

        ApplyCarryPhysics();
    }

    [ServerRpc(RequireOwnership = false)]
    public void StopCarryingServerRpc()
    {
        _isBeingCarried.Value = false;
        _carrierClientId.Value = ulong.MaxValue;

        ResetPhysics();
    }

    private void OnCarryStateChanged(bool oldValue, bool newValue)
    {
        if (newValue)
        {
            ApplyCarryPhysics();
        }
        else
        {
            ResetPhysics();
        }
    }

    private void ApplyCarryPhysics()
    {
        if (_rb != null)
        {
            _rb.isKinematic = false;
            _rb.useGravity = false;
            _rb.freezeRotation = true;
            _rb.linearDamping = _linearDamping;
            _rb.angularDamping = _angularDamping;
        }
    }

    private void ResetPhysics()
    {
        if (_rb != null)
        {
            _rb.useGravity = true;
            _rb.freezeRotation = false;
            _rb.linearDamping = 0f;
            _rb.angularDamping = 0.05f;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!IsServer || !_isBeingCarried.Value) return;

        float impactForce = collision.relativeVelocity.magnitude * _rb.mass;

        if (impactForce > _breakForce)
        {
            var carrierObject = NetworkManager.Singleton.SpawnManager.GetPlayerNetworkObject(_carrierClientId.Value);
            if (carrierObject != null)
            {
                var carryController = carrierObject.GetComponent<ObjectCarryController>();
                if (carryController != null)
                {
                    carryController.ForceDropObjectServerRpc();
                }
            }
        }
    }
}