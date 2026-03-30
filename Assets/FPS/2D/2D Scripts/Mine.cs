using UnityEngine;
using Unity.Netcode;
using UnityEngine.Rendering.Universal;

public class Mine : NetworkBehaviour
{
    [Header("Explosion")]
    [SerializeField] private float _explosionDelay = 2f;
    [SerializeField] private float _explosionRadius = 3f;
    [SerializeField] private float _explosionDamage = 75f;
    [SerializeField] private float _explosionForce = 1200f;

    [Header("Visual")]
    [SerializeField] private ParticleSystem _explosionParticles;
    [SerializeField] private float _explosionVisualDuration = 0.5f;
    [SerializeField] private SpriteRenderer _mineSprite;
    [SerializeField] private Light2D _warningLight;

    [Header("Beep Settings")]
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _beepSound;
    [SerializeField][Range(0f, 1f)] private float _beepVolume = 0.5f;
    [SerializeField] private float _minBeepFrequency = 1f;
    [SerializeField] private float _maxBeepFrequency = 10f;
    [SerializeField] private float _minPitch = 0.8f;
    [SerializeField] private float _maxPitch = 1.5f;

    [Header("Audio")]
    [SerializeField] private AudioClip _explosionSound;
    [SerializeField][Range(0f, 1f)] private float _explosionSoundVolume = 0.7f;

    private NetworkVariable<bool> _isActivated = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private bool _hasExploded = false;
    private float _activatedTime;
    private float _nextBeepTime;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        _isActivated.OnValueChanged += OnActivatedChanged;
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        _isActivated.OnValueChanged -= OnActivatedChanged;
    }

    private void OnActivatedChanged(bool oldValue, bool newValue)
    {
        if (newValue)
        {
            _activatedTime = Time.time;
            _nextBeepTime = Time.time;
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!IsServer) return;
        if (_isActivated.Value || _hasExploded) return;

        if (collision.CompareTag("Enemy"))
        {
            _isActivated.Value = true;
            _activatedTime = Time.time;
        }
    }

    private void Update()
    {
        if (_hasExploded) return;
        if (!_isActivated.Value) return;

        float timeUntilExplosion = (_activatedTime + _explosionDelay) - Time.time;
        float normalizedTime = 1f - (timeUntilExplosion / _explosionDelay);

        if (Time.time >= _nextBeepTime)
        {
            Beep(normalizedTime);
            float interval = 1f / Mathf.Lerp(_minBeepFrequency, _maxBeepFrequency, normalizedTime);
            _nextBeepTime = Time.time + interval;
        }

        if (IsServer && Time.time >= _activatedTime + _explosionDelay)
            Explode();
    }

    private void Beep(float normalizedTime)
    {
        if (_audioSource != null && _beepSound != null)
        {
            _audioSource.pitch = Mathf.Lerp(_minPitch, _maxPitch, normalizedTime);
            _audioSource.PlayOneShot(_beepSound, _beepVolume);
        }

        if (_warningLight != null)
        {
            _warningLight.enabled = true;
            Invoke(nameof(TurnOffLight), 0.1f);
        }
    }

    private void TurnOffLight()
    {
        if (_warningLight != null)
            _warningLight.enabled = false;
    }

    private void Explode()
    {
        if (!IsServer || _hasExploded) return;
        _hasExploded = true;

        PlayExplosionSoundClientRpc();
        PlayExplosionParticlesClientRpc();

        Collider2D[] hitColliders = Physics2D.OverlapCircleAll(transform.position, _explosionRadius);
        foreach (var hit in hitColliders)
        {
            float distance = Vector2.Distance(transform.position, hit.transform.position);
            float falloff = Mathf.Clamp01(1f - (distance / _explosionRadius));

            if (hit.CompareTag("Enemy"))
            {
                var enemy = hit.GetComponent<Enemy>();
                if (enemy != null)
                {
                    enemy.TakeDamageServerRpc(_explosionDamage * falloff);
                    Vector2 dir = ((Vector2)hit.transform.position - (Vector2)transform.position).normalized;
                    enemy.ApplyKnockback(dir * _explosionForce * falloff, 0.5f);
                }
            }
            else if (hit.CompareTag("Player"))
            {
                var ph = hit.GetComponent<PlayerHealth>();
                if (ph != null)
                {
                    ph.TakeDamageServerRpc(_explosionDamage * falloff);
                    var rb = hit.GetComponent<Rigidbody2D>();
                    if (rb != null && !ph.IsDead)
                    {
                        Vector2 dir = ((Vector2)hit.transform.position - (Vector2)transform.position).normalized;
                        rb.AddForce(dir * _explosionForce * falloff, ForceMode2D.Impulse);
                    }
                }
            }
        }

        Invoke(nameof(DestroyMine), _explosionVisualDuration);
    }

    [ClientRpc]
    private void PlayExplosionSoundClientRpc()
    {
        if (_explosionSound != null)
            AudioSource.PlayClipAtPoint(_explosionSound, transform.position, _explosionSoundVolume);
    }

    [ClientRpc]
    private void PlayExplosionParticlesClientRpc()
    {
        _hasExploded = true;

        if (_mineSprite != null)
            _mineSprite.enabled = false;

        if (_warningLight != null)
            _warningLight.enabled = false;

        if (_explosionParticles != null)
            _explosionParticles.Play();
    }

    private void DestroyMine()
    {
        if (NetworkObject != null && NetworkObject.IsSpawned)
            NetworkObject.Despawn(true);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _explosionRadius);
    }
}