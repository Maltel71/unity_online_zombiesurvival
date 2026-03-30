using Unity.Netcode;
using UnityEngine;

public class ScopeController : NetworkBehaviour
{
    [Header("Scope References")]
    [SerializeField] private Camera _scopeCamera;
    [SerializeField] private Renderer _scopeRenderer;
    [SerializeField] private string _renderTextureMaterialProperty = "_MainTex";

    [Header("Scope Settings")]
    [SerializeField] private int _renderTextureWidth = 512;
    [SerializeField] private int _renderTextureHeight = 512;

    private RenderTexture _personalRenderTexture;
    private Material _personalMaterial;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        // Only the owner needs their own render texture
        if (!IsOwner) return;

        // Create a unique render texture for this player
        _personalRenderTexture = new RenderTexture(_renderTextureWidth, _renderTextureHeight, 24);
        _personalRenderTexture.name = $"ScopeRT_Player{OwnerClientId}";

        // Assign it to the scope camera
        _scopeCamera.targetTexture = _personalRenderTexture;

        // Create a unique material instance for this player
        if (_scopeRenderer != null)
        {
            _personalMaterial = new Material(_scopeRenderer.sharedMaterial);
            _personalMaterial.SetTexture(_renderTextureMaterialProperty, _personalRenderTexture);
            _scopeRenderer.material = _personalMaterial;
        }
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (_personalRenderTexture != null)
        {
            _personalRenderTexture.Release();
            Destroy(_personalRenderTexture);
        }

        if (_personalMaterial != null)
        {
            Destroy(_personalMaterial);
        }
    }
}