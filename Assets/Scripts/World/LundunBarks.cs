using System.Runtime.CompilerServices;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// G8.2b: VOICED NPC LINES ("barks"). Short London lines at moments the game already has: bumped into or shoved,
/// a carjacked driver, panic at gunfire, a witness phoning the police, gangs watching, warning and kicking off, and
/// G8.4a's filmers, rubberneckers, cowerers, have-a-go heroes and their friends, and the bus queue when the bus comes.
///   lines    104 original lines (the table below), each written for one of 6 voices: three men (M1 young, M2 30s–40s,
///            M3 older) and three women (F1 young, F2 30s–40s, F3 older). Each speaker gets a voice that fits their
///            model (VoiceFor), so a woman never speaks with a man's voice. A small pitch shift per person (±5%) makes
///            six voices sound like more.
///   audio    Resources/Barks/<LINE_ID>.mp3 (e.g. Barks/PANIC_F1_A.mp3). Any line without a file still works as text.
///            Nothing to set up: drop the files in and they play.
///   text     a small speech bubble over the speaker's head (VOICES: VOICE + TEXT, the default), or none (VOICE ONLY),
///            or nothing at all (OFF). The gangs keep their existing message line instead of a bubble.
///   limits   only people within 25 m of James (35 m for a witness on the phone); at most 2 speaking at once; one
///            line every 0.8 s at most; a person speaks at most once every 6 s; the same line not again for 2 minutes;
///            nothing during a cutscene (the controls locked)
/// Story and Free Roam alike. Police, missions, scenes and saves are untouched.
public class LundunBarks : MonoBehaviour
{
    public static LundunBarks Instance { get; private set; }

    public enum Moment { Bumped, Shoved, Angry, Panic, WitnessGun, WitnessFight, WitnessCar, WitnessAny, GangLook, GangWarn, GangAttack, GangSpotted, Film, Watch, Cower, HaveAGo, BackUp, Bus }
    public enum Show { VoiceAndText, VoiceOnly, Off }

    public class Line { public string id, voice, text, direction; public Moment moment; }

    public const float Hear = 25f, HearWitness = 35f, PersonGap = 6f, LineGap = 120f, AnyGap = 0.8f;
    public const int MaxAtOnce = 2;
    const string PrefKey = "lad_voices";

