using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// G9c: the story's on-screen moments, all in one style, all over the live game (nothing here pauses it):
///   TitleDrop   a mission starting: thin letterbox bars slide in, a small chapter line and who's asking, then the
///               mission's name in big spaced letters; it holds, then everything slides away (about 3.5 s)
///   Banner      MISSION PASSED / MISSION FAILED: a band across the middle, the words slam in (a little overshoot), a line
///               under it (the money counting up, the medal and time; or why it failed), then it fades
///   Letterbox   the bars on their own (G9d's chapter titles and captions use them too)
/// Its canvas is kept when the HUD's hidden (LundunHudSwitch.Keep) and sits just above the mission UI.
public class LundunCinema : MonoBehaviour
{
    static LundunCinema instance;
    static readonly Color Orange = new Color(1f, 0.6f, 0.16f);

    RectTransform root, barTop, barBottom, dropBox, band;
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
    void OnDestroy() { if (instance == this) instance = null; }

    void Update()
    {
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
        root = (RectTransform)go.transform;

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
    }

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
