using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LaptopStoryView : MonoBehaviour
{
    private GameObject popup;
    private Image notification;
    private Sprite success, failure;
    private GameObject confirmButton;
    private Material artworkMaterial;
    public static bool Matches(DialogueLine line)
    {
        string bg = (line.background ?? "").Normalize(NormalizationForm.FormC).ToLowerInvariant();
        return bg.Contains("/s13 ") && bg.Contains("노트북 화면");
    }
    private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); return r;
    }
    private static Image Picture(RectTransform r, Sprite sprite, Color color)
    { var image = r.gameObject.AddComponent<Image>(); image.sprite = sprite; image.color = color; image.raycastTarget = false; return image; }
    private static TMP_Text Label(Transform parent, TMP_FontAsset font, string text, float x, float y, float w, float h, float size, Color color)
    {
        var label = Rect(parent, "Label", x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font; label.text = text; label.fontSize = size; label.color = color;
        label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
        label.enableAutoSizing = true; label.fontSizeMin = size - 4; label.fontSizeMax = size;
        label.richText = false; return label;
    }
    public static LaptopStoryView Create(Transform parent, GameUISkin skin, TMP_FontAsset font)
    {
        var root = new GameObject("Story Laptop Submission", typeof(RectTransform)); root.transform.SetParent(parent,false);
        var r = (RectTransform)root.transform; r.anchorMin = r.anchorMax = r.pivot = Vector2.one * 0.5f;
        r.sizeDelta = new Vector2(962,722); r.localScale = Vector3.one * 1.35f;
        var view = root.AddComponent<LaptopStoryView>();
        Shader shader = Resources.Load<Shader>("LaptopUI");
        if (shader != null) view.artworkMaterial = new Material(shader);
        Picture(r,skin.laptopPanel,Color.white).material = view.artworkMaterial;
        var alert = Rect(r,"Submission Popup",481,290,1291,848);
        alert.pivot = Vector2.one * 0.5f; alert.localScale = Vector3.one * 0.40f;
        view.success = skin.laptopNotification;
        view.failure = skin.laptopFailureNotification;
        view.notification = Picture(Rect(alert,"Notification Art",0,0,1291,650),view.success,Color.white);
        Picture(Rect(alert,"Window Interior",18,650,1254,153),null,new Color32(255,255,255,255));
        Picture(Rect(alert,"Frame Left",0,650,18,153),skin.laptopNotificationLeft,Color.white);
        Picture(Rect(alert,"Frame Right",1272,650,19,153),skin.laptopNotificationRight,Color.white);
        Picture(Rect(alert,"Frame Bottom",0,803,1291,45),skin.laptopNotificationBottom,Color.white);
        view.confirmButton = Rect(alert,"Confirm Button",427,653,435,142).gameObject;
        Picture((RectTransform)view.confirmButton.transform,skin.laptopConfirmButton,Color.white);
        view.popup = alert.gameObject; root.SetActive(false); return view;
    }
    public void Show(bool late)
    {
        gameObject.SetActive(true); notification.sprite = late && failure != null ? failure : success;
        UIPresentation.Enter(popup);
        UIPresentation.Prompt(confirmButton);
    }
    private void OnDestroy() { if (artworkMaterial != null) Destroy(artworkMaterial); }
    public void Hide() => gameObject.SetActive(false);
}
