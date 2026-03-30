using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public enum WeaponCategory
{
    Primary,
    Secondary,
    Special
}

[System.Serializable]
public class WeaponData
{
    public string weaponName;
    public WeaponCategory category;
    public GameObject weaponObject;
    public GameObject pickupPrefab;
}

public class WeaponController : NetworkBehaviour
{
    [Header("Weapon Database")]
    [SerializeField] private List<WeaponData> _weaponDatabase = new List<WeaponData>();

    [Header("References")]
    [SerializeField] private Camera _playerCamera;
    [SerializeField] private Transform _weaponContainer;

    [Header("Pickup Settings")]
    [SerializeField] private float _pickupRange = 3f;
    [SerializeField] private LayerMask _pickupLayer;

    [Header("Drop Settings")]
    [SerializeField] private Transform _weaponDropPoint;
    [SerializeField] private float _dropForce = 5f;
    [SerializeField] private float _dropTorque = 3f;

    [Header("UI References")]
    [SerializeField] private Image _ammoBarImage;
    [SerializeField] private TextMeshProUGUI _ammoText;
    [SerializeField] private TextMeshProUGUI _fireModeText;
    [SerializeField] private Canvas _ammoCanvas;

    [Header("ADS Zoom Settings")]
    [SerializeField] private float _normalFocalLength = 19f;
    [SerializeField] private float _adsFocalLength = 66f;
    [SerializeField] private float _zoomInSpeed = 10f;
    [SerializeField] private float _zoomOutSpeed = 8f;

    private InputAction _shootAction;
    private InputAction _reloadAction;
    private InputAction _toggleFireModeAction;
    private InputAction _adsAction;
    private InputAction _pickupAction;
    private InputAction _primarySlotAction;
    private InputAction _secondarySlotAction;
    private InputAction _specialSlotAction;
    private InputAction _quickSwitchAction;
    private InputAction _dropWeaponAction;

    private WeaponData _primarySlot = null;
    private WeaponData _secondarySlot = null;
    private WeaponData _specialSlot = null;

    private WeaponData _currentWeaponData = null;
    private WeaponData _lastWeaponData = null;
    private MonoBehaviour _currentWeapon = null; // Can be WeaponShooting or WeaponShootingProjectiles

    private int _maxAmmo;
    private bool _isAiming = false;
    private float _currentFocalLength;

    public event System.Action OnShoot;
    public event System.Action<bool> OnADSChanged;

    private void Awake()
    {
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (_ammoCanvas != null)
        {
            _ammoCanvas.enabled = false;
        }

        StartCoroutine(InitializeWeaponsAfterSpawn());

        if (!IsOwner) return;

        if (_playerCamera == null)
        {
            _playerCamera = GetComponentInChildren<Camera>();
        }

        if (_playerCamera != null)
        {
            _currentFocalLength = _normalFocalLength;
            _playerCamera.focalLength = _currentFocalLength;
        }

        _shootAction = InputSystem.actions.FindAction("Fire");
        _reloadAction = InputSystem.actions.FindAction("Reload");
        _toggleFireModeAction = InputSystem.actions.FindAction("ToggleFireMode");
        _adsAction = InputSystem.actions.FindAction("ADS");
        _pickupAction = InputSystem.actions.FindAction("Pickup");
        _primarySlotAction = InputSystem.actions.FindAction("Weapon1");
        _secondarySlotAction = InputSystem.actions.FindAction("Weapon2");
        _specialSlotAction = InputSystem.actions.FindAction("Weapon3");
        _quickSwitchAction = InputSystem.actions.FindAction("CycleWeapon");
        _dropWeaponAction = InputSystem.actions.FindAction("DropWeapon");

        _shootAction?.Enable();
        _reloadAction?.Enable();
        _toggleFireModeAction?.Enable();
        _adsAction?.Enable();
        _pickupAction?.Enable();
        _primarySlotAction?.Enable();
        _secondarySlotAction?.Enable();
        _specialSlotAction?.Enable();
        _quickSwitchAction?.Enable();
        _dropWeaponAction?.Enable();
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (!IsOwner) return;

        _shootAction?.Disable();
        _reloadAction?.Disable();
        _toggleFireModeAction?.Disable();
        _adsAction?.Disable();
        _pickupAction?.Disable();
        _primarySlotAction?.Disable();
        _secondarySlotAction?.Disable();
        _specialSlotAction?.Disable();
        _quickSwitchAction?.Disable();
        _dropWeaponAction?.Disable();

        if (_currentWeapon != null)
        {
            var currentAmmoProp = _currentWeapon.GetType().GetProperty("CurrentAmmo");
            if (currentAmmoProp != null)
            {
                var networkVar = currentAmmoProp.GetValue(_currentWeapon) as NetworkVariable<int>;
                if (networkVar != null)
                {
                    networkVar.OnValueChanged -= UpdateAmmoUI;
                }
            }
        }
    }

