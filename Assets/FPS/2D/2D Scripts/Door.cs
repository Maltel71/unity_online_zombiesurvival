using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class SlideDoor : NetworkBehaviour
{
    [Header("Door Settings")]
    [SerializeField] private Transform _doorVisual; // The child object with sprite
    [SerializeField] private float _openSpeed = 2f;
    [SerializeField] private float _doorHeight = 2f; // Full height of the door when closed

    [Header("Audio")]
    [SerializeField] private AudioClip _openSound;
    [SerializeField] private AudioClip _closeSound;
    [SerializeField] private AudioSource _audioSource;
    [SerializeField][Range(0f, 1f)] private float _doorSoundVolume = 0.5f;

    private BoxCollider2D _triggerCollider;
    private BoxCollider2D _doorCollider;
    private Vector3 _closedPosition;
    private Vector3 _closedScale;
    private Vector3 _openPosition;
    private Vector3 _openScale;
    private int _playersInTrigger = 0;
    private bool _isOpen = false;
    private Coroutine _doorCoroutine;

    private void Awake()
    {
        _triggerCollider = GetComponent<BoxCollider2D>();

        if (_triggerCollider != null)
        {
            _triggerCollider.isTrigger = true;
        }

        if (_doorVisual != null)
        {
            _doorCollider = _doorVisual.GetComponent<BoxCollider2D>();

            // Store closed state (current position and scale)
            _closedPosition = _doorVisual.localPosition;
            _closedScale = _doorVisual.localScale;

            // Calculate open state (scale Y to 0, move down by half the door height)
            _openScale = new Vector3(_closedScale.x, 0f, _closedScale.z);
            _openPosition = _closedPosition + new Vector3(0f, -_doorHeight / 2f, 0f);
        }

        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
        }

        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 1f; // 3D sound
        _audioSource.volume = _doorSoundVolume;
        _audioSource.minDistance = 1f;
        _audioSource.maxDistance = 10f;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!IsServer) return;

        if (collision.CompareTag("Player"))
        {
            _playersInTrigger++;

            if (_playersInTrigger == 1 && !_isOpen)
            {
                OpenDoorClientRpc();
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (!IsServer) return;

        if (collision.CompareTag("Player"))
        {
            _playersInTrigger--;

            if (_playersInTrigger <= 0)
            {
                _playersInTrigger = 0;

                if (_isOpen)
                {
                    CloseDoorClientRpc();
                }
            }
        }
    }

    [ClientRpc]
    private void OpenDoorClientRpc()
    {
        if (_doorCoroutine != null)
        {
            StopCoroutine(_doorCoroutine);
        }

        _doorCoroutine = StartCoroutine(AnimateDoor(true));
    }

    [ClientRpc]
    private void CloseDoorClientRpc()
    {
        if (_doorCoroutine != null)
        {
            StopCoroutine(_doorCoroutine);
        }

        _doorCoroutine = StartCoroutine(AnimateDoor(false));
    }

    private IEnumerator AnimateDoor(bool open)
    {
        _isOpen = open;

        // Play sound
        if (_audioSource != null)
        {
            AudioClip soundToPlay = open ? _openSound : _closeSound;
            if (soundToPlay != null)
            {
                _audioSource.PlayOneShot(soundToPlay, _doorSoundVolume);
            }
        }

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

        // Disable door collider when open
        if (_doorCollider != null)
        {
            _doorCollider.enabled = !open;
        }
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