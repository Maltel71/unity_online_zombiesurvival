using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;

public class SheepHealthBarUI : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Image _fillImage;
    [SerializeField] private Sheep _sheep;

    [Header("Settings")]
    [SerializeField] private Vector3 _offset = new Vector3(0, 0.8f, 0);

    private Canvas _canvas;

    private void Awake()
    {
        _canvas = GetComponent<Canvas>();

        if (_sheep == null)
        {
            _sheep = GetComponentInParent<Sheep>();
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (_canvas != null)
        {
            _canvas.enabled = true;
        }
    }

    private void LateUpdate()
    {
        if (_sheep == null || _fillImage == null) return;

        float healthPercent = _sheep.CurrentHealth / _sheep.MaxHealth;
        _fillImage.fillAmount = healthPercent;

        transform.rotation = Quaternion.identity;
    }
}