    private System.Collections.IEnumerator InitializeWeaponsAfterSpawn()
    {
        yield return new WaitForSeconds(0.3f);

        foreach (var weaponData in _weaponDatabase)
        {
            if (weaponData.weaponObject != null)
            {
                weaponData.weaponObject.SetActive(false);
            }
        }

        Debug.Log($"[WEAPON CONTROLLER] Initialized weapons for Player {OwnerClientId}");
    }

    private void Update()
    {
        if (!IsOwner || !IsSpawned) return;

        HandleWeaponSlotSwitching();
        HandleWeaponPickup();
        HandleWeaponDrop();
        HandleADS();
        HandleShooting();
        HandleReloading();
        HandleFireModeToggle();
        UpdateCameraZoom();
    }

    private void HandleWeaponSlotSwitching()
    {
        if (_quickSwitchAction != null && _quickSwitchAction.WasPressedThisFrame())
        {
            QuickSwitchWeapon();
            return;
        }

        if (_primarySlotAction != null && _primarySlotAction.WasPressedThisFrame())
        {
            SwitchToSlotServerRpc(WeaponCategory.Primary);
        }

        if (_secondarySlotAction != null && _secondarySlotAction.WasPressedThisFrame())
        {
            SwitchToSlotServerRpc(WeaponCategory.Secondary);
        }

        if (_specialSlotAction != null && _specialSlotAction.WasPressedThisFrame())
        {
            SwitchToSlotServerRpc(WeaponCategory.Special);
        }
    }

    private void QuickSwitchWeapon()
    {
        if (_lastWeaponData != null && _lastWeaponData != _currentWeaponData)
        {
            SwitchToSlotServerRpc(_lastWeaponData.category);
            Debug.Log($"[WEAPON CONTROLLER] Quick switched to {_lastWeaponData.weaponName}");
        }
        else
        {
            WeaponData nextWeapon = FindNextAvailableWeapon();
            if (nextWeapon != null)
            {
                SwitchToSlotServerRpc(nextWeapon.category);
                Debug.Log($"[WEAPON CONTROLLER] No previous weapon, switched to {nextWeapon.weaponName}");
            }
            else
            {
                Debug.Log("[WEAPON CONTROLLER] No other weapon available");
            }
        }
    }

    private WeaponData FindNextAvailableWeapon()
    {
        if (_primarySlot != null && _primarySlot != _currentWeaponData)
            return _primarySlot;

        if (_secondarySlot != null && _secondarySlot != _currentWeaponData)
            return _secondarySlot;

        if (_specialSlot != null && _specialSlot != _currentWeaponData)
            return _specialSlot;

        return null;
    }

    [ServerRpc]
    private void SwitchToSlotServerRpc(WeaponCategory category)
    {
        SwitchToSlotClientRpc(category);
    }

    [ClientRpc]
    private void SwitchToSlotClientRpc(WeaponCategory category)
    {
        SwitchToSlot(category);
    }

