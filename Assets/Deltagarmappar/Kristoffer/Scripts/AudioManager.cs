using System;
using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public Sound[] Sounds;

    private void Awake()
    {
        foreach (Sound sound in Sounds)
        {
            sound.Source = gameObject.AddComponent<AudioSource>();
            sound.Source.clip = sound.Clip;
            sound.Source.volume = sound.Volume;
            sound.Source.loop = sound.Looping;

            sound.Source.playOnAwake = false;
        }
    }

    private void Start()
    {
        PlaySound("ThemeMusic");
    }

    public void PlaySound(string soundName)
    {
        Sound s = Array.Find(Sounds, sound => sound.SoundName == soundName);
        s.Source.Play();
    }
}