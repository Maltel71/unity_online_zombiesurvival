using UnityEngine;


public enum SoundType
{
    SFX,
    Music
}

[System.Serializable]
public class Sound
{
    public string SoundName;
    public SoundType SoundType;
    public AudioClip Clip;
    [Range(0f, 1f)]
    public float Volume = 0.5f;
    public bool Looping = false;
    
    [HideInInspector]
    public AudioSource Source;
}
