using UnityEngine;

public class GameAudioBank : ScriptableObject
{
    [System.Serializable]
    public class Entry { public string id; public AudioClip clip; }
    public Entry[] clips;
}
