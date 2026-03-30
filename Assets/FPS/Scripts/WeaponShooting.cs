using Unity.Netcode;
using UnityEngine;
using System.Collections;

public class WeaponShooting : NetworkBehaviour
{
    [Header("Weapon Settings")]
    [SerializeField] private float _damage = 25f;
    [SerializeField] private float _range = 100f;
    [SerializeField] private float _semiAutoFireRate = 0.25f;
    [SerializeField] private float _fullAutoFireRate = 0.1f;
    [SerializeField] private LayerMask _hitLayers = -1;

    [Header("Physics")]
    [SerializeField] private float _shootForce = 20f;

    [Header("Ammo Settings")]
    [SerializeField] private int _maxAmmo = 30;
    [SerializeField] private float _reloadTime = 3f;

    [Header("Fire Mode")]
    [SerializeField] private bool _startInFullAuto = false;
    private NetworkVariable<bool> _isFullAuto = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    [Header("Accuracy Settings - Hip Fire")]
    [SerializeField] private float _maxInaccuracy = 5f;
    [SerializeField] private float _inaccuracyPerShot = 0.5f;
    [SerializeField] private float _accuracyRecoveryDelay = 1f;
    [SerializeField] private float _accuracyRecoverySpeed = 2f;

    [Header("Accuracy Settings - ADS")]
    [SerializeField] private float _adsMaxInaccuracy = 1f;
    [SerializeField] private float _adsInaccuracyPerShot = 0.1f;
    [SerializeField] private float _adsAccuracyRecoveryDelay = 0.5f;
    [SerializeField] private float _adsAccuracyRecoverySpeed = 3f;
    [Header("Recoil Settings")]
    [SerializeField] private Transform _recoilTarget;
    [SerializeField] private float _recoilAmount = 10f;
    [SerializeField] private float _recoilSpeed = 15f;
    [SerializeField] private float _returnSpeed = 8f;

    [Header("Audio Settings")]
    [SerializeField] private AudioClip _shootSound;
    [SerializeField] private AudioSource _audioSource;
    [SerializeField][Range(0f, 1f)] private float _soundVolume = 0.7f;
    [SerializeField] private float _soundMaxDistance = 50f;
    [SerializeField] private float _soundMinDistance = 5f;
    [SerializeField] private float _pitchVariation = 0.1f;

    [SerializeField] private AudioClip _emptyClickSound;
    [SerializeField] private AudioSource _emptyClickAudioSource;

    [SerializeField] private AudioClip _reloadSound;
    [SerializeField] private AudioSource _reloadAudioSource;

    [SerializeField] private AudioClip _fireModeSound;
    [SerializeField] private AudioSource _fireModeAudioSource;

    [Header("Visual Effects")]
    [SerializeField] private ParticleSystem _muzzleFlashParticles;
    [SerializeField] private ParticleSystem _smokeEffect;
    [SerializeField] private ParticleSystem _bulletCasings;
    [SerializeField] private bool _autoFindParticleSystem = true;
    [SerializeField] private GameObject _impactSpherePrefab;
    [SerializeField] private GameObject _bloodParticlePrefab;

    [Header("Muzzle Flash Light")]
    [SerializeField] private Light _muzzleFlashLight;
    [SerializeField] private float _lightDuration = 0.1f;

    [Header("Debug")]
    [SerializeField] private bool _showDebugRays = true;
    [SerializeField] private float _debugRayDuration = 2f;
    [SerializeField] private Color _debugRayColor = Color.red;

    private float _lastFireTime = -999f;
    private bool _isReloading = false;
    private Coroutine _muzzleFlashCoroutine;

    public bool IsReloading => _isReloading;
    private NetworkVariable<int> _currentAmmo = new NetworkVariable<int>();

    // Client-side only variables
    private float _currentInaccuracy = 0f;
    private float _lastShotTime = 0f;
    private Vector3 _currentRecoil;
    private Vector3 _targetRecoil;
    private bool _isADS = false;

    public NetworkVariable<int> CurrentAmmo => _currentAmmo;
    public int MaxAmmo => _maxAmmo;
    public bool IsFullAuto => _isFullAuto.Value;