    public static Show Setting
    {
        get { return (Show)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, 2); }
        set { PlayerPrefs.SetInt(PrefKey, (int)value); PlayerPrefs.Save(); }
    }

    // ------------------------------------------------------------------ the lines: "ID|voice|text|direction (for the recording script)"
    static readonly string[] Table =
    {
        // bumped into while walking
        "BUMP_M1_A|M1|Watch it, bruv.|irritated, quick, under the breath",
        "BUMP_M1_B|M1|Oi, mind yourself!|sharp, turning round",
        "BUMP_M2_A|M2|Excuse me, mate!|sarcastic, loud",
        "BUMP_M2_B|M2|Steady on.|tutting, more tired than angry",
        "BUMP_M3_A|M3|Look where you're going, son.|grumpy old man",
        "BUMP_M3_B|M3|Bloody hell...|startled, muttering",
        "BUMP_F1_A|F1|Erm, excuse me?!|outraged, rising pitch",
        "BUMP_F1_B|F1|Watch where you're walking, yeah?|annoyed, cool",
        "BUMP_F2_A|F2|No, no, don't worry, I'll move.|heavy sarcasm",
        "BUMP_F3_A|F3|Ooh! Mind my bag!|startled auntie",
        // shoved hard
        "SHOVE_M1_A|M1|Are you mad?!|shocked, angry",
        "SHOVE_M2_A|M2|What's your problem?!|angry, squaring up a little",
        "SHOVE_M3_A|M3|You could've knocked me over!|shaken, indignant",
        "SHOVE_F1_A|F1|Did you just push me?!|disbelief",
        "SHOVE_F2_A|F2|Oh my God, what is wrong with you?|shouting after him",
        "SHOVE_F3_A|F3|Hooligan!|outraged, shaking her fist",
        // a carjacked driver (or anyone squaring up after being wronged)
        "ANGRY_M1_A|M1|That's my car, bruv! Get out!|furious, running",
        "ANGRY_M1_B|M1|You're not getting away with that!|furious, out of breath",
        "ANGRY_M2_A|M2|Get out of my car! Now!|furious, commanding",
        "ANGRY_M2_B|M2|Somebody stop him!|shouting to the street",
        "ANGRY_M3_A|M3|That's my motor!|outraged, old-school",
        "ANGRY_F1_A|F1|Are you serious?! That's my car!|disbelief turning to rage",
        "ANGRY_F2_A|F2|Get out of my car!|screaming",
        "ANGRY_F3_A|F3|Thief! Somebody stop him!|shrill, to the street",
        // panic at gunfire
        "PANIC_M1_A|M1|Run! He's got a gun!|terrified, shouting",
        "PANIC_M1_B|M1|Nah nah nah, I'm out!|panicking, already running",
        "PANIC_M2_A|M2|Everybody get down!|urgent, loud",
        "PANIC_M2_B|M2|Move, move!|urgent",
        "PANIC_M3_A|M3|Oh my God!|frightened",
        "PANIC_F1_A|F1|Oh my days, run!|terrified",
        "PANIC_F1_B|F1|No no no no!|panic",
        "PANIC_F2_A|F2|Get inside! Get inside!|urgent, to others",
        "PANIC_F3_A|F3|Lord have mercy!|frightened",
        "PANIC_F3_B|F3|Help! Somebody help!|frightened, calling out",
        // a witness phoning the police (the text adds where; the audio stays general)
        "WITGUN_M2_A|M2|Police? There's a man with a gun!|urgent phone call, a bit breathless",
        "WITGUN_F2_A|F2|Hello, police? Someone's shooting!|frightened phone call",
        "WITGUN_M3_A|M3|Yes, police, please. Gunshots, right outside.|shaken but clear, phone call",
        "WITFIGHT_F1_A|F1|Police? A man's just attacked someone!|urgent phone call",
        "WITFIGHT_M1_A|M1|Yeah, police. There's a fight, some guy's going mad.|phone call, watching it happen",
        "WITCAR_F3_A|F3|Police? Someone's just stolen a car!|indignant phone call",
        "WITCAR_M2_A|M2|Hi, I need to report a car being taken. Right now.|phone call, quick",
        "WITANY_F2_A|F2|Police, please. Something's going on, you need to come.|worried phone call",
        "WITANY_M1_A|M1|Hello? Yeah, I need the police.|phone call, low voice",
        // gangs (the first lines are the existing message-line texts)
        "GLOOK_M1_A|M1|What you looking at?|hard stare, slow",
        "GLOOK_M1_B|M1|Oi! You lost?|calling over, mocking",
        "GLOOK_M1_C|M1|Wrong ends, bruv.|low, threatening",
        "GLOOK_M2_A|M2|Keep walking.|flat, threatening",
        "GLOOK_M2_B|M2|You got a problem?|stepping forward",
        "GLOOK_F1_A|F1|Who's this?|suspicious, to her mates",
        "GLOOK_F1_B|F1|Can I help you?|cold, sarcastic",
        "GWARN_M1_A|M1|Last chance. Move.|quiet, serious",
        "GWARN_M1_B|M1|You deaf? Go on!|aggressive",
        "GWARN_M2_A|M2|Don't make me ask again.|cold",
        "GWARN_F1_A|F1|Go on. Move.|cold, final warning",
        "GATT_M1_A|M1|Get him!|shouting, it's kicking off",
        "GATT_M1_B|M1|Run him!|shouting",
        "GATT_M2_A|M2|Draw it!|shouting to his mates",
        "GATT_F1_A|F1|Get him!|shouting",
        "GSPOT_M1_A|M1|That's him!|recognising, pointing",
        "GSPOT_M1_B|M1|It's him, from before!|recognising, to the group",
        "GSPOT_M2_A|M2|Oi! Remember us?|menacing",
        "GSPOT_F1_A|F1|That's the one!|pointing, to the group",
        // filming
        "FILM_M1_A|M1|Bro, I'm getting all of this.|excited, half-laughing",
        "FILM_M1_B|M1|Is this real? This is going online.|disbelief, excited",
        "FILM_M2_A|M2|Someone's going to want to see this.|to himself, phone up",
        "FILM_M3_A|M3|Unbelievable. Absolutely unbelievable.|tutting, filming anyway",
        "FILM_F1_A|F1|Oh my days, I'm recording!|excited",
        "FILM_F1_B|F1|Nah, the group chat needs to see this.|laughing",
        "FILM_F2_A|F2|I've got it all on video.|firm, a warning",
        "FILM_F3_A|F3|I'm filming you, young man!|scolding auntie",
        // rubbernecking
        "WATCH_M1_A|M1|Rah. That's a mess.|impressed, low",
        "WATCH_M2_A|M2|Is everyone alright?|concerned, calling over",
        "WATCH_M3_A|M3|In my day you'd get a clip round the ear.|grumbling",
        "WATCH_F1_A|F1|Oh my God, look at the car!|shocked",
        "WATCH_F2_A|F2|Someone call an ambulance!|urgent",
        "WATCH_F3_A|F3|Ooh, that's nasty.|wincing",
        // cowering
        "COWER_M1_A|M1|Please, please, please...|whispering, scared",
        "COWER_M2_A|M2|Stay down, stay down.|whispering, to himself",
        "COWER_M3_A|M3|Not today, not today...|whispering",
        "COWER_F1_A|F1|Oh my God, oh my God.|whispering, scared",
        "COWER_F2_A|F2|Please just go away.|whispering",
        "COWER_F3_A|F3|Lord, keep me safe.|whispered prayer",
        // have-a-go
        "HAVEAGO_M1_A|M1|Oi! Who do you think you are?|squaring up",
        "HAVEAGO_M1_B|M1|Pick on someone your own size!|squaring up, loud",
        "HAVEAGO_M2_A|M2|Right, that's enough!|stepping in, firm",
        "HAVEAGO_M2_B|M2|You want some? Come on then!|fired up",
        "HAVEAGO_M3_A|M3|I'm not having that!|old but game",
        "HAVEAGO_F1_A|F1|Leave them alone!|furious, stepping in",
        "HAVEAGO_F2_A|F2|You think you're hard, yeah?|furious",
        "HAVEAGO_F3_A|F3|You ought to be ashamed of yourself!|scolding auntie, marching over",
        // friends backing them up
        "BACKUP_M1_A|M1|I'm with you, bro!|running over",
        "BACKUP_M2_A|M2|Two of us now, mate.|cocky",
        "BACKUP_M3_A|M3|Go on, son!|cheering on",
        "BACKUP_F1_A|F1|I've got you!|running over",
        "BACKUP_F2_A|F2|Come on then!|fired up",
        "BACKUP_F3_A|F3|Give him what for!|egging on",
        // the bus queue, when the bus pulls in
        "BUS_M1_A|M1|Finally, man.|relieved, fed up",
        "BUS_M1_B|M1|Is this the one?|checking the front of the bus",
        "BUS_M2_A|M2|About time.|dry",
        "BUS_M3_A|M3|Twenty minutes I've been stood here.|grumbling",
        "BUS_F1_A|F1|Oh thank God.|relieved",
        "BUS_F2_A|F2|Watch, three of them'll turn up at once.|dry",
        "BUS_F2_B|F2|Typical.|sigh",
        "BUS_F3_A|F3|Took your time, driver!|calling to the driver, cheeky",
    };

    static Dictionary<Moment, List<Line>> lines;
    public static IEnumerable<Line> AllLines() { Load(); foreach (var kv in lines) foreach (Line l in kv.Value) yield return l; }

    static Moment MomentOf(string id)
    {
        string p = id.Substring(0, id.IndexOf('_'));
        switch (p)
        {
            case "BUMP": return Moment.Bumped; case "SHOVE": return Moment.Shoved; case "ANGRY": return Moment.Angry; case "PANIC": return Moment.Panic;
            case "WITGUN": return Moment.WitnessGun; case "WITFIGHT": return Moment.WitnessFight; case "WITCAR": return Moment.WitnessCar; case "WITANY": return Moment.WitnessAny;
            case "GLOOK": return Moment.GangLook; case "GWARN": return Moment.GangWarn; case "GATT": return Moment.GangAttack; case "GSPOT": return Moment.GangSpotted;
            case "FILM": return Moment.Film; case "WATCH": return Moment.Watch; case "COWER": return Moment.Cower; case "HAVEAGO": return Moment.HaveAGo;
            case "BACKUP": return Moment.BackUp; default: return Moment.Bus;
        }
    }

    static void Load()
    {
        if (lines != null) return;
        lines = new Dictionary<Moment, List<Line>>();
        foreach (string row in Table)
        {
            string[] f = row.Split('|');
            Line l = new Line { id = f[0], voice = f[1], text = f[2], direction = f.Length > 3 ? f[3] : "", moment = MomentOf(f[0]) };
            if (!lines.ContainsKey(l.moment)) lines[l.moment] = new List<Line>();
            lines[l.moment].Add(l);
        }
    }

    // ------------------------------------------------------------------ who sounds like what
    /// The voices that fit a person, from their model (the town's people are Ped_<look>_<n>). Women's models: Casual_1,
    /// Casual_2, Suit_2. G8.5a: Casual_3 is a man (it had women's voices). Anyone else unknown: a man's or a woman's
    /// voice by a coin toss that stays with them.
    public static string[] VoicesFor(GameObject who)
    {
        string n = who != null ? who.name : "";
        if (n.Contains("Street_")) return new[] { "M1" };
        if (n.Contains("Suit_1")) return new[] { "M2" };
        if (n.Contains("Work_")) return new[] { "M3", "M2" };
        if (n.Contains("Casual_1")) return new[] { "F1" };
        if (n.Contains("Casual_2")) return new[] { "F1", "F2" };
        if (n.Contains("Suit_2")) return new[] { "F2" };
        if (n.Contains("Casual_3")) return new[] { "M2", "M1" };                 // G8.5a: a man's model
        return (Hash(n) & 1) == 0 ? new[] { "M2", "M1" } : new[] { "F2", "F1" };
    }

    public static string VoiceFor(GameObject who)
    {
        string[] v = VoicesFor(who);
        return v[(int)(Hash(who != null ? RuntimeHelpers.GetHashCode(who).ToString() : "") % (uint)v.Length)];   // identity hash: no GetInstanceID (obsolete in Unity 6.6)
    }

    static uint Hash(string s) { unchecked { uint h = 2166136261; foreach (char c in s) { h ^= c; h *= 16777619; } return h; } }

    // ------------------------------------------------------------------ speaking
    class Speaking { public GameObject who; public Line line; public AudioSource src; public RectTransform bubble; public TextMeshProUGUI text; public float until; }

    private readonly List<Speaking> now = new List<Speaking>();
    private readonly Dictionary<string, float> lineUsed = new Dictionary<string, float>();
    private readonly Dictionary<GameObject, float> personUsed = new Dictionary<GameObject, float>();
    private float lastAny = -99f;
    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private readonly HashSet<string> missing = new HashSet<string>();
    private Canvas canvas;
    private VehicleSystem vehicles;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; lines = null; }

    public static LundunBarks Ensure()
    {
        if (Instance != null) return Instance;
        GameObject g = new GameObject("LundunBarks");
        return g.AddComponent<LundunBarks>();
    }

    void Awake() { if (Instance != null && Instance != this) { Destroy(gameObject); return; } Instance = this; Load(); }
    void OnDestroy() { if (Instance == this) Instance = null; }

    /// Say something for this moment, if it's allowed now. Returns the line said (or null). 'where' (a witness's street)
    /// is added to the text only. 'bubble' false: the caller shows the text its own way (the gangs' message line).
    public static Line Say(GameObject who, Moment m, string where = null, bool bubble = true)
    {
        if (who == null || Setting == Show.Off) return null;
        LundunBarks b = Ensure();
        return b.Speak(who, m, where, bubble);
    }

    /// The gangs: pick a line, voice it at 'who' (a member), and give the text back for the existing message line.
    /// Falls back to the given text when nobody can say it now (or VOICES is OFF), so the message line never changes.
    public static string Gang(GameObject who, Moment m, string fallback)
    {
        if (Setting == Show.Off || who == null) return fallback;
        Line l = Ensure().Speak(who, m, null, false);
        return l != null ? l.text : fallback;
    }

    Line Speak(GameObject who, Moment m, string where, bool bubble)
    {
        if (VehicleSystem.Locked) return null;                                   // a cutscene
        Vector3 james;
        if (!James(out james)) return null;
        float hear = m == Moment.WitnessGun || m == Moment.WitnessFight || m == Moment.WitnessCar || m == Moment.WitnessAny ? HearWitness : Hear;
        if (Flat(who.transform.position, james) > hear) return null;
        Tidy();
        if (now.Count >= MaxAtOnce || Time.unscaledTime - lastAny < AnyGap) return null;
        GameObject key = who;
        float t;
        if (personUsed.TryGetValue(key, out t) && Time.unscaledTime - t < PersonGap) return null;
        foreach (Speaking s in now) if (s.who == who) return null;
        Line line = Pick(m, VoicesFor(who), VoiceFor(who));
        if (line == null) return null;

        lastAny = Time.unscaledTime; personUsed[key] = Time.unscaledTime; lineUsed[line.id] = Time.unscaledTime;
        Speaking sp = new Speaking { who = who, line = line };
        float length = Mathf.Clamp(1.4f + line.text.Length * 0.05f, 1.8f, 4f);
        AudioClip clip = Clip(line.id);
        if (clip != null)
        {
            GameObject v = new GameObject("Voice");
            v.transform.SetParent(who.transform, false);
            v.transform.localPosition = Vector3.up * 1.6f;
            AudioSource a = v.AddComponent<AudioSource>();
            a.clip = clip; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 6f; a.maxDistance = hear + 10f;   // G8.2c: full volume out to 6 m, carries further
            a.pitch = 0.95f + (Hash(key.ToString()) % 100) / 1000f;              // ±5%, the same for this person
            a.volume = 1f; a.priority = 96; a.dopplerLevel = 0f;
            a.Play();
            sp.src = a;
            length = Mathf.Max(length, clip.length / Mathf.Max(0.5f, a.pitch) + 0.3f);
        }
        if (bubble && Setting == Show.VoiceAndText) Bubble(sp, string.IsNullOrEmpty(where) ? line.text : line.text + " " + where);
        sp.until = Time.unscaledTime + length;
        if (clip == null && sp.bubble == null) return line;                     // nothing to show or hear: still counted (no spam)
        now.Add(sp);
        return line;
    }

    /// A line for this moment in one of these voices (the person's own first), not used in the last 2 minutes.
    Line Pick(Moment m, string[] voices, string own)
    {
        List<Line> l;
        if (!lines.TryGetValue(m, out l)) return null;
        List<Line> ok = new List<Line>(), mine = new List<Line>();
        foreach (Line x in l)
        {
            if (System.Array.IndexOf(voices, x.voice) < 0 && x.voice[0] != own[0]) continue;     // same sex at least
            float t;
            if (lineUsed.TryGetValue(x.id, out t) && Time.unscaledTime - t < LineGap) continue;
            ok.Add(x);
            if (x.voice == own) mine.Add(x);
        }
        List<Line> from = mine.Count > 0 ? mine : ok.FindAll(x => System.Array.IndexOf(voices, x.voice) >= 0);
        if (from.Count == 0) from = ok;
        return from.Count > 0 ? from[Random.Range(0, from.Count)] : null;
    }

    AudioClip Clip(string id)
    {
        if (Setting == Show.Off) return null;
        AudioClip c;
        if (clips.TryGetValue(id, out c)) return c;
        if (missing.Contains(id)) return null;
        c = Resources.Load<AudioClip>("Barks/" + id);
        if (c == null) missing.Add(id); else clips[id] = c;
        return c;
    }

    void Tidy()
    {
        for (int i = now.Count - 1; i >= 0; i--)
        {
            Speaking s = now[i];
            if (s.who == null || !s.who.activeInHierarchy || Time.unscaledTime >= s.until || Dead(s.who))
            {
                if (s.src != null) Destroy(s.src.gameObject);
                if (s.bubble != null) Destroy(s.bubble.gameObject);
                now.RemoveAt(i);
            }
        }
    }

    static bool Dead(GameObject g) { Health h = g.GetComponent<Health>(); return h != null && h.IsDead; }

    bool James(out Vector3 at)
    {
        at = Vector3.zero;
        if (vehicles == null) vehicles = FindAnyObjectByType<VehicleSystem>();
        if (vehicles == null || vehicles.PlayerTarget == null) return false;
        at = vehicles.PlayerTarget.position;
        return true;
    }

    // ------------------------------------------------------------------ the speech bubble
    void Bubble(Speaking sp, string text)
    {
        if (canvas == null)
        {
            GameObject cg = new GameObject("BarksCanvas");
            cg.transform.SetParent(transform, false);
            canvas = cg.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 66;          // over the HUD, under pop-ups and pause
            CanvasScaler sc = cg.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
        }
        GameObject b = new GameObject("Bubble", typeof(RectTransform));
        b.transform.SetParent(canvas.transform, false);
        RectTransform r = (RectTransform)b.transform;
        r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = new Vector2(0.5f, 0f);
        Image bg = b.AddComponent<Image>();
        bg.sprite = LundunHudArt.Pill; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 1.4f;
        bg.color = new Color(0.05f, 0.05f, 0.07f, 0.82f); bg.raycastTarget = false;
        GameObject tg = new GameObject("Text", typeof(RectTransform));
        tg.transform.SetParent(b.transform, false);
        RectTransform tr = (RectTransform)tg.transform;
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(16f, 8f); tr.offsetMax = new Vector2(-16f, -8f);
        TextMeshProUGUI t = tg.AddComponent<TextMeshProUGUI>();
        if (LundunHud.Instance != null && LundunHud.Instance.FontAsset != null) t.font = LundunHud.Instance.FontAsset;
        t.text = text; t.fontSize = 24f; t.color = Color.white; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        Vector2 size = t.GetPreferredValues(text, 420f, 0f);
        r.sizeDelta = new Vector2(Mathf.Min(452f, size.x + 32f), size.y + 16f);
        sp.bubble = r; sp.text = t;
        Follow(sp);
    }

    void LateUpdate()
    {
        Tidy();
        foreach (Speaking s in now) if (s.bubble != null) Follow(s);
    }

    void Follow(Speaking s)
    {
        Camera cam = Camera.main;
        if (cam == null || canvas == null || s.who == null) return;
        Vector3 head = s.who.transform.position + Vector3.up * 2.15f;
        Vector3 sp = cam.WorldToScreenPoint(head);
        bool show = sp.z > 0.5f && sp.x > -40f && sp.x < Screen.width + 40f && sp.y > -40f && sp.y < Screen.height + 40f;
        if (s.bubble.gameObject.activeSelf != show) s.bubble.gameObject.SetActive(show);
        if (!show) return;
        float k = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        s.bubble.anchoredPosition = new Vector2(sp.x / k, sp.y / k);
        float fade = Mathf.Clamp01((s.until - Time.unscaledTime) / 0.3f);
        s.text.alpha = fade;
        s.bubble.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.07f, 0.82f * fade);
    }

    static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    // ------------------------------------------------------------------ for the witness's text: "On Rye Lane."
    /// The moment for a witness's call about this crime.
    public static Moment WitnessMoment(CrimeType type)
    {
        switch (type)
        {
            case CrimeType.Gunfire: return Moment.WitnessGun;
            case CrimeType.AssaultPedestrian: case CrimeType.AssaultOfficer: case CrimeType.KillPedestrian: case CrimeType.KillOfficer: return Moment.WitnessFight;
            case CrimeType.CarTheft: return Moment.WitnessCar;
            default: return Moment.WitnessAny;
        }
    }

    /// "On Rye Lane." (the nearest named road within 40 m, base city and expansions), or null.
    public static string Where(Vector3 p)
    {
        LundunNavigation nav = LundunNavigation.Instance;
        if (nav == null || nav.World == null) return null;
        float best = 40f; string name = null;
        Nearest(nav.World.roads, p, ref best, ref name);
        if (nav.World.expansion != null) Nearest(nav.World.expansion.roads, p, ref best, ref name);
        return name != null ? "On " + name + "." : null;
    }

    static void Nearest(LwRoad[] roads, Vector3 p, ref float best, ref string name)
    {
        if (roads == null) return;
        Vector2 q = new Vector2(p.x, p.z);
        foreach (LwRoad r in roads)
        {
            if (r == null || r.points == null || string.IsNullOrEmpty(r.name)) continue;
            for (int i = 0; i + 1 < r.points.Length; i++)
            {
                Vector2 a = new Vector2(r.points[i].x, r.points[i].z), b = new Vector2(r.points[i + 1].x, r.points[i + 1].z);
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
                float d = Vector2.Distance(q, a + ab * t);
                if (d < best) { best = d; name = r.name; }
            }
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [ContextMenu("Test: the nearest person says something")]
    void TestSay()
    {
        Vector3 j; if (!James(out j)) return;
        NPCBrain best = null; float bd = 25f;
        foreach (NPCBrain b in FindObjectsByType<NPCBrain>(FindObjectsSortMode.None))
        { float d = Flat(b.transform.position, j); if (b.isActiveAndEnabled && d < bd && d > 1.5f) { bd = d; best = b; } }
        if (best == null) { Debug.Log("[Barks] nobody within 25 m"); return; }
        personUsed.Clear(); lastAny = -99f;
        Line l = Speak(best.gameObject, (Moment)Random.Range(0, 18), null, true);
        Debug.Log("[Barks] " + best.name + " (" + VoiceFor(best.gameObject) + "): " + (l != null ? l.id + " \"" + l.text + "\"" + (Clip(l.id) != null ? " (audio)" : " (text only: no Barks/" + l.id + ".mp3 yet)") : "nothing (limits)"));
    }
#endif
}
