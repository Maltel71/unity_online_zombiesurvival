using Unity.Netcode;
using UnityEngine;
using System.Collections;

public class WeaponShootingProjectiles : NetworkBehaviour
{
    [Header("Projectile Settings")]
    [SerializeField] private GameObject _projectilePrefab;
    [SerializeField] private Transform _projectileBarrelPoint;
    [SerializeField] private float _projectileSpeed = 30f;
    [SerializeField] private float _fireRate = 1f;

    [Header("Ammo Settings")]
    [SerializeField] private int _maxAmmo = 6;
    [SerializeField] private float _reloadTime = 3f;

    [Header("Audio Settings")]
    [SerializeField] private AudioClip _shootSound;
    [SerializeField] private AudioSource _audioSource;
    [SerializeField][Range(0f, 1f)] private float _soundVolume = 0.7f;

    [SerializeField] private AudioClip _emptyClickSound;
    [SerializeField] private AudioSource _emptyClickAudioSource;

    [SerializeField] private AudioClip _reloadSound;
    [SerializeField] private AudioSource _reloadAudioSource;

    [Header("Visual Effects")]
    [SerializeField] private ParticleSystem _muzzleFlashParticles;
    [SerializeField] private Light _muzzleFlashLight;
    [SerializeField] private float _lightDuration = 0.1f;

    [Header("Recoil Settings")]
    [SerializeField] private Transform _recoilTarget;
    [SerializeField] private float _recoilAmount = 15f;
    [SerializeField] private float _recoilSpeed = 10f;
    [SerializeField] private float _returnSpeed = 5f;

    private float _lastFireTime = -999f;
    private bool _isReloading = false;
    private NetworkVariable<int> _currentAmmo = new NetworkVariable<int>();
    private Vector3 _currentRecoil;
    private Vector3 _targetRecoil;

    public bool IsReloading => _isReloading;
    public NetworkVariable<int> CurrentAmmo => _currentAmmo;
    public int MaxAmmo => _maxAmmo;
    public bool IsFullAuto => false;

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

        if (_muzzleFlashLight != null)
        {
            _muzzleFlashLight.enabled = false;
        }
    }

    private void Update()
    {
        if (!IsOwner) return;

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
        }
    }

    [ServerRpc]
    public void ShootServerRpc(Vector3 origin, Vector3 direction, ulong shooterClientId)
    {
        if (Time.time < _lastFireTime + _fireRate || _isReloading)
        {
            return;
        }

        if (_currentAmmo.Value <= 0)
        {
            _lastFireTime = Time.time;
            PlayEmptyClickClientRpc(shooterClientId);
            return;
        }

        _currentAmmo.Value--;
        _lastFireTime = Time.time;

        // Spawn projectile
        GameObject projectile = Instantiate(_projectilePrefab, _projectileBarrelPoint.position, Quaternion.LookRotation(direction));
        NetworkObject netObj = projectile.GetComponent<NetworkObject>();

        if (netObj != null)
        {
            netObj.Spawn(true);

            Projectile projScript = projectile.GetComponent<Projectile>();
            if (projScript != null)
            {
                projScript.Initialize(direction * _projectileSpeed, shooterClientId);
            }
        }

        ProcessShotClientRpc(shooterClientId);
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
    private void ProcessShotClientRpc(ulong shooterClientId)
    {
        PlayShootSound();
        PlayMuzzleFlash();

        if (NetworkManager.Singleton.LocalClientId == shooterClientId)
        {
            ApplyRecoil();

            var animController = GetComponentInParent<AnimationControllerMalteSimple>();
            if (animController != null)
            {
                animController.TriggerShootAnimation();
            }
        }

        if (_muzzleFlashLight != null)
        {
            StartCoroutine(MuzzleFlashLightCoroutine());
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

    private void ApplyRecoil()
    {
        _targetRecoil += new Vector3(-_recoilAmount, Random.Range(-_recoilAmount * 0.2f, _recoilAmount * 0.2f), 0);
    }

    private IEnumerator MuzzleFlashLightCoroutine()
    {
        _muzzleFlashLight.enabled = true;
        yield return new WaitForSeconds(_lightDuration);
        _muzzleFlashLight.enabled = false;
    }

    public void SetADS(bool isADS) { }
    public float GetCurrentInaccuracy() => 0f;
    public void ToggleFireMode() { } // Projectile weapons are always semi-auto
}