using UnityEngine;
using UnityEngine.Video;

public class GameVideoBank : ScriptableObject
{
    public VideoClip opening;
    public VideoClip expelled;
    public VideoClip graduate;
    public VideoClip repeat;
    public VideoClip excellent;
    public VideoClip credits;

    public VideoClip Ending(int number)
    {
        switch (number)
        {
            case 4: return expelled;
            case 2: return repeat;
            case 3: return excellent;
            default: return graduate;
        }
    }
}
