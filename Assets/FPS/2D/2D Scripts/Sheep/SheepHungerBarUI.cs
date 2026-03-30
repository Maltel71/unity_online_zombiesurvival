using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;

public class SheepHungerBarUI : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Image _fillImage;
    [SerializeField] private Sheep _sheep;

    [Header("Settings")]
    [SerializeField] private Vector3 _offset = new Vector3(0, 0.6f, 0);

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

        float hungerPercent = _sheep.CurrentHunger / _sheep.MaxHunger;
        _fillImage.fillAmount = hungerPercent;

        transform.rotation = Quaternion.identity;
    }
}