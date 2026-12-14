using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// G9c: the story's on-screen moments, all in one style, all over the live game (nothing here pauses it):
///   TitleDrop   a mission starting: thin letterbox bars slide in, a small chapter line and who's asking, then the
///               mission's name in big spaced letters; it holds, then everything slides away (about 3.5 s)
///   Banner      MISSION PASSED / MISSION FAILED: a band across the middle, the words slam in (a little overshoot), a line
///               under it (the money counting up, the medal and time; or why it failed), then it fades
///   Letterbox   the bars on their own
///   Choose      G9d: a choice in the scene: the bars, the HUD away, the game slowed right down (not frozen), who's
///               talking and the question, the options stacked at the bottom, a timer that picks the safe one
///   Caption     G9d: words over the live scene (a story beat, "TO BE CONTINUED"): the bars, the HUD away, a soft
///               darkening, a title and a few lines; on until hidden
///   Chapter     G9d: a chapter title: the HUD away, a drone shot over where the story goes next, CHAPTER 4, OPERATOR,
///               a one-line hook, then back to James (about 6.5 s)
///   Black       G9d: the screen to black and back (under the captions)
/// Its canvas is kept when the HUD's hidden (LundunHudSwitch.Keep) and sits just above the mission UI.
public class LundunCinema : MonoBehaviour
{
    static LundunCinema instance;
    static readonly Color Orange = new Color(1f, 0.6f, 0.16f);

    RectTransform root, barTop, barBottom, dropBox, band, choiceBox, captionBox;
    Image blackImg, shade, timerFill;
    TextMeshProUGUI choiceWho, choiceQ, capTitle, capBody, capTap;
    readonly object hudOwner = new object();
    int hudHolds;
    TextMeshProUGUI dropChapter, dropGiver, dropTitle, bandTitle, bandLine, bandSub;
    CanvasGroup dropGroup, bandGroup;
    float bars, barsWant;
    Coroutine dropping, banning;

    static LundunCinema I
    {
        get
        {
            if (instance == null) instance = new GameObject("LundunCinema").AddComponent<LundunCinema>();
            return instance;
        }
    }

    void Awake() { instance = this; Build(); }

    // ------------------------------------------------------------------ G9d: the HUD and the controls, shared by the moments
    bool weLocked;
    void HoldScene(bool on)
    {
        if (on)
        {
            if (hudHolds++ > 0) return;
            LundunHudSwitch.Hide(hudOwner);
            VehicleSystem vs = FindAnyObjectByType<VehicleSystem>();
            weLocked = vs != null && !VehicleSystem.Locked;
            if (weLocked) vs.LockControls(true);
        }
        else
        {
            if (hudHolds == 0 || --hudHolds > 0) return;
            LundunHudSwitch.Show(hudOwner);
            if (weLocked) { VehicleSystem vs = FindAnyObjectByType<VehicleSystem>(); if (vs != null) vs.LockControls(false); }
            weLocked = false;
        }
    }
    void OnDestroy() { if (instance == this) instance = null; }

    void Update()
    {
        if (choosing)
        {
            if (timerFill != null && choiceSeconds > 0f) timerFill.fillAmount = Mathf.Clamp01((choiceEnds - Time.unscaledTime) / choiceSeconds);
            if (Time.unscaledTime >= choiceEnds) Pick(choiceFallback);
        }
        // the bars ease in and out (real time: they work in slow motion too)
        bars = Mathf.MoveTowards(bars, barsWant, Time.unscaledDeltaTime * 2.6f);
        float h = 0.095f * Mathf.SmoothStep(0f, 1f, bars);
        barTop.anchorMin = new Vector2(0f, 1f - h); barBottom.anchorMax = new Vector2(1f, h);
        barTop.gameObject.SetActive(h > 0.001f); barBottom.gameObject.SetActive(h > 0.001f);
    }

    // ------------------------------------------------------------------ the API
    public static void Letterbox(bool on) { I.barsWant = on ? 1f : 0f; }

