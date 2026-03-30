using UnityEngine;
using Unity.Netcode; // Make sure to add this using statement

public class SpawnPointComponent : MonoBehaviour
{
    [Header("Spawn Point Settings")]
    [SerializeField] private bool _isActive = true;
    [SerializeField] private Color _gizmoColor = Color.green;
    [SerializeField] private float _gizmoSize = 1f;

    [Header("Spawn Configuration")]
    [SerializeField] private bool _useSpawnRotation = true;
    [SerializeField] private Vector3 _spawnOffset = Vector3.up * 0.1f;

    public bool IsActive => _isActive;
    public Vector3 SpawnPosition => transform.position + _spawnOffset;
    public Quaternion SpawnRotation => _useSpawnRotation ? transform.rotation : Quaternion.identity;

    public void SpawnPlayer(RespawningComponent player)
    {
        if (!_isActive)
        {
            Debug.LogWarning($"[SPAWN POINT] Attempted to spawn at inactive spawn point: {gameObject.name}");
            return;
        }

        Debug.Log($"[SPAWN POINT] Spawning player {player.OwnerClientId} at {gameObject.name}");

        // Now you'll call the new ClientRpc method
        player.CompleteRespawnClientRpc(SpawnPosition);
    }

    private void OnPlayerSpawned(RespawningComponent player)
    {
        // Override this method in derived classes for custom spawn effects
        // For example: particle effects, sound effects, etc.
    }

    public void SetActive(bool active)
    {
        _isActive = active;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = _isActive ? _gizmoColor : Color.red;
        Gizmos.DrawWireCube(SpawnPosition, Vector3.one * _gizmoSize);

        if (_useSpawnRotation)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawRay(SpawnPosition, transform.forward * _gizmoSize);
        }
    }
}