using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GameUISkin : ScriptableObject
{
    public ResultsSpriteSet resultsParts;
    public Sprite settingsPanel;
    public Sprite sliderHandle;
    public Sprite buttonNormal;
    public Sprite titlePracticeButton;
    public Sprite titlePracticeHighlighted;
    public Sprite collectionLockedCard, collectionUnlockedCard, collectionNumberTab;
    public Sprite collectionLock, collectionBadge, collectionHeader;
    public Sprite buttonHighlighted;
    public Sprite buttonPressed;
    public Sprite buttonDisabled;
    public Sprite dialoguePanel;
    public Sprite dialogueNamePanel;
    public Sprite phonePanel;
    public Sprite laptopPanel;
    public Sprite laptopNotification;
    public Sprite laptopFailureNotification;
    public Sprite laptopNotificationBottom, laptopNotificationLeft, laptopNotificationRight, laptopConfirmButton;
    public Sprite phoneIncomingBubble;
    public Sprite phoneOutgoingBubble;
    public Sprite choiceButton;

    public void ApplyDialogue(DialogueManager manager)
    {
        Image image = manager.dialoguePanel.GetComponent<Image>();
        if (image != null)
            ApplyImage(image, dialoguePanel, 1.25f);

        if (manager.choiceButtons != null)
        {
            for (int i = 0; i < manager.choiceButtons.Length; i++)
            {
                GameObject choice = manager.choiceButtons[i];
                Button button = choice != null ? choice.GetComponent<Button>() : null;
                if (button == null) continue;
                ApplyButton(button);
                button.GetComponent<AudioUIFeedback>().clickSound = "choice_select";
                ApplyImage(button.targetGraphic as Image, choiceButton, 1.5f);
                RectTransform rect = choice.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, 112f);
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 300f - i * 145f);
            }
        }

        if (manager.namePanel == null)
        {
            manager.namePanel = new GameObject("Speaker Name Panel", typeof(RectTransform), typeof(Image));
            manager.namePanel.transform.SetParent(manager.dialoguePanel.transform, false);
        }
        RectTransform nameRect = (RectTransform)manager.namePanel.transform;
        nameRect.anchorMin = nameRect.anchorMax = new Vector2(0f, 1f);
        nameRect.pivot = new Vector2(0f, 0.5f);
        nameRect.anchoredPosition = new Vector2(68f, -2f);
        nameRect.sizeDelta = new Vector2(240f, 82f);
        Image nameImage = manager.namePanel.GetComponent<Image>();
        ApplyImage(nameImage, dialogueNamePanel != null ? dialogueNamePanel : buttonNormal, 1.5f);
        if (nameImage != null) nameImage.raycastTarget = false;
        RectTransform nameTextRect = manager.nameText.rectTransform;
        nameTextRect.SetParent(nameRect, false);
        nameTextRect.anchorMin = Vector2.zero;
        nameTextRect.anchorMax = Vector2.one;
        nameTextRect.offsetMin = new Vector2(38f, 10f);
        nameTextRect.offsetMax = new Vector2(-38f, -10f);
        manager.nameText.alignment = TextAlignmentOptions.Center;
        manager.nameText.richText = false;
        manager.nameText.textWrappingMode = TextWrappingModes.NoWrap;
        manager.nameText.fontSize = 32f;
        manager.nameText.enableAutoSizing = true;
        manager.nameText.fontSizeMin = 24f;
        manager.nameText.fontSizeMax = 32f;
        manager.dialogueText.rectTransform.anchoredPosition = new Vector2(0f, -5f);
        manager.dialogueText.rectTransform.sizeDelta = new Vector2(1440f, 240f);
    }

    private static void ApplyImage(Image image, Sprite sprite, float borderScale)
    {
        if (image == null || sprite == null) return;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = borderScale;
        image.color = Color.white;
    }

    public void ApplyPanel(Image image)
    {
        ApplyImage(image, settingsPanel, 2f);
    }

    public void ApplyButton(Button button)
    {
        if (button.GetComponent<AudioUIFeedback>() == null) button.gameObject.AddComponent<AudioUIFeedback>();
        Image image = button.targetGraphic as Image;
        if (image == null)
            return;

        image.sprite = buttonNormal;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1.5f;
        image.color = Color.white;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = buttonHighlighted,
            selectedSprite = buttonHighlighted,
            pressedSprite = buttonPressed,
            disabledSprite = buttonDisabled
        };
        ColorBlock colors = button.colors;
        colors.normalColor = colors.highlightedColor = colors.selectedColor =
            colors.pressedColor = colors.disabledColor = Color.white;
        colors.colorMultiplier = 1f;
        button.colors = colors;
        foreach (TMP_Text label in button.GetComponentsInChildren<TMP_Text>(true))
            label.color = Color.white;
    }
}
