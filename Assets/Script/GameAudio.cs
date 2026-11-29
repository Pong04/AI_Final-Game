using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameAudio : MonoBehaviour
{
    private static GameAudio instance;
    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    private readonly AudioSource[] music = new AudioSource[2];
    private readonly AudioSource[] effects = new AudioSource[8];
    private AudioSource ui;
    private AudioSource jingle;
    private int nextVoice, currentMusic;
    private string musicId;
    private float fadeElapsed = 1f;
    private float oldMusicGain, newMusicGain, fadeFromGain;
    private int previousMusic;
    private const float MusicLevel = 0.38f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInstance() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize() => Ensure();

    private static GameAudio Ensure()
    {
        if (instance == null)
        {
            var root = new GameObject("Game Audio");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<GameAudio>();
        }
        return instance;
    }

    private void Awake()
    {
        instance = this;
        GameAudioBank bank = Resources.Load<GameAudioBank>("GameAudioBank");
        if (bank != null && bank.clips != null)
            foreach (GameAudioBank.Entry entry in bank.clips)
                if (entry != null && entry.clip != null && !string.IsNullOrEmpty(entry.id)) clips[entry.id] = entry.clip;
        for (int i = 0; i < music.Length; i++) { music[i] = CreateSource(); music[i].loop = true; music[i].volume = 0f; }
        for (int i = 0; i < effects.Length; i++) effects[i] = CreateSource();
        ui = CreateSource();
        jingle = CreateSource();
        ui.ignoreListenerPause = true;
        SceneManager.sceneLoaded += SceneLoaded;
        GamePreferences.AudioChanged += ApplyVolumes;
    }

    private AudioSource CreateSource()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        return source;
    }

    private void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) ClearEffects();
        if (scene.name == "Start_S1") Music("BGM_01");
        else if (scene.name.StartsWith("MiniGame") && int.TryParse(scene.name.Substring(8), out int number) && number >= 1 && number <= 4)
        {
            Music("BGM_" + (number + 4).ToString("00"));
            if (number <= 2) Cue("countdown_go", 0.55f);
        }
    }

    public static void Music(string id)
    {
        GameAudio audio = Ensure();
        if (audio.musicId == id) return;
        audio.musicId = id;
        audio.previousMusic = audio.currentMusic;
        audio.oldMusicGain = audio.newMusicGain;
        audio.fadeFromGain = audio.oldMusicGain;
        audio.currentMusic = 1 - audio.currentMusic;
        AudioSource next = audio.music[audio.currentMusic];
        next.Stop();
        next.clip = id != null && audio.clips.TryGetValue(id, out AudioClip clip) ? clip : null;
        audio.newMusicGain = 0f;
        audio.fadeElapsed = 0f;
        if (next.clip != null) next.Play();
    }

    private void Update()
    {
        if (SettingsMenu.IsPaused || fadeElapsed >= 0.6f) return;
        if (fadeElapsed < 0.6f)
        {
            fadeElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(fadeElapsed / 0.6f);
            newMusicGain = music[currentMusic].clip != null ? MusicLevel * t : 0f;
            oldMusicGain = fadeFromGain * (1f - t);
            if (t >= 1f)
            {
                music[previousMusic].Stop();
                music[previousMusic].clip = null;
            }
        }
        ApplyMusicVolumes();
    }

    private void ApplyMusicVolumes()
    {
        music[currentMusic].volume = newMusicGain * GamePreferences.Music;
        music[previousMusic].volume = oldMusicGain * GamePreferences.Music;
    }

    private void ApplyVolumes()
    {
        ApplyMusicVolumes();
        foreach (AudioSource source in effects) source.volume = GamePreferences.Effects;
        ui.volume = GamePreferences.Effects;
        jingle.volume = GamePreferences.Effects;
    }

    public static void Cue(string id, float gain = 0.65f, bool menu = false)
    {
        GameAudio audio = Ensure();
        if (!menu && SettingsMenu.BlocksGameplay) return;
        if (!audio.clips.TryGetValue(id, out AudioClip clip)) return;
        float now = Time.unscaledTime;
        float gap = id.StartsWith("text_blip") ? 0.075f : id.StartsWith("key_type") ? 0.055f : 0.065f;
        string throttle = id.StartsWith("text_blip") ? "text_blip" : id.StartsWith("key_type") ? "key_type" : id;
        if (audio.lastPlayed.TryGetValue(throttle, out float last) && now - last < gap) return;
        audio.lastPlayed[throttle] = now;
        AudioSource source = menu ? audio.ui : id.StartsWith("JINGLE_") ? audio.jingle : audio.effects[audio.nextVoice++ % audio.effects.Length];
        if (!menu) source.Stop();
        source.volume = GamePreferences.Effects;
        source.PlayOneShot(clip, Mathf.Clamp01(gain));
    }

    public static void ClearEffects()
    {
        if (instance == null) return;
        foreach (AudioSource source in instance.effects) source.Stop();
        instance.jingle.Stop();
        instance.StopAllCoroutines();
    }

    public static void Result(Grade grade, bool final)
    {
        Music(null);
        Cue(final ? "JINGLE_result" : grade == Grade.F ? "JINGLE_fail" : "JINGLE_clear", 0.65f);
        Cue("gauge_fill", 0.2f);
        Cue("score_count", 0.2f);
        Ensure().StartCoroutine(GradeSound(grade));
    }

    private static IEnumerator GradeSound(Grade grade)
    {
        float elapsed = 0f;
        while (elapsed < 0.38f) { if (!SettingsMenu.BlocksGameplay) elapsed += Time.unscaledDeltaTime; yield return null; }
        Cue(grade == Grade.F ? "grade_bad" : "grade_good", 0.35f);
    }

    public static void StoryLine(DialogueLine line, int episode, bool ending, bool finalIntro, int endingNumber)
    {
        string text = line.dialogue ?? "";
        string background = (line.background ?? "").Normalize(NormalizationForm.FormC);
        if (ending) Music(endingNumber == 2 || endingNumber == 4 ? "BGM_10" : "BGM_09");
        else if (finalIntro) Music("BGM_04");
        else if (PhoneStoryView.ConversationFor(line) is string phoneConversation) Music(phoneConversation == "mail20" ? "BGM_02" : "BGM_03");
        else if ((background.Contains("자취방") && (text.Contains("밤") || episode == 1 || episode == 2)) || background.Contains("밤") || (episode == 2 && background.Contains("열람실"))) Music("BGM_03");
        else if (background.Contains("학사관리처")) Music("BGM_04");
        else if (episode == 3 && (background.Contains("연구실") || background.Contains("상담"))) Music("BGM_11");
        else if (!string.IsNullOrEmpty(background)) Music("BGM_02");

        if (text.Contains("진동")) Cue("phone_vibrate",0.5f);
        else if (text.Contains("띠링") || text.Contains("메일 알림")) Cue("phone_notify",0.55f);
        else if (text.Contains("똑똑")) Cue("door_knock",0.6f);
        else if (text.Contains("문을 열") || text.Contains("문을 살며시")) Cue("door_open",0.5f);
        else if (text.Contains("시험지") || text.Contains("성적표") || text.Contains("서류")) Cue("paper_flip",0.35f);
        else if (text.Contains("삐비빅")) Cue("system_alarm",0.5f);
        else if (text.Contains("헉헉") || text.Contains("땀")) Cue("emote_sweat",0.3f);
        else if (text.Contains("(한숨") || text.Contains("휴…") || text.Contains("후…")) Cue("emote_sigh",0.35f);
        else if (text.Contains("?!?!") || text.Contains("진짜요?!")) Cue("emote_surprise",0.5f);
        else if (text.Contains("(속마음)") && text.Contains("생각")) Cue("emote_idea",0.3f);
        else if (line.speaker == "교수님" && (text.Contains("어렵겠네") || text.Contains("지각 처리"))) Cue("emote_anger",0.4f);
        if (text.Contains("졸업식 날")) Cue("school_bell",0.5f);
        if (text.Contains("제적이요")) Cue("JINGLE_gameover",0.55f);
        if (text.Contains("건넨다")) Cue("item_pickup",0.35f);
        if (text.Contains("무사히… 졸업했다")) { Cue("cap_throw",0.7f); Cue("confetti_pop",0.6f); Cue("applause",0.45f); }
        if (text.Contains("졸업 요건") && !ending) Cue("emote_sparkle",0.3f);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        GamePreferences.AudioChanged -= ApplyVolumes;
        if (instance == this) instance = null;
    }
}
