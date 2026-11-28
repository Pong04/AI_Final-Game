using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class MiniGameSceneFlow : MonoBehaviour
{
    public string nextSceneName;
    public int episodeIndex;
    public int professorAffinity;
    public int scoreBefore;

    public Action<int> ReturnToStory { get; set; }

    private bool isMoving;
    private bool waitingForContinue;
    private int resultHearts;
    private float presentationElapsed;

    public void OnGameFinished(int hearts)
    {
        if (isMoving || (ReturnToStory == null && string.IsNullOrWhiteSpace(nextSceneName)))
            return;

        isMoving = true;
        resultHearts = hearts;
        presentationElapsed = 0f;
        waitingForContinue = true;
    }

    private void Update()
    {
        if (!waitingForContinue || SettingsMenu.BlocksGameplay) return;
        // Let the stamp land, and ignore the Space press that finished the game.
        presentationElapsed += Time.unscaledDeltaTime;
        if (presentationElapsed < 0.65f) return;
#if ENABLE_INPUT_SYSTEM
        bool pressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
        bool pressed = Input.GetKeyDown(KeyCode.Space);
#endif
        if (!pressed) return;
        GameAudio.Cue("ui_confirm",0.45f,true);
        waitingForContinue = false;

        if (ReturnToStory != null)
            ReturnToStory(resultHearts);
        else
            SceneManager.LoadScene(nextSceneName);
    }
}
