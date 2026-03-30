using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;

public class EnemyHealthBarUI : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Image _fillImage;
    [SerializeField] private Enemy _enemy;

    [Header("Settings")]
    [SerializeField] private Vector3 _offset = new Vector3(0, 0.8f, 0);

    private Canvas _canvas;
    private float _maxHealth = 50f;

    private void Awake()
    {
        _canvas = GetComponent<Canvas>();

        if (_enemy == null)
        {
            _enemy = GetComponentInParent<Enemy>();
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        // Always show health bars in world space
        if (_canvas != null)
        {
            _canvas.enabled = true;
        }

        // Get max health from enemy
        if (_enemy != null)
        {
            _maxHealth = _enemy.MaxHealth;
        }
    }

    private void LateUpdate()
    {
        if (_enemy == null || _fillImage == null) return;

        // Update fill amount
        float healthPercent = _enemy.CurrentHealth / _maxHealth;
        _fillImage.fillAmount = healthPercent;

        // Keep health bar upright (don't rotate with enemy)
        transform.rotation = Quaternion.identity;
    }
}