    /// A mission begins: "CHAPTER 2 · RUNNER", "MARCUS" in his colour, then "ESTATE BUSINESS".
    public static void TitleDrop(string chapter, string giver, Color giverColour, string title)
    {
        LundunCinema c = I;
        if (c.dropping != null) c.StopCoroutine(c.dropping);
        c.dropping = c.StartCoroutine(c.Drop(chapter, giver, giverColour, title));
    }

    /// MISSION PASSED (count: the money to count up to, 0 for none) / MISSION FAILED. Gone after 'seconds' unless held
    /// (hold: stays until Hide(), for the fail banner that waits on RETRY / QUIT).
    public static void Banner(string title, Color colour, string line, Color lineColour, string sub, long count, float seconds, bool hold = false)
    {
        LundunCinema c = I;
        if (c.banning != null) c.StopCoroutine(c.banning);
        c.banning = c.StartCoroutine(c.Band(title, colour, line, lineColour, sub, count, seconds, hold));
    }

    public static void HideBanner()
    {
        if (instance == null) return;
        if (instance.banning != null) instance.StopCoroutine(instance.banning);
        instance.banning = instance.StartCoroutine(instance.FadeBand());
    }

    public static bool BannerShowing { get { return instance != null && instance.band.gameObject.activeSelf; } }

    // ------------------------------------------------------------------ G9d: choices
    public class Option
    {
        public string text; public Color colour = new Color(0.1f, 0.14f, 0.26f, 0.95f); public bool enabled = true; public float height = 92f;
        public Option(string t) { text = t; }
    }

    const float ChoiceSlowMo = 0.12f;
    System.Action<int> choicePicked;
    float choiceBefore = 1f, choiceEnds, choiceSeconds;
    int choiceFallback;
    bool choosing;

    /// Asks in the scene. who / question at the top of the panel; seconds: the timer (0: none); fallback: what the
    /// timer picks (an enabled one). picked gets the index once.
    public static void Choose(string who, Color whoColour, string question, System.Collections.Generic.List<Option> options, float seconds, int fallback, System.Action<int> picked)
    {
        LundunCinema c = I;
        c.EndChoiceNow(false);
        c.choosing = true; c.choicePicked = picked; c.choiceFallback = fallback; c.choiceSeconds = seconds;
        c.choiceEnds = seconds > 0f ? Time.unscaledTime + seconds : float.MaxValue;
        c.choiceBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = ChoiceSlowMo;
        c.barsWant = 1f;
        c.HoldScene(true);
        c.BuildChoice(who, whoColour, question, options);
        LundunHaptics.Medium();
    }

    /// The step ended some other way (a retry, a quit): tidy up without picking.
    public static void EndChoice() { if (instance != null) instance.EndChoiceNow(false); }

    void Pick(int i)
    {
        if (!choosing) return;
        System.Action<int> cb = choicePicked;
        EndChoiceNow(true);
        LundunHaptics.Light();
        if (cb != null) cb(i);
    }

    void EndChoiceNow(bool picked)
    {
        if (!choosing) return;
        choosing = false; choicePicked = null;
        foreach (Transform t in choiceBox) Destroy(t.gameObject);
        choiceBox.gameObject.SetActive(false);
        if (Time.timeScale == ChoiceSlowMo) Time.timeScale = choiceBefore;
        barsWant = 0f;
        HoldScene(false);
    }

