using UnityEngine;
using TMPro;
using System.Collections; // Needed for Coroutines

public class PlayerNameUI : MonoBehaviour
{
    public TMP_InputField nameInputField; // Reference to the input field
    public PlayerName playerName;          // Reference to the PlayerName script

    private bool isNameSet = false;        // Flag to check if name is set

    void Start()
    {
        // Start the coroutine that checks the input field every 1 second
        StartCoroutine(UpdateNameEverySecond());
    }

    // Coroutine to check and apply the name every second
    private IEnumerator UpdateNameEverySecond()
    {
        while (true) // This will loop indefinitely
        {
            if (nameInputField != null && !string.IsNullOrEmpty(nameInputField.text) && !isNameSet)
            {
                Debug.Log("Setting player name from input field: " + nameInputField.text);
                playerName.SetPlayerName(nameInputField.text); // Update player name
                isNameSet = true; // Ensure the name is only set once
            }

            // Wait for 1 second before checking again
            yield return new WaitForSeconds(1f);
        }
    }

    // Method called when pressing the "K" key or button submission
    public void SubmitName()
    {
        if (playerName != null && !string.IsNullOrEmpty(nameInputField.text))
        {
            playerName.SetPlayerName(nameInputField.text);
            Debug.Log("Player name set to: " + nameInputField.text); // Debug log to confirm name is set
        }
    }

    // This method is called by the Submit button in the UI
    public void OnSubmitNameButton()
    {
        if (nameInputField != null && !string.IsNullOrEmpty(nameInputField.text))
        {
            Debug.Log("Submitting name: " + nameInputField.text);
            playerName.SetPlayerName(nameInputField.text); // Use playerName to call SetPlayerName
        }
    }
}
