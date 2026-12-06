using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class FinalResultsView
{
    private static RectTransform Place(Transform parent, string name, float x, float y, float width, float height)
    {
        Transform existing = parent.Find(name);
        RectTransform rect = existing != null ? (RectTransform)existing : new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        if (existing == null) rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x + width * 0.5f - 500f, 320f - y - height * 0.5f);
        return rect;
    }

    private static Image Picture(Transform parent, string name, Sprite sprite, float x, float y, float w, float h, bool aspect = false, bool fillCenter = true)
    {
        RectTransform rect = Place(parent, name, x, y, w, h);
        Image image = rect.GetComponent<Image>();
        if (image == null) image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        image.color = Color.white;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.pixelsPerUnitMultiplier = 1.5f;
        image.fillCenter = fillCenter;
        image.preserveAspect = aspect;
        return image;
    }

    private static TMP_Text Label(Transform parent, string name, string value, TMP_FontAsset font, float x, float y, float w, float h, float size, Color color)
    {
        RectTransform rect = Place(parent, name, x, y, w, h);
        TMP_Text text = rect.GetComponent<TMP_Text>();
        if (text == null) text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = value;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Midline;
        text.color = color;
        text.raycastTarget = false;
        text.enableAutoSizing = true;
        text.fontSize = size;
        text.fontSizeMin = size * 0.85f;
        text.fontSizeMax = size;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    public static void Show(GameObject panel, TMP_Text original, Grade grade, int hearts, MiniGameSceneFlow context, int episode, GameUISkin skin,
        int[] finalPoints = null, Grade[] finalGrades = null, int finalAffinity = 0)
    {
        if (skin == null) return;
        ResultsSpriteSet art = skin.resultsParts;
        if (art == null) return;
        RectTransform rect = (RectTransform)panel.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(1500f, 960f);
        Image oldBackground = panel.GetComponent<Image>();
        if (oldBackground != null) { oldBackground.sprite = null; oldBackground.color = Color.clear; }
        Transform existing = panel.transform.Find("Result Layout");
        RectTransform layout = existing != null ? (RectTransform)existing : new GameObject("Result Layout", typeof(RectTransform)).GetComponent<RectTransform>();
        if (existing == null) layout.SetParent(panel.transform, false);
        layout.anchorMin = layout.anchorMax = new Vector2(0.5f,0.5f);
        layout.anchoredPosition = Vector2.zero;
        layout.sizeDelta = new Vector2(1000f,640f);
        layout.localScale = Vector3.one * 1.5f;
        TMP_FontAsset font = original != null ? original.font : TMP_Settings.defaultFontAsset;
        bool final = finalPoints != null;
        int affinity = final ? finalAffinity : context != null ? context.professorAffinity : 0;
        int earned = StoryRules.PointsForHearts(hearts, episode);
        int total = (context != null ? context.scoreBefore : 0) + earned;
        if (final)
        {
            total = 0;
            for (int i = 0; i < finalPoints.Length; i++) total += finalPoints[i];
        }
        int completed = Mathf.Clamp(episode + 1,1,4);
        int maximum = episode == 2 ? StoryRules.MemoryFullHearts : episode == 3 ? StoryRules.TypingFullHearts : StoryRules.FullHearts;
        float average = (float)total / completed;
        string combined = average >= 81f ? "A" : average >= 50f ? "B" : "F";
        GameAudio.Result(final ? (combined == "A" ? Grade.A : combined == "B" ? Grade.B : Grade.F) : grade, final);
        bool failed = !final && hearts <= 0 && (episode == 1 || episode == 3);
        int attainment = failed ? 0 : Mathf.Clamp(Mathf.RoundToInt(total / 220f * 100f),0,100);
        Color navy = new Color32(9,20,68,255);
        string[] titles = {"출석", "조별과제", "기말고사", "졸업논문"};

        Picture(layout,"Body Fill",null,12,60,976,564).color = new Color32(247,252,255,255);
        Picture(layout,"Outer Frame",art.frame,0,0,1000,640,false,false);
        Picture(layout,"Title Bar",art.header,0,0,1000,80);
        Label(layout,"Result Header",final ? "최종 성적표" : titles[Mathf.Clamp(episode,0,3)]+" 결과",font,45,10,final ? 590 : 760,50,26,Color.white);
        Picture(layout,"Left Group",art.leftPanel,25,90,630,370,false,false);
        Picture(layout,"Right Group",art.rightPanel,675,90,300,370);
        float[] rowY={119f,226f,333f};
        Sprite[] icons={art.professor,art.gradeIcon,final ? art.gradeIcon : art.heart};
        string[] captions={"교수님 호감도",final ? "종합 등급" : "이번 등급",final ? "누적 점수" : "체력"};
        string[] values={affinity+" / 2",final ? combined : grade.ToString(),final ? total+" / 400" : hearts+" / "+maximum};
        for(int i=0;i<3;i++)
        {
            float y=rowY[i];
            Picture(layout,"Row "+i,art.row,48,y,585,95);
            Picture(layout,"Row Icon "+i,icons[i],68,y+11,100,73,true);
            Picture(layout,"Row Divider "+i,art.divider,184,y+16,4,64);
            Label(layout,"Row Name "+i,captions[i],font,200,y+8,210,80,31,navy);
            Picture(layout,"Value Box "+i,i==1?art.goldValue:art.blueValue,425,y+18,190,59);
            Label(layout,"Row Value "+i,values[i],font,430,y+20,180,55,36,navy);
        }
        Picture(layout,"Progress Caption Box",art.caption,692,105,266,58);
        Label(layout,"Progress Caption","졸업 기준 달성률",font,696,109,258,50,24,navy);
        Picture(layout,"Ring Track",art.ring,723,176,204,204,true).color=new Color32(190,205,225,160);
        Image ring=Picture(layout,"Graduation Ring",art.ring,723,176,204,204,true);
        ring.type=Image.Type.Filled;ring.fillMethod=Image.FillMethod.Radial360;ring.fillOrigin=2;ring.fillClockwise=true;ring.fillAmount=attainment/100f;
        Picture(layout,"Ring Accent Left",art.sparkLeft,702,187,40,50,true);
        Picture(layout,"Ring Accent Right",art.sparkRight,908,187,40,50,true);
        TMP_Text percent = Label(layout,"Graduation Percent",attainment+"%",font,766,240,118,76,36,navy);
        percent.fontSizeMin = 24f;
        percent.margin = new Vector4(3f, 0f, 3f, 0f);
        Picture(layout,"Footer Frame",art.footer,25,480,950,140);
        Picture(layout,"Calendar",art.calendar,51,508,91,91,true);
        Picture(layout,"Footer Divider",art.divider,158,499,4,100);
        Label(layout,"Episode Caption","에피소드 진행도",font,178,490,220,58,27,navy);
        Picture(layout,"Episode Value Box",art.blueValue,410,497,190,50);
        Label(layout,"Episode Value","EP "+completed.ToString("00")+" / 04",font,415,499,180,46,30,navy);
        Picture(layout,"Remaining Divider",art.divider,634,497,4,56);
        Label(layout,"Remaining Caption",failed?"진행 상태":"남은 과제",font,657,493,146,55,26,navy);
        Picture(layout,"Remaining Box",art.goldValue,820,497,130,50);
        Label(layout,"Remaining",failed?"재도전":(4-completed)+"개",font,824,499,122,46,30,navy);
        Picture(layout,"Episode Track",art.progress,178,562,774,28);
        Image fill=Picture(layout,"Episode Fill",null,184,568,762f*completed/4f,16);
        fill.color=new Color32(0,177,244,255);
        if (final)
        {
            Label(layout,"Episode Caption","최종 성적",font,178,490,220,58,27,navy);
            Label(layout,"Episode Value","400점 만점",font,415,499,180,46,27,navy);
            Label(layout,"Remaining Caption","최종 판정",font,657,493,146,55,26,navy);
            int ending = StoryRules.FinalEnding(total, affinity);
            if (finalGrades != null && finalGrades.Length > 3 && finalGrades[3] == Grade.F) ending = 2;
            Label(layout,"Remaining",ending == 2 ? "재수강" : ending == 3 ? "대학원" : "졸업",font,824,499,122,46,27,navy);
            layout.Find("Episode Track").gameObject.SetActive(false);
            layout.Find("Episode Fill").gameObject.SetActive(false);
            for (int i = 0; i < 4; i++)
            {
                string value = i < finalPoints.Length && finalGrades != null && i < finalGrades.Length
                    ? "EP"+(i+1)+"  "+finalGrades[i]+" · "+finalPoints[i]+"점" : "EP"+(i+1)+"  미완료";
                Label(layout,"Episode Score "+i,value,font,178+i*195,557,190,44,21,navy);
            }
        }
        Picture(layout,"Continue Box",art.blueValue,698,396,254,45);
        Label(layout,"Continue Hint",final ? "SPACE · 엔딩으로" : context != null && context.IsPractice ? "SPACE · 연습 목록" : "SPACE · 계속하기",font,706,400,238,37,21,navy);
        if (!final && grade == Grade.F && context != null && !context.IsPractice)
        {
            Picture(layout,"Retry Backing",art.rightPanel,998,190,130,190);
            Label(layout,"Retry Title","재도전 기회",font,1003,205,120,32,18,navy);
            TMP_Text remaining = Label(layout,"Retry Remaining",context.retriesRemaining+" / 3",font,1003,244,120,42,29,navy);
            Image buttonImage = Picture(layout,"Retry Button",skin.buttonNormal,1004,303,118,62);
            buttonImage.raycastTarget = true;
            Button retryButton = buttonImage.GetComponent<Button>();
            if (retryButton == null) retryButton = buttonImage.gameObject.AddComponent<Button>();
            retryButton.targetGraphic = buttonImage;
            skin.ApplyButton(retryButton);
            retryButton.interactable = context.CanRetry;
            TMP_Text retryCaption = Label(layout,"Retry Button Label",context.CanRetry ? "재도전" : "기회 소진",font,1008,308,110,52,20,Color.white);
            retryButton.onClick.RemoveAllListeners();
            retryButton.onClick.AddListener(() => context.RequestRetry(left =>
            {
                remaining.text = left+" / 3";
                retryButton.interactable = false;
                retryCaption.text = "다시 시작";
                UIPresentation.Pulse(remaining.gameObject, 0.12f);
            }));
        }
        if(original!=null)original.gameObject.SetActive(false);
        UIPresentation.Enter(panel);
        UIPresentation.Stamp(layout.Find("Row Value 1").gameObject);
        UIPresentation.Prompt(layout.Find("Continue Box").gameObject);
        UIPresentation.Prompt(layout.Find("Continue Hint").gameObject);
    }
}
