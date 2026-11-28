using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
[DisallowMultipleComponent]
public class AudioUIFeedback : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    public string clickSound = "ui_click";
    private Button button;
    private void Awake() { button = GetComponent<Button>(); button.onClick.AddListener(Clicked); }
    private void Clicked() => GameAudio.Cue(clickSound,0.5f,true);
    public void OnPointerEnter(PointerEventData data) { if (button.IsInteractable()) GameAudio.Cue("ui_hover",0.25f,true); }
    public void OnSelect(BaseEventData data) { if (button.IsInteractable()) GameAudio.Cue("ui_hover",0.25f,true); }
    private void OnDestroy() { if (button != null) button.onClick.RemoveListener(Clicked); }
}
