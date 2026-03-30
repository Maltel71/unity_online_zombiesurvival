using Unity.Netcode;
using UnityEngine;

[System.Serializable]
public class FootstepSoundSet
{
    public GroundType groundType;
    public AudioClip[] footstepClips;
}

public class SFX_PlayerFootsteps : NetworkBehaviour
{
    [Header("Footstep Sound Sets")]
    [SerializeField] private FootstepSoundSet[] _footstepSoundSets;

    [Header("Ground Detection")]
    [SerializeField] private Transform _footTransform;
    [SerializeField] private float _detectionRadius = 0.3f;
    [SerializeField] private float _detectionDistance = 1f;

    [Header("Audio Settings")]
    [SerializeField] private AudioSource _audioSource;
    [SerializeField][Range(0f, 1f)] private float _volume = 0.5f;
    [SerializeField] private float _pitchVariation = 0.1f;

    [Header("Timing")]
    [SerializeField] private float _walkStepInterval = 0.5f;
    [SerializeField] private float _runStepInterval = 0.3f;
    [SerializeField] private float _crouchStepInterval = 0.7f;

    [Header("Debug")]
    [SerializeField] private bool _showDebugLogs = false;

    private CharacterController _controller;
    private FPSPlayerController _playerController;
    private float _stepTimer = 999f;
    private GroundType _currentGroundType = GroundType.Concrete;
    private bool _wasMoving = false;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _playerController = GetComponent<FPSPlayerController>();

        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
        }

        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 1f;
        _audioSource.volume = _volume;
    }

    private void Update()
    {
        if (_controller == null || !_controller.isGrounded) return;

        DetectGroundType();

        Vector2 moveInput = _playerController.MoveInput;
        bool isMoving = moveInput.magnitude > 0.1f;

        if (!isMoving)
        {
            _wasMoving = false;
            return;
        }

        if (!_wasMoving)
        {
            _stepTimer = 999f;
            _wasMoving = true;
        }

        float stepInterval = GetStepInterval();
        _stepTimer += Time.deltaTime;

        if (_stepTimer >= stepInterval)
        {
            _stepTimer = 0f;
            if (_showDebugLogs) Debug.Log($"Playing footstep for: {_currentGroundType}");

            if (IsOwner)
            {
                PlayFootstepServerRpc(_currentGroundType);
            }
        }
    }

    private float GetStepInterval()
    {
        // Use the player's state from FPSPlayerController instead of Input
        if (_playerController == null) return _walkStepInterval;

        string currentState = _playerController.GetType()
            .GetField("_currentState", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            ?.GetValue(_playerController) as string;

        if (currentState == "Crouch" || currentState == "Crouch_walk")
            return _crouchStepInterval;

        if (currentState == "Run")
            return _runStepInterval;

        return _walkStepInterval;
    }

    private void DetectGroundType()
    {
        if (_footTransform == null)
        {
            if (_showDebugLogs) Debug.LogWarning("Foot Transform is null!");
            return;
        }

        Vector3 castOrigin = _footTransform.position + Vector3.up * 0.5f;
        RaycastHit hit;
        bool didHit = Physics.SphereCast(castOrigin, _detectionRadius, Vector3.down, out hit, _detectionDistance + 0.5f);

        if (_showDebugLogs)
        {
            Debug.DrawRay(castOrigin, Vector3.down * (_detectionDistance + 0.5f), didHit ? Color.green : Color.red, 0.1f);
        }

        if (didHit)
        {
            var groundType = hit.collider.GetComponent<SFX_GroundType>();
            if (groundType != null)
            {
                _currentGroundType = groundType.GetGroundType();
                if (_showDebugLogs) Debug.Log($"Ground Type: {_currentGroundType}");
            }
        }
    }

    [ServerRpc]
    private void PlayFootstepServerRpc(GroundType groundType)
    {
        PlayFootstepClientRpc(groundType);
    }

    [ClientRpc]
    private void PlayFootstepClientRpc(GroundType groundType)
    {
        FootstepSoundSet soundSet = System.Array.Find(_footstepSoundSets, set => set.groundType == groundType);

        if (soundSet == null || soundSet.footstepClips == null || soundSet.footstepClips.Length == 0)
            return;

        AudioClip clip = soundSet.footstepClips[Random.Range(0, soundSet.footstepClips.Length)];

        if (clip != null && _audioSource != null)
        {
            _audioSource.pitch = 1f + Random.Range(-_pitchVariation, _pitchVariation);
            _audioSource.PlayOneShot(clip, _volume);
        }
    }
}