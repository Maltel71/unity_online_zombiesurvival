using UnityEngine;
using Unity.Netcode;
using TMPro;
using System.Collections;
using UnityEngine.UI;

public class PlayerHealth : NetworkBehaviour
{
    [Header("Health")]
    [SerializeField] private float _maxHealth = 100f;

    [Header("Downed State")]
    [SerializeField] private float _downedDuration = 30f;

    [Header("Revive Settings")]
    [SerializeField] private float _reviveDistance = 2f;
    [SerializeField] private float _reviveDuration = 3f;

    [Header("Graphics")]
    [SerializeField] private GameObject _graphicAlive;
    [SerializeField] private GameObject _graphicDowned;
    [SerializeField] private GameObject _graphicDead;

    [Header("UI - Health Bar")]
    [SerializeField] private GameObject _healthBarBG;
    [SerializeField] private Image _healthBarFill;

    [Header("UI - Downed Bar")]
    [SerializeField] private GameObject _downedBarBG;
    [SerializeField] private Image _downedBarFill;

    [Header("UI - Revive Bar")]
    [SerializeField] private GameObject _reviveBarBG;
    [SerializeField] private Image _reviveBarFill;
    [SerializeField] private TextMeshProUGUI _reviveText;

    [Header("UI - Other")]
    [SerializeField] private TextMeshProUGUI _gameOverText;

    [Header("Visual Effects")]
    [SerializeField] private ParticleSystem _bloodParticles;
    [SerializeField] private float _cameraShakeIntensity = 0.3f;
    [SerializeField] private float _cameraShakeDuration = 0.2f;

    [Header("Audio")]
    [SerializeField] private AudioClip _hurtSound;
    [SerializeField] private AudioSource _audioSource;
    [SerializeField][Range(0f, 1f)] private float _hurtSoundVolume = 0.5f;

    [Header("Debug - Current Health (Read Only)")]
    [SerializeField] private float _currentHealthDisplay;

