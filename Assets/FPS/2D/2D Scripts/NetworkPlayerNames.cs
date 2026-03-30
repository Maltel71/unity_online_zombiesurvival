using Unity.Netcode;
using Unity.Collections;
using UnityEngine;
using TMPro;

public class NetworkPlayerNames : NetworkBehaviour
{
    public static NetworkPlayerNames Instance { get; private set; }

    private NetworkList<PlayerNameData> _playerNames;

    private static string _cachedLocalName = "";

    // NEW: Session name synced across network
    private NetworkVariable<FixedString64Bytes> _sessionName = new NetworkVariable<FixedString64Bytes>(
        "",
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public string SessionName => _sessionName.Value.ToString();

    public static void CacheLocalName(string name)
    {
        _cachedLocalName = name;
        Debug.Log($"[NAME SYNC] Cached local name: {name}");
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        _playerNames = new NetworkList<PlayerNameData>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        // Subscribe to connection events (server only)
        if (IsServer)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnectedToServer;

            // Set session name on server
            SetSessionName();
        }

        // Send own name with delay
        if (IsOwner)
        {
            Invoke(nameof(SendName), 0.1f);
        }
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (IsServer && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnectedToServer;
        }
    }

    private void OnClientConnectedToServer(ulong clientId)
    {
        // When a new client connects, tell ALL clients to resend their names
        Debug.Log($"[NAME SYNC] Client {clientId} connected, requesting all names");
        RequestAllNamesClientRpc();
    }

    [ClientRpc]
    private void RequestAllNamesClientRpc()
    {
        // Each client sends their name
        Invoke(nameof(SendName), 0.05f);
    }

    private void SendName()
    {
        string name = GetNameFromInputField();
        RegisterNameServerRpc(NetworkManager.Singleton.LocalClientId, name);
    }

    private void SetSessionName()
    {
        var allInputFields = FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None);
        foreach (var field in allInputFields)
        {
            if (field.gameObject.name.Contains("Session") || field.transform.parent.name.Contains("Session"))
            {
                if (!string.IsNullOrEmpty(field.text))
                {
                    _sessionName.Value = field.text;
                    Debug.Log($"[NAME SYNC] Set session name: {field.text}");
                    break;
                }
            }
        }
    }

    private string GetNameFromInputField()
    {
        // First try cached name
        if (!string.IsNullOrEmpty(_cachedLocalName))
        {
            Debug.Log($"[NAME SYNC] Using cached name: {_cachedLocalName}");
            return _cachedLocalName;
        }

        // Try to find input field
        GameObject inputField = GameObject.Find("Canvas_Network/InputNameArea");
        if (inputField != null)
        {
            TMP_InputField field = inputField.GetComponent<TMP_InputField>();
            if (field != null && !string.IsNullOrEmpty(field.text.Trim()))
            {
                string name = CleanName(field.text);
                _cachedLocalName = name;
                return name;
            }
        }

        // Fallback
        return $"Player{NetworkManager.Singleton.LocalClientId}";
    }

    private string CleanName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";

        int hashIndex = name.IndexOf("#");
        if (hashIndex != -1)
        {
            name = name.Substring(0, hashIndex);
        }

        return name.Trim();
    }

    [ServerRpc(RequireOwnership = false)]
    private void RegisterNameServerRpc(ulong clientId, FixedString64Bytes playerName)
    {
        // Check if already exists, update it
        for (int i = 0; i < _playerNames.Count; i++)
        {
            if (_playerNames[i].clientId == clientId)
            {
                var entry = _playerNames[i];
                entry.playerName = playerName;
                _playerNames[i] = entry;
                Debug.Log($"[NAME SYNC] Updated name for client {clientId}: {playerName}");
                return;
            }
        }

        // Add new entry
        _playerNames.Add(new PlayerNameData
        {
            clientId = clientId,
            playerName = playerName
        });

        Debug.Log($"[NAME SYNC] Registered name for client {clientId}: {playerName}");
    }

    public string GetPlayerName(ulong clientId)
    {
        foreach (var entry in _playerNames)
        {
            if (entry.clientId == clientId)
            {
                return entry.playerName.ToString();
            }
        }

        return $"Player {clientId}";
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}

public struct PlayerNameData : INetworkSerializable, System.IEquatable<PlayerNameData>
{
    public ulong clientId;
    public FixedString64Bytes playerName;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref clientId);
        serializer.SerializeValue(ref playerName);
    }

    public bool Equals(PlayerNameData other)
    {
        return clientId == other.clientId && playerName.Equals(other.playerName);
    }

    public override bool Equals(object obj)
    {
        return obj is PlayerNameData other && Equals(other);
    }

    public override int GetHashCode()
    {
        return System.HashCode.Combine(clientId, playerName);
    }
}