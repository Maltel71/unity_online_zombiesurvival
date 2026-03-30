using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Linq;

public class RespawningComponent : NetworkBehaviour
{
    [Header("Respawn Settings")]
    [SerializeField] private float _respawnDelay = 1f;
    [SerializeField] private GameObject _deathScreenPanel;

    [Header("Debug/Testing")]
    [SerializeField] private bool _enableKillKey = true;
    [SerializeField] private Key _killKey = Key.P;

    public static System.Action<ulong> OnPlayerDeath;

    private CharacterController _controller;
    private FPSPlayerController _playerController;
    private WeaponController _weaponController;
    private Renderer[] _playerRenderers;
    private bool _isDead = false;

    private NetworkBehaviour _networkBehaviour;

    public ulong OwnerClientId => _networkBehaviour?.OwnerClientId ?? 0;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _playerController = GetComponent<FPSPlayerController>();
        _weaponController = GetComponent<WeaponController>();
        _playerRenderers = GetComponentsInChildren<Renderer>();
        _networkBehaviour = GetComponent<NetworkBehaviour>();
    }

    private void Start()
    {
        if (_playerController != null)
        {
            var healthNetworkVar = _playerController.GetHealthNetworkVariable();
            if (healthNetworkVar != null)
            {
                healthNetworkVar.OnValueChanged += OnHealthChanged;
            }
        }
    }

    private void Update()
    {
        if (_networkBehaviour != null && _networkBehaviour.IsOwner && _enableKillKey)
        {
            if (Keyboard.current != null && Keyboard.current[_killKey].wasPressedThisFrame)
            {
                if (_playerController != null)
                {
                    _playerController.TakeDamageServerRpc(1000);
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (_playerController != null)
        {
            var healthNetworkVar = _playerController.GetHealthNetworkVariable();
            if (healthNetworkVar != null)
            {
                healthNetworkVar.OnValueChanged -= OnHealthChanged;
            }
        }
    }

    private void OnHealthChanged(int oldHealth, int newHealth)
    {
        if (_networkBehaviour == null || !_networkBehaviour.IsServer) return;
        if (newHealth <= 0 && !_isDead)
        {
            // Track death
            var playerStats = GetComponent<PlayerStats>();
            if (playerStats != null)
            {
                playerStats.AddDeathServerRpc();
            }

            SetPlayerDeadStateClientRpc(true);
            StartCoroutine(RespawnSequence());
        }
    }

    [ClientRpc]
    public void SetPlayerDeadStateClientRpc(bool isDead)
    {
        _isDead = isDead;

        if (_playerRenderers != null && _playerRenderers.Length > 0)
        {
            foreach (var renderer in _playerRenderers)
            {
                if (renderer != null)
                {
                    renderer.enabled = !isDead;
                }
            }
        }

        if (_controller != null)
        {
            _controller.enabled = !isDead;
        }

        if (_playerController != null)
        {
            _playerController.enabled = !isDead;

            // Turn off flashlight when dead
            if (isDead)
            {
                _playerController.SetFlashlightOffServerRpc();
            }
        }

        if (_weaponController != null)
        {
            _weaponController.enabled = !isDead;
        }

        if (_networkBehaviour != null && _networkBehaviour.IsOwner && _deathScreenPanel != null)
        {
            _deathScreenPanel.SetActive(isDead);
        }
    }

    private IEnumerator RespawnSequence()
    {
        if (_networkBehaviour == null || !_networkBehaviour.IsServer) yield break;

        Debug.Log($"[RESPAWN] Player {_networkBehaviour.OwnerClientId} has died. Respawning in {_respawnDelay} second(s)...");

        yield return new WaitForSeconds(_respawnDelay);

        OnPlayerDeath?.Invoke(_networkBehaviour.OwnerClientId);
    }

    [ClientRpc]
    public void CompleteRespawnClientRpc(Vector3 spawnPosition)
    {
        if (_networkBehaviour == null) return;

        Debug.Log($"[RESPAWN] Player {_networkBehaviour.OwnerClientId} respawned at {spawnPosition}");

        SetPlayerDeadStateClientRpc(false);

        transform.position = spawnPosition;

        if (_playerController != null)
        {
            var healthNetworkVar = _playerController.GetHealthNetworkVariable();
            if (healthNetworkVar != null)
            {
                healthNetworkVar.Value = 100;
            }
        }

        // Reset ammo to full on respawn
        if (_weaponController != null)
        {
            // Try WeaponShooting first
            var weapon = _weaponController.GetComponentInChildren<WeaponShooting>();
            if (weapon != null)
            {
                weapon.ResetAmmoOnRespawn();
            }
            else
            {
                // Try WeaponShootingProjectiles
                var projectileWeapon = _weaponController.GetComponentInChildren<WeaponShootingProjectiles>();
                if (projectileWeapon != null)
                {
                    projectileWeapon.ResetAmmoOnRespawn();
                }
            }
        }
    }
}