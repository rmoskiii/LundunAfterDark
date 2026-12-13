using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// G9a ONE WORLD: the bits that make the story an open world with optional missions (added by LundunStoryUI).
///   SKIP TUTORIAL   during One Last Favour (it plays by itself at the start of a new game), after its first minute: a
///                   button under the money. It counts as done and pays as passed (LundunMissions.SkipTutorial)
///   THE CITY'S YOURS  once, after One Last Favour is passed or skipped: a card of what there is to do (missions are
///                   the markers, how to make money, where the guns are, getting around, spending it). Tap to close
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

    GameObject canvas, skipButton, card;
    float ownTime, nextNudge = FirstNudge, nextCheck;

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
        bool free = run == null && !LundunMissions.CardOpen && Time.timeScale > 0f && !(LundunSettings.Instance != null && LundunSettings.Instance.IsOpen) && card == null;
        if (!free) return;

        // THE CITY'S YOURS (once)
        List<string> flags = LundunStory.Data.flags;
        if (flags.Contains(LundunMissions.CityCardFlag) && !flags.Contains(SeenFlag)) { ShowCityCard(); return; }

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
        if (!NudgeLines.TryGetValue(giver, out line)) line = "Got work for you. Come and find me.";
        LundunMissions.Say(giver, "(phone) " + line, 5f);
        LundunMissions.Toast("NEXT: " + m.Title.ToUpperInvariant() + "\nWhenever you're ready. It's the marker on your map");
    }

    // ------------------------------------------------------------------ the city's yours
    void ShowCityCard()
    {
        List<string> flags = LundunStory.Data.flags;
        flags.Remove(LundunMissions.CityCardFlag);
        if (!flags.Contains(SeenFlag)) flags.Add(SeenFlag);
        LundunStory.MarkDirty();

        RectTransform root = (RectTransform)canvas.transform;
        RectTransform box = Stretch(Rect("CityCard", root));
        card = box.gameObject;
        box.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.7f);
        RectTransform panel = Rect("Panel", box);
        Place(panel, Vector2.zero, new Vector2(1240f, 760f));
        Image pi = panel.gameObject.AddComponent<Image>();
        pi.sprite = LundunHudArt.Panel; pi.type = Image.Type.Sliced; pi.pixelsPerUnitMultiplier = 0.35f; pi.color = Ink;

        TextMeshProUGUI t = Label(panel, "THE CITY'S YOURS", 62f, Accent, TextAlignmentOptions.Center);
        t.characterSpacing = 14f;
        Place(t.rectTransform, new Vector2(0f, 300f), new Vector2(1160f, 80f));
        TextMeshProUGUI s = Label(panel, "No rush. Do it your way.", 28f, Dim, TextAlignmentOptions.Center);
        Place(s.rectTransform, new Vector2(0f, 240f), new Vector2(1160f, 40f));

        string[][] rows =
        {
            new[] { "STORY", "The yellow markers. The letter on the map is who's asking. Take them when you like." },
            new[] { "MONEY", "Rob a till, sell a car at Arches Motors, side jobs, stunt jumps (£250 the first time)." },
            new[] { "GUNS", "SURPLUS & SECURITY at the Brixtun arches sells the lot. Ammo's never free." },
            new[] { "GET ABOUT", "Any car, Lundun Cycles, hire scooters (£1, stupid fast), the Tube." },
            new[] { "SPEND IT", "Chicken shops, off-licences, FADEZ BARBERS, the pubs. Saving up? THE AURELIA." },
        };
        float y = 150f;
        foreach (string[] r in rows)
        {
            TextMeshProUGUI k = Label(panel, r[0], 30f, Accent, TextAlignmentOptions.Left);
            k.characterSpacing = 6f;
            Place(k.rectTransform, new Vector2(-400f, y), new Vector2(280f, 44f));
            TextMeshProUGUI v = Label(panel, r[1], 26f, Color.white, TextAlignmentOptions.Left);
            v.textWrappingMode = TextWrappingModes.Normal;
            Place(v.rectTransform, new Vector2(140f, y), new Vector2(820f, 70f));
            y -= 88f;
        }
        Button(panel, "LET'S GO", new Vector2(0f, -310f), new Vector2(420f, 96f), Accent, CloseCard);
        Time.timeScale = 0f;
        LundunHaptics.Medium();
    }

    void CloseCard()
    {
        LundunHaptics.Light();
        if (card != null) Destroy(card);
        card = null;
        Time.timeScale = 1f;
        LundunStory.Write();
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