    private void SwitchToSlot(WeaponCategory category)
    {
        WeaponData targetWeapon = GetWeaponInSlot(category);

        if (targetWeapon == null)
        {
            Debug.Log($"[WEAPON CONTROLLER] No weapon in {category} slot");
            return;
        }

        if (targetWeapon == _currentWeaponData)
        {
            Debug.Log($"[WEAPON CONTROLLER] Already have {category} weapon equipped");
            return;
        }

        _lastWeaponData = _currentWeaponData;

        // Deactivate current weapon
        if (_currentWeaponData != null && _currentWeaponData.weaponObject != null)
        {
            _currentWeaponData.weaponObject.SetActive(false);
        }

        _currentWeaponData = targetWeapon;

        // Activate new weapon
        if (_currentWeaponData.weaponObject != null)
        {
            _currentWeaponData.weaponObject.SetActive(true);
        }

        // Try to get either WeaponShooting or WeaponShootingProjectiles
        MonoBehaviour newWeapon = _currentWeaponData.weaponObject.GetComponent<WeaponShooting>();
        if (newWeapon == null)
        {
            newWeapon = _currentWeaponData.weaponObject.GetComponent<WeaponShootingProjectiles>();
        }
        if (newWeapon == null)
        {
            newWeapon = _currentWeaponData.weaponObject.GetComponentInChildren<WeaponShooting>();
        }
        if (newWeapon == null)
        {
            newWeapon = _currentWeaponData.weaponObject.GetComponentInChildren<WeaponShootingProjectiles>();
        }

        SetCurrentWeapon(newWeapon);

        Debug.Log($"[WEAPON CONTROLLER] Switched to {category} weapon: {_currentWeaponData.weaponName}");
    }

    private WeaponData GetWeaponInSlot(WeaponCategory category)
    {
        switch (category)
        {
            case WeaponCategory.Primary:
                return _primarySlot;
            case WeaponCategory.Secondary:
                return _secondarySlot;
            case WeaponCategory.Special:
                return _specialSlot;
            default:
                return null;
        }
    }

    private void HandleWeaponPickup()
    {
        if (_pickupAction != null && _pickupAction.WasPressedThisFrame())
        {
            TryPickupWeapon();
        }
    }

