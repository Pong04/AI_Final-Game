using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class OpeningVideo : MonoBehaviour
{
    private static OpeningVideo active;
    public static bool IsPlaying => active != null && !active.finished;
    private VideoPlayer player;
    private RawImage screen;
    private RenderTexture texture;
    private Action onCompleted;
    private bool finished;
    private bool prepared;
    private bool paused;
    private float prepareElapsed;
    private VideoClip[] sequence;
    private int sequenceIndex;
    private float canSkipAt;
    private AudioSource videoAudio;

    public static void Play(Action completed, TMP_FontAsset font = null)
    {
        GameVideoBank bank = Resources.Load<GameVideoBank>("GameVideoBank");
        PlaySequence(new[] { bank != null ? bank.opening : null }, completed, font);
    }

    public static void PlayEnding(int ending, Action completed, TMP_FontAsset font = null, bool includeCredits = true)
    {
        GameVideoBank bank = Resources.Load<GameVideoBank>("GameVideoBank");
        if (bank == null) { Debug.LogError("엔딩 영상 설정을 찾지 못했습니다."); completed?.Invoke(); return; }
        PlaySequence(includeCredits ? new[] { bank.Ending(ending), bank.credits } : new[] { bank.Ending(ending) }, completed, font);
    }

    private static void PlaySequence(VideoClip[] clips, Action completed, TMP_FontAsset font)
    {
        GameAudio.ClearEffects();
        GameAudio.Music(null);
        var root = new GameObject("Opening Video", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        var video = root.AddComponent<OpeningVideo>();
        active = video;
        video.sequence = clips;
        video.onCompleted = completed;
        video.Initialize();
        if (!video.finished) video.CreateSkipButton(font);
    }

    private void CreateSkipButton(TMP_FontAsset font)
    {
        GameObject buttonObject = new GameObject("Skip Opening", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-45f, -35f);
        rect.sizeDelta = new Vector2(280f, 80f);
        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color32(25, 40, 68, 230);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(Skip);
        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(20f, 8f);
        labelRect.offsetMax = new Vector2(-20f, -8f);
        TMP_Text label = labelObject.GetComponent<TMP_Text>();
        label.font = font != null ? font : TMP_Settings.defaultFontAsset;
        label.text = "건너뛰기 · ESC";
        label.fontSize = 26f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;
        GameUISkin skin = Resources.Load<GameUISkin>("GameUISkin");
        if (skin != null) skin.ApplyButton(button);
    }

    private void Skip()
    {
        if (!finished && !SettingsMenu.BlocksGameplay && Time.unscaledTime >= canSkipAt)
        {
            GameAudio.Cue("ui_confirm",0.4f,true);
            AdvanceClip();
        }
    }

    private void Initialize()
    {
        var backdrop = new GameObject("Black Background", typeof(RectTransform), typeof(Image));
        backdrop.transform.SetParent(transform, false);
        var bounds = backdrop.GetComponent<RectTransform>();
        bounds.anchorMin = Vector2.zero;
        bounds.anchorMax = Vector2.one;
        bounds.offsetMin = bounds.offsetMax = Vector2.zero;
        backdrop.GetComponent<Image>().color = Color.black;

        var image = new GameObject("Video Screen", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        image.transform.SetParent(backdrop.transform, false);
        screen = image.GetComponent<RawImage>();
        screen.raycastTarget = false;
        screen.color = Color.clear;
        image.GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        videoAudio = gameObject.AddComponent<AudioSource>();
        videoAudio.playOnAwake = false;
        videoAudio.spatialBlend = 0f;
        gameObject.AddComponent<SettingsAudioSource>();
        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.source = VideoSource.VideoClip;
        player.isLooping = false;
        player.waitForFirstFrame = true;
        player.skipOnDrop = true;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        player.prepareCompleted += OnPrepared;
        player.loopPointReached += OnEnded;
        player.errorReceived += OnError;
        PrepareClip();
    }

    private void PrepareClip()
    {
        if (sequence == null || sequenceIndex >= sequence.Length) { Complete(); return; }
        VideoClip clip = sequence[sequenceIndex];
        if (clip == null)
        {
            Debug.LogWarning("영상이 연결되지 않아 다음 단계로 이동합니다.");
            sequenceIndex++;
            PrepareClip();
            return;
        }
        prepared = false;
        paused = false;
        prepareElapsed = 0f;
        canSkipAt = Time.unscaledTime + 0.3f;
        screen.color = Color.clear;
        player.clip = clip;
        player.controlledAudioTrackCount = (ushort)(clip.audioTrackCount > 0 ? 1 : 0);
        if (clip.audioTrackCount > 0)
        {
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, videoAudio);
        }
        else if (sequence.Length > 1 && sequenceIndex == sequence.Length - 1) GameAudio.Music("BGM_09");
        player.Prepare();
    }

    private void AdvanceClip()
    {
        if (finished) return;
        player.Stop();
        ReleaseTexture();
        sequenceIndex++;
        PrepareClip();
    }

    private void OnPrepared(VideoPlayer source)
    {
        if (finished) return;
        prepared = true;
        float width = Mathf.Max(1f, source.width);
        float height = Mathf.Max(1f, source.height);
        float scale = Mathf.Min(1f, Mathf.Min(1920f / width, 1080f / height));
        texture = new RenderTexture(Mathf.Max(1, Mathf.RoundToInt(width * scale)),
            Mathf.Max(1, Mathf.RoundToInt(height * scale)), 0, RenderTextureFormat.ARGB32);
        texture.name = "Opening Video Output";
        texture.Create();
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = texture;
        GL.Clear(true, true, Color.black);
        RenderTexture.active = previous;
        source.targetTexture = texture;
        screen.texture = texture;
        screen.color = Color.white;
        screen.GetComponent<AspectRatioFitter>().aspectRatio = width / height;
        paused = SettingsMenu.IsPaused;
        if (!paused) source.Play();
    }

    private void Update()
    {
        if (finished || player == null) return;
#if ENABLE_INPUT_SYSTEM
        bool skipPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        bool skipPressed = Input.GetKeyDown(KeyCode.Escape);
#endif
        if (skipPressed && !SettingsMenu.BlocksGameplay)
        {
            Skip();
            return;
        }
        bool shouldPause = SettingsMenu.IsPaused;
        if (!prepared)
        {
            if (!shouldPause) prepareElapsed += Time.unscaledDeltaTime;
            if (prepareElapsed > 20f)
            {
                Debug.LogWarning("영상 준비 시간이 초과되어 다음 영상 또는 스토리로 이동합니다.");
                AdvanceClip();
            }
            return;
        }
        if (shouldPause == paused) return;
        paused = shouldPause;
        if (paused) player.Pause();
        else player.Play();
    }

    private void OnEnded(VideoPlayer source) => AdvanceClip();
    private void OnError(VideoPlayer source, string message)
    {
        Debug.LogWarning("영상을 재생하지 못해 다음 단계로 이동합니다: " + message);
        AdvanceClip();
    }

    private void Complete()
    {
        if (finished) return;
        finished = true;
        Unsubscribe();
        if (player != null) player.Stop();
        ReleaseTexture();
        Action completed = onCompleted;
        onCompleted = null;
        Destroy(gameObject);
        completed?.Invoke();
    }

    private void Unsubscribe()
    {
        if (player == null) return;
        player.prepareCompleted -= OnPrepared;
        player.loopPointReached -= OnEnded;
        player.errorReceived -= OnError;
    }

    private void OnDestroy()
    {
        if (active == this) active = null;
        Unsubscribe();
        ReleaseTexture();
    }

    private void ReleaseTexture()
    {
        if (player != null) player.targetTexture = null;
        if (screen != null) screen.texture = null;
        if (texture == null) return;
        texture.Release();
        Destroy(texture);
        texture = null;
    }
}
