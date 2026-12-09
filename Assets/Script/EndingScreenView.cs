using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class EndingScreenView : MonoBehaviour
{
    private bool leaving;
    private string playerName;
    private TMP_FontAsset textFont;
    private Action finished;
    private Material pixelMaterial;
    public static EndingScreenView Show(int ending, string name, TMP_FontAsset font, Action completed)
    {
        EndingScreenArt art = EndingScreenBank.Load(ending);
        if (art == null) { Debug.LogError("엔딩 화면 에셋이 없습니다."); completed?.Invoke(); return null; }
        GameSaveStore.UnlockEnding(ending);
        GameAudio.ClearEffects(); GameAudio.Music(ending == 2 || ending == 4 ? "BGM_10" : "BGM_09");
        var root = new GameObject("Ending Screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 850;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920,1080); scaler.matchWidthOrHeight = 0.5f;
        var view = root.AddComponent<EndingScreenView>(); view.playerName = name; view.textFont = font; view.finished = completed;
        var scene = Rect(root.transform,"Ending Composition",0,0,1920,1080);
        scene.anchorMin = scene.anchorMax = scene.pivot = Vector2.one * 0.5f; scene.anchoredPosition = Vector2.zero;
        Shader shader = Resources.Load<Shader>("EndingPixelUI");
        if (shader != null) view.pixelMaterial = new Material(shader);
        view.Build(scene,art,ending,font); return view;
    }
    private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var r = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent,false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0,1); r.anchoredPosition = new Vector2(x,-y); r.sizeDelta = new Vector2(w,h); return r;
    }
    private Image Art(Transform parent, string name, Sprite sprite, float x,float y,float w,float h)
    {
        if (sprite == null) return null;
        var rect = Rect(parent,name,x,y,w,h);
        rect.pivot = Vector2.one * 0.5f;
        rect.anchoredPosition = new Vector2(x + w * 0.5f, -y - h * 0.5f);
        var image = rect.gameObject.AddComponent<Image>(); image.sprite = sprite;
        image.preserveAspect = true; image.raycastTarget = false; image.material = pixelMaterial; return image;
    }
    private void Build(RectTransform scene, EndingScreenArt art, int ending, TMP_FontAsset font)
    {
        var background = Rect(scene,"Background",0,0,1920,1080).gameObject.AddComponent<RawImage>();
        background.texture = art.background; background.raycastTarget = false;
        if (art.background != null)
        {
            float ratio = (float)art.background.width / art.background.height / (1920f/1080f);
            background.uvRect = ratio > 1 ? new Rect((1-1/ratio)*0.5f,0,1/ratio,1) : new Rect(0,(1-ratio)*0.5f,1,ratio);
        }
        var stage = Rect(scene,"Characters",0,0,1920,760); stage.gameObject.AddComponent<RectMask2D>();
        Art(stage,"Gloom",art.gloom,590,120,700,350);
        if (ending == 3) Art(stage,"Character",art.character,420,160,1000,650);
        else Art(stage,"Character",art.character,640,145,640,680);
        Art(stage,"Tuition Bill",art.item,145,325,340,400);
        Art(stage,"Ghost",art.ghost,1080,180,140,190);
        Image stamp = Art(stage,"Ending Stamp",art.stamp,1240,220,430,430);
        Art(scene,"Ending Header",art.header,355,75,1210,100);
        Art(scene,"Bottom Panel",art.panel,140,760,1640,250).preserveAspect = false;
        Art(scene,"Ending Title",art.title,215,810,850,135);
        // Ending 4's panel has a narrower visible interior than its sprite rect.
        float buttonHeight = ending == 4 ? 68f : 82f;
        Button home = MakeButton(scene,"Title",art.home,1245,ending == 4 ? 825 : 792,() => Leave(false),buttonHeight);
        MakeButton(scene,"Retry",art.retry,1245,ending == 4 ? 915 : 892,() => Leave(true),buttonHeight);
        if (stamp != null) UIPresentation.Stamp(stamp.gameObject);
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(home.gameObject);
    }
    private Button MakeButton(Transform parent,string name,Sprite sprite,float x,float y,UnityEngine.Events.UnityAction clicked,float height = 82f)
    {
        Image image = Art(parent,name,sprite,x,y,380,height); image.raycastTarget = true;
        image.preserveAspect = false;
        Button button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors; colors.highlightedColor = new Color(1f,0.94f,0.75f); colors.pressedColor = new Color(0.7f,0.8f,1f); button.colors = colors;
        image.gameObject.AddComponent<AudioUIFeedback>(); button.onClick.AddListener(clicked); return button;
    }
    private void OnDestroy() { if (pixelMaterial != null) Destroy(pixelMaterial); }
    private void Leave(bool retry)
    {
        if (leaving || SettingsMenu.BlocksGameplay) return;
        leaving = true; GameSaveStore.NewGame(retry ? playerName : null);
        finished?.Invoke(); finished = null;
        if (retry)
        {
            Destroy(gameObject);
            // Replay starts a fresh run with the same player name and the new opening video.
            OpeningVideo.Play(() => SceneManager.LoadScene("Story_S"), textFont);
        }
        else SceneManager.LoadScene("Start_S1");
    }
}
