using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;

public class TurretHealthBarUI : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Image _fillImage;
    [SerializeField] private TurretHealth _turretHealth;

    [Header("Settings")]
    [SerializeField] private Vector3 _offset = new Vector3(0, 0.8f, 0);

    private Canvas _canvas;

    private void Awake()
    {
        _canvas = GetComponent<Canvas>();

        if (_turretHealth == null)
        {
            _turretHealth = GetComponentInParent<TurretHealth>();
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
        if (_turretHealth == null || _fillImage == null) return;

        float healthPercent = _turretHealth.CurrentHealth / _turretHealth.MaxHealth;
        _fillImage.fillAmount = healthPercent;

        transform.rotation = Quaternion.identity;
    }
}