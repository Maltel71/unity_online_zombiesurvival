using UnityEngine;

public class GameState : MonoBehaviour
{
    private static GameState _instance;
    
    private float _noiseLevel { get; set; }
    private bool _lightsInScene { get; set; }

    public static GameState Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = GameObject.FindObjectOfType<GameState>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("Game State");
                    _instance = go.AddComponent<GameState>();
                    DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
    }

    public bool AreLightsOn()
    {
        return _lightsInScene;
    }

    public void ToggleLights(bool value)
    {
        _lightsInScene = value;
    }

    public float GetNoiseLevel()
    {
        return _noiseLevel;
    }

    public void SetNoiseLevel(float noiseLevel)
    {
        _noiseLevel = noiseLevel;
    }
}
