using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GameUISkin : ScriptableObject
{
    public ResultsSpriteSet resultsParts;
    public Sprite settingsPanel;
    public Sprite sliderHandle;
    public Sprite buttonNormal;
    public Sprite buttonHighlighted;
    public Sprite buttonPressed;
    public Sprite buttonDisabled;
    public Sprite dialoguePanel;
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
                ApplyImage(button.targetGraphic as Image, choiceButton, 1.5f);
                RectTransform rect = choice.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, 112f);
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 300f - i * 145f);
            }
        }

        manager.nameText.rectTransform.anchoredPosition = new Vector2(-635f, 145f);
        manager.nameText.rectTransform.sizeDelta = new Vector2(330f, 50f);
        manager.dialogueText.rectTransform.anchoredPosition = new Vector2(0f, -28f);
        manager.dialogueText.rectTransform.sizeDelta = new Vector2(1440f, 200f);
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
