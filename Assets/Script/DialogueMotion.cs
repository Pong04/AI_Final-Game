using System.Collections;
using UnityEngine;

public enum DialogueMotionStyle { None, Vibration, Running, Shock }

// Shake the panel only; portraits are siblings so they remain steady.
public class DialogueMotion : MonoBehaviour
{
    private RectTransform rect;
    private Vector2 restPosition;
    private bool initialized;
    private Coroutine motion;

    public void Play(DialogueMotionStyle style)
    {
        Stop();
        if (style == DialogueMotionStyle.None) return;
        if (!initialized)
        {
            rect = GetComponent<RectTransform>();
            if (rect == null) return;
            restPosition = rect.anchoredPosition;
            initialized = true;
        }
        motion = StartCoroutine(Animate(style));
    }

    public void Stop()
    {
        if (motion != null) StopCoroutine(motion);
        motion = null;
        if (initialized && rect != null) rect.anchoredPosition = restPosition;
    }

    private IEnumerator Animate(DialogueMotionStyle style)
    {
        float duration = style == DialogueMotionStyle.Shock ? 0.55f : 1.6f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (!SettingsMenu.BlocksGameplay)
            {
                elapsed += Time.deltaTime;
                float fade = Mathf.Clamp01((duration - elapsed) / (duration * 0.3f));
                Vector2 offset;
                if (style == DialogueMotionStyle.Running)
                    offset = new Vector2(Mathf.Sin(elapsed * 20f) * 5f,
                        Mathf.Sin(elapsed * 40f) * 7f);
                else if (style == DialogueMotionStyle.Vibration)
                    offset = new Vector2(Mathf.Sin(elapsed * 105f) * 5f,
                        Mathf.Sin(elapsed * 83f) * 2f);
                else
                    offset = new Vector2(Mathf.Sin(elapsed * 85f) * 12f,
                        Mathf.Sin(elapsed * 69f) * 6f) * Mathf.Clamp01(1f - elapsed / duration);
                rect.anchoredPosition = restPosition + offset * fade;
            }
            yield return null;
        }
        rect.anchoredPosition = restPosition;
        motion = null;
    }

    private void OnDisable() => Stop();
}

public static class StoryPresentation
{
    public static void ResolveFinalArtwork(DialogueLine line, out string actor, out string item)
    {
        actor = line.portrait;
        item = line.illustration;
        string text = line.dialogue ?? "";
        if (line.speaker == "학사관리처 직원")
        {
            actor = "Final/Staff";
            if (item == "S05/3-1") item = "Final/Phone";
        }
        switch (text)
        {
            case "출석, 팀플, 시험, 논문… 할 수 있는 건 다 했어. 이제 결과만 남았다.": actor = "Final/Serious"; break;
            case "…진짜요? 진짜로요?!": actor = "Final/Happy"; break;
            case "무사히… 졸업했다!!!": actor = "Final/CapLaugh"; item = "Final/Hat"; break;
            case "네가 한 말이잖아.": actor = "Final/Graduate"; break;
            case "한 학기만… 더…": actor = "Final/Crying"; item = "Final/Rejected"; break;
            case "(주먹을 불끈 쥐며) …다음 학기엔, 진짜로 무사히 졸업한다!!!": actor = "Final/Fist"; break;
            case "잘 버텼네, OO. 혹시 대학원 생각 있으면 연락하게. 자네 같은 학생이 필요하거든.": actor = "Final/Professor"; item = "Final/Bouquet"; break;
            case "네…? 대, 대학원이요…?": actor = "Final/Surprised"; break;
            case "아, 아직 간다고는 안 했어!!": actor = "Final/Surprised"; break;
            case "제, 제적이요…? 졸업이 아니라… 제적…?": actor = "Final/Shocked"; break;
            case "(멍하니) 조별과제 하나 때문에… 4년이…": actor = "Final/Back"; break;
        }
        if (text.Contains("{report}")) item = "Final/Report";
        if (text.StartsWith("졸업식 날.")) item = "Final/Hat";
        if (text.StartsWith("1년 후 / 연구실")) { actor = "Final/Sleep"; item = null; }
        if (text.StartsWith("(전화) OO 학생,")) item = "Final/Phone";
    }

    public static bool IsFullBody(string id) => id == "S04/1" || id == "S03/5" || id == "S08/1";

    // Explicit cues: ordinary exclamation marks and quiet dialogue do not shake.
    public static DialogueMotionStyle MotionFor(DialogueLine line)
    {
        if (line == null) return DialogueMotionStyle.None;
        if (line.portrait == "S03/5" || line.illustration == "S03/5")
            return DialogueMotionStyle.Running;
        switch (line.dialogue)
        {
            case "삐비빅- 삐비빅-":
            case "지이잉- 핸드폰 진동. 화면에 ‘지훈’이 뜬다.":
            case "띠링- 메일 알림 ‘[졸업논문] 최종 상담 일정 안내 – 금요일 오후 2시, 교수 연구실’":
                return DialogueMotionStyle.Vibration;
            case "헉헉… 어찌저찌 정문까진 왔는데 인문대까지 왜 이렇게 먼 거야…":
            case "네! 최대한 빨리 가겠습니다!":
                return DialogueMotionStyle.Running;
            case "지금 몇 시야?!?!":
            case "망했다아아아!!!":
            case "어제 출석 조심하라고 그렇게 들었는데!!!":
            case "일단 학교부터 가야 해!!!":
            case "아직! 근데 복도에서 목소리 들려. 3분 안에 와라!":
            case "으아아 알았어!!":
            case "1분… 딱 1분 늦었는데…!":
            case "제, 제적이요…? 졸업이 아니라… 제적…?":
                return DialogueMotionStyle.Shock;
            default:
                return DialogueMotionStyle.None;
        }
    }
}
