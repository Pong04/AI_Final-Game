using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PhoneStoryView : MonoBehaviour
{
    public struct Message
    {
        public string sender, text;
        public bool outgoing, system;
        public Message(string sender, string text, bool outgoing, bool system = false)
        { this.sender = sender; this.text = text; this.outgoing = outgoing; this.system = system; }
    }

    private RectTransform frame, viewport, content;
    private ScrollRect scroll;
    private TMP_Text heading;
    private TMP_FontAsset font;
    private Sprite incomingBubble, outgoingBubble;
    private readonly List<GameObject> rows = new List<GameObject>();
    private float contentHeight;
    private bool centeredMail;
    private string currentConversation;
    private readonly List<Message> displayedMessages = new List<Message>(8);
    private static readonly Color Ink = new Color32(29, 37, 55, 255);

    public static string ConversationFor(DialogueLine line)
    {
        string background = (line.background ?? "").Normalize(NormalizationForm.FormC).ToLowerInvariant();
        if (!background.Contains("핸드폰 화면")) return null;
        if (background.Contains("/s20 ")) return "mail20";
        if (background.Contains("/s09 "))
            return (line.dialogue ?? "").Contains("카톡으로 파일") ? "file09" : "chat09";
        if (background.Contains("/s11 ")) return "chat11";
        if (background.Contains("/s13 ")) return "chat13";
        return null;
    }

    public static PhoneStoryView Create(Transform parent, Sprite phone, TMP_FontAsset font)
    {
        var root = new GameObject("Story Phone Conversation", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        PhoneStoryView view = root.AddComponent<PhoneStoryView>();
        view.Build(phone, font);
        return view;
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private TMP_Text Text(Transform parent, string value, float x, float y, float width, float height, float size, Color color)
    {
        TMP_Text label = Rect(parent, "Text", x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = value;
        label.fontSize = size;
        label.color = color;
        label.richText = false;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.TopLeft;
        label.textWrappingMode = TextWrappingModes.Normal;
        return label;
    }

    private void Build(Sprite phone, TMP_FontAsset textFont)
    {
        font = textFont;
        GameUISkin skin = Resources.Load<GameUISkin>("GameUISkin");
        if (skin != null) { incomingBubble = skin.phoneIncomingBubble; outgoingBubble = skin.phoneOutgoingBubble; }
        frame = (RectTransform)transform;
        frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
        frame.pivot = new Vector2(0.5f, 0.5f);
        frame.anchoredPosition = Vector2.zero;
        frame.sizeDelta = new Vector2(704f, 1330f);
        frame.localScale = Vector3.one * 0.74f;
        Image image = gameObject.AddComponent<Image>();
        image.sprite = phone;
        image.preserveAspect = true;
        image.raycastTarget = false;
        heading = Text(frame, "조별과제 단톡방", 135, 192, 260, 64, 29, Ink);
        heading.alignment = TextAlignmentOptions.MidlineLeft;
        heading.fontStyle = FontStyles.Bold;
        heading.enableAutoSizing = true;
        heading.fontSizeMin = 23;
        heading.fontSizeMax = 29;
        viewport = Rect(frame, "Message Viewport", 62, 280, 574, 806);
        viewport.gameObject.AddComponent<RectMask2D>();
        Image touchArea = viewport.gameObject.AddComponent<Image>();
        touchArea.color = Color.clear;
        content = Rect(viewport, "Messages", 0, 0, 574, 806);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.sizeDelta = new Vector2(0, 806);
        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30;
        TMP_Text hint = Text(frame, "SPACE · 다음 메시지", 145, 1121, 388, 64, 25, Ink);
        hint.alignment = TextAlignmentOptions.Midline;
        hint.textWrappingMode = TextWrappingModes.NoWrap;
    }

    public void Show(string conversation, List<Message> messages)
    {
        bool wasHidden = !gameObject.activeSelf;
        gameObject.SetActive(true);
        bool append = currentConversation == conversation && messages.Count >= displayedMessages.Count;
        if (append)
            for (int i = 0; i < displayedMessages.Count; i++)
            {
                Message previous = displayedMessages[i], next = messages[i];
                if (previous.sender != next.sender || previous.text != next.text ||
                    previous.outgoing != next.outgoing || previous.system != next.system) { append = false; break; }
            }
        if (!append)
        {
            foreach (GameObject row in rows) { row.SetActive(false); Destroy(row); }
            rows.Clear(); displayedMessages.Clear();
            contentHeight = 18;
            content.anchoredPosition = Vector2.zero;
        }
        currentConversation = conversation;
        heading.text = conversation == "mail20" ? "교수님 메일" : conversation == "file09" ? "지훈" : "조별과제 단톡방";
        centeredMail = conversation == "mail20";
        GameObject newest = null;
        for (int i = displayedMessages.Count; i < messages.Count; i++)
        {
            newest = AddMessage(messages[i]);
            displayedMessages.Add(messages[i]);
        }
        content.sizeDelta = new Vector2(0f, Mathf.Max(806f, contentHeight + 18f));
        Canvas.ForceUpdateCanvases();
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 0f;
        if (wasHidden) UIPresentation.Enter(gameObject);
        if (newest != null) UIPresentation.Enter(newest);
    }

    private GameObject AddMessage(Message message)
    {
        if (message.system)
        {
            TMP_Text note = Text(content, message.text, 18, contentHeight, 538, 40, 24, new Color32(112, 118, 125, 255));
            float h = note.GetPreferredValues(message.text, 538f, Mathf.Infinity).y + 12f;
            note.rectTransform.sizeDelta = new Vector2(538, h);
            note.alignment = TextAlignmentOptions.Center;
            rows.Add(note.gameObject);
            contentHeight += h + 20;
            return note.gameObject;
        }
        float textWidth = Mathf.Min(420f, Mathf.Max(130f, font != null ?
            Measure(message.text, 420f).x : 420f));
        if (centeredMail) textWidth = 420f;
        Vector2 preferred = Measure(message.text, textWidth);
        float bubbleWidth = textWidth + 56;
        float bubbleHeight = Mathf.Max(64f, preferred.y + 48);
        float x = centeredMail ? (574f - bubbleWidth) * 0.5f : message.outgoing ? 556f - bubbleWidth : 18f;
        var row = Rect(content, "Message Row", 0, contentHeight, 574, bubbleHeight + 42);
        rows.Add(row.gameObject);
        TMP_Text sender = Text(row, message.sender, x, 0, bubbleWidth, 34, 23, new Color32(94, 100, 110, 255));
        if (centeredMail) sender.alignment = TextAlignmentOptions.Center;
        else if (message.outgoing) sender.alignment = TextAlignmentOptions.TopRight;
        RectTransform bubble = Rect(row, "Message Bubble", x, 36, bubbleWidth, bubbleHeight);
        Image image = bubble.gameObject.AddComponent<Image>();
        image.color = message.outgoing ? new Color32(255, 226, 72, 255) : new Color32(235, 240, 245, 255);
        image.sprite = message.outgoing ? outgoingBubble : incomingBubble;
        if (image.sprite != null)
        {
            image.color = Color.white;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2f;
        }
        image.raycastTarget = false;
        TMP_Text body = Text(bubble, message.text, 28, 24, textWidth, bubbleHeight - 44, 27, Ink);
        if (centeredMail) body.alignment = TextAlignmentOptions.Center;
        contentHeight += bubbleHeight + 60;
        return row.gameObject;
    }

    private Vector2 Measure(string value, float width)
    {
        // Reuse an existing TMP label's font metrics without adding layout components per message.
        float previousSize = heading.fontSize;
        bool previousAuto = heading.enableAutoSizing;
        heading.enableAutoSizing = false;
        heading.fontSize = 27f;
        Vector2 result = heading.GetPreferredValues(value, width, Mathf.Infinity);
        heading.fontSize = previousSize;
        heading.enableAutoSizing = previousAuto;
        return result;
    }

    public void Hide() => gameObject.SetActive(false);
}
