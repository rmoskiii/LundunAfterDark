using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// G9b: the front of the game. Black, then the city fades up at night: a drone gliding over Knightsbury's towers, the
/// river at Canary Quay, Rye Lane, the whole city wide, with a soft fade between each. The HUD's gone completely
/// (LundunHudSwitch). LUNDUN in big white neon letters, AFTER DARK in orange under it, a thin orange line, a slow flicker.
///   one button   START GAME (no save yet) or CONTINUE (with a line: the chapter you're on and your money)
///   the cog      Settings, top right
///   CONTINUE     the logo fades, the drone sweeps down behind James, the HUD comes back and you're playing (no reload)
///   START GAME   the character screen (over the same drone shot), then the new game loads and the cold open plays
/// While it's up: James is locked and can't be hurt, nothing in the story starts (Showing), the city's clock shows
/// night (put back after). Added by LundunStoryUI when the game launches.
public class LundunTitleScreen : MonoBehaviour
{
    public static bool Showing { get; private set; }
    public static LundunTitleScreen Instance { get; private set; }

    const float ShotSeconds = 13f, FadeSeconds = 0.9f, NightHour = 22.5f, HandBackSeconds = 2.2f;
    static readonly Color Orange = new Color(1f, 0.6f, 0.16f);
    static readonly Color Ink = new Color(0.02f, 0.025f, 0.05f, 1f);

    /// One drone shot: a slow arc round a centre (metres), at a height above the ground there, looking at a point above it.
    struct Shot
    {
        public Vector2 centre; public float radius, height, look, from, sweep;
        public Shot(float x, float z, float r, float h, float l, float a0, float sw) { centre = new Vector2(x, z); radius = r; height = h; look = l; from = a0; sweep = sw; }
    }
    static readonly Shot[] Shots =
    {
        new Shot(783f, 946f, 200f, 115f, 35f, 205f, 26f),     // Knightsbury's towers (THE AURELIA)
        new Shot(1160f, 826f, 160f, 75f, 10f, 120f, 30f),     // Canary Quay and the river
        new Shot(803f, 339f, 120f, 55f, 6f, 40f, 34f),        // Peckam, Rye Lane
        new Shot(700f, 650f, 440f, 230f, 0f, 300f, 22f),      // the whole city
    };

