using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class SlideDoor2D : NetworkBehaviour
{
    [Header("Door Settings")]
    [SerializeField] private Transform _doorVisual;
    [SerializeField] private float _openSpeed = 2f;
    [SerializeField] private float _doorHeight = 2f;

    [Header("Health")]
    [SerializeField] private float _maxHealth = 100f;
    [SerializeField] private float _repairDuration = 5f;

    [Header("Sprites")]
    [SerializeField] private SpriteRenderer _doorSprite;
    [SerializeField] private SpriteRenderer _doorBrokenSprite;
    [SerializeField] private GameObject _repairIcon;

    [Header("Debug - Current Health (Read Only)")]
    [SerializeField] private float _currentHealthDisplay;

    [Header("Visual Effects")]
    [SerializeField] private ParticleSystem _damageParticles;
    [SerializeField] private ParticleSystem _destroyParticles;

    [Header("Audio")]
    [SerializeField] private AudioClip _openSound;
    [SerializeField] private AudioClip _closeSound;
    [SerializeField] private AudioClip _damageSound;
    [SerializeField] private AudioClip _destroySound;
    [SerializeField] private AudioClip _repairSound;
    [SerializeField] private AudioSource _audioSource;
    [SerializeField][Range(0f, 1f)] private float _doorSoundVolume = 0.5f;

    private NetworkVariable<float> _currentHealth = new NetworkVariable<float>(100f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<bool> _isBroken = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<float> _repairProgress = new NetworkVariable<float>(0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<bool> _isBeingRepaired = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private BoxCollider2D _triggerCollider;
    private BoxCollider2D _doorCollider;
    private Vector3 _closedPosition;
    private Vector3 _closedScale;
    private Vector3 _openPosition;
    private Vector3 _openScale;
    private int _playersInTrigger = 0;
    private bool _isOpen = false;
    private Coroutine _doorCoroutine;

    // Repair state tracked per-client for input
    private ulong _repairerClientId = ulong.MaxValue;
    private System.Collections.Generic.HashSet<ulong> _playersInsideTrigger = new();

    public float CurrentHealth => _currentHealth.Value;
    public float MaxHealth => _maxHealth;
    public bool IsBroken => _isBroken.Value;
    public float RepairProgress => _repairProgress.Value;
    public bool IsBeingRepaired => _isBeingRepaired.Value;

    private void Awake()
    {
        _triggerCollider = GetComponent<BoxCollider2D>();
        if (_triggerCollider != null)
            _triggerCollider.isTrigger = true;

        if (_doorVisual != null)
        {
            _doorCollider = _doorVisual.GetComponent<BoxCollider2D>();
            _closedPosition = _doorVisual.localPosition;
            _closedScale = _doorVisual.localScale;
            _openScale = new Vector3(_closedScale.x, 0f, _closedScale.z);
            _openPosition = _closedPosition + new Vector3(0f, -_doorHeight / 2f, 0f);
        }

        if (_audioSource == null)
            _audioSource = gameObject.AddComponent<AudioSource>();

        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 1f;
        _audioSource.volume = _doorSoundVolume;
        _audioSource.minDistance = 1f;
        _audioSource.maxDistance = 10f;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
            _currentHealth.Value = _maxHealth;

        _isBroken.OnValueChanged += OnBrokenStateChanged;
        _currentHealthDisplay = _currentHealth.Value;

        // Apply initial visual state (important for late-joining clients)
        ApplyBrokenVisuals(_isBroken.Value);
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        _isBroken.OnValueChanged -= OnBrokenStateChanged;
    }

    private void Update()
    {
        _currentHealthDisplay = _currentHealth.Value;

        if (IsServer && _isBeingRepaired.Value)
        {
            if (!ValidateRepairer())
            {
                CancelRepair();
                return;
            }

            _repairProgress.Value += Time.deltaTime / _repairDuration;

            if (_repairProgress.Value >= 1f)
                CompleteRepair();
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!IsServer) return;

        if (collision.CompareTag("Player"))
        {
            _playersInTrigger++;

            var netObj = collision.GetComponent<NetworkObject>();
            if (netObj != null)
                _playersInsideTrigger.Add(netObj.OwnerClientId);

            if (!_isBroken.Value && _playersInTrigger == 1 && !_isOpen)
                OpenDoorClientRpc();
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (!IsServer) return;

        if (collision.CompareTag("Player"))
        {
            _playersInTrigger = Mathf.Max(0, _playersInTrigger - 1);

            var netObj = collision.GetComponent<NetworkObject>();
            if (netObj != null)
                _playersInsideTrigger.Remove(netObj.OwnerClientId);

            if (!_isBroken.Value && _playersInTrigger == 0 && _isOpen)
                CloseDoorClientRpc();
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float damage)
    {
        if (_isBroken.Value) return;

        _currentHealth.Value = Mathf.Max(0f, _currentHealth.Value - damage);
        PlayDamageEffectsClientRpc();

        if (_currentHealth.Value <= 0f)
            BreakDoor();
    }

    private void BreakDoor()
    {
        _isBroken.Value = true;
        _repairProgress.Value = 0f;
        _playersInTrigger = 0;

        if (_doorCollider != null)
            _doorCollider.enabled = false;

        PlayBreakEffectsClientRpc();
        Debug.Log("[DOOR] Door broken!");
    }

    private void CompleteRepair()
    {
        _currentHealth.Value = _maxHealth;
        _isBroken.Value = false;
        _isBeingRepaired.Value = false;
        _repairProgress.Value = 0f;
        _repairerClientId = ulong.MaxValue;

        if (_doorCollider != null)
            _doorCollider.enabled = true;

        PlayRepairSoundClientRpc();
        Debug.Log("[DOOR] Door repaired!");
    }

    private void CancelRepair()
    {
        _isBeingRepaired.Value = false;
        _repairProgress.Value = 0f;
        _repairerClientId = ulong.MaxValue;
    }

    private bool ValidateRepairer()
    {
        if (_repairerClientId == ulong.MaxValue) return false;
        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(_repairerClientId, out var client)) return false;
        if (client.PlayerObject == null) return false;

        return _playersInTrigger > 0 && _playersInsideTrigger.Contains(_repairerClientId);
    }

    [ServerRpc(RequireOwnership = false)]
    public void StartRepairServerRpc(ServerRpcParams rpcParams = default)
    {
        if (!_isBroken.Value) return;
        if (_isBeingRepaired.Value) return;

        ulong senderId = rpcParams.Receive.SenderClientId;
        if (!_playersInsideTrigger.Contains(senderId)) return;

        _isBeingRepaired.Value = true;
        _repairerClientId = senderId;
        _repairProgress.Value = 0f;
        Debug.Log($"[DOOR] Repair started by client {senderId}");
    }

    [ServerRpc(RequireOwnership = false)]
    public void StopRepairServerRpc()
    {
        CancelRepair();
    }

    private void OnBrokenStateChanged(bool oldValue, bool newValue)
    {
        ApplyBrokenVisuals(newValue);
    }

    public void SetRepairIconVisible(bool visible)
    {
        if (_repairIcon != null)
            _repairIcon.SetActive(visible && _isBroken.Value);
    }

    private void ApplyBrokenVisuals(bool broken)
    {
        if (_doorSprite != null)
            _doorSprite.enabled = !broken;

        if (_doorBrokenSprite != null)
            _doorBrokenSprite.enabled = broken;

        if (_repairIcon != null)
            _repairIcon.SetActive(false);

        if (_doorCollider != null && !broken)
            _doorCollider.enabled = true;
    }

    [ClientRpc]
    private void PlayDamageEffectsClientRpc()
    {
        if (_damageParticles != null) _damageParticles.Play();
        if (_audioSource != null && _damageSound != null)
            _audioSource.PlayOneShot(_damageSound, _doorSoundVolume);
    }

    [ClientRpc]
    private void PlayBreakEffectsClientRpc()
    {
        if (_destroyParticles != null) _destroyParticles.Play();
        if (_audioSource != null && _destroySound != null)
            _audioSource.PlayOneShot(_destroySound, _doorSoundVolume);
    }

    [ClientRpc]
    private void PlayRepairSoundClientRpc()
    {
        if (_audioSource != null && _repairSound != null)
            _audioSource.PlayOneShot(_repairSound, _doorSoundVolume);
    }

    [ClientRpc]
    private void OpenDoorClientRpc()
    {
        if (_isBroken.Value) return;
        if (_doorCoroutine != null) StopCoroutine(_doorCoroutine);
        _doorCoroutine = StartCoroutine(AnimateDoor(true));
    }

    [ClientRpc]
    private void CloseDoorClientRpc()
    {
        if (_isBroken.Value) return;
        if (_doorCoroutine != null) StopCoroutine(_doorCoroutine);
        _doorCoroutine = StartCoroutine(AnimateDoor(false));
    }

    private IEnumerator AnimateDoor(bool open)
    {
        _isOpen = open;

        AudioClip soundToPlay = open ? _openSound : _closeSound;
        if (_audioSource != null && soundToPlay != null)
            _audioSource.PlayOneShot(soundToPlay, _doorSoundVolume);

        Vector3 targetPosition = open ? _openPosition : _closedPosition;
        Vector3 targetScale = open ? _openScale : _closedScale;
        float elapsed = 0f;
        Vector3 startPosition = _doorVisual.localPosition;
        Vector3 startScale = _doorVisual.localScale;

        while (elapsed < 1f)
        {
            elapsed += Time.deltaTime * _openSpeed;
            _doorVisual.localPosition = Vector3.Lerp(startPosition, targetPosition, elapsed);
            _doorVisual.localScale = Vector3.Lerp(startScale, targetScale, elapsed);
            yield return null;
        }

        _doorVisual.localPosition = targetPosition;
        _doorVisual.localScale = targetScale;

        if (_doorCollider != null)
            _doorCollider.enabled = !open;
    }

    private void OnDrawGizmosSelected()
    {
        if (_triggerCollider != null)
        {
            Gizmos.color = new Color(0f, 1f, 1f, 0.3f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(_triggerCollider.offset, _triggerCollider.size);
        }
    }
}