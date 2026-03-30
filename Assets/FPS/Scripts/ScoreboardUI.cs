using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using System.Linq;

public class ScoreboardUI : NetworkBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject _scoreboardPanel;
    [SerializeField] private TextMeshProUGUI _scoreboardText;

    private InputAction _scoreboardAction;

    private void Awake()
    {
        if (_scoreboardPanel != null)
        {
            _scoreboardPanel.SetActive(false);
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        // Only enable scoreboard for the local player
        if (!IsOwner)
        {
            if (_scoreboardPanel != null)
            {
                _scoreboardPanel.SetActive(false);
            }
            enabled = false;
            return;
        }

        _scoreboardAction = InputSystem.actions.FindAction("Scoreboard");
        if (_scoreboardAction != null)
        {
            _scoreboardAction.Enable();
        }
        else
        {
            Debug.LogError("ScoreboardUI: 'Scoreboard' input action not found. Please add it to your Input Actions asset.");
        }

        PlayerStats.OnStatsChanged += UpdateScoreboard;
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (!IsOwner) return;

        if (_scoreboardAction != null)
        {
            _scoreboardAction.Disable();
        }

        PlayerStats.OnStatsChanged -= UpdateScoreboard;
    }

    private void Update()
    {
        if (_scoreboardAction == null || _scoreboardPanel == null) return;

        bool isPressed = _scoreboardAction.IsPressed();

        if (_scoreboardPanel.activeSelf != isPressed)
        {
            _scoreboardPanel.SetActive(isPressed);

            if (isPressed)
            {
                UpdateScoreboard();
            }
        }
    }

    private void UpdateScoreboard()
    {
        if (_scoreboardText == null || NetworkManager.Singleton == null) return;

        var allPlayers = FindObjectsOfType<PlayerStats>()
            .OrderByDescending(p => p.Kills)
            .ToList();

        if (allPlayers.Count == 0)
        {
            _scoreboardText.text = "No players in game";
            return;
        }

        string scoreboardContent = "";

        foreach (var playerStats in allPlayers)
        {
            var networkBehaviour = playerStats.GetComponent<NetworkBehaviour>();
            if (networkBehaviour != null)
            {
                // Look for IPlayerName on the SAME GameObject as PlayerStats
                string playerName = GetPlayerName(playerStats.gameObject, networkBehaviour.OwnerClientId);
                scoreboardContent += $"{playerName} -- Kills: {playerStats.Kills} -- Deaths: {playerStats.Deaths}\n";
            }
        }

        _scoreboardText.text = scoreboardContent.TrimEnd('\n');
    }

    private string GetPlayerName(GameObject playerObject, ulong clientId)
    {
        Debug.Log($"[ScoreboardUI] Getting name for Client {clientId}, GameObject: {playerObject.name}");

        // First try: Look for IPlayerName component
        var nameProvider = playerObject.GetComponent<IPlayerName>();
        if (nameProvider != null)
        {
            string name = nameProvider.GetPlayerName();
            Debug.Log($"[ScoreboardUI] Found IPlayerName for Client {clientId}, got name: '{name}'");
            return name;
        }

        Debug.LogWarning($"[ScoreboardUI] No IPlayerName found on player {clientId}");

        // Fallback: Try to find PlayerName component directly
        var playerNameComp = playerObject.GetComponent<PlayerName>();
        if (playerNameComp != null)
        {
            string nameValue = playerNameComp.playerName.Value.ToString();
            Debug.Log($"[ScoreboardUI] Found PlayerName component for Client {clientId}, value: '{nameValue}'");

            if (!string.IsNullOrEmpty(nameValue) && nameValue != "RandomName")
            {
                Debug.Log($"[ScoreboardUI] Using PlayerName directly for Client {clientId}: {nameValue}");
                return nameValue;
            }
            else
            {
                Debug.LogWarning($"[ScoreboardUI] PlayerName value was empty or 'RandomName' for Client {clientId}");
            }
        }
        else
        {
            Debug.LogWarning($"[ScoreboardUI] PlayerName component not found on player {clientId}");
        }

        // Last resort
        Debug.LogWarning($"[ScoreboardUI] Using fallback name for Client {clientId}");
        return $"Player {clientId}";
    }
}