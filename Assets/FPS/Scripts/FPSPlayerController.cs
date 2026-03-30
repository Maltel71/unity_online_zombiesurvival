using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Linq;

public class FPSPlayerController : NetworkBehaviour
{
    [Header("Player Profile")]
    [SerializeField] private PlayerProfile _playerProfile;

    [Header("Movement Settings")]
    private float _playerSpeed => _playerProfile.PlayerSpeed;
    private float _runSpeed => _playerProfile.RunSpeed;
    private float _crouchSpeed => _playerProfile.CrouchSpeed;
    private float _gravityValue => _playerProfile.GravityValue;
    private float _rotationSmoothingSpeed => _playerProfile.RotationSmoothingSpeed;

    [Header("Jump Settings")]
    [SerializeField] private float _jumpHeight = 1.5f;

    [Header("Camera Settings")]
    [SerializeField] private float _mouseSensitivity = 2f;
    [SerializeField] private float _minVerticalAngle = -180f;
    [SerializeField] private float _maxVerticalAngle = -20f;
    [SerializeField] private Transform _bodyBone;

    [Header("Physics")]
    [SerializeField] private float _pushPower = 2f;

    [Header("References")]
    [SerializeField] private Camera _playerCamera;
    [SerializeField] private Transform _mesh;
    [SerializeField] private GameObject _flashlight;

    [Header("Visuals")]
    [SerializeField] private Renderer _playerRenderer;

    [Header("Hurt Sound Settings")]
    [SerializeField] private AudioClip[] _hurtSounds;
    [SerializeField] private AudioSource _hurtAudioSource;
    [SerializeField][Range(0f, 1f)] private float _hurtSoundVolume = 0.7f;

    private CharacterController _controller;
    private AudioListener _audioListener;

    private InputAction _moveAction;
    private InputAction _runAction;
    private InputAction _crouchAction;
    private InputAction _lookAction;
    private InputAction _flashlightAction;
    private InputAction _jumpAction;

    private Vector2 _lookInput;
    private Vector2 _moveInput;

    private bool _groundedPlayer;
    private Vector3 _playerVelocity;
    private Vector3 _currentDirection;
    private Vector3 _targetDirection;

    private float _verticalRotation = 0f;

    private string _currentState;
    private bool _isCrouchingCached = false;

    public event System.Action<string> OnStateChanged;

    private Color _originalColor;

