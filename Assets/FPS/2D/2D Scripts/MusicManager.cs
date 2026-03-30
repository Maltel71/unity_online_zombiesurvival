using UnityEngine;

public class MusicManager : MonoBehaviour
{
    [Header("Audio Sources")]
    [SerializeField] private AudioSource _waitingRoomAudioSource;
    [SerializeField] private AudioSource _gameplayAudioSource;

    [Header("Music Tracks")]
    [SerializeField] private AudioClip _waitingRoomMusic;
    [SerializeField] private AudioClip _gameplayMusic;

    [Header("Volume Settings")]
    [SerializeField][Range(0f, 1f)] private float _waitingRoomVolume = 0.405f;
    [SerializeField][Range(0f, 1f)] private float _gameplayVolume = 0.405f;

    private void Awake()
    {
        // Setup waiting room audio source
        if (_waitingRoomAudioSource != null)
        {
            _waitingRoomAudioSource.clip = _waitingRoomMusic;
            _waitingRoomAudioSource.loop = true;
            _waitingRoomAudioSource.volume = _waitingRoomVolume;
            _waitingRoomAudioSource.playOnAwake = false;
        }

        // Setup gameplay audio source
        if (_gameplayAudioSource != null)
        {
            _gameplayAudioSource.clip = _gameplayMusic;
            _gameplayAudioSource.loop = true;
            _gameplayAudioSource.volume = _gameplayVolume;
            _gameplayAudioSource.playOnAwake = false;
        }
    }

    private void Start()
    {
        PlayWaitingRoomMusic();
    }

    public void PlayWaitingRoomMusic()
    {
        if (_gameplayAudioSource != null)
        {
            _gameplayAudioSource.Stop();
        }

        if (_waitingRoomAudioSource != null)
        {
            _waitingRoomAudioSource.Play();
        }
    }

    public void PlayGameplayMusic()
    {
        if (_waitingRoomAudioSource != null)
        {
            _waitingRoomAudioSource.Stop();
        }

        if (_gameplayAudioSource != null)
        {
            _gameplayAudioSource.Play();
        }
    }

    public void StopAllMusic()
    {
        if (_waitingRoomAudioSource != null)
        {
            _waitingRoomAudioSource.Stop();
        }

        if (_gameplayAudioSource != null)
        {
            _gameplayAudioSource.Stop();
        }
    }
}