using Unity.Netcode;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class RespawnManager : NetworkBehaviour
{
    [Header("Respawn Settings")]
    [SerializeField] private bool _useRandomSpawnPoint = true;
    [SerializeField] private bool _avoidOccupiedSpawns = true;
    [SerializeField] private float _spawnCheckRadius = 2f;

    private List<SpawnPointComponent> _spawnPoints = new List<SpawnPointComponent>();

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            RespawningComponent.OnPlayerDeath += HandlePlayerRespawn;
            RefreshSpawnPoints();
        }
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (IsServer)
        {
            RespawningComponent.OnPlayerDeath -= HandlePlayerRespawn;
        }
    }

    private void RefreshSpawnPoints()
    {
        _spawnPoints.Clear();
        _spawnPoints.AddRange(FindObjectsOfType<SpawnPointComponent>());

        Debug.Log($"[RESPAWN MANAGER] Found {_spawnPoints.Count} spawn points");

        if (_spawnPoints.Count == 0)
        {
            Debug.LogError("[RESPAWN MANAGER] No spawn points found! Players will not be able to respawn.");
        }
    }

    private void HandlePlayerRespawn(ulong clientId)
    {
        if (!IsServer) return;

        Debug.Log($"[RESPAWN MANAGER] Received respawn request for player {clientId}");

        var playerObject = NetworkManager.Singleton.SpawnManager.GetPlayerNetworkObject(clientId);
        if (playerObject == null)
        {
            Debug.LogError($"[RESPAWN MANAGER] Player object for client {clientId} not found!");
            return;
        }

        var respawningComponent = playerObject.GetComponent<RespawningComponent>();
        if (respawningComponent == null)
        {
            Debug.LogError($"[RESPAWN MANAGER] RespawningComponent not found on player {clientId}");
            return;
        }

        SpawnPointComponent selectedSpawn = SelectSpawnPoint();

        if (selectedSpawn != null)
        {
            // Now you can call the SpawnPlayer method correctly.
            selectedSpawn.SpawnPlayer(respawningComponent);
        }
        else
        {
            Debug.LogError("[RESPAWN MANAGER] No spawn point available to respawn player.");
        }
    }

    private SpawnPointComponent SelectSpawnPoint()
    {
        if (_useRandomSpawnPoint)
        {
            return SelectRandomSpawnPoint();
        }
        else
        {
            return SelectSequentialSpawnPoint();
        }
    }

    private SpawnPointComponent SelectRandomSpawnPoint()
    {
        List<SpawnPointComponent> availableSpawns = _spawnPoints.Where(s => !_avoidOccupiedSpawns || !IsSpawnPointOccupied(s)).ToList();

        if (availableSpawns.Count == 0)
        {
            availableSpawns = _spawnPoints;
        }

        return availableSpawns[Random.Range(0, availableSpawns.Count)];
    }

    private SpawnPointComponent SelectSequentialSpawnPoint()
    {
        foreach (var spawn in _spawnPoints)
        {
            if (!_avoidOccupiedSpawns || !IsSpawnPointOccupied(spawn))
            {
                return spawn;
            }
        }
        return _spawnPoints[0];
    }

    private bool IsSpawnPointOccupied(SpawnPointComponent spawnPoint)
    {
        var colliders = Physics.OverlapSphere(spawnPoint.transform.position, _spawnCheckRadius);

        foreach (var collider in colliders)
        {
            if (collider.GetComponent<FPSPlayerController>() != null)
            {
                return true;
            }
        }
        return false;
    }

    private void OnDrawGizmos()
    {
        if (_spawnPoints != null)
        {
            Gizmos.color = Color.yellow;
            foreach (var spawn in _spawnPoints)
            {
                if (spawn != null)
                {
                    Gizmos.DrawWireSphere(spawn.transform.position, _spawnCheckRadius);
                }
            }
        }
    }
}