using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public class TurretPlacementManager : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject _turretPrefab;
    [SerializeField] private GameObject _turretGhostPrefab;
    [SerializeField] private Camera _playerCamera;

    [Header("Settings")]
    [SerializeField] private int _turretCost = 50;
    [SerializeField] private LayerMask _groundLayer;

    [Header("Placement Audio")]
    [SerializeField] private AudioClip _placementSound;
    [SerializeField] private AudioSource _audioSource;
    [SerializeField][Range(0f, 1f)] private float _placementSoundVolume = 0.5f;

    private ResourceManager _resourceManager;
    private GameObject _currentGhost;
    private bool _isPlacementMode = false;
    private InputAction _leftClickAction;
    private InputAction _rightClickAction;

    public int TurretCost => _turretCost;

    private void Awake()
    {
        _resourceManager = GetComponent<ResourceManager>();

        if (_playerCamera == null)
        {
            _playerCamera = GetComponentInChildren<Camera>();
        }

        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
        }

        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 0f; // 2D sound for UI-like placement
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner) return;

        _leftClickAction = InputSystem.actions.FindAction("Fire");
        _rightClickAction = InputSystem.actions.FindAction("Shove");
    }

    private void Update()
    {
        if (!IsOwner) return;
        if (!_isPlacementMode) return;

        UpdateGhostPosition();

        // Left click to place
        if (_leftClickAction != null && _leftClickAction.WasPressedThisFrame())
        {
            PlaceTurret();
        }

        // Right click to cancel
        if (_rightClickAction != null && _rightClickAction.WasPressedThisFrame())
        {
            CancelPlacement();
        }
    }

    public void StartPlacementMode()
    {
        if (!IsOwner) return;
        if (_resourceManager.ScrapMetal < _turretCost)
        {
            Debug.Log("[TURRET] Not enough scrap metal!");
            return;
        }

        _isPlacementMode = true;

        // Create ghost
        if (_turretGhostPrefab != null)
        {
            _currentGhost = Instantiate(_turretGhostPrefab);
        }

        Debug.Log("[TURRET] Placement mode started");
    }

    private void UpdateGhostPosition()
    {
        if (_currentGhost == null || _playerCamera == null) return;

        Vector3 mousePos = _playerCamera.ScreenToWorldPoint(Input.mousePosition);
        mousePos.z = 0;
        _currentGhost.transform.position = mousePos;
    }

    private void PlaceTurret()
    {
        if (_currentGhost == null) return;

        Vector3 placePosition = _currentGhost.transform.position;

        // Play local placement sound immediately for instant feedback
        if (_audioSource != null && _placementSound != null)
        {
            _audioSource.PlayOneShot(_placementSound, _placementSoundVolume);
        }

        // Request server to place turret
        PlaceTurretServerRpc(placePosition);

        CancelPlacement();
    }

    [ServerRpc]
    private void PlaceTurretServerRpc(Vector3 position)
    {
        // Check if player has enough resources
        if (_resourceManager.ScrapMetal < _turretCost)
        {
            Debug.Log("[TURRET] Not enough scrap metal on server!");
            return;
        }

        // Deduct cost
        _resourceManager.AddScrapMetalServerRpc(-_turretCost);

        // Spawn turret
        GameObject turret = Instantiate(_turretPrefab, position, Quaternion.identity);
        NetworkObject netObj = turret.GetComponent<NetworkObject>();
        if (netObj != null)
        {
            netObj.Spawn();
        }

        // Trigger placement particle on the turret
        TriggerPlacementParticleClientRpc(netObj.NetworkObjectId);

        // Play placement sound on all OTHER clients (not the one who placed it)
        PlayPlacementSoundClientRpc(new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIdsNativeArray = GetOtherClients()
            }
        });

        Debug.Log("[TURRET] Turret placed!");
    }

    [ClientRpc]
    private void TriggerPlacementParticleClientRpc(ulong turretNetworkId)
    {
        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(turretNetworkId, out NetworkObject turretNetObj))
        {
            // Find the specific placement particle system
            Transform placementParticleTransform = turretNetObj.transform.Find("PartSyst_Placement");
            if (placementParticleTransform != null)
            {
                ParticleSystem placementParticle = placementParticleTransform.GetComponent<ParticleSystem>();
                if (placementParticle != null)
                {
                    placementParticle.Play();
                }
            }
        }
    }

    [ClientRpc]
    private void PlayPlacementSoundClientRpc(ClientRpcParams clientRpcParams = default)
    {
        if (_audioSource != null && _placementSound != null)
        {
            _audioSource.PlayOneShot(_placementSound, _placementSoundVolume);
        }
    }

    private Unity.Collections.NativeArray<ulong> GetOtherClients()
    {
        var allClients = NetworkManager.Singleton.ConnectedClientsIds;
        var otherClients = new System.Collections.Generic.List<ulong>();

        foreach (var clientId in allClients)
        {
            if (clientId != OwnerClientId)
            {
                otherClients.Add(clientId);
            }
        }

        var nativeArray = new Unity.Collections.NativeArray<ulong>(otherClients.Count, Unity.Collections.Allocator.Temp);
        for (int i = 0; i < otherClients.Count; i++)
        {
            nativeArray[i] = otherClients[i];
        }

        return nativeArray;
    }

    private void CancelPlacement()
    {
        _isPlacementMode = false;

        if (_currentGhost != null)
        {
            Destroy(_currentGhost);
        }

        Debug.Log("[TURRET] Placement cancelled");
    }
}