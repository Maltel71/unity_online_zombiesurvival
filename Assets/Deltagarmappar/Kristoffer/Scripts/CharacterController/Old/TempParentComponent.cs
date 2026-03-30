using System;
using UnityEngine;

public class TempParentComponent : MonoBehaviour
{
    public static TempParentComponent Instance { get; private set; }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(this);
        }
    }
}
