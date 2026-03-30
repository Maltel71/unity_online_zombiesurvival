using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(MeshCollider), typeof(NetworkTransform), typeof(NetworkObject))]
public class InteractObjectComponent : NetworkBehaviour, IInteractable
{
    [SerializeField] private string[] _audioClips;
    private MeshCollider _collider;
    private MeshRenderer _meshRenderer;
    private AudioManager _audioManager;
    
    public UnityEvent OnInteract;
    
    private int _currentAudioClip = 0;
    
    private void Start()
    {
        if (OnInteract == null)
        {
            OnInteract = new UnityEvent();
        }
        
        SetLayers("Interactables");
        
        _collider = GetComponent<MeshCollider>();
        _meshRenderer = GetComponent<MeshRenderer>();
        _audioManager = FindFirstObjectByType<AudioManager>();
        // _collider.convex = true;
    }

    public void SetLayers(string layerName)
    {
        gameObject.layer = LayerMask.NameToLayer(layerName);
    }

    public void OnLookEnter()
    {
    }

    public void OnLookExit()
    {
    }

    public void Interact(ulong playerId, Transform carryPosition = null)
    {
        if (!IsServer) return;
        OnInteract.Invoke();
        _audioManager.PlaySound(_audioClips[_currentAudioClip]);
        _currentAudioClip++;
        
        if (_currentAudioClip >= _audioClips.Length)
        {
            _currentAudioClip = 0;
        }
        
        print("Interacted with " + this.name);
    }
}