    private NetworkVariable<bool> _isFlashlightOn = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<int> _currentHealth = new NetworkVariable<int>(100,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    // Network variable for body bone rotation
    private NetworkVariable<float> _networkVerticalRotation = new NetworkVariable<float>(0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    public int CurrentHealth => _currentHealth.Value;
    public Vector2 MoveInput => _moveInput;

    public NetworkVariable<int> GetHealthNetworkVariable() => _currentHealth;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        if (_controller == null)
        {
            Debug.LogError("FPSPlayerController: CharacterController not found! Player will not be able to move.");
        }

        if (_playerCamera != null)
        {
            _audioListener = _playerCamera.GetComponent<AudioListener>();
        }

        if (_hurtAudioSource != null)
        {
            _hurtAudioSource.playOnAwake = false;
            _hurtAudioSource.loop = false;
            _hurtAudioSource.volume = _hurtSoundVolume;
            _hurtAudioSource.spatialBlend = 1f;
        }
    }

    public void SetPlayerControlsEnabled(bool enabled)
    {
        if (IsOwner)
        {
            if (enabled)
            {
                _moveAction.Enable();
                _lookAction.Enable();
                _runAction.Enable();
                _crouchAction.Enable();
                _jumpAction.Enable();
                _flashlightAction.Enable();

                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                _moveAction.Disable();
                _lookAction.Disable();
                _runAction.Disable();
                _crouchAction.Disable();
                _jumpAction.Disable();
                _flashlightAction.Disable();

                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        gameObject.name = IsOwner ? $"Player_{OwnerClientId}_LOCAL" : $"Player_{OwnerClientId}_REMOTE";

        if (IsServer)
        {
            _currentHealth.Value = 100;
        }

        if (_flashlight != null)
        {
            _flashlight.SetActive(_isFlashlightOn.Value);
        }

        _isFlashlightOn.OnValueChanged += FlashlightToggled;

        // Subscribe to body rotation changes for remote players
        if (!IsOwner)
        {
            _networkVerticalRotation.OnValueChanged += OnVerticalRotationChanged;
        }

        if (!IsOwner)
        {
            if (_playerCamera != null)
                _playerCamera.enabled = false;

            if (_audioListener != null)
                _audioListener.enabled = false;

            return;
        }

        if (_audioListener != null)
            _audioListener.enabled = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        _moveAction = InputSystem.actions.FindAction("Move");
        _runAction = InputSystem.actions.FindAction("Run");
        _crouchAction = InputSystem.actions.FindAction("Crouch");
        _lookAction = InputSystem.actions.FindAction("Look");
        _flashlightAction = InputSystem.actions.FindAction("Flashlight");
        _jumpAction = InputSystem.actions.FindAction("Jump");

        _moveAction.Enable();
        _runAction.Enable();
        _crouchAction.Enable();
        _lookAction.Enable();
        _flashlightAction.Enable();
        _jumpAction.Enable();

        _currentState = "Idle";

        if (_playerRenderer != null)
        {
            _originalColor = _playerRenderer.sharedMaterial.color;
        }
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        _isFlashlightOn.OnValueChanged -= FlashlightToggled;

        if (!IsOwner)
        {
            _networkVerticalRotation.OnValueChanged -= OnVerticalRotationChanged;
            return;
        }

        if (_moveAction != null && _moveAction.enabled)
            _moveAction.Disable();
        if (_runAction != null && _runAction.enabled)
            _runAction.Disable();
        if (_crouchAction != null && _crouchAction.enabled)
            _crouchAction.Disable();
        if (_lookAction != null && _lookAction.enabled)
            _lookAction.Disable();
        if (_flashlightAction != null && _flashlightAction.enabled)
            _flashlightAction.Disable();
        if (_jumpAction != null && _jumpAction.enabled)
            _jumpAction.Disable();
    }

    private void Update()
    {
        if (!IsOwner || !IsSpawned) return;

        HandleInput();
        UpdateCrouchState();
        MovePlayer();
        HandlePlayerState();
        HandleFlashlightToggle();
        HandleJump();
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (!IsOwner) return;

        Rigidbody rb = hit.collider.attachedRigidbody;

        if (rb == null || rb.isKinematic)
            return;

        if (hit.moveDirection.y < -0.3f)
            return;

        Vector3 pushDir = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);

        if (IsServer)
        {
            rb.AddForce(pushDir * _pushPower, ForceMode.Impulse);
        }
        else
        {
            NetworkObject networkObject = rb.GetComponent<NetworkObject>();
            if (networkObject != null)
            {
                PushObjectServerRpc(networkObject.NetworkObjectId, pushDir * _pushPower);
            }
        }
    }

    [ServerRpc]
    private void PushObjectServerRpc(ulong networkObjectId, Vector3 force)
    {
        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out NetworkObject networkObject))
        {
            Rigidbody rb = networkObject.GetComponent<Rigidbody>();
            if (rb != null && !rb.isKinematic)
            {
                rb.AddForce(force, ForceMode.Impulse);
            }
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(int damageAmount, ulong shooterClientId = ulong.MaxValue)
    {
        if (_currentHealth.Value <= 0) return;

        int previousHealth = _currentHealth.Value;
        _currentHealth.Value -= damageAmount;
        Debug.Log($"[PLAYER] Player {OwnerClientId} took {damageAmount} damage. Health is now {_currentHealth.Value}");

        // Track kill if this damage killed the player
        if (_currentHealth.Value <= 0 && previousHealth > 0 && shooterClientId != ulong.MaxValue && shooterClientId != OwnerClientId)
        {
            var shooterObject = NetworkManager.Singleton.SpawnManager.GetPlayerNetworkObject(shooterClientId);
            if (shooterObject != null)
            {
                var shooterStats = shooterObject.GetComponent<PlayerStats>();
                if (shooterStats != null)
                {
                    shooterStats.AddKillServerRpc();
                }
            }
        }

        PlayHurtSoundClientRpc();
    }

    [ServerRpc(RequireOwnership = false)]
    public void SetFlashlightOffServerRpc()
    {
        _isFlashlightOn.Value = false;
    }

    private void UpdateCrouchState()
    {
        _isCrouchingCached = _crouchAction != null && _crouchAction.IsPressed();
    }

    private void HandleFlashlightToggle()
    {
        if (_flashlightAction.WasPressedThisFrame())
        {
            ToggleFlashlightServerRpc();
        }
    }

    private void HandleJump()
    {
        if (_jumpAction.WasPressedThisFrame() && _groundedPlayer)
        {
            _playerVelocity.y = Mathf.Sqrt(_jumpHeight * -2f * _gravityValue);
        }
    }

    [ServerRpc]
    private void ToggleFlashlightServerRpc()
    {
        _isFlashlightOn.Value = !_isFlashlightOn.Value;
    }

    private void FlashlightToggled(bool oldState, bool newState)
    {
        if (_flashlight != null)
        {
            _flashlight.SetActive(newState);
        }
    }

    private void OnVerticalRotationChanged(float oldRotation, float newRotation)
    {
        // Remote clients apply the rotation received from the owner
        if (_bodyBone != null)
        {
            _bodyBone.localRotation = Quaternion.Euler(newRotation, 0f, 0f);
        }
    }

    [ClientRpc]
    public void ShowHitEffectClientRpc()
    {
        Debug.Log($"[PLAYER] Hit effect RPC received on client: {OwnerClientId}");

        if (_playerRenderer != null)
        {
            StopAllCoroutines();
            _playerRenderer.material.color = Color.red;
            StartCoroutine(ResetMaterialAfterDelay(0.2f));
        }
    }

    [ClientRpc]
    private void PlayHurtSoundClientRpc()
    {
        if (_hurtAudioSource != null && _hurtSounds != null && _hurtSounds.Length > 0)
        {
            AudioClip randomHurtSound = _hurtSounds[Random.Range(0, _hurtSounds.Length)];
            _hurtAudioSource.PlayOneShot(randomHurtSound, _hurtSoundVolume);
        }
    }

    private IEnumerator ResetMaterialAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);

        if (_playerRenderer != null)
        {
            _playerRenderer.material.color = _originalColor;
        }
    }

