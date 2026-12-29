using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// S1: runs the story's missions (Story mode only; added by LundunStoryUI).
///   start markers  a yellow glow where each available mission starts, with its giver's letter on the minimap
///                  (K Kemi, M Marcus, T Tayo, F Uncle Femi, L Leah). G9c: its name floats over it as you come near;
///                  walk (or pull up and stop) into one, not wanted, and the mission starts: no card. Its name drops in
///                  letterboxed (LundunCinema). Difficulty is a setting (Settings → CONTROLS → MISSIONS)
///   during it      the objective line at the top, what people say at the bottom, a yellow marker (and the GPS route) for
///                  where to go, the city's own gangs, rough sleepers, bus queues, cyclists and patrols kept off its set
///                  pieces (LundunMissionZones). The pause menu's switch button becomes QUIT MISSION
///   failing        WASTED, BUSTED or the mission's own reason: G9c: MISSION FAILED and why across the middle, the game
///                  slowed right down behind, RETRY (from the last checkpoint the difficulty allows; free) or QUIT
///   passing        G9c: MISSION PASSED across the middle over the live game (the pay counting up, the medal, the time);
///                  saved at once. Seconds later the next mission's giver rings: the GPS route, and HOLD: GO NOW
public class LundunMissions : MonoBehaviour
{
    public static LundunMissions Instance { get; private set; }
    public static bool Running { get { return Instance != null && Instance.run != null; } }
    /// Phase 5: the optional objectives of the attempt running now, as lines for the pinned objective box ("" if none).
    public static string OptionalLines
    {
        get
        {
            LundunMissionRun r = CurrentRun;
            if (r == null || r.optionals.Count == 0) return "";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (LundunMissionRun.Optional o in r.optionals)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(o.done ? "<color=#59F273>DONE</color>  <s>" + o.label + "</s>" : "<color=#FFA82E>OPTIONAL</color>  " + o.label);
                if (o.bonus > 0 && !o.done) sb.Append("  <color=#59F273>+" + LundunWallet.Format(o.bonus) + "</color>");
            }
            return sb.ToString();
        }
    }
    /// Phase 3: a mission's card is up (the wardrobe keeps out of its way).
    /// G9c: there's no mission card any more (missions start when you step into their marker). Kept for its callers.
    public static bool CardOpen { get { return false; } }

    /// G9c: EASY / NORMAL / HARD for every mission, from Settings (was chosen on each mission's card). Kept in the save.
    public static LundunDifficulty Difficulty
    {
        get { return (LundunDifficulty)Mathf.Clamp(LundunSave.GetInt(DifficultyKey, 1), 0, 2); }
        set { LundunSave.SetInt(DifficultyKey, (int)value); LundunSave.Save(); }
    }
    const string DifficultyKey = "LundunDifficulty";
    /// V2f: the attempt that's running (null if none), for LundunCctv.
    public static LundunMissionRun CurrentRun { get { return Instance != null ? Instance.run : null; } }
    /// Guidance: the step on now (null between missions).
    public static LundunStep CurrentStep { get { return Instance != null && Instance.run != null && Instance.run.failed == null ? Instance.run.Current : null; } }
    private static bool skip;
    /// Guidance: how long a line stays up: an easy reading pace, at least 4 seconds.
    public static float ReadTime(string text)
    {
        int words = string.IsNullOrEmpty(text) ? 1 : text.Split(' ').Length;
        return Mathf.Clamp(1.4f + words * 0.36f, 4f, 10f);
    }
    /// Guidance: the subtitle was tapped (once).
    public static bool TakeSkip() { bool s = skip; skip = false; return s; }

    static readonly Color Ink = new Color(0.05f, 0.07f, 0.12f, 0.94f);
    static readonly Color Accent = new Color(1f, 0.66f, 0.18f);
    static readonly Color Dim = new Color(0.62f, 0.66f, 0.74f);
    static readonly Color MarkerYellow = new Color(1f, 0.8f, 0.15f);

    // who's who: their letter and colour
    static readonly Dictionary<string, Color> Colours = new Dictionary<string, Color>
    {
        { "JAMES", Color.white }, { "MARCUS", new Color(0.95f, 0.35f, 0.3f) }, { "TAYO", new Color(0.4f, 0.9f, 0.45f) },
        { "KEMI", new Color(0.78f, 0.5f, 1f) }, { "UNCLE FEMI", new Color(1f, 0.6f, 0.2f) }, { "LEAH", new Color(0.35f, 0.85f, 0.9f) },
        { "HOLLIS", new Color(0.75f, 0.78f, 0.82f) },
        { "KINGSLEY", new Color(0.85f, 0.2f, 0.25f) }, { "TOWER BLOCK KING", new Color(0.8f, 0.35f, 0.3f) }, { "RYE LANE RIDER", new Color(0.95f, 0.5f, 0.2f) },
        { "ELECTRIC YOUTH", new Color(0.95f, 0.82f, 0.1f) },
        { "ARMS DEALER", new Color(0.6f, 0.7f, 0.45f) },                                                       // v50
    };

    private LundunMissionRun run;
    private int checkpointAt;
    private Vector3 checkpointPos; private Quaternion checkpointRot;
    private CarController checkpointCar; private bool checkpointInCar; private Vector3 carPos; private Quaternion carRot;
    private readonly Dictionary<LundunMission, Transform> starts = new Dictionary<LundunMission, Transform>();
    private LundunMission declined;                    // G9c: just quit (or arrived by GO NOW): won't start until you've stepped away
    private Transform objectiveMarker;
    private bool routeSet;
    private readonly List<GameObject> leftovers = new List<GameObject>();     // people a passed mission leaves in the street

    // UI
    private GameObject canvasGo, failPanel;
    private TextMeshProUGUI objectiveText, subWho, subText;
    private RectTransform approach;                                 // G9c: the name over the nearest mission marker
    private TextMeshProUGUI approachTitle, approachWho;
    private RectTransform objectiveBox, subBox;
    private float subUntil;
    private bool failShown;
    private float timeScaleBefore = 1f;
    private static Material markerMat, parcelMat;

    void Awake() { Instance = this; }
    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        LundunMissionZones.Clear();
    }

    void OnEnable() { WastedSystem.Happened += OnWasted; BustedSystem.Happened += OnBusted; }
    void OnDisable() { WastedSystem.Happened -= OnWasted; BustedSystem.Happened -= OnBusted; }

    IEnumerator Start()
    {
        yield return null;                                       // the HUD and minimap first
        yield return null;
        BuildUI();
        LundunTrust.Recalc(false);                               // S5: trust from the choices made (and the defaults)
        foreach (LundunMission m in LundunMissionBook.All) MakeStart(m);
        // G9a: a brand-new game: One Last Favour plays straight away as the tutorial (beside Kemi at James's door)
        if (LundunGame.NewGameJustStarted)
        {
            LundunGame.NewGameJustStarted = false;
            LundunMission first = null;
            foreach (LundunMission m in LundunMissionBook.All) if (m.Id == FirstMissionId) first = m;
            if (first != null && first.Available(LundunStory.Data) && run == null) StartCoroutine(GoTo(first, true));
        }
    }

    /// G9a: the opening mission (the tutorial), and the flag that queues the "city's yours" card once it's passed or skipped.
    public const string FirstMissionId = "m01_one_last_favour";
    public const string CityCardFlag = "g9:city-card";

    /// G9a: SKIP TUTORIAL during One Last Favour (offered after its first minute): it counts as done, pays as passed
    /// (no medal), James stays where he is and the city's his.
    public void SkipTutorial()
    {
        if (run == null || run.mission.Id != FirstMissionId) return;
        LundunMission m = run.mission;
        if (run.failed == null) { LundunStep s = run.Current; if (s != null) s.End(run); }
        Clean(true);
        if (failPanel != null) failPanel.SetActive(false);
        if (Time.timeScale == 0f) Time.timeScale = timeScaleBefore;
        m.Tidy();
        run = null;
        LundunStoryData d = LundunStory.Data;
        string doneFlag = "done:" + m.Id;
        if (!d.flags.Contains(doneFlag)) { d.flags.Add(doneFlag); if (m.Story) d.missionsDone++; }
        if (!d.flags.Contains(CityCardFlag)) d.flags.Add(CityCardFlag);
        d.currentMission = "";
        LundunTrust.Recalc(false);
        LundunWallet.Earn(m.Reward, "Tutorial skipped");
        LundunStory.Write();
        RefreshStarts();
        ShowStarts(true);
        Toast("Tutorial skipped");
    }

    // ------------------------------------------------------------------ for steps and other systems
    /// A line of dialogue at the bottom of the screen (who = null hides it).
    /// Phone lines (they start "(phone)") ring the phone first (LundunPhone): the line shows after the ring, without
    /// the tag, while the caller's voice murmurs down the line.
    public static void Say(string who, string text, float seconds)
    {
        LundunMissions m = Instance;
        if (m == null || m.subBox == null) return;
        if (who == null) { m.subBox.gameObject.SetActive(false); m.subShowAt = 0f; LundunPhone.Quiet(); return; }
        bool phone = text != null && text.StartsWith("(phone)");
        if (phone) text = text.Substring(7).TrimStart();
        float delay = LundunPhone.Line(who, text, phone, seconds);
        Color c; if (!Colours.TryGetValue(who, out c)) c = Accent;
        m.subWho.text = who; m.subWho.color = c;
        m.subText.text = text;
        if (delay > 0f) { m.subBox.gameObject.SetActive(false); m.subShowAt = Time.time + delay; }
        else { m.subBox.gameObject.SetActive(true); m.subShowAt = 0f; }
        m.subUntil = Time.time + delay + seconds + 0.3f;
        m.lastDelay = delay;
    }

    /// The ring before a call's first line (0 if none): talk steps wait that much longer. Once.
    public static float TakeDelay() { if (Instance == null) return 0f; float d = Instance.lastDelay; Instance.lastDelay = 0f; return d; }
    private float subShowAt, lastDelay;
    /// A line is waiting for the phone to be answered.
    public static bool Ringing { get { return Instance != null && Instance.subShowAt > 0f; } }

    /// S4: is any start marker on show at a place 'test' accepts (LAGOS FOODS opens for a mission that starts inside it)?
    public static bool StartWhere(System.Func<Vector3, bool> test)
    {
        if (Instance == null || Running) return false;
        foreach (var kv in Instance.starts) if (kv.Value != null && kv.Value.gameObject.activeSelf && test(kv.Value.position)) return true;
        return false;
    }

    /// S2: someone's colour (their name on screen and their name tag).
    public static Color ColourOf(string who) { Color c; return who != null && Colours.TryGetValue(who, out c) ? c : Accent; }
    /// S2: a line is on screen right now (the crew don't talk over it).
    public static bool Talking { get { return Instance != null && Instance.subBox != null && (Instance.subBox.gameObject.activeSelf || Instance.subShowAt > 0f); } }

    /// S4: fail the mission now for 'why' (Marcus went down and nobody got to him). Applied on the next frame.
    public static void FailNow(string why) { if (Instance != null && Instance.run != null && Instance.pendingFail == null) Instance.pendingFail = why; }
    private string pendingFail;

    /// v50: an armed fight James isn't kitted for: lend him the best gun he hasn't got (taken back when the mission ends).
    public static void LendGun()
    {
        LundunWeapons w = LundunWeapons.Instance;
        if (w == null || !LundunGame.IsStory) return;
        LundunWeapons.Kind? k = w.LendForFight();
        if (k == null) return;
        string n = k == LundunWeapons.Kind.Smg ? "SMG" : k == LundunWeapons.Kind.Carbine ? "CARBINE" : "SHOTGUN";
        Toast("LOANER " + n + "\nFor this job only — swap from the weapon panel");
    }

    public static void Toast(string s) { if (LundunNavigation.Instance != null) LundunNavigation.Instance.ShowToast(s); }

    /// Enemies show as red dots on the minimap while they're a threat.
    public static void Mark(List<Health> people, bool on) { foreach (Health h in people) Mark(h, on); }
    public static void Mark(Health h, bool on)
    {
        LundunMinimap mm = FindAnyObjectByType<LundunMinimap>();
        if (mm == null || h == null) return;
        if (on) mm.Track(h.transform, new Color(1f, 0.25f, 0.2f), "", 12f, false); else mm.Untrack(h.transform);
    }

    public static Material ParcelMaterial
    {
        get
        {
            if (parcelMat == null)
            {
                parcelMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "MissionParcel" };
                Color c = new Color(0.62f, 0.45f, 0.25f);
                parcelMat.SetColor("_BaseColor", c); parcelMat.color = c;
                parcelMat.EnableKeyword("_EMISSION"); parcelMat.SetColor("_EmissionColor", new Color(0.5f, 0.38f, 0.1f));
            }
            return parcelMat;
        }
    }

    // ------------------------------------------------------------------ start markers
    void MakeStart(LundunMission m)
    {
        if (!m.Available(LundunStory.Data) && !replaying.Contains(m.Id)) return;
        Transform t = Glow("Start_" + m.Id, LundunMissionRun.Ground(m.StartAt), 1.3f, 2.4f);
        starts[m] = t;
        LundunMinimap mm = FindAnyObjectByType<LundunMinimap>();
        Color c; if (!Colours.TryGetValue(m.Giver, out c)) c = MarkerYellow;
        if (mm != null) mm.Track(t, c, m.Giver.Substring(0, 1) == "U" ? "F" : m.Giver.Substring(0, 1), 26f, false);
        GiverWaits(m, t);
    }

    /// S2: the mission's giver stands just beside its start marker, facing the way it faces (out from the door).
    static void GiverWaits(LundunMission m, Transform marker)
    {
        if (marker == null || !LundunCast.Has(m.Giver)) return;
        // S8: one person can't wait in two places: a story mission's giver waits there, not at their side job
        if (!m.Story && Instance != null)
            foreach (var kv in Instance.starts) if (kv.Key != m && kv.Key.Story && kv.Key.Giver == m.Giver && kv.Value != null) return;
        Vector3 f = m.GiverFacing; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, f);
        LundunCrew.Wait(m.Giver, marker.position + side * 1.6f + f * 0.4f, Quaternion.LookRotation(f).eulerAngles.y);
    }

    void ShowStarts(bool on)
    {
        foreach (var kv in starts) if (kv.Value != null) kv.Value.gameObject.SetActive(on);
        if (!on) LundunCrew.ClearWaits();                                       // S2: givers not taken along wander off
        else foreach (var kv in starts) GiverWaits(kv.Key, kv.Value);
    }

    void Update()
    {
        if (subBox != null && subShowAt > 0f && Time.time >= subShowAt) { subShowAt = 0f; subBox.gameObject.SetActive(true); }   // picked up
        if (subBox != null && subBox.gameObject.activeSelf && Time.time > subUntil) subBox.gameObject.SetActive(false);
        for (int i = leftovers.Count - 1; i >= 0; i--)
        {
            GameObject g = leftovers[i];
            Camera cam = Camera.main;
            if (g == null) { leftovers.RemoveAt(i); continue; }
            if (cam != null && !LundunView.CanSee(cam, g.transform.position) && (g.transform.position - cam.transform.position).sqrMagnitude > 60f * 60f)
            { Destroy(g); leftovers.RemoveAt(i); }
        }

        // G9b: nothing starts under the title screen (James loads beside One Last Favour's marker)
        if (run == null) { LundunCrew.HangBack = false; pendingFail = null; if (!LundunTitleScreen.Showing) { WatchStarts(); OfferGoNow(); } return; }
        if (pendingFail != null && run.failed == null) { run.Fail(pendingFail); pendingFail = null; EndAttempt(); return; }
        if (run.failed != null) { if (!failShown && !VehicleSystem.Locked && !Dead()) ShowFail(); return; }

        WantedSystem w = WantedSystem.Instance;
        if (w != null && w.Stars > 0) run.wanted = true;

        LundunStep s = run.Current;
        if (s == null) return;
        LundunCrew.HangBack = s is LundunFight || (s is LundunIf && ((LundunIf)s).Inner is LundunFight);     // S5: a fight that might not happen
        bool done = s.Tick(run);
        if (run.failed != null) { EndAttempt(); return; }
        Objective(s.objective);
        if (done) Next();
    }

    static bool Dead() { return PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead; }

    /// G9c: walk (or pull up and stop) into a mission's marker and it starts: no card. Its name floats over the marker
    /// as you come near (22 m).
    void WatchStarts()
    {
        Transform j = LundunMissionRun.James();
        LundunMission near = null; float nearD = 22f;
        if (j != null && !VehicleSystem.Locked && !Dead())
        {
            WantedSystem w = WantedSystem.Instance;
            bool wanted = w != null && w.Stars > 0;
            VehicleSystem vs = FindAnyObjectByType<VehicleSystem>();
            foreach (var kv in starts)
            {
                if (kv.Value == null) continue;
                float d = LundunMissionRun.FlatDistance(j.position, kv.Value.position);
                if (d < nearD) { nearD = d; near = kv.Key; }
                if (declined == kv.Key) { if (d > 7f) declined = null; continue; }
                if (d > 3f || wanted) continue;
                if (vs != null && vs.IsDriving && vs.PlayerSpeed > 2.5f) continue;     // pull up and stop
                ShowApproach(null);
                Begin(kv.Key);
                return;
            }
        }
        ShowApproach(near);
    }

    void ShowApproach(LundunMission m)
    {
        if (approach == null) return;
        Camera cam = Camera.main;
        Transform at = m != null && starts.ContainsKey(m) ? starts[m] : null;
        if (at == null || cam == null || Time.timeScale == 0f) { approach.gameObject.SetActive(false); return; }
        Vector3 sp = cam.WorldToScreenPoint(at.position + Vector3.up * 3f);
        if (sp.z <= 0f) { approach.gameObject.SetActive(false); return; }
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvasGo.transform, sp, null, out local);
        approach.anchoredPosition = local;
        approachTitle.text = m.Title.ToUpperInvariant();
        Color gc; if (!Colours.TryGetValue(m.Giver, out gc)) gc = Accent;
        approachWho.text = m.Giver; approachWho.color = gc;
        approach.gameObject.SetActive(true);
    }

    // ------------------------------------------------------------------ running
    void Begin(LundunMission m)
    {
        LundunHaptics.Light();
        ShowApproach(null);
        goNow = null;
        run = new LundunMissionRun(m, Difficulty);
        m.Build(run);
        checkpointAt = 0;
        SaveCheckpointPose();
        StartAt(0);
        LundunStory.Data.currentMission = m.Id;
        LundunStory.MarkDirty();
        // G9c: its name drops in, letterboxed (One Last Favour has its own cold open)
        if (m.Id != FirstMissionId)
        {
            Color gc; if (!Colours.TryGetValue(m.Giver, out gc)) gc = Accent;
            LundunCinema.TitleDrop(LundunChapters.For(m), m.Giver, gc, m.Title);
        }
    }

    /// Start (or restart) the attempt at step 'from'.
    void StartAt(int from)
    {
        run.startedAt = Time.time;
        LundunMissionZones.Clear();
        foreach (var z in run.zones) LundunMissionZones.Add(z.Key, z.Value);
        ShowStarts(false);
        objectiveBox.gameObject.SetActive(true);
        // S2: who should be with James by this point (starting again from a checkpoint after they joined)
        for (int i = 0; i < from && i < run.steps.Count; i++)
        {
            LundunSetup setup = run.steps[i] as LundunSetup;                    // S3: every set-up step (people, the shop, cars)
            if (setup != null) setup.Apply(run);
        }
        run.index = from - 1;
        Next();
    }

    void Next()
    {
        LundunStep old = run.Current;
        if (old != null) old.End(run);
        run.index++;
        LundunStep s = run.Current;
        if (s == null) { Pass(); return; }
        if (run.index > 0 && run.UsesCheckpoint(s.checkpoint)) { checkpointAt = run.index; SaveCheckpointPose(); }
        s.Begin(run);
        PointAt(s);
        Objective(s.objective);
        if (LundunGuide.Instance != null && !string.IsNullOrEmpty(s.objective)) LundunGuide.Instance.Announce(s.objective);   // guidance: big, then pinned
    }

    /// S8: a step moved its marker (the next drop): show it again.
    public static void Repoint()
    {
        if (Instance == null || Instance.run == null || Instance.run.Current == null) return;
        Instance.PointAt(Instance.run.Current);
    }

    /// The marker and GPS route for the step (none if it has none).
    void PointAt(LundunStep s)
    {
        if (objectiveMarker != null) { LundunMinimap mm = FindAnyObjectByType<LundunMinimap>(); if (mm != null) mm.Untrack(objectiveMarker); Destroy(objectiveMarker.gameObject); objectiveMarker = null; }
        LundunNavigation nav = LundunNavigation.Instance;
        if (routeSet && nav != null) { nav.Clear(); routeSet = false; }
        if (!s.hasMarker) return;
        objectiveMarker = Glow("Objective", s.marker, Mathf.Max(0.9f, s.markerRadius * 0.45f), 3f);
        LundunMinimap map = FindAnyObjectByType<LundunMinimap>();
        if (map != null) map.Track(objectiveMarker, MarkerYellow, "", 22f, true);
        bool far = LundunMissionRun.James() != null && LundunMissionRun.FlatDistance(LundunMissionRun.James().position, s.marker) > 40f;
        if (s.air && nav != null) { nav.SetStraight(s.marker, s.objective); routeSet = true; }                   // S8: flying
        else if ((s.route || far) && nav != null) { nav.SetDestination(s.marker, s.objective); routeSet = true; }   // guidance: a route whenever it's a walk
    }

    void SaveCheckpointPose()
    {
        VehicleSystem vs = FindAnyObjectByType<VehicleSystem>();
        PlayerHealth ph = PlayerHealth.Instance;
        if (vs == null || ph == null || ph.Body == null) return;
        checkpointCar = vs.CurrentCar;
        checkpointInCar = checkpointCar != null;
        if (checkpointInCar)
        {
            carPos = checkpointCar.transform.position; carRot = checkpointCar.transform.rotation;
            checkpointPos = carPos + checkpointCar.transform.right * 1.9f;          // beside the driver's door
            checkpointRot = Quaternion.Euler(0f, carRot.eulerAngles.y, 0f);
        }
        else { checkpointPos = ph.Body.position; checkpointRot = Quaternion.Euler(0f, ph.Body.eulerAngles.y, 0f); }
    }

    /// Back to the checkpoint: police gone, health full, James where he was (and his car beside him, if he had one).
    void ToCheckpoint()
    {
        VehicleSystem vs = FindAnyObjectByType<VehicleSystem>();
        PlayerHealth ph = PlayerHealth.Instance;
        try { if (WantedSystem.Instance != null) WantedSystem.Instance.ClearWanted(); } catch (System.Exception e) { Debug.LogException(e); }
        try { PoliceAI.ClearAll(); } catch (System.Exception e) { Debug.LogException(e); }
        if (vs != null && vs.IsDriving) vs.ExitCar();
        // he was driving: the same car if it's still in one piece, otherwise his own (the Kestrel); on foot: no car
        CarController car = null;
        if (checkpointInCar)
        {
            car = checkpointCar;
            VehicleHealth cvh = car != null ? car.GetComponent<VehicleHealth>() : null;
            if (car == null || (cvh != null && cvh.IsWrecked))
            {
                Transform k = LundunPlaces.Instance != null ? LundunPlaces.Instance.Kestrel : null;
                car = k != null ? k.GetComponent<CarController>() : null;
                VehicleHealth kvh = car != null ? car.GetComponent<VehicleHealth>() : null;
                if (kvh != null && kvh.IsWrecked) car = null;                          // both gone: on foot it is
            }
        }
        if (car != null)
        {
            Rigidbody rb = car.GetComponent<Rigidbody>();
            Vector3 at = carPos + Vector3.up * 0.4f;
            car.transform.SetPositionAndRotation(at, carRot);
            if (rb != null) { rb.position = at; rb.rotation = carRot; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            VehicleHealth vh = car.GetComponent<VehicleHealth>();
            if (vh != null && !vh.IsWrecked) vh.Repair();
        }
        if (ph != null && ph.Body != null)
        {
            CharacterController cc = ph.Body.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            ph.Body.SetPositionAndRotation(checkpointPos + Vector3.up * 0.1f, checkpointRot);
            if (cc != null) cc.enabled = true;
            ph.ResetHealth();
        }
    }

    void Objective(string s)
    {
        if (objectiveText == null) return;
        if (LundunGuide.Instance != null)                                       // guidance: the pinned box under the minimap
        {
            LundunGuide.Instance.Pin(s);
            if (objectiveBox.gameObject.activeSelf) objectiveBox.gameObject.SetActive(false);
            return;
        }
        if (objectiveText.text != s) objectiveText.text = s;
        objectiveBox.gameObject.SetActive(!string.IsNullOrEmpty(s));
    }

    // ------------------------------------------------------------------ failing, retrying, quitting, passing
    void OnWasted() { if (run != null) { run.Fail("You were wasted"); EndAttempt(); } }
    void OnBusted() { if (run != null) { run.Fail("You were busted"); EndAttempt(); } }

    /// Stop this attempt: clear what it spawned and its markers (the fail screen comes once any WASTED / BUSTED
    /// screen has finished).
    void EndAttempt()
    {
        LundunStep s = run.Current;
        if (s != null) s.End(run);
        Clean(false);
        failShown = false;
    }

    void Clean(bool keepVisiblePeople)
    {
        Say(null, null, 0f);
        LundunCrew.HangBack = false;
        if (keepVisiblePeople) foreach (string who in run.crew) LundunCrew.Leave(who);       // passed / quit: they walk off
        else LundunCrew.LeaveAll(true);                                                    // failed: gone (retry brings them back)
        run.crew.Clear();
        // S3: whatever the mission switched on
        LundunCrew.ClearStaged();
        LundunCrew.DisarmAll();                                                 // S4: guns given for the mission
        LundunChaseCar.Clear();                                                 // S4: enemy cars
        LundunStoryShop.MissionOpen = false;
        LundunTube.ForcedTo = null;                                             // S5: following someone down the Tube
        LundunRoadblocks.MissionFromStars = 0;
        LundunRobbery.MissionStore = null; LundunRobbery.MissionCash = 0;
        LundunArches.MissionInside = false;                                     // S8: Warehouse 9's floor
        LundunFlyHeli.LetGoAll();                                               // S8: the helicopter (James back on his feet)
        LundunWheel.SpeedScale = 1f;                                            // S9a: the Wheel back to its own pace
        if (LundunWeapons.Instance != null && LundunWeapons.Instance.ReturnLoans()) Toast("Loaner handed back");   // v50
        if (LundunTrain.Instance != null) LundunTrain.Instance.StopHolding();
        LundunMissionZones.Clear();
        if (objectiveMarker != null) { LundunMinimap mm = FindAnyObjectByType<LundunMinimap>(); if (mm != null) mm.Untrack(objectiveMarker); Destroy(objectiveMarker.gameObject); objectiveMarker = null; }
        if (routeSet && LundunNavigation.Instance != null) { LundunNavigation.Instance.Clear(); routeSet = false; }
        if (objectiveBox != null) objectiveBox.gameObject.SetActive(false);
        LundunMinimap map = FindAnyObjectByType<LundunMinimap>();
        Camera cam = Camera.main;
        foreach (GameObject g in run.spawned)
        {
            if (g == null) continue;
            if (map != null) map.Untrack(g.transform);
            Health h = g.GetComponent<Health>();
            bool person = h != null;
            // people someone can see stay (and go once out of sight); everything else goes now
            if (keepVisiblePeople && person && cam != null && LundunView.CanSee(cam, g.transform.position))
            {
                LundunAngryDriver ad = g.GetComponent<LundunAngryDriver>(); if (ad != null) Destroy(ad);
                leftovers.Add(g);
            }
            else Destroy(g);
        }
        run.spawned.Clear();
    }

    /// S3: a car the mission made, now it's done with: James keeps it if he's in it; one in view goes once nobody's
    /// looking; otherwise it goes now.
    public static void LetGo(GameObject car)
    {
        if (car == null) return;
        VehicleSystem vs = FindAnyObjectByType<VehicleSystem>();
        if (vs != null && vs.CurrentCar != null && vs.CurrentCar.gameObject == car) return;
        Camera cam = Camera.main;
        if (Instance != null && cam != null && LundunView.CanSee(cam, car.transform.position)) { Instance.leftovers.Add(car); return; }
        Destroy(car);
    }

    /// S5: missions played again (from the pause menu's CREW page): their start markers come back until passed.
    private static readonly HashSet<string> replaying = new HashSet<string>();
    public static bool Replaying(string id) { return replaying.Contains(id); }

    /// S5: play a passed mission again (its start marker comes back, its giver waits there). The choice in it is made
    /// again, and trust follows the new choice. False if a mission's on or it hasn't been passed.
    public static bool Replay(string id)
    {
        if (Instance == null || Running || !LundunMissionBook.Done(LundunStory.Data, id)) return false;
        replaying.Add(id);
        Instance.RefreshStarts();
        return true;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// TEST only (not compiled into release builds): straight to any mission, from the pause menu's MISSIONS tab. Quits
    /// the one that's on, fills in the story before it as if it had been played (missions done; choices you haven't made:
    /// M05 pay, M07 fight, M08 let him go, M11 service gate), then starts it beside its giver. It changes this save.
    public static bool SkipToForTest(string id)
    {
        LundunMissions me = Instance;
        LundunStoryData d = LundunStory.Data;
        if (me == null || d == null || !LundunGame.IsStory || LundunTitleScreen.Showing || Dead()) return false;
        List<LundunMission> all = LundunMissionBook.All;
        LundunMission m = all.Find(x => x.Id == id);
        if (m == null) return false;
        if (me.run != null) me.Quit();
        me.goNow = null;

        // how much of the story comes before it (a side job: the mission that opens it)
        string opensAfter = id == "m13_kemis_deliveries" ? "m03_no_way_home" : id == "m14_prove_yourself" ? "m05_uncles_rules"
                          : id == "m15_warehouse_9" ? "m10_open_for_business" : null;
        int before = opensAfter == null ? all.IndexOf(m) : all.FindIndex(x => x.Id == opensAfter) + 1;
        for (int i = 0; i < before; i++)
        {
            string done = "done:" + all[i].Id;
            if (!all[i].Story || d.flags.Contains(done)) continue;
            d.flags.Add(done); d.missionsDone++;
        }
        if (before >= 5 && !LundunTrust.Made("choice:m05")) d.flags.Add("choice:m05:a");
        if (before >= 7 && !LundunTrust.Made("choice:m07")) d.flags.Add("choice:m07:b");
        if (before >= 8 && !LundunTrust.Made("choice:m08")) d.flags.Add("choice:m08:b");
        if (before >= 11 && M11FamilyMeeting.WayIn < 0) d.flags.Add("m11:way:1");
        // LAGOS FOODS: smashed from the end of M08 until M10 puts it right (and puts a camera up)
        d.flags.Remove(LundunStoryShop.SmashedFlag);
        if (before == 8 || before == 9) d.flags.Add(LundunStoryShop.SmashedFlag);
        if (before >= 10 && !d.flags.Contains(LundunStoryShop.CameraFlag)) d.flags.Add(LundunStoryShop.CameraFlag);
        if (id == "m05_uncles_rules" && LundunWallet.Cash < 1000) LundunWallet.Earn(1000 - LundunWallet.Cash, "Test cash");   // so PAY can be picked

        // the hour it would have had, following on from the mission before
        foreach (string[] c in Chains.Values)
        {
            float h;
            if (c[0] == id && LundunClock.Instance != null && float.TryParse(c[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out h))
                LundunClock.Instance.SetHour(h);
        }
        if (LundunMissionBook.Done(d, id)) replaying.Add(id);
        LundunTrust.Recalc(false);
        LundunStory.Write();
        me.RefreshStarts();
        me.StartCoroutine(me.GoTo(m, true));
        return true;
    }
#endif

    /// S3: start markers again, for whatever's available now (after a mission's passed).
    void RefreshStarts()
    {
        LundunMinimap mm = FindAnyObjectByType<LundunMinimap>();
        foreach (var kv in starts) if (kv.Value != null) { if (mm != null) mm.Untrack(kv.Value); Destroy(kv.Value.gameObject); }
        starts.Clear();
        foreach (LundunMission m in LundunMissionBook.All) MakeStart(m);
    }

    /// G9c: MISSION FAILED across the middle, why under it, the game slowed right down behind; RETRY / QUIT at the
    /// bottom (no black page).
    void ShowFail()
    {
        failShown = true;
        timeScaleBefore = 1f;
        Time.timeScale = FailSlowMo;
        LundunCinema.Banner("MISSION FAILED", new Color(1f, 0.35f, 0.3f), run.failed, Color.white, "", 0, 0f, true);
        failPanel.SetActive(true);
    }
    const float FailSlowMo = 0.15f;

    void Retry()
    {
        failPanel.SetActive(false);
        LundunCinema.HideBanner();
        Time.timeScale = timeScaleBefore;
        LundunMission m = run.mission;
        int from = checkpointAt;
        run = new LundunMissionRun(m, Difficulty);
        m.Build(run);
        ToCheckpoint();
        StartAt(from);
    }

    /// QUIT from the fail screen or the pause menu: back to free roam (the mission can be started again).
    public void Quit()
    {
        if (run == null) return;
        if (run.failed == null) { LundunStep s = run.Current; if (s != null) s.End(run); Clean(true); }
        if (failPanel != null && failPanel.activeSelf) { failPanel.SetActive(false); LundunCinema.HideBanner(); }
        if (Time.timeScale == 0f || Time.timeScale == FailSlowMo) Time.timeScale = timeScaleBefore;
        declined = run.mission;                                                // G9c: not again till you've stepped away
        run.mission.Tidy();                                                    // S3: its cars
        run = null;
        LundunStory.Data.currentMission = "";
        LundunStory.MarkDirty();
        ShowStarts(true);
        Toast("Mission abandoned");
    }

    /// S8: a mission's been passed (its id, the medal): daily challenges listen.
    public static event System.Action<string, int> Passed;

    void Pass()
    {
        LundunMission m = run.mission;
        int medal = Mathf.Clamp(m.Medal(run), 0, 3);
        if (run.difficulty == LundunDifficulty.Easy) medal = Mathf.Min(medal, 2);   // gold needs Normal or Hard
        try { Passed?.Invoke(m.Id, medal); } catch (System.Exception e) { Debug.LogException(e); }
        long bonus = run.OptionalBonus;                                         // Phase 5: optional objectives (not scaled)
        long pay = (long)Mathf.Round(m.Reward * run.RewardScale) + bonus;
        int secs = Mathf.Max(1, Mathf.RoundToInt(run.Elapsed));
        Clean(true);
        LundunStoryData d = LundunStory.Data;
        string doneFlag = "done:" + m.Id;
        bool first = !d.flags.Contains(doneFlag);
        if (first) { d.flags.Add(doneFlag); if (m.Story) d.missionsDone++; }
        if (first && m.Id == FirstMissionId && !d.flags.Contains(CityCardFlag)) d.flags.Add(CityCardFlag);   // G9a: "the city's yours" next
        string medalKey = "medal:" + m.Id + ":";
        int best = 0;
        foreach (string s in d.medals) if (s.StartsWith(medalKey)) { int v; if (int.TryParse(s.Substring(medalKey.Length), out v)) best = Mathf.Max(best, v); }
        if (medal > best) { d.medals.RemoveAll(s => s.StartsWith(medalKey)); d.medals.Add(medalKey + medal); }
        // S6: the best time too (kept with the medals: "time:<id>:<seconds>")
        int bestTime = BestTime(m.Id);
        bool newBest = !first && (medal > best || (bestTime > 0 && secs < bestTime));
        if (bestTime <= 0 || secs < bestTime) { string tk = "time:" + m.Id + ":"; d.medals.RemoveAll(s => s.StartsWith(tk)); d.medals.Add(tk + secs); }
        d.currentMission = "";
        replaying.Remove(m.Id);                                                // S5
        LundunTrust.Recalc(false);
        LundunWallet.Earn(pay, "Mission passed");
        LundunStory.Write();
        m.Tidy();                                                              // S3: its cars
        run = null;

        // G9c: MISSION PASSED over the live game (the money counting up, the medal and time); no page, no pause
        string medalName = medal == 3 ? "GOLD" : medal == 2 ? "SILVER" : medal == 1 ? "BRONZE" : "";
        string medalHex = medal == 3 ? "#FFD140" : medal == 2 ? "#CCD6E6" : "#D98C4D";
        string sub = (medalName.Length > 0 ? "<color=" + medalHex + ">" + medalName + "</color>     " : "") + Clock(secs) + (newBest ? "     NEW BEST!" : "");
        LundunCinema.Banner("MISSION PASSED", Accent, bonus > 0 ? "  <size=55%>incl. " + LundunWallet.Format(bonus) + " optional</size>" : "",
                            new Color(0.35f, 0.95f, 0.45f), sub, pay, 4.5f);
        LundunHaptics.Medium();
        RefreshStarts();                                                       // S3: the next mission's marker
        StartCoroutine(AfterPass(m, first));
    }

    // ------------------------------------------------------------------ G9c: after a pass, the next one rings
    private LundunMission goNow;
    private float goNowUntil, goNowHeld;
    const float RingAfter = 7f, GoNowFor = 20f, GoNowHold = 0.6f, BannerSeconds = 4.8f;

    /// G9d: missions that carry straight on from the one before (the same night, the next morning): the next mission's
    /// id, the caption over black, and the hour to set ("" leaves the clock alone). Change the pairs here.
    static readonly Dictionary<string, string[]> Chains = new Dictionary<string, string[]>
    {
        { "m02_easy_money",     new[] { "m03_no_way_home",       "MOMENTS LATER",    "" } },
        { "m07_home_turf",      new[] { "m08_blood_is_thicker",  "LATER THAT NIGHT", "" } },
        { "m09_paper_trail",    new[] { "m10_open_for_business", "THE NEXT MORNING", "9.5" } },
        { "m11_family_meeting", new[] { "m12_lundun_after_dark", "THAT NIGHT",       "21.5" } },
    };

    /// G9d: the chapter titles, after the last mission of the chapter before (Chapter 3's is M05's own preview).
    static readonly Dictionary<string, string[]> ChapterAfter = new Dictionary<string, string[]>
    {
        { "m03_no_way_home",      new[] { "CHAPTER 2", "RUNNER",    "Trusted with jobs. Owes a favour." } },
        { "m08_blood_is_thicker", new[] { "CHAPTER 4", "OPERATOR",  "He plans. The family follows." } },
        { "m11_family_meeting",   new[] { "CHAPTER 5", "KINGMAKER", "Everyone waits on his call." } },
    };

    /// Black, the caption, the clock moved on if it says, then the next mission starts beside its giver.
    System.Collections.IEnumerator RollOn(LundunMission next, string caption, string hour)
    {
        goNow = null;
        yield return LundunCinema.Black(true, 0.6f);                          // to black
        LundunCinema.Caption("", "<size=180%><b>" + caption + "</b></size>", 1f); // the words, on black (under the fade)
        float h;
        if (!string.IsNullOrEmpty(hour) && float.TryParse(hour, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out h) && LundunClock.Instance != null)
            LundunClock.Instance.SetHour(h);
        yield return LundunCinema.Black(false, 0.35f);                         // the words fade up
        yield return new WaitForSecondsRealtime(2.2f);
        yield return LundunCinema.Black(true, 0.3f);                           // and away
        LundunCinema.HideCaption();
        yield return GoTo(next, true);                                         // James by the giver; the mission begins
        yield return LundunCinema.Black(false, 0.5f);
    }

    /// A few seconds after MISSION PASSED (once the banner's gone and you're still free), whoever has the next mission
    /// rings: the GPS route goes on, and for a while HOLD: GO NOW takes you straight there. Or just carry on.
    /// G9d: the first time through, a chapter's last mission is followed by the next chapter's title, and a story beat
    /// that carries straight on rolls into the next mission (Chains).
    System.Collections.IEnumerator AfterPass(LundunMission passed, bool first)
    {
        yield return new WaitForSecondsRealtime(BannerSeconds);
        while (Time.timeScale == 0f || LundunCinema.BannerShowing) yield return null;
        if (run != null) yield break;
        string[] ch;
        if (first && ChapterAfter.TryGetValue(passed.Id, out ch) && !Dead())
        {
            LundunMission nx = NextUp();
            Vector3 over = nx != null ? LundunMissionRun.Ground(nx.StartAt) : (LundunMissionRun.James() != null ? LundunMissionRun.James().position : Vector3.zero);
            yield return LundunCinema.Chapter(ch[0], ch[1], ch[2], over);
        }
        string[] chain;
        if (first && Chains.TryGetValue(passed.Id, out chain) && run == null && !Dead())
        {
            LundunMission nx = NextUp();
            if (nx != null && nx.Id == chain[0] && nx.Available(LundunStory.Data)) { yield return RollOn(nx, chain[1], chain[2]); yield break; }
        }
        yield return new WaitForSecondsRealtime(RingAfter - BannerSeconds);
        while (Time.timeScale == 0f || LundunCinema.BannerShowing) yield return null;
        if (run != null) yield break;
        LundunMission n = NextUp();
        if (n == null) yield break;
        string giver = string.IsNullOrEmpty(n.Giver) ? "" : n.Giver.ToUpperInvariant();
        Say(giver, "(phone) " + LundunOneWorld.NudgeLine(giver), 5f);
        LundunNavigation nav = LundunNavigation.Instance;
        if (nav != null) nav.SetDestination(LundunMissionRun.Ground(n.StartAt), n.Title);
        Toast("NEXT: " + n.Title.ToUpperInvariant() + "\nFollow the route, or HOLD: GO NOW");
        goNow = n; goNowUntil = Time.unscaledTime + GoNowFor; goNowHeld = 0f;
    }

    /// HOLD: GO NOW, while it's offered (called from Update when no mission's on).
    void OfferGoNow()
    {
        if (goNow == null) return;
        if (Time.unscaledTime > goNowUntil || VehicleSystem.Locked || Dead() || (WantedSystem.Instance != null && WantedSystem.Instance.Stars > 0)) { goNow = null; return; }
        goNowHeld = LundunHoldPrompt.Held(this) ? goNowHeld + Time.unscaledDeltaTime : 0f;
        LundunHoldPrompt.Offer(this, "HOLD: GO NOW  ·  " + goNow.Title.ToUpperInvariant(), goNowHeld / GoNowHold, new Color(0.55f, 0.32f, 0.05f, 0.92f));
        if (goNowHeld >= GoNowHold) { LundunMission m = goNow; goNow = null; StartCoroutine(GoTo(m)); }
    }

    // ------------------------------------------------------------------ S6: medals and times
    /// The best medal won on a mission (0 none, 1 bronze, 2 silver, 3 gold).
    public static int BestMedal(string id)
    {
        LundunStoryData d = LundunStory.Data;
        if (d == null || d.medals == null) return 0;
        string key = "medal:" + id + ":"; int best = 0;
        foreach (string s in d.medals) if (s.StartsWith(key)) { int v; if (int.TryParse(s.Substring(key.Length), out v)) best = Mathf.Max(best, v); }
        return best;
    }

    /// The best time on a mission in seconds (0: none yet).
    public static int BestTime(string id)
    {
        LundunStoryData d = LundunStory.Data;
        if (d == null || d.medals == null) return 0;
        string key = "time:" + id + ":"; int best = 0;
        foreach (string s in d.medals) if (s.StartsWith(key)) { int v; if (int.TryParse(s.Substring(key.Length), out v) && (best == 0 || v < best)) best = v; }
        return best;
    }

    public static string Clock(int secs) { return (secs / 60) + ":" + (secs % 60).ToString("00"); }

    // ------------------------------------------------------------------ fix: on to the next mission
    private RectTransform fade;
    private Image fadeImage;

    /// The next mission in the story's order that can be played now (null: none left).
    public static LundunMission NextUp()
    {
        LundunStoryData d = LundunStory.Data;
        if (d == null) return null;
        foreach (LundunMission m in LundunMissionBook.All)
        {
            if (!m.Available(d)) continue;
            if (!m.Story && LundunMissionBook.Done(d, m.Id)) continue;          // S8: a side job you've done is there to repeat, not "next"
            return m;
        }
        return null;
    }

    /// Fade out, put James beside the next mission's start (out of any car), fade in: he's in its marker, so it starts
    /// (G9c: HOLD: GO NOW).
    System.Collections.IEnumerator GoTo(LundunMission m) { return GoTo(m, false); }

    /// begin: G9a's opening: start it straight away (no card) while the screen's still black.
    System.Collections.IEnumerator GoTo(LundunMission m, bool begin)
    {
        fade.gameObject.SetActive(true);
        fadeImage.raycastTarget = true;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.45f) { fadeImage.color = new Color(0f, 0f, 0f, t); yield return null; }
        fadeImage.color = Color.black;
        try { if (WantedSystem.Instance != null) WantedSystem.Instance.ClearWanted(); } catch (System.Exception e) { Debug.LogException(e); }
        VehicleSystem vs = FindAnyObjectByType<VehicleSystem>();
        if (vs != null && vs.IsDriving) vs.ExitCar();
        yield return null;
        Vector3 start = LundunMissionRun.Ground(m.StartAt);
        Vector3 f = m.GiverFacing; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
        Vector3 stand = start + f * 2.2f;                                       // just in front, facing the marker and the giver
        UnityEngine.AI.NavMeshHit hit;
        if (UnityEngine.AI.NavMesh.SamplePosition(stand + Vector3.up, out hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) stand = hit.position;
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph != null && ph.Body != null)
        {
            CharacterController cc = ph.Body.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            ph.Body.SetPositionAndRotation(stand + Vector3.up * 0.1f, Quaternion.LookRotation(-f));
            if (cc != null) cc.enabled = true;
        }
        declined = null;
        LundunCrew.ShowUpNow();                                                 // the giver's there when the screen comes back
        if (begin && run == null) { timeScaleBefore = 1f; Begin(m); }
        float until = Time.unscaledTime + 0.6f;
        while (Time.unscaledTime < until) yield return null;
        for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.45f) { fadeImage.color = new Color(0f, 0f, 0f, t); yield return null; }
        fadeImage.color = new Color(0f, 0f, 0f, 0f);
        fadeImage.raycastTarget = false;
        fade.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ the glow (start markers and objectives)
    Transform Glow(string name, Vector3 at, float radius, float height)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        g.name = "Mission" + name;
        Collider c = g.GetComponent<Collider>(); if (c != null) Destroy(c);
        g.transform.position = at + Vector3.up * (height * 0.5f);
        g.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        Renderer r = g.GetComponent<Renderer>();
        r.sharedMaterial = MarkerMaterial();
        r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        g.transform.SetParent(transform, true);
        return g.transform;
    }

    static Material MarkerMaterial()
    {
        if (markerMat != null) return markerMat;
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        markerMat = new Material(s) { name = "MissionGlow" };
        markerMat.SetFloat("_Surface", 1f); markerMat.SetFloat("_Blend", 0f); markerMat.SetFloat("_ZWrite", 0f);
        markerMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); markerMat.SetFloat("_DstBlend", (float)BlendMode.One);   // additive glow
        markerMat.SetFloat("_Cull", (float)CullMode.Off);
        markerMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        markerMat.SetOverrideTag("RenderType", "Transparent");
        markerMat.renderQueue = (int)RenderQueue.Transparent;
        Color c = new Color(1f, 0.75f, 0.1f, 0.35f);
        markerMat.SetColor("_BaseColor", c); markerMat.color = c;
        return markerMat;
    }

    // ------------------------------------------------------------------ UI
    void BuildUI()
    {
        canvasGo = new GameObject("LundunMissionUI", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        Canvas cv = canvasGo.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 70;
        CanvasScaler sc = canvasGo.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        RectTransform root = (RectTransform)canvasGo.transform;

        // the objective line, top centre under the pause button
        objectiveBox = Pill(root, new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(980f, 64f), new Color(0f, 0f, 0f, 0.55f));
        objectiveText = Label(objectiveBox, "", 32f, Color.white); Stretch(objectiveText.rectTransform);
        objectiveBox.gameObject.SetActive(false);

        // dialogue, bottom centre above the controls
        subBox = Pill(root, new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(1100f, 110f), new Color(0f, 0f, 0f, 0.6f));
        subWho = Label(subBox, "", 26f, Accent); subWho.characterSpacing = 8f;
        RectTransform wr = subWho.rectTransform; wr.anchorMin = new Vector2(0f, 0.58f); wr.anchorMax = Vector2.one; wr.offsetMin = wr.offsetMax = Vector2.zero;
        subText = Label(subBox, "", 30f, Color.white); subText.textWrappingMode = TextWrappingModes.Normal;
        RectTransform tr = subText.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = new Vector2(1f, 0.62f); tr.offsetMin = new Vector2(30f, 6f); tr.offsetMax = new Vector2(-30f, 0f);
        // guidance: tap the subtitle for the next line ("tap to skip" in its corner)
        Image subImg = subBox.GetComponent<Image>(); subImg.raycastTarget = true;
        Button subBtn = subBox.gameObject.AddComponent<Button>(); subBtn.targetGraphic = subImg; subBtn.transition = Selectable.Transition.None;
        subBtn.onClick.AddListener(() => { skip = true; subUntil = 0f; });
        TextMeshProUGUI hint = Label(subBox, "TAP ›", 18f, new Color(1f, 1f, 1f, 0.45f));
        RectTransform hr = hint.rectTransform; hr.anchorMin = hr.anchorMax = new Vector2(1f, 0f); hr.pivot = new Vector2(1f, 0f);
        hr.anchoredPosition = new Vector2(-22f, 8f); hr.sizeDelta = new Vector2(120f, 26f);
        subBox.gameObject.SetActive(false);

        // G9c failed: just RETRY / QUIT at the bottom (LundunCinema shows MISSION FAILED and why, the game slowed behind)
        RectTransform fp = Rect("FailButtons", root); Stretch(fp);
        failPanel = fp.gameObject;
        Button(fp, "RETRY", new Vector2(-210f, -330f), new Vector2(380f, 96f), Accent, Retry);
        Button(fp, "QUIT", new Vector2(210f, -330f), new Vector2(380f, 96f), new Color(0f, 0f, 0f, 0.55f), Quit);
        failPanel.SetActive(false);

        // G9c: a mission's name over its marker as you come near
        approach = Rect("Approach", root);
        approach.anchorMin = approach.anchorMax = new Vector2(0.5f, 0.5f); approach.pivot = new Vector2(0.5f, 0f); approach.sizeDelta = new Vector2(900f, 100f);
        approachWho = Label(approach, "", 24f, Accent); approachWho.characterSpacing = 10f;
        Place(approachWho.rectTransform, new Vector2(0f, 72f), new Vector2(900f, 32f));
        approachTitle = Label(approach, "", 40f, Color.white); approachTitle.characterSpacing = 8f; approachTitle.fontStyle = FontStyles.Bold;
        Place(approachTitle.rectTransform, new Vector2(0f, 30f), new Vector2(900f, 52f));
        approach.gameObject.SetActive(false);

        fade = Rect("Fade", root); Stretch(fade);
        fadeImage = fade.gameObject.AddComponent<Image>(); fadeImage.color = new Color(0f, 0f, 0f, 0f); fadeImage.raycastTarget = false;
        fade.gameObject.SetActive(false);
    }


    RectTransform Button(RectTransform parent, string text, Vector2 at, Vector2 size, Color colour, System.Action click)
    {
        RectTransform r = Rect("Button_" + text, parent);
        Place(r, at, size);
        Image img = r.gameObject.AddComponent<Image>();
        img.sprite = LundunHudArt.Pill; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 0.6f; img.color = colour;
        Button b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(() => { LundunHaptics.Light(); click(); });
        r.gameObject.AddComponent<LundunPressFX>();
        TextMeshProUGUI t = Label(r, text, 36f, colour.a > 0.5f ? new Color(0.08f, 0.05f, 0.02f) : Color.white);
        t.characterSpacing = 8f; Stretch(t.rectTransform);
        return r;
    }

    static RectTransform Pill(RectTransform parent, Vector2 anchor, Vector2 at, Vector2 size, Color c)
    {
        RectTransform r = Rect("Box", parent);
        r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(0.5f, anchor.y); r.anchoredPosition = at; r.sizeDelta = size;
        Image i = r.gameObject.AddComponent<Image>(); i.sprite = LundunHudArt.Pill; i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 0.8f; i.color = c; i.raycastTarget = false;
        return r;
    }

    static RectTransform Rect(string name, Transform parent)
    {
        GameObject g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        return (RectTransform)g.transform;
    }

    static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

    static void Place(RectTransform r, Vector2 at, Vector2 size)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = at; r.sizeDelta = size;
    }

    static TextMeshProUGUI Label(RectTransform parent, string text, float size, Color col)
    {
        RectTransform r = Rect("Text", parent);
        TextMeshProUGUI t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (LundunHud.Instance != null && LundunHud.Instance.FontAsset != null) t.font = LundunHud.Instance.FontAsset;
        t.text = text; t.fontSize = size; t.color = col; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }
}
