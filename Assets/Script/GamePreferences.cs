using System;
using System.Collections.Generic;
using UnityEngine;

public static class GamePreferences
{
    private const string Prefix = "Graduation.Settings.";
    private static readonly float[] DialogueDelays = { 0.09f, 0.05f, 0.025f, 0f };

    private static int cachedDialogueSpeed = -1;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache() => cachedDialogueSpeed = -1;

    public static event Action AudioChanged;

    public static float Master => GetVolume("Master");
    public static float Music => GetVolume("Music");
    public static float Effects => GetVolume("Effects");
    public static int DialogueSpeed => cachedDialogueSpeed >= 0 ? cachedDialogueSpeed :
        (cachedDialogueSpeed = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "DialogueSpeed", 1), 0, 3));
    public static float DialogueDelay => DialogueDelays[DialogueSpeed];
    public static bool Fullscreen => PlayerPrefs.GetInt(Prefix + "Fullscreen", Screen.fullScreen ? 1 : 0) != 0;

    public static Vector2Int[] GetResolutions()
    {
        Resolution desktop = Screen.currentResolution;
        Resolution[] supported = Screen.resolutions;
        // currentResolution can be the selected 800x600 mode in a standalone player.
        // Determine the monitor limits before filtering presets, not from the game size.
        int maxWidth = Mathf.Max(desktop.width, Screen.width);
        int maxHeight = Mathf.Max(desktop.height, Screen.height);
        if (Display.main != null)
        {
            maxWidth = Mathf.Max(maxWidth, Display.main.systemWidth);
            maxHeight = Mathf.Max(maxHeight, Display.main.systemHeight);
        }
        foreach (Resolution resolution in supported)
        {
            maxWidth = Mathf.Max(maxWidth, resolution.width);
            maxHeight = Mathf.Max(maxHeight, resolution.height);
        }
        List<Vector2Int> sizes = new List<Vector2Int>();
        Vector2Int[] presets =
        {
            new Vector2Int(1280, 720), new Vector2Int(1600, 900),
            new Vector2Int(1920, 1080), new Vector2Int(2560, 1440),
            new Vector2Int(3840, 2160)
        };

        foreach (Vector2Int size in presets)
            if (size.x <= maxWidth && size.y <= maxHeight)
                sizes.Add(size);

        foreach (Resolution resolution in supported)
        {
            Vector2Int size = new Vector2Int(resolution.width, resolution.height);
            if (size.x >= 800 && size.y >= 600 && size.x <= maxWidth && size.y <= maxHeight && !sizes.Contains(size))
                sizes.Add(size);
        }

        Vector2Int nativeSize = new Vector2Int(maxWidth, maxHeight);
        if (!sizes.Contains(nativeSize))
            sizes.Add(nativeSize);

        sizes.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        return sizes.ToArray();
    }

    public static int GetResolutionIndex(Vector2Int[] sizes)
    {
        Vector2Int saved = new Vector2Int(
            PlayerPrefs.GetInt(Prefix + "Width", 1920),
            PlayerPrefs.GetInt(Prefix + "Height", 1080));
        int closest = 0;
        float distance = float.MaxValue;
        for (int i = 0; i < sizes.Length; i++)
        {
            float candidate = ((Vector2)sizes[i] - (Vector2)saved).sqrMagnitude;
            if (candidate < distance)
            {
                closest = i;
                distance = candidate;
            }
        }

        return closest;
    }

    public static void SetResolution(Vector2Int size)
    {
        PlayerPrefs.SetInt(Prefix + "Width", size.x);
        PlayerPrefs.SetInt(Prefix + "Height", size.y);
        ApplyResolution(size);
        PlayerPrefs.Save();
    }

    private static float GetVolume(string key)
    {
        float defaultVolume = key == "Music" ? 0.4f : key == "Effects" ? 0.5f : 1f;
        return Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + key, defaultVolume));
    }

    public static void SetVolume(string key, float value)
    {
        PlayerPrefs.SetFloat(Prefix + key, Mathf.Clamp01(value));
        AudioListener.volume = Master;
        AudioChanged?.Invoke();
    }

    public static void SetDialogueSpeed(int index)
    {
        cachedDialogueSpeed = Mathf.Clamp(index, 0, 3);
        PlayerPrefs.SetInt(Prefix + "DialogueSpeed", cachedDialogueSpeed);
        PlayerPrefs.Save();
    }

    public static void SetFullscreen(bool fullscreen)
    {
        PlayerPrefs.SetInt(Prefix + "Fullscreen", fullscreen ? 1 : 0);
        ApplyDisplay();
        PlayerPrefs.Save();
    }

    public static void ApplyDisplay()
    {
        if (Application.isEditor)
            return;

        Vector2Int[] sizes = GetResolutions();
        Vector2Int size = sizes[GetResolutionIndex(sizes)];
        ApplyResolution(size);
    }

    private static void ApplyResolution(Vector2Int size)
    {
        if (Application.isEditor) return;
        // Submit the selected value directly. Unity applies the change after this frame.
        Screen.SetResolution(size.x, size.y,
            Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }
}