    Camera cam;
    CameraFollow follow;
    VehicleSystem vehicles;
    float hourWas = -1f, shotTime;
    int shot;
    bool handingBack, waitingForSettings;
    GameObject ui;
    CanvasGroup front;
    Image black;
    TextMeshProUGUI logo, logo2, line;
    Image rule;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; Showing = false; }

    IEnumerator Start()
    {
        Showing = true;
        yield return null;                                           // the HUD and the story build first
        cam = Camera.main;
        follow = FindAnyObjectByType<CameraFollow>();
        vehicles = FindAnyObjectByType<VehicleSystem>();
        if (vehicles != null) vehicles.LockControls(true);
        if (follow != null) follow.enabled = false;
        LundunHudSwitch.Hide(this);
        LundunClock clock = LundunClock.Instance;
        if (clock != null) { hourWas = clock.Hour; clock.SetHour(NightHour); }
        if (Time.timeScale == 0f) Time.timeScale = 1f;
        BuildUI();
        shot = 0; shotTime = 0f;
        Pose(0f);
        black.color = Color.black;
    }

    void LateUpdate()
    {
        if (ui == null || cam == null || handingBack) return;
        float dt = Time.unscaledDeltaTime;
        shotTime += dt;
        if (shotTime > ShotSeconds) { shotTime = 0f; shot = (shot + 1) % Shots.Length; }
        Pose(shotTime / ShotSeconds);

        // the fade at each end of a shot
        float edge = Mathf.Min(shotTime, ShotSeconds - shotTime);
        float a = 1f - Mathf.Clamp01(edge / FadeSeconds);
        black.color = new Color(0f, 0f, 0f, a);

        // the neon: a slow breathe, and now and then a flicker
        float t = Time.unscaledTime;
        float flick = (Mathf.Sin(t * 37f) > 0.97f && Mathf.Sin(t * 1.3f) > 0.6f) ? 0.55f : 1f;
        float breathe = 0.85f + 0.15f * Mathf.Sin(t * 1.7f);
        if (logo2 != null) logo2.color = new Color(Orange.r, Orange.g, Orange.b, breathe * flick);
        if (rule != null) rule.color = new Color(Orange.r, Orange.g, Orange.b, 0.8f * breathe);
        if (waitingForSettings && (LundunSettings.Instance == null || !LundunSettings.Instance.IsOpen)) { waitingForSettings = false; SetFront(true); }
    }

    void Pose(float u)
    {
        Shot s = Shots[shot];
        float ang = (s.from + s.sweep * Mathf.SmoothStep(0f, 1f, u)) * Mathf.Deg2Rad;
        Vector3 c = new Vector3(s.centre.x, 0f, s.centre.y);
        float ground = LundunGround.On(c).y;
        Vector3 at = c + new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * s.radius;
        at.y = Mathf.Max(ground, LundunGround.On(at).y) + s.height;
        Vector3 look = c + Vector3.up * (ground + s.look);
        cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at, Vector3.up));
    }

    // ------------------------------------------------------------------ the buttons
    void Continue()
    {
        if (handingBack) return;
        LundunHaptics.Medium();
        StartCoroutine(HandBack());
    }

    IEnumerator HandBack()
    {
        handingBack = true;
        Transform james = vehicles != null ? vehicles.PlayerTarget : (PlayerHealth.Instance != null ? PlayerHealth.Instance.Body : null);
        Vector3 fromPos = cam.transform.position;
        Quaternion fromRot = cam.transform.rotation;
        Color bc = black.color;
        float t = 0f;
        while (t < HandBackSeconds)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.SmoothStep(0f, 1f, t / HandBackSeconds);
            front.alpha = 1f - Mathf.Clamp01(t / 0.5f);
            black.color = new Color(0f, 0f, 0f, Mathf.Lerp(bc.a, 0f, Mathf.Clamp01(t / 0.4f)));
            if (james != null)
            {
                Vector3 behind = james.position - james.forward * 5.5f + Vector3.up * 2.6f;
                Vector3 look = james.position + Vector3.up * 1.4f;
                // an arc down: high and far first, then in behind him
                Vector3 pos = Vector3.Lerp(fromPos, behind, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 25f * (1f - u));
                Quaternion rot = Quaternion.Slerp(fromRot, Quaternion.LookRotation(look - pos, Vector3.up), Mathf.Clamp01(u * 1.4f));
                cam.transform.SetPositionAndRotation(pos, rot);
            }
            yield return null;
        }
        Finish();
        LundunGame.Play(LundunGame.Mode.Story, false);               // marks the menu done (no reload: already the story)
    }

    void StartGame()
    {
        LundunHaptics.Medium();
        SetFront(false);
        LundunStoryUI.OpenNewGame(() => SetFront(true));             // BACK on the character screen comes back here
    }

    void OpenSettings()
    {
        LundunHaptics.Light();
        if (LundunSettings.Instance == null) return;
        SetFront(false);
        LundunSettings.Instance.OpenFromTitle();
        waitingForSettings = true;
    }

    void SetFront(bool on) { if (front != null) { front.alpha = on ? 1f : 0f; front.interactable = on; front.blocksRaycasts = on; } }

    /// Back to the game: the HUD, the camera and the controls, the clock as it was.
    void Finish()
    {
        if (follow != null) follow.enabled = true;
        LundunClock clock = LundunClock.Instance;
        if (clock != null && hourWas >= 0f) clock.SetHour(hourWas);
        hourWas = -1f;
        if (vehicles != null) vehicles.LockControls(false);
        LundunHudSwitch.Show(this);
        if (ui != null) Destroy(ui);
        ui = null;
        Showing = false;
        Destroy(this);
    }

    // ------------------------------------------------------------------ UI
    void BuildUI()
    {
        ui = new GameObject("LundunTitle", typeof(RectTransform));
        ui.AddComponent<LundunHudSwitch.Keep>();
        Canvas c = ui.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 94;
        CanvasScaler sc = ui.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        ui.AddComponent<GraphicRaycaster>();
        RectTransform root = (RectTransform)ui.transform;

        // darker at the top and bottom, so the words read over any shot (and touches never reach the game)
        RawImage shade = Full(root, "Shade").gameObject.AddComponent<RawImage>();
        shade.texture = Gradient();
        black = Full(root, "Black").gameObject.AddComponent<Image>();
        black.color = Color.black; black.raycastTarget = false;

        RectTransform fr = Full(root, "Front");
        front = fr.gameObject.AddComponent<CanvasGroup>();

        logo = Text(fr, "LUNDUN", 150f, Color.white, new Vector2(0f, 230f), new Vector2(1600f, 170f));
        logo.characterSpacing = 38f; logo.fontStyle = FontStyles.Bold;
        Glow(logo, new Color(0.75f, 0.85f, 1f, 0.6f), 0.35f);
        logo2 = Text(fr, "AFTER DARK", 74f, Orange, new Vector2(0f, 105f), new Vector2(1600f, 90f));
        logo2.characterSpacing = 46f; logo2.fontStyle = FontStyles.Bold;
        Glow(logo2, new Color(1f, 0.45f, 0.05f, 0.85f), 0.6f);
        rule = Box(fr, "Rule", new Vector2(0f, 45f), new Vector2(620f, 4f), Orange);

        bool hasGame = LundunStory.Exists;
        RectTransform b = Pill(fr, hasGame ? "CONTINUE" : "START GAME", new Vector2(0f, -190f), new Vector2(620f, 124f), hasGame ? (System.Action)Continue : StartGame);
        if (hasGame)
        {
            line = Text(fr, Progress(), 28f, new Color(1f, 1f, 1f, 0.72f), new Vector2(0f, -290f), new Vector2(1200f, 44f));
            line.characterSpacing = 6f;
        }

        // Settings, top right
        RectTransform cog = Pill(fr, "SETTINGS", Vector2.zero, new Vector2(250f, 76f), OpenSettings, true);
        cog.anchorMin = cog.anchorMax = new Vector2(1f, 1f); cog.pivot = new Vector2(1f, 1f); cog.anchoredPosition = new Vector2(-40f, -36f);
        cog.GetComponentInChildren<TextMeshProUGUI>().fontSize = 26f;
    }

    /// "CHAPTER 2 · RUNNER  ·  £4,250"
    static string Progress()
    {
        LundunStoryData d = LundunStory.Data;
        string chapter;
        LundunMission next = LundunMissions.NextUp();
        if (next != null) { chapter = LundunChapters.For(next); if (string.IsNullOrEmpty(chapter)) chapter = "SIDE JOBS"; }
        else chapter = d.missionsDone > 0 ? "STORY COMPLETE" : "CHAPTER 1  ·  NEWCOMER";
        return chapter + "    ·    " + LundunWallet.Format(d.money);
    }

    static Texture2D gradient;
    static Texture2D Gradient()
    {
        if (gradient != null) return gradient;
        gradient = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "TitleShade" };
        for (int y = 0; y < 64; y++)
        {
            float v = y / 63f;
            float a = Mathf.Max(Mathf.Pow(1f - v, 2.2f) * 0.85f, Mathf.Pow(v, 3f) * 0.55f) + 0.08f;   // bottom darkest, a little at the top
            gradient.SetPixel(0, y, new Color(0.01f, 0.012f, 0.03f, a));
        }
        gradient.Apply();
        return gradient;
    }

    // ------------------------------------------------------------------ bits
    static RectTransform Full(RectTransform parent, string name)
    {
        RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        return r;
    }

    static TextMeshProUGUI Text(RectTransform parent, string s, float size, Color col, Vector2 at, Vector2 box)
    {
        RectTransform r = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = at; r.sizeDelta = box;
        TextMeshProUGUI t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (LundunHud.Instance != null && LundunHud.Instance.FontAsset != null) t.font = LundunHud.Instance.FontAsset;
        t.text = s; t.fontSize = size; t.color = col; t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
        return t;
    }

    /// TextMesh Pro's glow (its own material copy), for the neon.
    static void Glow(TextMeshProUGUI t, Color glow, float outer)
    {
        Material m = t.fontMaterial;                                  // an instance for this text
        if (m == null || !m.HasProperty(ShaderUtilities.ID_GlowColor)) return;
        m.EnableKeyword(ShaderUtilities.Keyword_Glow);
        m.SetColor(ShaderUtilities.ID_GlowColor, glow);
        m.SetFloat(ShaderUtilities.ID_GlowOuter, outer);
        m.SetFloat(ShaderUtilities.ID_GlowPower, 0.6f);
        t.fontMaterial = m;
    }

    static Image Box(RectTransform parent, string name, Vector2 at, Vector2 size, Color col)
    {
        RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = at; r.sizeDelta = size;
        Image i = r.gameObject.AddComponent<Image>(); i.color = col; i.raycastTarget = false;
        return i;
    }

    RectTransform Pill(RectTransform parent, string label, Vector2 at, Vector2 size, System.Action click, bool quiet = false)
    {
        RectTransform r = new GameObject("Button_" + label, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = at; r.sizeDelta = size;
        Image img = r.gameObject.AddComponent<Image>();
        img.sprite = LundunHudArt.Pill; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 0.6f;
        img.color = quiet ? new Color(1f, 1f, 1f, 0.14f) : Orange;
        Button b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(() => click());
        r.gameObject.AddComponent<LundunPressFX>();
        TextMeshProUGUI t = Text(r, label, 46f, quiet ? Color.white : new Color(0.08f, 0.05f, 0.02f), Vector2.zero, size);
        t.characterSpacing = 16f; t.fontStyle = FontStyles.Bold;
        t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
        return r;
    }
}
