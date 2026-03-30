using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Adapter to connect the existing PlayerName component to the scoreboard system.
/// Add this to your player prefab alongside the existing PlayerName component.
/// </summary>
public class PlayerNameAdapter : NetworkBehaviour, IPlayerName
{
    private PlayerName _playerNameComponent;

    private void Awake()
    {
        _playerNameComponent = GetComponent<PlayerName>();

        if (_playerNameComponent == null)
        {
            Debug.LogError("[PlayerNameAdapter] PlayerName component not found on this GameObject!");
        }
        else
        {
            Debug.Log("[PlayerNameAdapter] PlayerName component found successfully!");
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        Debug.Log($"[PlayerNameAdapter] OnNetworkSpawn - OwnerClientId: {OwnerClientId}, IsOwner: {IsOwner}");

        if (_playerNameComponent != null)
        {
            Debug.Log($"[PlayerNameAdapter] Current playerName value: {_playerNameComponent.playerName.Value}");
        }
    }

    public string GetPlayerName()
    {
        if (_playerNameComponent == null)
        {
            Debug.LogWarning($"[PlayerNameAdapter] PlayerName component is null! Returning fallback: Player {OwnerClientId}");
            return $"Player {OwnerClientId}";
        }

        string name = _playerNameComponent.playerName.Value.ToString();

        Debug.Log($"[PlayerNameAdapter] GetPlayerName called for Client {OwnerClientId}: '{name}'");

        // Return the name if it's valid, otherwise fall back to client ID
        if (!string.IsNullOrEmpty(name) && name != "RandomName")
        {
            Debug.Log($"[PlayerNameAdapter] Returning valid name: {name}");
            return name;
        }

        Debug.LogWarning($"[PlayerNameAdapter] Name was empty or 'RandomName', returning fallback: Player {OwnerClientId}");
        return $"Player {OwnerClientId}";
    }
}