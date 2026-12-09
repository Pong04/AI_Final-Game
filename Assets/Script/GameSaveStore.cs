using System;
using UnityEngine;

[Serializable]
public class GameSaveData
{
    public int version = 1;
    public string storyId;
    public int episode;
    public int phase;
    public int line;
    public bool choosing;
    public bool minigame;
    public Grade[] grades;
    public bool[] hasGrade;
    public int[] points;
    public int[] choices;
    public int affinity;
    public int retriesUsed;
    public float examTimeBonus; // Retained only to read version-1 saves.
    public string playerName;
    public string background;
}

// One automatic checkpoint, separate from audio/display preferences.
public static class GameSaveStore
{
    // Collection survives NewGame and is independent of the story checkpoint.
    private const string EndingsKey = "Graduation.Endings.v1";
    public static bool HasEnding(int ending) => ending >= 1 && ending <= 4 &&
        (PlayerPrefs.GetInt(EndingsKey, 0) & (1 << (ending - 1))) != 0;

    public static void UnlockEnding(int ending)
    {
        if (ending < 1 || ending > 4 || HasEnding(ending)) return;
        PlayerPrefs.SetInt(EndingsKey, PlayerPrefs.GetInt(EndingsKey, 0) | (1 << (ending - 1)));
        PlayerPrefs.Save();
    }

    private const string Key = "Graduation.Save.v1";
    private const string BackupKey = Key + ".Backup";
    private static bool continueRequested;
    private static string newPlayerName;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRequest()
    {
        continueRequested = false;
        newPlayerName = null;
    }

    public static string ConsumeNewPlayerName()
    {
        string value = newPlayerName;
        newPlayerName = null;
        return value;
    }

    public static bool HasSave => TryRead(out _);

    public static bool TryRead(out GameSaveData data)
    {
        return TryParse(PlayerPrefs.GetString(Key, ""), out data) ||
               TryParse(PlayerPrefs.GetString(BackupKey, ""), out data);
    }

    private static bool TryParse(string json, out GameSaveData data)
    {
        data = null;
        if (string.IsNullOrEmpty(json)) return false;
        try
        {
            GameSaveData value = JsonUtility.FromJson<GameSaveData>(json);
            if (value == null || value.version != 1 || string.IsNullOrEmpty(value.storyId) ||
                value.episode < 0 || value.phase < 0 || value.phase > 8 || value.line < 0 ||
                value.affinity < 0 || value.affinity > 2 || float.IsNaN(value.examTimeBonus) ||
                float.IsInfinity(value.examTimeBonus) || value.grades == null || value.grades.Length == 0 ||
                value.hasGrade == null || value.points == null || value.choices == null ||
                value.hasGrade.Length != value.grades.Length || value.points.Length != value.grades.Length ||
                value.choices.Length != value.grades.Length || value.episode > value.grades.Length)
                return false;
            data = value;
            return true;
        }
        catch (ArgumentException) { return false; }
    }

    public static bool Write(GameSaveData data)
    {
        string json = JsonUtility.ToJson(data);
        if (!TryParse(json, out _)) return false;
        try
        {
            string previous = PlayerPrefs.GetString(Key, "");
            if (TryParse(previous, out _)) PlayerPrefs.SetString(BackupKey, previous);
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
            return true;
        }
        catch (PlayerPrefsException exception)
        {
            Debug.LogWarning("진행 상황을 저장하지 못했습니다: " + exception.Message);
            return false;
        }
    }

    public static bool RequestContinue()
    {
        continueRequested = HasSave;
        return continueRequested;
    }

    public static bool ConsumeContinue(out GameSaveData data)
    {
        bool requested = continueRequested;
        continueRequested = false;
        data = null;
        return requested && TryRead(out data);
    }

    public static void NewGame(string playerName = null)
    {
        continueRequested = false;
        newPlayerName = playerName;
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.DeleteKey(BackupKey);
        PlayerPrefs.Save();
    }
}