    private void TryPickupWeapon()
    {
        if (_playerCamera == null) return;

        Ray ray = new Ray(_playerCamera.transform.position, _playerCamera.transform.forward);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, _pickupRange, _pickupLayer))
        {
            if (hit.collider.CompareTag("WeaponPickup"))
            {
                var pickup = hit.collider.GetComponent<WeaponPickup>();
                if (pickup != null && pickup.CanPickup(transform.position))
                {
                    string weaponName = pickup.GetWeaponName();
                    pickup.PickupServerRpc();
                    AddWeaponToSlotServerRpc(weaponName);
                }
            }
        }
    }

    [ServerRpc]
    private void AddWeaponToSlotServerRpc(string weaponName)
    {
        AddWeaponToSlotClientRpc(weaponName);
    }

    [ClientRpc]
    private void AddWeaponToSlotClientRpc(string weaponName)
    {
        string cleanName = weaponName.Replace("(Clone)", "").Replace("_Pickup", "").Trim();

        WeaponData weaponData = _weaponDatabase.Find(w => w.weaponName == cleanName);

        if (weaponData == null)
        {
            Debug.LogError($"[WEAPON CONTROLLER] Weapon '{cleanName}' not found in database!");
            return;
        }

        WeaponData existingWeapon = GetWeaponInSlot(weaponData.category);
        if (existingWeapon != null)
        {
            Debug.Log($"[WEAPON CONTROLLER] {weaponData.category} slot already occupied by {existingWeapon.weaponName}. Dropping existing weapon...");

            // Only deactivate if it's a DIFFERENT weapon
            if (existingWeapon.weaponName != weaponData.weaponName && existingWeapon.weaponObject != null)
            {
                existingWeapon.weaponObject.SetActive(false);
            }

            Vector3 spawnPosition = _weaponDropPoint != null
                ? _weaponDropPoint.position
                : transform.position + transform.forward * 1f + Vector3.up * 0.5f;

            if (IsOwner)
            {
                SpawnWeaponPickupServerRpc(existingWeapon.weaponName, spawnPosition, _playerCamera.transform.forward);
            }
        }

        // Assign weapon to slot on ALL clients FIRST
        switch (weaponData.category)
        {
            case WeaponCategory.Primary:
                _primarySlot = weaponData;
                break;
            case WeaponCategory.Secondary:
                _secondarySlot = weaponData;
                break;
            case WeaponCategory.Special:
                _specialSlot = weaponData;
                break;
        }

        Debug.Log($"[WEAPON CONTROLLER] Added {weaponData.weaponName} to {weaponData.category} slot");

        // Use coroutine to ensure proper timing
        StartCoroutine(SwitchToSlotAfterDelay(weaponData.category));
    }

    private System.Collections.IEnumerator SwitchToSlotAfterDelay(WeaponCategory category)
    {
        // Small delay to ensure all clients have processed the slot assignment
        yield return new WaitForSeconds(0.05f);
        SwitchToSlot(category);
    }

    private void HandleWeaponDrop()
    {
        if (_dropWeaponAction != null && _dropWeaponAction.WasPressedThisFrame())
        {
            if (_currentWeaponData != null)
            {
                DropCurrentWeapon();
            }
        }
    }

    private void DropCurrentWeapon()
    {
        if (_currentWeaponData == null) return;

        Debug.Log($"[WEAPON CONTROLLER] Dropping {_currentWeaponData.weaponName}");

        string weaponToDrop = _currentWeaponData.weaponName;
        WeaponCategory categoryToDrop = _currentWeaponData.category;

        Vector3 spawnPosition = _weaponDropPoint != null
            ? _weaponDropPoint.position
            : transform.position + transform.forward * 1f + Vector3.up * 0.5f;

        SpawnWeaponPickupServerRpc(weaponToDrop, spawnPosition, _playerCamera.transform.forward);

        // Deactivate on all clients
        DeactivateWeaponByNameServerRpc(weaponToDrop);

        // Clear slot
        switch (categoryToDrop)
        {
            case WeaponCategory.Primary:
                _primarySlot = null;
                break;
            case WeaponCategory.Secondary:
                _secondarySlot = null;
                break;
            case WeaponCategory.Special:
                _specialSlot = null;
                break;
        }

        _currentWeaponData = null;
        SetCurrentWeapon(null);

        if (_ammoCanvas != null)
        {
            _ammoCanvas.enabled = false;
        }

        if (_primarySlot != null)
        {
            SwitchToSlotServerRpc(WeaponCategory.Primary);
        }
        else if (_secondarySlot != null)
        {
            SwitchToSlotServerRpc(WeaponCategory.Secondary);
        }
        else if (_specialSlot != null)
        {
            SwitchToSlotServerRpc(WeaponCategory.Special);
        }
    }

    [ServerRpc]
    private void DeactivateWeaponByNameServerRpc(string weaponName)
    {
        DeactivateWeaponByNameClientRpc(weaponName);
    }

    [ClientRpc]
    private void DeactivateWeaponByNameClientRpc(string weaponName)
    {
        WeaponData weaponData = _weaponDatabase.Find(w => w.weaponName == weaponName);
        if (weaponData != null && weaponData.weaponObject != null)
        {
            weaponData.weaponObject.SetActive(false);
            Debug.Log($"[WEAPON CONTROLLER] Deactivated {weaponName} on client {NetworkManager.LocalClientId}");
        }
    }

    [ServerRpc]
    private void SpawnWeaponPickupServerRpc(string weaponName, Vector3 position, Vector3 throwDirection)
    {
        WeaponData weaponData = _weaponDatabase.Find(w => w.weaponName == weaponName);

        if (weaponData == null || weaponData.pickupPrefab == null)
        {
            Debug.LogWarning($"[WEAPON CONTROLLER] No pickup prefab found for weapon: {weaponName}");
            return;
        }

        GameObject pickup = Instantiate(weaponData.pickupPrefab, position, Quaternion.identity);

        Rigidbody rb = pickup.GetComponent<Rigidbody>();
        if (rb == null)
        {
            Debug.LogError($"[WEAPON CONTROLLER] Pickup prefab '{weaponName}' missing Rigidbody! Add it to the prefab.");
            rb = pickup.AddComponent<Rigidbody>();
            rb.mass = 1f;
        }

        rb.AddForce(throwDirection * _dropForce, ForceMode.Impulse);
        Vector3 randomTorque = new Vector3(
            Random.Range(-_dropTorque, _dropTorque),
            Random.Range(-_dropTorque, _dropTorque),
            Random.Range(-_dropTorque, _dropTorque)
        );
        rb.AddTorque(randomTorque, ForceMode.Impulse);

        NetworkObject netObj = pickup.GetComponent<NetworkObject>();
        if (netObj != null)
        {
            netObj.Spawn(true);
            Debug.Log($"[WEAPON CONTROLLER] Spawned weapon pickup '{weaponName}' on network");
        }
        else
        {
            Debug.LogError($"[WEAPON CONTROLLER] Pickup prefab '{weaponName}' missing NetworkObject component!");
            Destroy(pickup);
        }
    }

    private void HandleADS()
    {
        if (_adsAction == null || _currentWeapon == null) return;

        var isReloadingProp = _currentWeapon.GetType().GetProperty("IsReloading");
        bool isReloading = isReloadingProp != null && (bool)isReloadingProp.GetValue(_currentWeapon);

        if (isReloading)
        {
            if (_isAiming)
            {
                _isAiming = false;
                var setADSMethod = _currentWeapon.GetType().GetMethod("SetADS");
                if (setADSMethod != null)
                {
                    setADSMethod.Invoke(_currentWeapon, new object[] { false });
                }
            }
            return;
        }

        bool wasAiming = _isAiming;
        _isAiming = _adsAction.IsPressed();

        if (_currentWeapon != null)
        {
            var setADSMethod = _currentWeapon.GetType().GetMethod("SetADS");
            if (setADSMethod != null)
            {
                setADSMethod.Invoke(_currentWeapon, new object[] { _isAiming });
            }
        }

        if (_isAiming != wasAiming)
        {
            OnADSChanged?.Invoke(_isAiming);
        }
    }

    private void UpdateCameraZoom()
    {
        if (_playerCamera == null) return;

        float targetFocalLength = _isAiming ? _adsFocalLength : _normalFocalLength;
        float zoomSpeed = _isAiming ? _zoomInSpeed : _zoomOutSpeed;
        _currentFocalLength = Mathf.Lerp(_currentFocalLength, targetFocalLength, zoomSpeed * Time.deltaTime);
        _playerCamera.focalLength = _currentFocalLength;
    }

    private void HandleShooting()
    {
        if (_currentWeapon == null || _playerCamera == null) return;

        // Check IsReloading property using reflection
        var isReloadingProp = _currentWeapon.GetType().GetProperty("IsReloading");
        if (isReloadingProp != null && (bool)isReloadingProp.GetValue(_currentWeapon)) return;

        NetworkBehaviour weaponNetBehaviour = _currentWeapon.GetComponent<NetworkBehaviour>();
        if (weaponNetBehaviour == null || !weaponNetBehaviour.IsSpawned)
        {
            Debug.LogWarning("[WEAPON CONTROLLER] Weapon not spawned on network, cannot shoot");
            return;
        }

        // Get IsFullAuto property
        var isFullAutoProp = _currentWeapon.GetType().GetProperty("IsFullAuto");
        bool isFullAuto = isFullAutoProp != null && (bool)isFullAutoProp.GetValue(_currentWeapon);

        bool shouldShoot = isFullAuto
            ? _shootAction.IsPressed()
            : _shootAction.WasPressedThisFrame();

        if (shouldShoot)
        {
            Vector3 shootOrigin = _playerCamera.transform.position;
            Vector3 shootDirection = _playerCamera.transform.forward;

            // Get GetCurrentInaccuracy method
            var getInaccuracyMethod = _currentWeapon.GetType().GetMethod("GetCurrentInaccuracy");
            float inaccuracy = 0f;
            if (getInaccuracyMethod != null)
            {
                inaccuracy = (float)getInaccuracyMethod.Invoke(_currentWeapon, null);
            }

            if (inaccuracy > 0f)
            {
                Vector3 spread = new Vector3(
                    Random.Range(-inaccuracy, inaccuracy),
                    Random.Range(-inaccuracy, inaccuracy),
                    0f
                );
                shootDirection = (shootDirection + _playerCamera.transform.TransformDirection(spread * 0.01f)).normalized;
            }

            // Call ShootServerRpc using reflection
            var shootMethod = _currentWeapon.GetType().GetMethod("ShootServerRpc");
            if (shootMethod != null)
            {
                shootMethod.Invoke(_currentWeapon, new object[] { shootOrigin, shootDirection, OwnerClientId });
            }
        }
    }

    private void HandleReloading()
    {
        if (_reloadAction != null && _reloadAction.WasPressedThisFrame())
        {
            if (_currentWeapon != null)
            {
                var reloadMethod = _currentWeapon.GetType().GetMethod("ReloadServerRpc");
                if (reloadMethod != null)
                {
                    reloadMethod.Invoke(_currentWeapon, null);
                }
            }
        }
    }

    private void HandleFireModeToggle()
    {
        if (_toggleFireModeAction != null && _toggleFireModeAction.WasPressedThisFrame())
        {
            if (_currentWeapon != null)
            {
                var toggleMethod = _currentWeapon.GetType().GetMethod("ToggleFireMode");
                if (toggleMethod != null)
                {
                    toggleMethod.Invoke(_currentWeapon, null);
                    UpdateFireModeUI();
                }
            }
        }
    }

    private void UpdateAmmoUI(int oldAmmo, int newAmmo)
    {
        if (_ammoBarImage != null && _maxAmmo > 0)
        {
            float fillAmount = (float)newAmmo / (float)_maxAmmo;
            _ammoBarImage.fillAmount = fillAmount;
        }

        if (_ammoText != null)
        {
            _ammoText.text = $"{newAmmo} / {_maxAmmo}";
        }
    }

    private void UpdateFireModeUI()
    {
        if (_fireModeText != null && _currentWeapon != null)
        {
            var isFullAutoProp = _currentWeapon.GetType().GetProperty("IsFullAuto");
            bool isFullAuto = isFullAutoProp != null && (bool)isFullAutoProp.GetValue(_currentWeapon);
            _fireModeText.text = isFullAuto ? "AUTO" : "SEMI";
        }
    }

    public void SetCurrentWeapon(MonoBehaviour newWeapon)
    {
        if (_currentWeapon != null)
        {
            var currentAmmoProp = _currentWeapon.GetType().GetProperty("CurrentAmmo");
            if (currentAmmoProp != null)
            {
                var networkVar = currentAmmoProp.GetValue(_currentWeapon) as NetworkVariable<int>;
                if (networkVar != null)
                {
                    networkVar.OnValueChanged -= UpdateAmmoUI;
                }
            }
        }

        _currentWeapon = newWeapon;

        if (_currentWeapon != null)
        {
            var maxAmmoProp = _currentWeapon.GetType().GetProperty("MaxAmmo");
            if (maxAmmoProp != null)
            {
                _maxAmmo = (int)maxAmmoProp.GetValue(_currentWeapon);
            }

            var currentAmmoProp = _currentWeapon.GetType().GetProperty("CurrentAmmo");
            if (currentAmmoProp != null)
            {
                var networkVar = currentAmmoProp.GetValue(_currentWeapon) as NetworkVariable<int>;
                if (networkVar != null)
                {
                    networkVar.OnValueChanged += UpdateAmmoUI;
                    UpdateAmmoUI(0, networkVar.Value);
                }
            }

            UpdateFireModeUI();

            if (_ammoCanvas != null && IsOwner)
            {
                _ammoCanvas.enabled = true;
            }
        }
        else
        {
            if (_ammoCanvas != null)
            {
                _ammoCanvas.enabled = false;
            }
        }
    }
}