    void BuildChoice(string who, Color wc, string question, System.Collections.Generic.List<Option> options)
    {
        choiceBox.gameObject.SetActive(true);
        // from the bottom bar up: the options, then the timer, then the question and who's asking
        float y = -380f;
        for (int i = options.Count - 1; i >= 0; i--)
        {
            Option o = options[i];
            int idx = i;
            RectTransform b = R("Option", choiceBox);
            b.anchorMin = b.anchorMax = new Vector2(0.5f, 0.5f); b.sizeDelta = new Vector2(1180f, o.height);
            b.anchoredPosition = new Vector2(0f, y + o.height / 2f);
            Image img = b.gameObject.AddComponent<Image>();
            if (LundunHudArt.Pill != null) { img.sprite = LundunHudArt.Pill; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 0.67f; }
            img.color = o.enabled ? o.colour : new Color(0.22f, 0.22f, 0.24f, 0.85f);
            Button bt = b.gameObject.AddComponent<Button>(); bt.targetGraphic = img;
            bt.onClick.AddListener(() => { if (o.enabled) Pick(idx); else LundunHaptics.Light(); });
            b.gameObject.AddComponent<LundunPressFX>();
            TextMeshProUGUI t = T(b, 32f, o.enabled ? Color.white : new Color(1f, 1f, 1f, 0.5f), Vector2.zero, new Vector2(1120f, o.height - 8f));
            t.text = o.text; t.richText = true; t.textWrappingMode = TextWrappingModes.Normal; t.fontStyle = FontStyles.Bold;
            y += o.height + 12f;
        }
        y += 6f;
        RectTransform tb = R("Timer", choiceBox);
        tb.anchorMin = tb.anchorMax = new Vector2(0.5f, 0.5f); tb.sizeDelta = new Vector2(520f, 6f); tb.anchoredPosition = new Vector2(0f, y + 3f);
        tb.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.18f);
        RectTransform tf = R("Fill", tb); tf.anchorMin = Vector2.zero; tf.anchorMax = Vector2.one; tf.offsetMin = tf.offsetMax = Vector2.zero;
        timerFill = tf.gameObject.AddComponent<Image>(); timerFill.color = Orange;
        timerFill.type = Image.Type.Filled; timerFill.fillMethod = Image.FillMethod.Horizontal;
        if (LundunHudArt.Pill != null) timerFill.sprite = LundunHudArt.Pill;
        tb.gameObject.SetActive(choiceSeconds > 0f);
        y += 30f;
        choiceQ = T(choiceBox, 40f, Color.white, new Vector2(0f, y + 40f), new Vector2(1500f, 80f));
        choiceQ.text = question ?? ""; choiceQ.textWrappingMode = TextWrappingModes.Normal; choiceQ.richText = true;
        Shadow(choiceQ);
        choiceWho = T(choiceBox, 28f, wc, new Vector2(0f, y + 100f), new Vector2(1200f, 40f));
        choiceWho.text = who ?? ""; choiceWho.characterSpacing = 10f;
    }

    // ------------------------------------------------------------------ G9d: captions
    float capShown;
    bool capTapped;

    /// Words over the live scene, until HideCaption. darken: how dark under them (0..1).
    public static void Caption(string title, string body, float darken = 0.55f)
    {
        LundunCinema c = I;
        c.barsWant = 1f;
        c.HoldScene(true);
        c.captionBox.gameObject.SetActive(true);
        c.shade.color = new Color(0f, 0f, 0f, darken);
        c.capTitle.text = title ?? ""; c.capBody.text = body ?? "";
        c.capShown = Time.unscaledTime; c.capTapped = false;
        c.capTap.gameObject.SetActive(false);
        LundunHaptics.Medium();
    }

    /// Tapped (after the first 2 s) since the caption came up.
    public static bool CaptionTapped { get { return instance != null && instance.capTapped; } }
    public static void CaptionTapHint(bool on) { if (instance != null) instance.capTap.gameObject.SetActive(on); }

    public static void HideCaption()
    {
        if (instance == null || !instance.captionBox.gameObject.activeSelf) return;
        instance.captionBox.gameObject.SetActive(false);
        instance.barsWant = 0f;
        instance.HoldScene(false);
    }

    // ------------------------------------------------------------------ G9d: black (under captions, between scenes)
    public static IEnumerator Black(bool to, float seconds)
    {
        LundunCinema c = I;
        c.blackImg.gameObject.SetActive(true);
        float a0 = c.blackImg.color.a, a1 = to ? 1f : 0f;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { c.blackImg.color = new Color(0f, 0f, 0f, Mathf.Lerp(a0, a1, t / seconds)); yield return null; }
        c.blackImg.color = new Color(0f, 0f, 0f, a1);
        if (!to) c.blackImg.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ G9d: chapter titles
    /// "CHAPTER 4", "OPERATOR", the hook, over a slow drone arc round 'over' (the next mission's start); then back.
    public static IEnumerator Chapter(string number, string name, string hook, Vector3 over)
    {
        LundunCinema c = I;
        Camera cam = Camera.main;
        CameraFollow follow = FindAnyObjectByType<CameraFollow>();
        if (cam == null) yield break;
        c.HoldScene(true);
        yield return Black(true, 0.35f);
        if (follow != null) follow.enabled = false;
        c.barsWant = 1f;
        c.captionBox.gameObject.SetActive(true);
        c.shade.color = new Color(0f, 0f, 0f, 0.25f);
        c.capTitle.text = ""; c.capBody.text = ""; c.capTap.gameObject.SetActive(false);
        c.chapterNo.text = number; c.chapterName.text = name; c.chapterHook.text = hook;
        c.chapterBox.gameObject.SetActive(true);
        float ground = LundunGround.On(new Vector3(over.x, 0f, over.z)).y;
        float a0 = Random.Range(0f, 360f);
        const float Secs = 6.5f;
        for (float t = 0f; t < Secs; t += Time.unscaledDeltaTime)
        {
            float u = t / Secs;
            float ang = (a0 + 28f * Mathf.SmoothStep(0f, 1f, u)) * Mathf.Deg2Rad;
            Vector3 at = new Vector3(over.x + Mathf.Sin(ang) * 130f, ground + 70f - 15f * u, over.z + Mathf.Cos(ang) * 130f);
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(over.x, ground + 5f, over.z) - at, Vector3.up));
            if (t < 0.4f) c.blackImg.color = new Color(0f, 0f, 0f, 1f - t / 0.4f);
            else if (c.blackImg.gameObject.activeSelf && t >= 0.4f && t < Secs - 0.4f) c.blackImg.gameObject.SetActive(false);
            float lettersIn = Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.7f), hookIn = Mathf.SmoothStep(0f, 1f, (t - 1.3f) / 0.7f);
            float outAll = 1f - Mathf.SmoothStep(0f, 1f, (t - (Secs - 1.1f)) / 0.7f);
            c.chapterNo.alpha = lettersIn * outAll; c.chapterName.alpha = lettersIn * outAll; c.chapterHook.alpha = hookIn * outAll;
            c.chapterName.characterSpacing = 60f - 30f * lettersIn;
            yield return null;
        }
        yield return Black(true, 0.3f);
        c.chapterBox.gameObject.SetActive(false);
        c.captionBox.gameObject.SetActive(false);
        c.barsWant = 0f;
        if (follow != null) follow.enabled = true;
        yield return null;
        c.HoldScene(false);
        yield return Black(false, 0.4f);
    }
    RectTransform chapterBox;
    TextMeshProUGUI chapterNo, chapterName, chapterHook;

    // ------------------------------------------------------------------ the title drop
    IEnumerator Drop(string chapter, string giver, Color gc, string title)
    {
        barsWant = 1f;
        dropBox.gameObject.SetActive(true);
        dropChapter.text = chapter ?? ""; dropGiver.text = giver ?? ""; dropGiver.color = gc;
        dropTitle.text = (title ?? "").ToUpperInvariant();
        float t = 0f;
        while (t < 3.6f)
        {
            t += Time.unscaledDeltaTime;
            // small lines first, the title a beat later, sliding up into place; all out together at the end
            float inSmall = Mathf.SmoothStep(0f, 1f, t / 0.4f);
            float inTitle = Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.45f);
            float outAll = 1f - Mathf.SmoothStep(0f, 1f, (t - 2.9f) / 0.6f);
            dropGroup.alpha = Mathf.Min(1f, outAll);
            dropChapter.alpha = inSmall; dropGiver.alpha = inSmall;
            dropTitle.alpha = inTitle;
            dropTitle.rectTransform.anchoredPosition = new Vector2(0f, -10f - 30f * (1f - inTitle));
            dropTitle.characterSpacing = 30f - 12f * inTitle;                              // letters settle together
            if (t > 2.9f) barsWant = 0f;
            yield return null;
        }
        dropBox.gameObject.SetActive(false);
        dropping = null;
    }

    // ------------------------------------------------------------------ the banner
    IEnumerator Band(string title, Color colour, string line, Color lineColour, string sub, long count, float seconds, bool hold)
    {
        band.gameObject.SetActive(true);
        bandTitle.text = title; bandTitle.color = colour;
        bandLine.color = lineColour;
        bandSub.text = sub ?? "";
        float t = 0f;
        while (hold || t < seconds)
        {
            t += Time.unscaledDeltaTime;
            float pop = t < 0.18f ? Mathf.Lerp(1.6f, 0.94f, t / 0.18f) : t < 0.32f ? Mathf.Lerp(0.94f, 1f, (t - 0.18f) / 0.14f) : 1f;   // the slam
            bandTitle.rectTransform.localScale = Vector3.one * pop;
            bandGroup.alpha = Mathf.Clamp01(t / 0.12f) * (hold ? 1f : 1f - Mathf.Clamp01((t - (seconds - 0.5f)) / 0.5f));
            if (count > 0) bandLine.text = "+" + LundunWallet.Format((long)Mathf.Round(count * Mathf.Clamp01((t - 0.35f) / 1.1f))) + (line ?? "");
            else bandLine.text = line ?? "";
            yield return null;
        }
        band.gameObject.SetActive(false);
        banning = null;
    }

    IEnumerator FadeBand()
    {
        float a = bandGroup.alpha;
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime) { bandGroup.alpha = a * (1f - t / 0.3f); yield return null; }
        band.gameObject.SetActive(false);
        banning = null;
    }

    // ------------------------------------------------------------------ UI
    void Build()
    {
        GameObject go = new GameObject("LundunCinemaUI", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        go.AddComponent<LundunHudSwitch.Keep>();
        Canvas cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 72;
        CanvasScaler sc = go.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();                                         // G9d: the choices are tapped here
        root = (RectTransform)go.transform;

        // G9d: captions and chapter titles sit under the bars
        captionBox = R("Caption", root); Full(captionBox);
        shade = captionBox.gameObject.AddComponent<Image>(); shade.color = new Color(0f, 0f, 0f, 0.55f);
        Button capBtn = captionBox.gameObject.AddComponent<Button>(); capBtn.targetGraphic = shade; capBtn.transition = Selectable.Transition.None;
        capBtn.onClick.AddListener(() => { if (Time.unscaledTime - capShown > 2f) capTapped = true; });
        capTitle = T(captionBox, 84f, Orange, new Vector2(0f, 190f), new Vector2(1700f, 120f)); capTitle.characterSpacing = 18f; capTitle.fontStyle = FontStyles.Bold;
        Shadow(capTitle);
        capBody = T(captionBox, 36f, new Color(1f, 1f, 1f, 0.92f), new Vector2(0f, -40f), new Vector2(1400f, 330f));
        capBody.textWrappingMode = TextWrappingModes.Normal; capBody.richText = true;
        Shadow(capBody);
        capTap = T(captionBox, 24f, new Color(1f, 1f, 1f, 0.5f), new Vector2(0f, -330f), new Vector2(600f, 40f)); capTap.text = "TAP ›"; capTap.characterSpacing = 10f;
        chapterBox = R("Chapter", captionBox); Full(chapterBox);
        chapterNo = T(chapterBox, 34f, new Color(1f, 1f, 1f, 0.8f), new Vector2(0f, 120f), new Vector2(1600f, 50f)); chapterNo.characterSpacing = 30f;
        chapterName = T(chapterBox, 150f, Color.white, new Vector2(0f, 20f), new Vector2(1800f, 170f)); chapterName.fontStyle = FontStyles.Bold;
        Shadow(chapterName);
        chapterHook = T(chapterBox, 36f, Orange, new Vector2(0f, -95f), new Vector2(1600f, 50f)); chapterHook.characterSpacing = 6f;
        Shadow(chapterHook);
        chapterBox.gameObject.SetActive(false);
        captionBox.gameObject.SetActive(false);

        barTop = Bar("BarTop", new Vector2(0f, 1f), Vector2.one);
        barBottom = Bar("BarBottom", Vector2.zero, new Vector2(1f, 0f));

        // the title drop: centre, a little above the middle
        dropBox = R("TitleDrop", root);
        dropBox.anchorMin = dropBox.anchorMax = new Vector2(0.5f, 0.5f); dropBox.anchoredPosition = new Vector2(0f, 150f); dropBox.sizeDelta = new Vector2(1700f, 260f);
        dropGroup = dropBox.gameObject.AddComponent<CanvasGroup>(); dropGroup.blocksRaycasts = false;
        dropChapter = T(dropBox, 24f, new Color(1f, 1f, 1f, 0.75f), new Vector2(0f, 95f), new Vector2(1600f, 34f)); dropChapter.characterSpacing = 14f;
        dropGiver = T(dropBox, 28f, Orange, new Vector2(0f, 55f), new Vector2(1600f, 40f)); dropGiver.characterSpacing = 12f;
        dropTitle = T(dropBox, 92f, Color.white, new Vector2(0f, -10f), new Vector2(1700f, 120f)); dropTitle.fontStyle = FontStyles.Bold;
        Shadow(dropTitle);
        dropBox.gameObject.SetActive(false);

        // the banner: a dark band across the middle
        band = R("Banner", root);
        band.anchorMin = new Vector2(0f, 0.5f); band.anchorMax = new Vector2(1f, 0.5f); band.anchoredPosition = new Vector2(0f, 60f); band.sizeDelta = new Vector2(0f, 250f);
        Image bi = band.gameObject.AddComponent<Image>(); bi.color = new Color(0f, 0f, 0f, 0.55f); bi.raycastTarget = false;
        bandGroup = band.gameObject.AddComponent<CanvasGroup>(); bandGroup.blocksRaycasts = false;
        bandTitle = T(band, 104f, Orange, new Vector2(0f, 38f), new Vector2(1800f, 130f)); bandTitle.fontStyle = FontStyles.Bold; bandTitle.characterSpacing = 10f;
        Shadow(bandTitle);
        bandLine = T(band, 50f, Color.white, new Vector2(0f, -55f), new Vector2(1600f, 64f)); bandLine.richText = true;
        bandSub = T(band, 30f, Color.white, new Vector2(0f, -102f), new Vector2(1600f, 40f)); bandSub.characterSpacing = 10f;
        band.gameObject.SetActive(false);

        // G9d: the choice panel (over the bars) and the black
        choiceBox = R("Choice", root); Full(choiceBox);
        choiceBox.gameObject.SetActive(false);
        blackImg = R("Black", root).gameObject.AddComponent<Image>();
        Full(blackImg.rectTransform); blackImg.color = new Color(0f, 0f, 0f, 0f); blackImg.raycastTarget = false;
        blackImg.gameObject.SetActive(false);
    }

    static void Full(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

    RectTransform Bar(string name, Vector2 min, Vector2 max)
    {
        RectTransform r = R(name, root);
        r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
        Image i = r.gameObject.AddComponent<Image>(); i.color = Color.black; i.raycastTarget = false;
        r.gameObject.SetActive(false);
        return r;
    }

    static RectTransform R(string name, Transform parent)
    {
        RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        return r;
    }

    static TextMeshProUGUI T(RectTransform parent, float size, Color col, Vector2 at, Vector2 box)
    {
        RectTransform r = R("Text", parent);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = at; r.sizeDelta = box;
        TextMeshProUGUI t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (LundunHud.Instance != null && LundunHud.Instance.FontAsset != null) t.font = LundunHud.Instance.FontAsset;
        t.fontSize = size; t.color = col; t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
        return t;
    }

    /// A soft dark underlay so big words read over a bright street.
    static void Shadow(TextMeshProUGUI t)
    {
        Material m = t.fontMaterial;
        if (m == null || !m.HasProperty(ShaderUtilities.ID_UnderlayColor)) return;
        m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.6f));
        m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.5f);
        m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.4f);
        t.fontMaterial = m;
    }
}