    private NetworkVariable<float> _currentHealth = new NetworkVariable<float>(100f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<PlayerState> _playerState = new NetworkVariable<PlayerState>(PlayerState.Alive,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<float> _downedTimer = new NetworkVariable<float>(0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<bool> _isBeingRevived = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<float> _reviveProgress = new NetworkVariable<float>(0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<ulong> _reviverClientId = new NetworkVariable<ulong>(999999,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private TopDownPlayerController _playerController;
    private PlayerHealth _currentReviveTarget;

    public float CurrentHealth => _currentHealth.Value;
    public bool IsDead => _playerState.Value == PlayerState.Dead;
    public bool IsDowned => _playerState.Value == PlayerState.Downed;
    public float DownedTimeRemaining => _downedDuration - _downedTimer.Value;
    public float DownedDuration => _downedDuration;
    public bool CanRevive { get; private set; }
    public bool IsBeingRevived => _isBeingRevived.Value;
    public float ReviveProgress => _reviveProgress.Value;

    private void Awake()
    {
        _playerController = GetComponent<TopDownPlayerController>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            _currentHealth.Value = _maxHealth;
            _playerState.Value = PlayerState.Alive;
            _downedTimer.Value = 0f;
        }

        _currentHealth.OnValueChanged += OnHealthChanged;
        _playerState.OnValueChanged += OnPlayerStateChanged;
        _isBeingRevived.OnValueChanged += OnReviveStateChanged;
        _currentHealthDisplay = _currentHealth.Value;

        if (IsOwner && _gameOverText != null)
        {
            _gameOverText.gameObject.SetActive(false);
        }

        // Initialize all bars
        InitializeBars();
        UpdateGraphics();
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        _currentHealth.OnValueChanged -= OnHealthChanged;
        _playerState.OnValueChanged -= OnPlayerStateChanged;
        _isBeingRevived.OnValueChanged -= OnReviveStateChanged;
    }

    private void Update()
    {
        _currentHealthDisplay = _currentHealth.Value;

        // Update all bar fill amounts
        UpdateHealthBar();
        UpdateDownedBar();
        UpdateReviveBar();

        if (IsServer)
        {
            // Handle downed state
            if (_playerState.Value == PlayerState.Downed)
            {
                _downedTimer.Value += Time.deltaTime;

                if (_downedTimer.Value >= _downedDuration)
                {
                    Die();
                }

                // Check if being revived - validate distance on server
                if (_isBeingRevived.Value)
                {
                    bool stillInRange = ValidateReviverDistance();

                    if (stillInRange)
                    {
                        _reviveProgress.Value += Time.deltaTime / _reviveDuration;

                        if (_reviveProgress.Value >= 1f)
                        {
                            CompleteRevive();
                        }
                    }
                    else
                    {
                        CancelRevive();
                    }
                }
            }
        }

        // Check if local player can revive someone (only for alive players)
        if (IsOwner && _playerState.Value == PlayerState.Alive)
        {
            CheckForDownedPlayers();
            UpdateReviveText();
        }
    }

    private void InitializeBars()
    {
        // Health bar always visible
        if (_healthBarBG != null)
            _healthBarBG.SetActive(true);

        // Downed bar hidden at start
        if (_downedBarBG != null)
            _downedBarBG.SetActive(false);

        // Revive bar hidden at start
        if (_reviveBarBG != null)
            _reviveBarBG.SetActive(false);

        if (_reviveText != null)
            _reviveText.gameObject.SetActive(false);
    }

    private void UpdateHealthBar()
    {
        if (_healthBarFill != null)
        {
            _healthBarFill.fillAmount = _currentHealth.Value / _maxHealth;
        }
    }

    private void UpdateDownedBar()
    {
        if (_downedBarFill != null && _playerState.Value == PlayerState.Downed)
        {
            _downedBarFill.fillAmount = DownedTimeRemaining / _downedDuration;
        }
    }

    private void UpdateReviveBar()
    {
        if (_reviveBarFill != null && _isBeingRevived.Value)
        {
            _reviveBarFill.fillAmount = _reviveProgress.Value;
        }
    }

    private void UpdateReviveText()
    {
        if (_reviveText != null)
        {
            _reviveText.gameObject.SetActive(CanRevive);
        }
    }

    private bool ValidateReviverDistance()
    {
        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(_reviverClientId.Value, out var client))
        {
            if (client.PlayerObject != null)
            {
                PlayerHealth reviverHealth = client.PlayerObject.GetComponent<PlayerHealth>();
                if (reviverHealth != null && reviverHealth._playerState.Value == PlayerState.Alive)
                {
                    float distance = Vector3.Distance(transform.position, client.PlayerObject.transform.position);
                    return distance <= _reviveDistance;
                }
            }
        }

        return false;
    }

    private void CancelRevive()
    {
        _isBeingRevived.Value = false;
        _reviveProgress.Value = 0f;
        _reviverClientId.Value = 999999;
        Debug.Log("[REVIVE] Revive cancelled - reviver moved away or died");
    }

    private void OnHealthChanged(float oldHealth, float newHealth)
    {
        _currentHealthDisplay = newHealth;
    }

    private void OnPlayerStateChanged(PlayerState oldState, PlayerState newState)
    {
        UpdateGraphics();
        UpdateBarVisibility(); // Move this outside the IsOwner check

        if (IsOwner)
        {
            UpdatePlayerControls();
        }

        // If reviver dies or gets downed while reviving, cancel the revive on server
        if (IsServer && oldState == PlayerState.Alive && newState != PlayerState.Alive)
        {
            CancelAllRevivesFromThisPlayer();
        }
    }

    private void OnReviveStateChanged(bool oldValue, bool newValue)
    {
        if (_reviveBarBG != null)
        {
            _reviveBarBG.SetActive(newValue);
        }
    }

    private void UpdateBarVisibility()
    {
        // Downed bar only visible when downed
        if (_downedBarBG != null)
        {
            _downedBarBG.SetActive(_playerState.Value == PlayerState.Downed);
        }
    }

    private void CancelAllRevivesFromThisPlayer()
    {
        var players = GameObject.FindGameObjectsWithTag("Player");
        foreach (var player in players)
        {
            PlayerHealth health = player.GetComponent<PlayerHealth>();
            if (health != null && health._isBeingRevived.Value && health._reviverClientId.Value == OwnerClientId)
            {
                health.CancelRevive();
            }
        }
    }

    private void UpdateGraphics()
    {
        if (_graphicAlive != null)
            _graphicAlive.SetActive(_playerState.Value == PlayerState.Alive);

        if (_graphicDowned != null)
            _graphicDowned.SetActive(_playerState.Value == PlayerState.Downed);

        if (_graphicDead != null)
            _graphicDead.SetActive(_playerState.Value == PlayerState.Dead);
    }

    private void UpdatePlayerControls()
    {
        if (_playerController != null)
        {
            _playerController.enabled = _playerState.Value == PlayerState.Alive;
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float damage)
    {
        if (_playerState.Value == PlayerState.Dead) return;
        if (_playerState.Value == PlayerState.Downed) return;

        _currentHealth.Value -= damage;

        if (_currentHealth.Value < 0)
        {
            _currentHealth.Value = 0;
        }

        PlayDamageEffectsClientRpc();

        Debug.Log($"Player took {damage} damage. Health: {_currentHealth.Value}");

        if (_currentHealth.Value <= 0 && _playerState.Value == PlayerState.Alive)
        {
            EnterDownedState();
        }
    }

    [ClientRpc]
    private void PlayDamageEffectsClientRpc()
    {
        if (_bloodParticles != null)
        {
            _bloodParticles.Play();
        }

        if (_audioSource != null && _hurtSound != null)
        {
            _audioSource.PlayOneShot(_hurtSound, _hurtSoundVolume);
        }

        if (IsOwner)
        {
            StartCoroutine(CameraShake());
        }
    }

    private IEnumerator CameraShake()
    {
        if (_playerController == null) yield break;

        Camera playerCamera = _playerController.GetComponentInChildren<Camera>();
        if (playerCamera == null) yield break;

        Vector3 originalPosition = playerCamera.transform.localPosition;
        float elapsed = 0f;

        while (elapsed < _cameraShakeDuration)
        {
            elapsed += Time.deltaTime;

            float strength = _cameraShakeIntensity * (1f - (elapsed / _cameraShakeDuration));

            float x = Random.Range(-1f, 1f) * strength;
            float y = Random.Range(-1f, 1f) * strength;

            playerCamera.transform.localPosition = originalPosition + new Vector3(x, y, 0);

            yield return null;
        }

        playerCamera.transform.localPosition = originalPosition;
    }

    private void EnterDownedState()
    {
        _playerState.Value = PlayerState.Downed;
        _downedTimer.Value = 0f;

        Debug.Log("Player is downed!");

        DisablePlayerMovementClientRpc();
    }

    [ServerRpc(RequireOwnership = false)]
    public void HealServerRpc(float amount)
    {
        if (_playerState.Value == PlayerState.Dead) return;

        _currentHealth.Value = Mathf.Min(_currentHealth.Value + amount, _maxHealth);
        Debug.Log($"Player healed {amount}. Health: {_currentHealth.Value}");

        if (_playerState.Value == PlayerState.Downed && _currentHealth.Value > 0)
        {
            RevivePlayer();
        }
    }

    private void RevivePlayer()
    {
        _playerState.Value = PlayerState.Alive;
        _downedTimer.Value = 0f;

        Debug.Log("Player revived!");

        EnablePlayerMovementClientRpc();
    }

    private void Die()
    {
        _playerState.Value = PlayerState.Dead;

        Debug.Log("Player died!");

        DisablePlayerCompletely();
        ShowGameOverClientRpc();
    }

    [ClientRpc]
    private void DisablePlayerMovementClientRpc()
    {
        if (_playerController != null)
        {
            _playerController.enabled = false;
        }

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.bodyType = RigidbodyType2D.Static;
        }
    }

    [ClientRpc]
    private void EnablePlayerMovementClientRpc()
    {
        if (_playerController != null)
        {
            _playerController.enabled = true;
        }

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
        }
    }

    private void DisablePlayerCompletely()
    {
        DisablePlayerMovementClientRpc();

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Static;
        }

        Collider2D collider = GetComponent<Collider2D>();
        if (collider != null)
        {
            collider.enabled = false;
        }
    }

    [ClientRpc]
    private void ShowGameOverClientRpc()
    {
        if (IsOwner && _gameOverText != null)
        {
            _gameOverText.gameObject.SetActive(true);
        }
    }

    private void CheckForDownedPlayers()
    {
        CanRevive = false;
        PlayerHealth closestDownedPlayer = null;
        float closestDistance = _reviveDistance;

        var players = GameObject.FindGameObjectsWithTag("Player");

        foreach (var player in players)
        {
            if (player == gameObject) continue;

            PlayerHealth otherHealth = player.GetComponent<PlayerHealth>();
            if (otherHealth != null && otherHealth.IsDowned)
            {
                float distance = Vector3.Distance(transform.position, player.transform.position);
                if (distance <= closestDistance)
                {
                    closestDistance = distance;
                    closestDownedPlayer = otherHealth;
                    CanRevive = true;
                }
            }
        }

        // Handle input for reviving
        if (closestDownedPlayer != null)
        {
            if (Input.GetKeyDown(KeyCode.E))
            {
                _currentReviveTarget = closestDownedPlayer;
                StartReviveServerRpc(closestDownedPlayer.NetworkObjectId);
            }
            else if (Input.GetKey(KeyCode.E) && _currentReviveTarget == closestDownedPlayer)
            {
                // Continue reviving (server validates distance)
            }
            else if (Input.GetKeyUp(KeyCode.E) && _currentReviveTarget == closestDownedPlayer)
            {
                StopReviveServerRpc();
                _currentReviveTarget = null;
            }
        }
        else
        {
            // No one in range
            if (Input.GetKeyUp(KeyCode.E) && _currentReviveTarget != null)
            {
                StopReviveServerRpc();
                _currentReviveTarget = null;
            }
        }
    }

    [ServerRpc(RequireOwnership = false)]
    private void StartReviveServerRpc(ulong targetNetworkId, ServerRpcParams rpcParams = default)
    {
        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetNetworkId, out NetworkObject targetNetObj))
        {
            PlayerHealth targetHealth = targetNetObj.GetComponent<PlayerHealth>();
            if (targetHealth != null && targetHealth.IsDowned)
            {
                // Validate distance on server
                if (NetworkManager.Singleton.ConnectedClients.TryGetValue(rpcParams.Receive.SenderClientId, out var client))
                {
                    if (client.PlayerObject != null)
                    {
                        float distance = Vector3.Distance(targetNetObj.transform.position, client.PlayerObject.transform.position);
                        if (distance <= _reviveDistance)
                        {
                            targetHealth._isBeingRevived.Value = true;
                            targetHealth._reviverClientId.Value = rpcParams.Receive.SenderClientId;
                            targetHealth._reviveProgress.Value = 0f;
                            Debug.Log($"[REVIVE] Started reviving player {targetNetworkId} by client {rpcParams.Receive.SenderClientId}");
                        }
                    }
                }
            }
        }
    }

    [ServerRpc(RequireOwnership = false)]
    private void StopReviveServerRpc(ServerRpcParams rpcParams = default)
    {
        var players = GameObject.FindGameObjectsWithTag("Player");
        foreach (var player in players)
        {
            PlayerHealth health = player.GetComponent<PlayerHealth>();
            if (health != null && health._isBeingRevived.Value && health._reviverClientId.Value == rpcParams.Receive.SenderClientId)
            {
                health._isBeingRevived.Value = false;
                health._reviveProgress.Value = 0f;
                health._reviverClientId.Value = 999999;
                Debug.Log($"[REVIVE] Stopped reviving by client {rpcParams.Receive.SenderClientId}");
            }
        }
    }

    private void CompleteRevive()
    {
        _currentHealth.Value = _maxHealth * 0.3f;
        _playerState.Value = PlayerState.Alive;
        _downedTimer.Value = 0f;
        _isBeingRevived.Value = false;
        _reviveProgress.Value = 0f;
        _reviverClientId.Value = 999999;

        Debug.Log("[REVIVE] Player revived by teammate!");

        EnablePlayerMovementClientRpc();
    }
}

public enum PlayerState
{
    Alive,
    Downed,
    Dead
}