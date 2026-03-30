using UnityEngine;
using UnityEngine.UI;

public class DoorUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SlideDoor2D _door;
    [SerializeField] private Image _healthBarFill;
    [SerializeField] private Image _repairBarFill;
    [SerializeField] private GameObject _repairBarBG;

    private Canvas _canvas;

    private void Awake()
    {
        _canvas = GetComponent<Canvas>();

        if (_door == null)
            _door = GetComponentInParent<SlideDoor2D>();
    }

    private void LateUpdate()
    {
        if (_door == null) return;

        if (_healthBarFill != null)
            _healthBarFill.fillAmount = _door.CurrentHealth / _door.MaxHealth;

        bool showRepair = _door.IsBroken && _door.IsBeingRepaired;
        if (_repairBarBG != null)
            _repairBarBG.SetActive(showRepair);

        if (_repairBarFill != null && showRepair)
            _repairBarFill.fillAmount = _door.RepairProgress;

        // Keep UI upright
        transform.rotation = Quaternion.identity;
    }
}