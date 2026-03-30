using Unity.Netcode;
using UnityEngine;
using TMPro;
using Unity.Services.Authentication;
using Unity.Collections; // Required for FixedString64Bytes
using System.Threading.Tasks;
using System.Collections.Generic;

public class PlayerName : NetworkBehaviour
{
    // Use FixedString64Bytes instead of string to negate problems with serialization
    public NetworkVariable<FixedString64Bytes> playerName = new NetworkVariable<FixedString64Bytes>(
        "RandomName",
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    public TextMeshPro floatingNameText;
    private Camera mainCamera;
    public TMP_InputField nameInputField;

    public static List<PlayerName> AllPlayers = new List<PlayerName>();

    public override void OnNetworkSpawn()
    {
        AllPlayers.Add(this);

        if (IsOwner)
        {
            InvokeRepeating(nameof(UpdateNameVisibilityForAll), 0f, 1f); // Check every 1s or on tag switch
        }

        UpdateNameVisibility(); // Make sure we evaluate even for remote players
    }

    public void UpdateNameVisibility()
    {
        // Find the local player's tag
        string localTag = "";

        foreach (var player in AllPlayers)
        {
            if (player.IsOwner)
            {
                localTag = player.gameObject.tag;
                break;
            }
        }

        // Check if this (remote) player's tag matches local
        bool show = gameObject.tag == localTag;

        if (floatingNameText != null)
            floatingNameText.gameObject.SetActive(show);
    }
    public void UpdateNameVisibilityForAll()
    {
        foreach (var player in AllPlayers)
        {
            player.UpdateNameVisibility();
        }
    }

    async void Start()
    {
        mainCamera = Camera.main;

        // Dynamically find inputField
        GameObject inputFieldObject = GameObject.Find("Canvas/InputNameArea");
        if (inputFieldObject != null)
        {
            nameInputField = inputFieldObject.GetComponent<TMP_InputField>();
        }

        if (nameInputField == null)
        {
            Debug.LogError("[PLAYER] cannot find InputField in scene!");
        }

        if (IsOwner)
        {
            await WaitForNetworkSpawn();

            string savedName = PlayerPrefs.GetString("SavedPlayerName", null);
            if (!string.IsNullOrEmpty(savedName))
            {
                Debug.Log("[PLAYER] found saved name.");
                SetPlayerName(savedName);
            }
            else
            {
                string authName = await GetAuthPlayerName();
                SetPlayerName(authName);
            }
        }

        if (floatingNameText != null)
        {
            floatingNameText.text = playerName.Value.ToString();
        }

        playerName.OnValueChanged += UpdateFloatingName;
        
        InvokeRepeating(nameof(UpdatePlayerNameFromInput), 1f, 1f);
    }

    private async Task WaitForNetworkSpawn()
    {
        while (!IsSpawned)
        {
            await Task.Yield();
        }
        Debug.Log("[NETCODE] Player has connected to session!");
    }

    void Update()
    {
        if (mainCamera != null && floatingNameText != null)
        {
            Vector3 direction = floatingNameText.transform.position - mainCamera.transform.position;
            floatingNameText.transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    private void UpdateFloatingName(FixedString64Bytes previousName, FixedString64Bytes newName)
    {
        Debug.Log($"[UI] Name updated from {previousName} to {newName}");

        if (floatingNameText != null)
        {
            floatingNameText.text = newName.ToString();
        }
    }

    private float lastNameUpdateTime = 0f;
    private float updateCooldown = 5f;

    public async void SetPlayerName(string newName)
    {
        newName = CleanPlayerName(newName);

        if (Time.time - lastNameUpdateTime < updateCooldown)
        {
            Debug.LogWarning("[PLAYER] Updating name too often. Skipping update.");
            return;
        }

        if (playerName.Value.ToString() != newName)
        {
            lastNameUpdateTime = Time.time;

            if (!IsOwner || !IsSpawned)
            {
                Debug.LogWarning("[PLAYER] Cannot set player name. Owner may not be spawned yet.");
                return;
            }

            Debug.Log($"[PLAYER] Trying to set player name to: {newName}");

            playerName.Value = newName;
            Debug.Log($"[PLAYER] playerName.Value after update: {playerName.Value}");

            try
            {
                await AuthenticationService.Instance.UpdatePlayerNameAsync(newName);
                Debug.Log($"[AUTH] Successfully updated Auth player's name to: {newName}");
            }
            catch (AuthenticationException ex)
            {
                Debug.LogError($"[AUTH] Failed to update Auth player's name: {ex.Message}");
            }
        }
        else
        {
            Debug.Log("Name hasn't changed. No updated needed.");
        }
    }

    private string CleanPlayerName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return "Guest" + Random.Range(1000, 9999);

        int hashIndex = name.IndexOf("#");
        if (hashIndex != -1)
        {
            name = name.Substring(0, hashIndex);
        }

        return name.Trim();
    }


    void UpdatePlayerNameFromInput()
    {
        if (nameInputField == null)
        {
            Debug.LogWarning("[UI] Name input field is empty or null!");
            return;
        }

        string inputName = nameInputField.text.Trim();

        if (!string.IsNullOrEmpty(inputName))
        {
            string currentSavedName = PlayerPrefs.GetString("SavedPlayerName", "");

            if (inputName != currentSavedName)
            {
                Debug.Log($"[INPUT] New name discovered: {inputName}, updating...");

                SetPlayerName(inputName); // Also saves to PlayerPrefs internally
            }
        }
        else
        {
            // Input is empty. Fallback to saved name
            string savedName = PlayerPrefs.GetString("SavedPlayerName", "");

            if (!string.IsNullOrEmpty(savedName) && playerName.Value.ToString() != savedName)
            {
                Debug.Log("[INPUT] No new name found. Using saved name.");
                SetPlayerName(savedName); // Resets to saved name
                nameInputField.text = savedName; // Optionally repopulate the input
            }
        }
    }

    void OnDestroy()
    {
        playerName.OnValueChanged -= UpdateFloatingName;
        CancelInvoke(nameof(UpdatePlayerNameFromInput));

        AllPlayers.Remove(this);

        if (IsOwner)
        {
            CancelInvoke(nameof(UpdateNameVisibilityForAll));
        }
    }

    private async Task<string> GetAuthPlayerName()
    {
        if (AuthenticationService.Instance.IsSignedIn)
        {
            Debug.Log($"[AUTH] Logged in as: {AuthenticationService.Instance.PlayerName}");
            return AuthenticationService.Instance.PlayerName ?? "Player" + Random.Range(1000, 9999);
        }

        Debug.Log("[AUTH] Not logged in. Using guest name.");
        return "Guest" + Random.Range(1000, 9999);
    }

    private async Task SetAuthPlayerName(string newName)
    {
        if (AuthenticationService.Instance.IsSignedIn)
        {
            await AuthenticationService.Instance.UpdatePlayerNameAsync(newName);
        }
    }
}
