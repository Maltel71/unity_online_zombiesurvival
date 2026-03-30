using UnityEngine;

public class DayNightClockUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform _clockHand;

    private DayAndNightManager _dayNightManager;

    private void Start()
    {
        _dayNightManager = FindFirstObjectByType<DayAndNightManager>();
    }

    private void Update()
    {
        if (_dayNightManager == null || _clockHand == null) return;

        float angle = _dayNightManager.TimeOfDay * 360f;
        _clockHand.localRotation = Quaternion.Euler(0f, 0f, -angle);
    }
}