using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LaptopStoryView : MonoBehaviour
{
    private GameObject popup, warning;
    private TMP_Text title;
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
        var alert = Rect(r,"Submission Popup",481,290,962,641);
        alert.pivot = Vector2.one * 0.5f; alert.localScale = Vector3.one * 0.48f;
        // Back the transparent notification interior with white so the baked caption is readable.
        Picture(Rect(alert,"Window Paper",86,140,790,435),null,new Color32(248,250,255,255));
        Picture(Rect(alert,"Notification Art",0,0,962,641),skin.laptopNotification,Color.white).material = view.artworkMaterial;
        view.title = Label(alert,font,"과제 제출",110,78,550,54,30,new Color32(25,37,60,255));
        view.warning = Rect(alert,"Late Submission",112,149,730,304).gameObject;
        Picture((RectTransform)view.warning.transform,null,new Color32(248,250,255,255));
        Label(view.warning.transform,font,"!",0,0,730,140,106,new Color32(205,67,64,255));
        Label(view.warning.transform,font,"제출 기한이 지났습니다.",20,160,690,100,42,new Color32(161,45,46,255));
        Label(r,font,"SPACE · 확인",310,624,342,38,21,new Color32(29,37,55,255));
        view.popup = alert.gameObject; root.SetActive(false); return view;
    }
    public void Show(bool late)
    {
        gameObject.SetActive(true); warning.SetActive(late); title.text = late ? "제출 오류" : "과제 제출";
        UIPresentation.Enter(popup);
    }
    private void OnDestroy() { if (artworkMaterial != null) Destroy(artworkMaterial); }
    public void Hide() => gameObject.SetActive(false);
}