    private void MovePlayer()
    {
        if (_controller == null)
        {
            Debug.LogError("CharacterController is null. Player cannot move.");
            return;
        }

        float moveSpeed = _playerSpeed;

        if (_isCrouchingCached && _moveAction.IsPressed())
        {
            moveSpeed = _crouchSpeed;
        }
        else if (_runAction.IsPressed() && _moveAction.IsPressed())
        {
            moveSpeed = _runSpeed;
        }

        HandleGravityAndGrounding();
        HandleBodyBone();
        HandlePlayerBodyRotation();
        HandleMovement(moveSpeed);
    }

    private void HandlePlayerState()
    {
        string newState = "Idle";

        bool isMoving = _moveInput.magnitude > 0.1f;

        if (_isCrouchingCached)
        {
            newState = isMoving ? "Crouch_walk" : "Crouch";
        }
        else if (_runAction.IsPressed() && isMoving)
        {
            newState = "Run";
        }
        else if (isMoving)
        {
            newState = "Walk";
        }

        // Only trigger event if state actually changed
        if (newState != _currentState)
        {
            _currentState = newState;
            OnStateChanged?.Invoke(newState);
        }
    }

    #region HelperMethods

    private void HandleInput()
    {
        _moveInput = _moveAction.ReadValue<Vector2>();
        _lookInput = _lookAction.ReadValue<Vector2>();
    }

    private void HandleGravityAndGrounding()
    {
        _groundedPlayer = _controller.isGrounded;
        if (_groundedPlayer && _playerVelocity.y < 0)
        {
            _playerVelocity.y = 0f;
        }

        _playerVelocity.y += _gravityValue * Time.deltaTime;
    }

    private void HandlePlayerBodyRotation()
    {
        float mouseX = _lookInput.x * _mouseSensitivity;
        transform.Rotate(Vector3.up * mouseX);

        if (_mesh != null)
        {
            _mesh.rotation = transform.rotation;
        }
    }

    private void HandleBodyBone()
    {
        if (_bodyBone == null) return;

        float mouseY = _lookInput.y * _mouseSensitivity;
        _verticalRotation -= mouseY;
        _verticalRotation = Mathf.Clamp(_verticalRotation, _minVerticalAngle, _maxVerticalAngle);

        _bodyBone.localRotation = Quaternion.Euler(_verticalRotation, 0f, 0f);

        // Update network variable for remote clients
        _networkVerticalRotation.Value = _verticalRotation;
    }

    private void HandleMovement(float moveSpeed)
    {
        _targetDirection = transform.forward * _moveInput.y + transform.right * _moveInput.x;
        _targetDirection.y = 0;
        _targetDirection = Vector3.ClampMagnitude(_targetDirection, 1f);

        _currentDirection = Vector3.Lerp(_currentDirection, _targetDirection, _rotationSmoothingSpeed * Time.deltaTime);

        Vector3 finalMove = (_currentDirection * moveSpeed) + (_playerVelocity.y * Vector3.up);
        _controller.Move(finalMove * Time.deltaTime);
    }

    #endregion
}