    private void Awake()
    {
        if (_audioSource == null)
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
            }
        }
        SetupAudioSource();

        if (_autoFindParticleSystem && _muzzleFlashParticles == null)
        {
            _muzzleFlashParticles = GetComponentInChildren<ParticleSystem>();
        }

        if (_muzzleFlashLight != null)
        {
            _muzzleFlashLight.enabled = false;
        }
    }

    private void Update()
    {
        if (!IsOwner) return;

        // Accuracy recovery
        // Accuracy recovery - use ADS or hip fire values
        float recoveryDelay = _isADS ? _adsAccuracyRecoveryDelay : _accuracyRecoveryDelay;
        float recoverySpeed = _isADS ? _adsAccuracyRecoverySpeed : _accuracyRecoverySpeed;
        if (Time.time - _lastShotTime > recoveryDelay)
        {
            _currentInaccuracy = Mathf.MoveTowards(_currentInaccuracy, 0f, _accuracyRecoverySpeed * Time.deltaTime);
        }

        // Recoil recovery
        _targetRecoil = Vector3.Lerp(_targetRecoil, Vector3.zero, _returnSpeed * Time.deltaTime);
        _currentRecoil = Vector3.Slerp(_currentRecoil, _targetRecoil, _recoilSpeed * Time.deltaTime);

        if (_recoilTarget != null)
        {
            _recoilTarget.localRotation = Quaternion.Euler(_currentRecoil);
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            _currentAmmo.Value = _maxAmmo;
            _isFullAuto.Value = _startInFullAuto;
        }
    }

    private void SetupAudioSource()
    {
        if (_audioSource != null)
        {
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.volume = _soundVolume;
            _audioSource.spatialBlend = 1f;
            _audioSource.rolloffMode = AudioRolloffMode.Custom;
            _audioSource.minDistance = _soundMinDistance;
            _audioSource.maxDistance = _soundMaxDistance;
        }
    }

    public void ToggleFireMode()
    {
        _isFullAuto.Value = !_isFullAuto.Value;

        if (_fireModeAudioSource != null && _fireModeSound != null)
        {
            _fireModeAudioSource.PlayOneShot(_fireModeSound);
        }

        Debug.Log($"Fire mode: {(_isFullAuto.Value ? "Full Auto" : "Semi Auto")}");
    }

    [ServerRpc]
    public void ShootServerRpc(Vector3 origin, Vector3 direction, ulong shooterClientId)
    {
        float currentFireRate = _isFullAuto.Value ? _fullAutoFireRate : _semiAutoFireRate;

        if (Time.time < _lastFireTime + currentFireRate || _isReloading)
        {
            return;
        }

        if (_currentAmmo.Value <= 0)
        {
            // Only play empty click if enough time has passed (respects fire rate)
            _lastFireTime = Time.time;
            PlayEmptyClickClientRpc(shooterClientId);
            return;
        }

        _currentAmmo.Value--;
        _lastFireTime = Time.time;

        RaycastHit hit;
        if (Physics.Raycast(origin, direction, out hit, _range, _hitLayers))
        {
            if (hit.collider.TryGetComponent(out FPSPlayerController player))
            {
                player.TakeDamageServerRpc((int)_damage, shooterClientId);
                player.ShowHitEffectClientRpc();
                SpawnBloodParticlesClientRpc(hit.point, hit.normal);
            }
            else
            {
                // Apply force to rigidbodies (server only)
                if (hit.collider.TryGetComponent(out Rigidbody rb))
                {
                    if (!rb.isKinematic)
                    {
                        Vector3 forceDirection = (hit.point - origin).normalized;
                        rb.AddForceAtPosition(forceDirection * _shootForce, hit.point, ForceMode.Impulse);
                    }
                }

                InstantiateImpactSphereClientRpc(hit.point, Quaternion.LookRotation(hit.normal));
            }
        }

        ProcessShotClientRpc(origin, direction, shooterClientId);
    }

    [ServerRpc]
    public void ReloadServerRpc()
    {
        if (_isReloading || _currentAmmo.Value >= _maxAmmo)
        {
            return;
        }

        _isReloading = true;
        StartCoroutine(PerformReload());
    }

    private IEnumerator PerformReload()
    {
        PlayReloadSoundClientRpc();
        PlayReloadAnimationClientRpc();

        yield return new WaitForSeconds(_reloadTime);

        _currentAmmo.Value = _maxAmmo;
        _isReloading = false;
    }

    [ClientRpc]
    private void PlayReloadAnimationClientRpc()
    {
        var animController = GetComponentInParent<AnimationControllerMalteSimple>();
        if (animController != null)
        {
            animController.PlayReloadAnimation();
        }
    }

    public void ResetAmmoOnRespawn()
    {
        if (IsServer)
        {
            _currentAmmo.Value = _maxAmmo;
            _isReloading = false;
        }
    }

    [ClientRpc]
    private void InstantiateImpactSphereClientRpc(Vector3 position, Quaternion rotation)
    {
        if (_impactSpherePrefab != null)
        {
            Instantiate(_impactSpherePrefab, position, rotation);
        }
    }

    [ClientRpc]
    private void SpawnBloodParticlesClientRpc(Vector3 position, Vector3 normal)
    {
        if (_bloodParticlePrefab != null)
        {
            Quaternion rotation = Quaternion.LookRotation(normal);
            Instantiate(_bloodParticlePrefab, position, rotation);
        }
    }

    [ClientRpc]
    private void ProcessShotClientRpc(Vector3 origin, Vector3 direction, ulong shooterClientId)
    {
        PlayShootSound();
        PlayMuzzleFlash();
        PlayBulletCasings();
        PlaySmokeEffect();

        if (NetworkManager.Singleton.LocalClientId == shooterClientId)
        {
            ApplyRecoil();
            IncreaseInaccuracy();

            // Trigger shoot animation
            var animController = GetComponentInParent<AnimationControllerMalteSimple>();
            if (animController != null)
            {
                animController.TriggerShootAnimation();
            }
        }

        if (_muzzleFlashLight != null)
        {
            if (_muzzleFlashCoroutine != null)
            {
                StopCoroutine(_muzzleFlashCoroutine);
            }
            _muzzleFlashCoroutine = StartCoroutine(MuzzleFlashLightCoroutine());
        }

        if (_showDebugRays)
        {
            Debug.DrawRay(origin, direction * _range, _debugRayColor, _debugRayDuration);
        }
    }

    [ClientRpc]
    private void PlayEmptyClickClientRpc(ulong shooterClientId)
    {
        if (NetworkManager.Singleton.LocalClientId == shooterClientId)
        {
            if (_emptyClickAudioSource != null && _emptyClickSound != null)
            {
                _emptyClickAudioSource.PlayOneShot(_emptyClickSound);
            }
        }
    }

    [ClientRpc]
    private void PlayReloadSoundClientRpc()
    {
        if (_reloadAudioSource != null && _reloadSound != null)
        {
            _reloadAudioSource.PlayOneShot(_reloadSound);
        }
    }

    private void PlayShootSound()
    {
        if (_audioSource != null && _shootSound != null)
        {
            _audioSource.pitch = 1f + Random.Range(-_pitchVariation, _pitchVariation);
            _audioSource.PlayOneShot(_shootSound, _soundVolume);
        }
    }

    private void PlayMuzzleFlash()
    {
        if (_muzzleFlashParticles != null)
        {
            _muzzleFlashParticles.Play();
        }
    }

    private void PlayBulletCasings()
    {
        if (_bulletCasings != null)
        {
            _bulletCasings.Play();
        }
    }

    private void PlaySmokeEffect()
    {
        if (_smokeEffect != null)
        {
            _smokeEffect.Play();
        }
    }

    private void ApplyRecoil()
    {
        _targetRecoil += new Vector3(
            -_recoilAmount,
            Random.Range(-_recoilAmount * 0.3f, _recoilAmount * 0.3f),
            0
        );
    }

    private void IncreaseInaccuracy()
    {
        _lastShotTime = Time.time;
        float maxInaccuracy = _isADS ? _adsMaxInaccuracy : _maxInaccuracy;
        float inaccuracyIncrease = _isADS ? _adsInaccuracyPerShot : _inaccuracyPerShot;
        _currentInaccuracy = Mathf.Min(_currentInaccuracy + inaccuracyIncrease, maxInaccuracy);
        Debug.Log($"[WEAPON] Inaccuracy increased - ADS: {_isADS}, Current: {_currentInaccuracy:F3}, Max: {maxInaccuracy}, Increase: {inaccuracyIncrease}");
    }

    private IEnumerator MuzzleFlashLightCoroutine()
    {
        _muzzleFlashLight.enabled = true;
        yield return new WaitForSeconds(_lightDuration);
        _muzzleFlashLight.enabled = false;
    }

    public void SetADS(bool isADS)
    {
        if (_isADS != isADS)
        {
            Debug.Log($"[WEAPON] ADS state changed: {isADS}, Max Inaccuracy: {(isADS ? _adsMaxInaccuracy : _maxInaccuracy)}, Inaccuracy/Shot: {(isADS ? _adsInaccuracyPerShot : _inaccuracyPerShot)}");
        }
        _isADS = isADS;
    }

    public float GetCurrentInaccuracy() => _currentInaccuracy;

    private void OnValidate()
    {
        if (_audioSource != null)
        {
            SetupAudioSource();
        }
        _soundVolume = Mathf.Clamp01(_soundVolume);
        _soundMaxDistance = Mathf.Max(_soundMinDistance, _soundMaxDistance);
        _soundMinDistance = Mathf.Max(_soundMinDistance, 0f);
    }
}