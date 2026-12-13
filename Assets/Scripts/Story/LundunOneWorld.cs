using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// G9a ONE WORLD: the bits that make the story an open world with optional missions (added by LundunStoryUI).
///   SKIP TUTORIAL   during One Last Favour (it plays by itself at the start of a new game), after its first minute: a
///                   button under the money. It counts as done and pays as passed (LundunMissions.SkipTutorial)
///   TIPS            G9c (was THE CITY'S YOURS, a full-screen card): once, after One Last Favour is passed or skipped,
///                   four short tips drop in at the top left, one at a time, 25 s of your own time apart: the story's
///                   markers, money, guns, scooters. Never blocks anything
///   NUDGES          now and then, when you've been doing your own thing for a while, whoever gives the next mission
///                   rings ("got something for you, come find me") and its title shows. Never during a mission, a card,
///                   a chase or indoors; never pushy (first after 4 minutes of your own time, then every 10)
public class LundunOneWorld : MonoBehaviour
{
    public static LundunOneWorld Instance { get; private set; }

    const float SkipAfter = 60f, FirstNudge = 240f, NudgeEvery = 600f;
    const string SeenFlag = "g9:city-card-seen";

    static readonly Color Ink = new Color(0.05f, 0.07f, 0.12f, 0.96f);
    static readonly Color Accent = new Color(1f, 0.66f, 0.18f);
    static readonly Color Dim = new Color(0.62f, 0.66f, 0.74f);

    static readonly Dictionary<string, string> NudgeLines = new Dictionary<string, string>
    {
        { "KEMI", "Oi. Where've you got to? Come find me, I've got something." },
        { "MARCUS", "Bro, you free? Need you for something. Pull up when you can." },
        { "TAYO", "It's Tayo. Got a little job for you. Come see me." },
        { "UNCLE FEMI", "James. Come to the shop when you have a moment. Not tomorrow. Today." },
        { "LEAH", "Hey, it's Leah. Something's come up. Come and find me?" },
    };

    GameObject canvas, skipButton;
    RectTransform tipBox;
    TextMeshProUGUI tipHead, tipText;
    float ownTime, nextNudge = FirstNudge, nextCheck, nextTip, tipUntil;
    const string TipFlag = "g9:tip:";
    const float TipEvery = 25f, TipShows = 7f;
    static readonly string[][] Tips =
    {
        new[] { "THE STORY", "The yellow markers. Walk into one when you're ready. The letter on the map is who's asking." },
        new[] { "MONEY", "Rob a till, sell a car at Arches Motors, side jobs, stunt jumps (£250 the first time each)." },
        new[] { "GUNS", "SURPLUS & SECURITY at the Brixtun arches sells the lot. Ammo's never free." },
        new[] { "GET ABOUT", "Hire scooters: £1 to unlock, and stupidly fast. Or any car. Or the Tube." },
    };

    /// G9c: what a giver says when they ring with the next job (shared with LundunMissions' after-pass call).
    public static string NudgeLine(string giver)
    {
        string line;
        if (giver != null && NudgeLines.TryGetValue(giver.ToUpperInvariant(), out line)) return line;
        return "Got work for you. Come and find me.";
    }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start() { Build(); }

    void Update()
    {
        if (!LundunGame.IsStory || canvas == null || LundunTitleScreen.Showing) return;
        LundunMissionRun run = LundunMissions.CurrentRun;

        // SKIP TUTORIAL
        bool skip = run != null && run.mission != null && run.mission.Id == LundunMissions.FirstMissionId
                    && run.failed == null && run.Elapsed > SkipAfter && Time.timeScale > 0f;
        if (skipButton.activeSelf != skip) skipButton.SetActive(skip);

        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.5f;
        if (tipBox != null && tipBox.gameObject.activeSelf && Time.unscaledTime > tipUntil) tipBox.gameObject.SetActive(false);
        bool free = run == null && Time.timeScale > 0f && !(LundunSettings.Instance != null && LundunSettings.Instance.IsOpen) && !LundunCinema.BannerShowing;
        if (!free) return;

        // TIPS (once each, after the opening)
        List<string> flags = LundunStory.Data.flags;
        if (flags.Contains(LundunMissions.CityCardFlag) && !flags.Contains(SeenFlag))
        {
            if (nextTip <= 0f) nextTip = Time.unscaledTime + 4f;
            if (Time.unscaledTime >= nextTip) { ShowTip(); nextTip = Time.unscaledTime + TipEvery; }
        }

        // NUDGES: only time you spend on your own counts
        WantedSystem w = WantedSystem.Instance;
        bool calm = (w == null || w.Stars == 0) && !LundunTowers.Indoors && !LundunWalkInRooms.Inside && !LundunPubs.InsidePub;
        if (!calm || !flags.Contains("done:" + LundunMissions.FirstMissionId)) return;
        ownTime += 0.5f;
        if (ownTime < nextNudge) return;
        nextNudge = ownTime + NudgeEvery;
        Nudge();
    }

