using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

public class OpeningVideo : MonoBehaviour
{
    private VideoPlayer player;
    private RawImage screen;
    private RenderTexture texture;
    private Action onCompleted;
    private bool finished;
    private bool prepared;
    private bool paused;
    private float prepareElapsed;

    public static void Play(Action completed)
    {
        var root = new GameObject("Opening Video", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        var video = root.AddComponent<OpeningVideo>();
        video.onCompleted = completed;
        video.Initialize();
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

        AudioSource audio = gameObject.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;
        gameObject.AddComponent<SettingsAudioSource>();
        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.source = VideoSource.Url;
        player.url = Application.streamingAssetsPath + "/Opening.mp4";
        player.isLooping = false;
        player.waitForFirstFrame = true;
        player.skipOnDrop = true;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        player.controlledAudioTrackCount = 1;
        player.EnableAudioTrack(0, true);
        player.SetTargetAudioSource(0, audio);
        player.prepareCompleted += OnPrepared;
        player.loopPointReached += OnEnded;
        player.errorReceived += OnError;
        player.Prepare();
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
        bool shouldPause = SettingsMenu.IsPaused;
        if (!prepared)
        {
            if (!shouldPause) prepareElapsed += Time.unscaledDeltaTime;
            if (prepareElapsed > 20f)
            {
                Debug.LogWarning("오프닝 영상 준비 시간이 초과되어 스토리로 이동합니다.");
                Complete();
            }
            return;
        }
        if (shouldPause == paused) return;
        paused = shouldPause;
        if (paused) player.Pause();
        else player.Play();
    }

    private void OnEnded(VideoPlayer source) => Complete();
    private void OnError(VideoPlayer source, string message)
    {
        Debug.LogWarning("오프닝 영상을 재생하지 못해 스토리로 이동합니다: " + message);
        Complete();
    }

    private void Complete()
    {
        if (finished) return;
        finished = true;
        Unsubscribe();
        if (player != null) player.Stop();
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
        Unsubscribe();
        if (player != null) player.targetTexture = null;
        if (screen != null) screen.texture = null;
        if (texture == null) return;
        texture.Release();
        Destroy(texture);
    }
}
