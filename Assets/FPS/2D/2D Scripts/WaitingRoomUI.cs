using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;
using TMPro;

public class WaitingRoomUI : NetworkBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject _waitingRoomPanel;
    [SerializeField] private TextMeshProUGUI _playerListText;
    [SerializeField] private Button _startGameButton;
    [SerializeField] private TextMeshProUGUI _statusText;
    [SerializeField] private TextMeshProUGUI _sessionNameText;

    private void Awake()
    {
        if (_waitingRoomPanel != null)
        {
            _waitingRoomPanel.SetActive(false);
        }

        if (_startGameButton != null)
        {
            _startGameButton.onClick.AddListener(OnStartGameClicked);
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        ShowWaitingRoom();

        NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
        NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;

        // Start updating immediately, then every 0.1 seconds
        UpdatePlayerList();
        InvokeRepeating(nameof(UpdatePlayerList), 0.1f, 0.1f);
        InvokeRepeating(nameof(UpdateSessionName), 0.1f, 0.5f);
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        CancelInvoke(nameof(UpdatePlayerList));
        CancelInvoke(nameof(UpdateSessionName));

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    private void ShowWaitingRoom()
    {
        // Enable network canvas
        GameObject networkCanvas = GameObject.Find("Canvas_Network");
        if (networkCanvas != null)
        {
            networkCanvas.SetActive(true);
        }

        if (_waitingRoomPanel != null)
        {
            _waitingRoomPanel.SetActive(true);
        }

        if (_startGameButton != null)
        {
            _startGameButton.gameObject.SetActive(NetworkManager.Singleton.IsHost);
        }

        if (_statusText != null)
        {
            _statusText.text = NetworkManager.Singleton.IsHost
                ? "Waiting for players..."
                : "Connected to host. Waiting to start...";
        }

        UpdateSessionName();
    }

    private void UpdateSessionName()
    {
        if (_sessionNameText != null && NetworkPlayerNames.Instance != null)
        {
            string sessionName = NetworkPlayerNames.Instance.SessionName;
            if (!string.IsNullOrEmpty(sessionName))
            {
                _sessionNameText.text = sessionName;
            }
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        UpdatePlayerList();
    }

    private void OnClientDisconnected(ulong clientId)
    {
        UpdatePlayerList();
    }

    private void UpdatePlayerList()
    {
        if (_playerListText == null) return;
        if (NetworkPlayerNames.Instance == null) return;

        string playerListString = "";

        foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
        {
            string playerName = NetworkPlayerNames.Instance.GetPlayerName(client.ClientId);

            // Add "[HOST]" indicator
            if (client.ClientId == NetworkManager.ServerClientId)
            {
                playerName += " [HOST]";
            }

            playerListString += playerName + "\n";
        }

        _playerListText.text = playerListString;
    }

    private void OnStartGameClicked()
    {
        if (!NetworkManager.Singleton.IsHost) return;

        Debug.Log("[WAITING ROOM] Host starting game...");

        StartGameServerRpc();
    }

    [ServerRpc(RequireOwnership = false)]
    private void StartGameServerRpc()
    {
        StartGameClientRpc();
    }

    [ClientRpc]
    private void StartGameClientRpc()
    {
        // Hide waiting room
        if (_waitingRoomPanel != null)
        {
            _waitingRoomPanel.SetActive(false);
        }

        // Hide the network lobby canvas
        GameObject lobbyCanvas = GameObject.Find("Canvas_Network");
        if (lobbyCanvas != null)
        {
            lobbyCanvas.SetActive(false);
        }

        // Switch to gameplay music
        GameObject musicObj = GameObject.Find("Music");
        if (musicObj != null)
        {
            MusicManager music = musicObj.GetComponent<MusicManager>();
            if (music != null)
            {
                music.PlayGameplayMusic();
            }
        }

        // Enable player controls
        EnablePlayerControls();

        // Start enemy spawning and sheep movement
        if (IsServer)
        {
            var spawners = FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None);
            foreach (var spawner in spawners)
            {
                spawner.StartSpawning();
            }

            // Start sheep movement
            var sheep = FindObjectsByType<Sheep>(FindObjectsSortMode.None);
            foreach (var s in sheep)
            {
                s.StartMoving();
            }

            // Start day/night cycle
            var dayNight = FindFirstObjectByType<DayAndNightManager>();
            if (dayNight != null)
                dayNight.StartCycle();
        }

        Debug.Log("[WAITING ROOM] Game started! Players can now play.");
    }

    private void EnablePlayerControls()
    {
        var localPlayer = NetworkManager.Singleton.LocalClient?.PlayerObject;
        if (localPlayer != null)
        {
            var playerController = localPlayer.GetComponent<TopDownPlayerController>();
            if (playerController != null)
            {
                playerController.enabled = true;
            }

            var camera = localPlayer.GetComponentInChildren<Camera>();
            if (camera != null)
            {
                camera.enabled = true;
            }
        }
    }
}