    void Nudge()
    {
        LundunMission m = LundunMissions.NextUp();
        if (m == null) return;
        string giver = string.IsNullOrEmpty(m.Giver) ? "" : m.Giver.ToUpperInvariant();
        string line;
        line = NudgeLine(giver);
        LundunMissions.Say(giver, "(phone) " + line, 5f);
        LundunMissions.Toast("NEXT: " + m.Title.ToUpperInvariant() + "\nWhenever you're ready. It's the marker on your map");
    }

    // ------------------------------------------------------------------ tips
    void ShowTip()
    {
        List<string> flags = LundunStory.Data.flags;
        int n = 0;
        while (n < Tips.Length && flags.Contains(TipFlag + n)) n++;
        if (n >= Tips.Length)
        {
            flags.Remove(LundunMissions.CityCardFlag);
            if (!flags.Contains(SeenFlag)) flags.Add(SeenFlag);
            LundunStory.MarkDirty();
            return;
        }
        flags.Add(TipFlag + n);
        LundunStory.MarkDirty();
        tipHead.text = Tips[n][0];
        tipText.text = Tips[n][1];
        tipBox.gameObject.SetActive(true);
        tipUntil = Time.unscaledTime + TipShows;
        LundunHaptics.Light();
    }

    // ------------------------------------------------------------------ UI
    void Build()
    {
        canvas = new GameObject("LundunOneWorldUI", typeof(RectTransform));
        canvas.transform.SetParent(transform, false);
        Canvas c = canvas.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 90;
        CanvasScaler sc = canvas.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        canvas.AddComponent<GraphicRaycaster>();
        RectTransform b = Button((RectTransform)canvas.transform, "SKIP TUTORIAL", Vector2.zero, new Vector2(330f, 76f), new Color(1f, 1f, 1f, 0.16f), () =>
        {
            LundunHaptics.Light();
            if (LundunMissions.Instance != null) LundunMissions.Instance.SkipTutorial();
        });
        b.anchorMin = b.anchorMax = new Vector2(1f, 1f); b.pivot = new Vector2(1f, 1f);
        b.anchoredPosition = new Vector2(-40f, -240f);                       // under the money
        b.GetComponentInChildren<TextMeshProUGUI>().fontSize = 28f;
        skipButton = b.gameObject;
        skipButton.SetActive(false);

        // the tip card: top left, under the minimap (never takes touches)
        tipBox = Rect("Tip", (RectTransform)canvas.transform);
        tipBox.anchorMin = tipBox.anchorMax = new Vector2(0f, 1f); tipBox.pivot = new Vector2(0f, 1f);
        tipBox.anchoredPosition = new Vector2(36f, -330f); tipBox.sizeDelta = new Vector2(560f, 150f);
        Image ti = tipBox.gameObject.AddComponent<Image>();
        ti.sprite = LundunHudArt.Panel; ti.type = Image.Type.Sliced; ti.pixelsPerUnitMultiplier = 0.35f; ti.color = Ink; ti.raycastTarget = false;
        tipHead = Label(tipBox, "", 26f, Accent, TextAlignmentOptions.Left); tipHead.characterSpacing = 8f;
        RectTransform hr = tipHead.rectTransform; hr.anchorMin = new Vector2(0f, 1f); hr.anchorMax = new Vector2(1f, 1f); hr.pivot = new Vector2(0.5f, 1f);
        hr.offsetMin = new Vector2(24f, -50f); hr.offsetMax = new Vector2(-24f, -14f);
        tipText = Label(tipBox, "", 24f, Color.white, TextAlignmentOptions.TopLeft); tipText.textWrappingMode = TextWrappingModes.Normal;
        RectTransform tr = tipText.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(24f, 14f); tr.offsetMax = new Vector2(-24f, -52f);
        tipBox.gameObject.SetActive(false);
    }

    RectTransform Button(RectTransform parent, string text, Vector2 at, Vector2 size, Color colour, System.Action click)
    {
        RectTransform r = Rect("Button_" + text, parent);
        Place(r, at, size);
        Image img = r.gameObject.AddComponent<Image>();
        img.sprite = LundunHudArt.Pill; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 0.6f; img.color = colour;
        Button bt = r.gameObject.AddComponent<Button>(); bt.targetGraphic = img; bt.onClick.AddListener(() => click());
        r.gameObject.AddComponent<LundunPressFX>();
        bool lit = colour.a > 0.5f;
        TextMeshProUGUI t = Label(r, text, 38f, lit ? new Color(0.08f, 0.05f, 0.02f) : Color.white, TextAlignmentOptions.Center);
        t.characterSpacing = 8f;
        Stretch(t.rectTransform);
        return r;
    }

    static RectTransform Rect(string name, Transform parent)
    {
        GameObject g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        return (RectTransform)g.transform;
    }

    static RectTransform Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; return r; }

    static void Place(RectTransform r, Vector2 at, Vector2 size)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = at; r.sizeDelta = size;
    }

    static TextMeshProUGUI Label(RectTransform parent, string text, float size, Color col, TextAlignmentOptions align)
    {
        RectTransform r = Rect("Text", parent);
        TextMeshProUGUI t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (LundunHud.Instance != null && LundunHud.Instance.FontAsset != null) t.font = LundunHud.Instance.FontAsset;
        t.text = text; t.fontSize = size; t.color = col; t.alignment = align; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }
}
