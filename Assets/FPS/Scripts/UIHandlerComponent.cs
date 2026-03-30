using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Unity.Netcode;
using System.Collections;
using System.Linq;
using UnityEngine.Audio;

public class UIHandlerComponent : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject _escMenuPanel;
    [SerializeField] private Button _resumeButton;
    [SerializeField] private Button _exitButton;

    [Header("Server Settings UI")]
    [SerializeField] private GameObject _ngoLobbyCanvas;

    [Header("Audio Settings")]
    [SerializeField] private Slider _masterVolumeSlider;
    [SerializeField] private AudioMixer _mainAudioMixer;
    [SerializeField] private string _masterVolumeParameterName = "MasterVolume";

    private InputAction _escAction;
    private FPSPlayerController _localPlayerController;

    private void Awake()
    {
        if (_escMenuPanel != null)
        {
            _escMenuPanel.SetActive(false);
        }
        else
        {
            Debug.LogError("UIHandlerComponent: ESC Menu Panel reference is missing!");
        }

        if (_resumeButton != null)
        {
            _resumeButton.onClick.AddListener(OnResumeButtonClicked);
        }
        else
        {
            Debug.LogError("UIHandlerComponent: Resume Button reference is missing!");
        }

        if (_exitButton != null)
        {
            _exitButton.onClick.AddListener(OnExitButtonClicked);
        }
        else
        {
            Debug.LogError("UIHandlerComponent: Exit Button reference is missing!");
        }

        if (_masterVolumeSlider != null && _mainAudioMixer != null)
        {
            _masterVolumeSlider.onValueChanged.AddListener(SetVolume);

            float volume;
            if (_mainAudioMixer.GetFloat(_masterVolumeParameterName, out volume))
            {
                _masterVolumeSlider.value = Mathf.Pow(10, volume / 20);
            }
        }
        else
        {
            Debug.LogError("UIHandlerComponent: Master Volume Slider or Audio Mixer reference is missing!");
        }
    }

    private void Start()
    {
        _escAction = InputSystem.actions.FindAction("Escape");
        if (_escAction != null)
        {
            _escAction.Enable();
            _escAction.performed += OnEscapePressed;
        }
        else
        {
            Debug.LogError("UIHandlerComponent: 'Escape' input action not found. Please check your Input Actions asset.");
        }

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
        }
    }

    private void OnDestroy()
    {
        if (_escAction != null)
        {
            _escAction.performed -= OnEscapePressed;
            _escAction.Disable();
        }

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        StartCoroutine(HideLobbyCanvasAfterConnection());
        StartCoroutine(FindLocalPlayerCoroutine());
    }

    private IEnumerator HideLobbyCanvasAfterConnection()
    {
        // Wait a frame to let the connection fully establish
        yield return new WaitForEndOfFrame();

       // if (_ngoLobbyCanvas != null)
       //{
       //    _ngoLobbyCanvas.SetActive(false);
       //}
    }

    private IEnumerator FindLocalPlayerCoroutine()
    {
        yield return new WaitUntil(() => NetworkManager.Singleton.LocalClient != null && NetworkManager.Singleton.LocalClient.PlayerObject != null);

        _localPlayerController = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<FPSPlayerController>();

        if (_localPlayerController == null)
        {
            Debug.LogError("UIHandlerComponent: Local player's FPSPlayerController not found!");
        }
    }

    private void OnEscapePressed(InputAction.CallbackContext context)
    {
        if (_escMenuPanel == null) return;
        bool isMenuOpen = _escMenuPanel.activeSelf;
        bool newMenuState = !isMenuOpen;

        _escMenuPanel.SetActive(newMenuState);

        if (_ngoLobbyCanvas != null)
        {
            _ngoLobbyCanvas.SetActive(newMenuState);
        }

        if (_localPlayerController != null)
        {
            _localPlayerController.SetPlayerControlsEnabled(!newMenuState);
        }
        else
        {
            Debug.LogError("Local player controller not found. Cannot set controls.");
        }
    }

    private void OnResumeButtonClicked()
    {
        if (_escMenuPanel != null)
        {
            _escMenuPanel.SetActive(false);

            if (_ngoLobbyCanvas != null)
            {
                _ngoLobbyCanvas.SetActive(false);
            }

            if (_localPlayerController != null)
            {
                _localPlayerController.SetPlayerControlsEnabled(true);
            }
        }
    }

    private void OnExitButtonClicked()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient)
        {
            NetworkManager.Singleton.Shutdown();
        }

        Debug.Log("Exiting game...");
    }

    private void SetVolume(float linearVolume)
    {
        if (_mainAudioMixer != null)
        {
            float volumeInDecibels = linearVolume > 0 ? 20 * Mathf.Log10(linearVolume) : -80f;
            _mainAudioMixer.SetFloat(_masterVolumeParameterName, volumeInDecibels);
        }
    }
}