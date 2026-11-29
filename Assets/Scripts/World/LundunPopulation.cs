using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// "Life bubble": the one place that decides who exists in the world.
/// Only the area around the player is alive. People appear on pavements just out of view and are
/// put away again once they're far behind you and unseen, so nothing far away costs battery.
/// People are reused (pooled) instead of created/destroyed, so there are no hitches.
/// R2 (traffic) and R4 (more people) plug into the same budget.
/// G8.4a Pass 0 (a busier city): more people (Low 14, Medium 28, High 40), packed closer to James (they appear 30–80 m
/// away and are put away beyond 105 m, so the same people fill about half the area), and London's own day: full in the
/// day with rush-hour peaks, busiest in the evening (7pm to midnight), still busy at 1am, quiet only 3–5am. People only
/// (PeopleFactor); traffic keeps its own curve (TimeOfDayFactor). Groups outside pubs and chicken shops in the evening
/// (LundunNightGroups) share the budget. The frame-rate safety net (Scale) is unchanged.
public class LundunPopulation : MonoBehaviour
{
    public enum Budget { Low, Medium, High }
    public static LundunPopulation Instance { get; private set; }

    [Header("Budget (iPhone 14 Plus: Medium)")]
    [SerializeField] private Budget budget = Budget.Medium;

    [Header("Pedestrians")]
    [SerializeField] private GameObject[] pedestrianPrefabs;
    [Tooltip("Pistol model for armed drivers (set by Lundun → 12  Build People)")]
    [SerializeField] private GameObject gunModel;
    [Tooltip("Given to any person who turns up without an animator controller (set by Lundun → 12)")]
    [SerializeField] private RuntimeAnimatorController peopleController;
    [Tooltip("How strongly districts prefer their own look (Ped_Suit_* in Knightsbury, Ped_Street_* on the estate / Peckam, Ped_Work_* at the warehouses)")]
    [SerializeField, Range(0f, 1f)] private float districtFlavour = 0.6f;
    [Tooltip("Parked cars still use this as their nearest spot")]
    [SerializeField] private float spawnNearest = 45f;
    // G8.4a Pass 0: spawnFarthest (110) and despawnBeyond (140) were for people only: replaced by the three below
    [Header("G8.4a Pass 0: people closer in (new names, so the scene's old 45 / 110 / 140 don't apply)")]
    [SerializeField] private float pedSpawnNearest = 30f;
    [SerializeField] private float pedSpawnFarthest = 80f;
    [SerializeField] private float pedDespawnBeyond = 105f;
    [SerializeField] private float tickEvery = 0.25f;       // how often the manager thinks (not every frame)
    [SerializeField] private int spawnsPerTick = 2;

    [Header("Shoving: run into people and they stumble")]
    [SerializeField] private float shoveSpeed = 3.5f;          // R2: from this (jogging, m/s) they stagger; slower, they brush past
    [SerializeField] private float shoveReach = 1.25f;         // metres, centre to centre (R2: the most a touch can be)
    [Range(0f, 1f)] [SerializeField] private float shoveFightBack = 0.25f;   // squares up to James afterwards
    [Range(0f, 1f)] [SerializeField] private float shoveRunOff = 0.35f;      // runs off; the rest just carry on
    [Header("R2: how hard you hit them")]
    [Tooltip("Sprinting (m/s) from here: the full stumble. Between Shove Speed and this: a short stagger")]
    [SerializeField] private float sprintShoveSpeed = 5.5f;
    [Tooltip("Gap (m) between James and them that still counts as touching")]
    [SerializeField] private float touchGap = 0.18f;
    [Tooltip("Seconds skipped at the start of the stumble clip (its slow start), so they react on contact")]
    [SerializeField] private float stumbleSkip = 0.35f;
    [Tooltip("How long the full stumble keeps them out of action before they blend back into walking")]
    [SerializeField] private float stumbleFor = 3.2f;
    [Tooltip("How long the jogging stagger lasts, and how far it pushes them (m)")]
    [SerializeField] private float staggerFor = 0.9f;
    [SerializeField] private float staggerPush = 0.8f;
    [Tooltip("James's speed for a moment after a bump: brush, stagger, full stumble (fraction of his pace)")]
    [SerializeField] private Vector3 bumpSlow = new Vector3(0.8f, 0.55f, 0.4f);
    [Tooltip("Camera shake for a stagger and for a full stumble")]
    [SerializeField] private Vector2 bumpShake = new Vector2(0.03f, 0.06f);

    [Header("R4a: gangs")]
    [Tooltip("Gangs on their corners in Gilmore, Angel Fields, Peckam and Brixtun at night (LundunGangs, added at runtime)")]
    [SerializeField] private bool gangs = true;

    [Header("Traffic and parked cars")]
    [SerializeField] private GameObject[] carPrefabs;          // made by Lundun → 9  Build Traffic
    [SerializeField] private float carSpawnNearest = 70f;
    [SerializeField] private float carSpawnFarthest = 170f;
    [SerializeField] private float carDespawnBeyond = 220f;
    [Tooltip("1 = normal. 0.5 = half as many moving cars, 1.5 = busier")]
    [SerializeField, Range(0f, 2f)] private float trafficDensity = 1f;
    [Tooltip("1 = normal. 0 = no parked cars")]
    [SerializeField, Range(0f, 2f)] private float parkedDensity = 1f;
    [SerializeField] private float movingCarSpacing = 25f;     // a new moving car never appears closer than this to another car
    [SerializeField] private float parkedCarSpacing = 10f;
    [SerializeField] private Color[] paintColours = {
        new Color(0.85f, 0.85f, 0.87f), new Color(0.08f, 0.08f, 0.09f), new Color(0.55f, 0.57f, 0.6f), new Color(0.6f, 0.06f, 0.06f),
        new Color(0.08f, 0.18f, 0.42f), new Color(0.12f, 0.3f, 0.18f), new Color(0.75f, 0.68f, 0.55f), new Color(0.95f, 0.95f, 0.95f) };

    [Header("Buses")]
    [SerializeField] private GameObject busPrefab;              // made by Lundun → 11  Make Double-Decker Bus
    [SerializeField] private float busSpeed = 9f;

    [Header("Safety net: shrink the budget if frame rate drops")]
    [SerializeField] private bool adaptive = true;
    [SerializeField] private float slowFrame = 0.037f;      // ~27 fps
    [SerializeField] private float okFrame = 0.034f;

    [Header("Testing")]
    [SerializeField] private bool showStats = true;

    // Budgets: pedestrians, moving cars, parked cars, buses (cars/buses used from R2)
    // G8.4a Pass 0: pedestrians 10 / 18 / 26 → 14 / 28 / 40 (cars and buses unchanged)
    static readonly int[,] Budgets = { { 14, 3, 5, 1 }, { 28, 6, 9, 2 }, { 40, 9, 14, 2 } };

    public int PedestrianBudget { get { return Budgets[(int)budget, 0]; } }
    public int MovingCarBudget { get { return Mathf.RoundToInt(Budgets[(int)budget, 1] * trafficDensity); } }
    public int ParkedCarBudget { get { return Mathf.RoundToInt(Budgets[(int)budget, 2] * parkedDensity); } }
    public int BusBudget { get { return Budgets[(int)budget, 3]; } }
    /// 0.4–1: shrinks when the phone struggles. Other spawners multiply their budgets by this too.
    public float Scale { get; private set; }
    /// Busier at rush hour, quiet at 3am.
    public float TimeOfDayFactor { get; private set; }
    /// G8.4a Pass 0: how busy the pavements are at this hour (people only; London's day and night).
    public float PeopleFactor { get; private set; }

    class Ped { public GameObject go; public Health health; public Renderer[] renderers; public bool active; public UnityEngine.AI.NavMeshAgent agent; }

    private readonly List<Ped> peds = new List<Ped>();
    private VehicleSystem vehicles;
    private readonly System.Random rng = new System.Random();
    private float nextTick, frameAvg = 0.033f, slowFor, fastFor;
    private TextMeshProUGUI stats;
    private int activeCount;

    class Car { public string model; public GameObject go; public LundunTrafficCar ai; public CarController cc; public Rigidbody rb; public VehicleHealth health; public Renderer[] renderers; public bool active; public bool parked; public bool bus; }
    private readonly List<Car> cars = new List<Car>();
    private int movingCount, parkedCount, busCount, nextRoute;
    private List<List<int>> busRoutes;
    // bus loops (three stops each, no U-turns): Peckam → Knightsbury Circus → Mayfield St, and Gilmore → Warehouses → Quay Bridge
    private static readonly float[][] RouteStops = {
        new float[] { 905, 190, 560, 920, 820, 1030 },
        new float[] { 430, 300, 1260, 780, 1230, 230 } };
    private static readonly string[] DriveClasses = { "ring", "arterial", "street", "service" };
    private static readonly string[] ParkClasses = { "street", "arterial" };
    private readonly Dictionary<Material, Material[]> paintCache = new Dictionary<Material, Material[]>();

    void Awake() { Instance = this; Scale = 1f; TimeOfDayFactor = 1f; PeopleFactor = 1f; if (gunModel != null) LundunAngryDriver.GunModel = gunModel; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        vehicles = FindAnyObjectByType<VehicleSystem>();
        if (gangs && GetComponent<LundunGangs>() == null) gameObject.AddComponent<LundunGangs>();     // R4a
        if (GetComponent<LundunTrafficLights>() == null) gameObject.AddComponent<LundunTrafficLights>();   // L4
        if (GetComponent<LundunBusPassengers>() == null) gameObject.AddComponent<LundunBusPassengers>();   // L5
        if (GetComponent<LundunHomeless>() == null) gameObject.AddComponent<LundunHomeless>();             // L6
        if (GetComponent<LundunCyclists>() == null) gameObject.AddComponent<LundunCyclists>();             // cyclists on hire bikes
        if (GetComponent<LundunNightGroups>() == null) gameObject.AddComponent<LundunNightGroups>();       // G8.4a Pass 0
        if (GetComponent<LundunBystanders>() == null) gameObject.AddComponent<LundunBystanders>();         // G8.4a Pass 1
        if (showStats) MakeStats();
    }

    void Update()
    {
        // average frame time (unscaled, so the paused map doesn't count)
        float dt = Time.unscaledDeltaTime;
        if (dt > 0f && dt < 0.5f) frameAvg = Mathf.Lerp(frameAvg, dt, 0.05f);
        CheckShoves();
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + tickEvery;
        if (vehicles == null) { vehicles = FindAnyObjectByType<VehicleSystem>(); if (vehicles == null) return; }

        Adapt();
        float hourNow = LundunClock.Instance != null ? LundunClock.Instance.Hour : 22f;
        TimeOfDayFactor = DensityAt(hourNow);
        PeopleFactor = PeopleAt(hourNow);                                         // G8.4a Pass 0

        Vector3 player = vehicles.PlayerTarget.position;
        int target = Mathf.RoundToInt(PedestrianBudget * Scale * PeopleFactor * StreetBusy(player));     // G8.4a Pass 0: PeopleFactor
        target = Mathf.Max(0, target - LundunGangs.ActiveMembers);              // R4a: gang members share the budget
        target = Mathf.Max(0, target - LundunBusPassengers.Active);             // L5: so do people at the bus stops
        target = Mathf.Max(0, target - LundunHomeless.Active);                  // L6: and people sleeping rough
        target = Mathf.Max(0, target - LundunCyclists.Active);                  // and cyclists
        target = Mathf.Max(0, target - LundunNightGroups.Active);               // G8.4a Pass 0: and the evening groups
        TickPedestrians(player, target);
        int movingTarget = Mathf.RoundToInt(MovingCarBudget * Scale * TimeOfDayFactor);
        // v53: more cars are left parked up at night (when there's less traffic to take one from)
        int parkedTarget = Mathf.RoundToInt(ParkedCarBudget * Scale * Mathf.Lerp(1.5f, 1f, Mathf.InverseLerp(0.35f, 0.9f, TimeOfDayFactor)));
        TickCars(player, movingTarget, parkedTarget);
        int busTarget = Scale < 0.5f ? 0 : Mathf.RoundToInt(BusBudget * Mathf.Min(1f, Scale));
        TickBuses(player, busTarget);

        if (stats != null)
            stats.text = Mathf.RoundToInt(1f / frameAvg) + " fps   people " + activeCount + "/" + target
                       + "   traffic " + movingCount + "/" + movingTarget + "   parked " + parkedCount + "/" + parkedTarget
                       + "   buses " + busCount + "/" + busTarget
                       + "   groups " + LundunNightGroups.Active
                       + "   scale " + Scale.ToString("0.00");
    }

    // ------------------------------------------------------------------ shoving (R2: by how fast James hits them)
    private CharacterController playerBody;
    private PlayerController playerMove;
    private CameraFollow cameraFollow;
    private float nextShove;
    private readonly Dictionary<GameObject, float> bumpedUntil = new Dictionary<GameObject, float>();
    const float ShoveClip = 4.3f;               // Anim_Shove_reaction (stumble and spin round)
    const float ShoveClipYaw = 12f;             // the stumble drifts ~12° right of straight ahead

    // L3: bumps find people by touch, not from the pedestrian list: gang members, the market and Wheel crowds, carjacked
    // drivers, officers on foot and the royal guards get bumped too, each in their own way
    static int npcMask = -1;
    static readonly Collider[] bumpNear = new Collider[16];
    private readonly Dictionary<Collider, Component> personOf = new Dictionary<Collider, Component>();
    private LundunRoyalGuard[] guards;
    private float nextGuardLook, nextLine;
    private Vector3 bumpFrom, bumpDir;
    private float bumpSpeed;

    /// James running into someone on foot. It counts the moment their bodies touch: his character controller reports
    /// it as it happens (LundunBumpSensor), and every frame anyone within touching distance a little ahead of where he's
    /// going counts too (people who walk into him, and those his controller slides past). Judged by how fast James is
    /// trying to go (his body is stopped by theirs, so his actual speed would say almost nothing):
    ///   walking   they brush past: a step aside and a look back at him
    ///   jogging   a short stagger, pushed the way he was going (no spin)
    ///   sprinting the full stumble, straight into it (its slow start skipped), turning into it rather than snapping
    /// James checks a little, more the harder he hit them, and the camera gives a small knock.
    void CheckShoves()
    {
        if (!BumpReady()) return;
        Vector3 me = bumpFrom;
        float myRadius = playerBody.radius * Mathf.Max(playerBody.transform.lossyScale.x, playerBody.transform.lossyScale.z);
        float touch = Mathf.Min(shoveReach, myRadius + 0.3f + touchGap);

        // people on the NPC layer (pedestrians, gangs, the crowds, drivers)
        if (npcMask == -1) npcMask = LayerMask.GetMask("NPC");
        int n = Physics.OverlapCapsuleNonAlloc(me + Vector3.up * 0.7f, me + Vector3.up * 1.4f, touch, bumpNear, npcMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (bumpNear[i] != null && Touched(bumpNear[i], true)) return;

        // officers on foot and the guards aren't on that layer: checked by distance (there are only a few)
        foreach (PoliceOfficer o in PoliceOfficer.Active)
            if (o != null && Near(o.transform.position, me, touch) && TouchedPerson(o, true)) return;
        if (guards == null || Time.time >= nextGuardLook) { nextGuardLook = Time.time + 10f; guards = FindObjectsByType<LundunRoyalGuard>(FindObjectsSortMode.None); }
        foreach (LundunRoyalGuard g in guards)
            if (g != null && Near(g.transform.position, me, touch) && TouchedPerson(g, true)) return;
    }

    /// James on foot and trying to move: where he is and which way he's going (for this frame's bumps).
    bool BumpReady()
    {
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph == null || ph.IsDead || !ph.OnFoot || Time.time < nextShove || ph.Body == null) return false;
        if (playerBody == null || playerBody.transform != ph.Body)
        {
            playerBody = ph.Body.GetComponent<CharacterController>();
            playerMove = ph.Body.GetComponent<PlayerController>();
            if (ph.Body.GetComponent<LundunBumpSensor>() == null) ph.Body.gameObject.AddComponent<LundunBumpSensor>();
        }
        if (playerBody == null) return false;
        Vector3 v = playerMove != null ? playerMove.MoveIntent : playerBody.velocity; v.y = 0f;
        bumpSpeed = v.magnitude;
        if (bumpSpeed < 0.6f) return false;
        bumpFrom = ph.Body.position;
        bumpDir = v / bumpSpeed;
        return true;
    }

    static bool Near(Vector3 a, Vector3 b, float d) { Vector3 t = a - b; t.y = 0f; return t.sqrMagnitude <= d * d; }

    /// Something James touched (from his controller, or the check above): if it's a person ahead of him, bump them.
    public bool Touched(Collider c, bool alreadyReady)
    {
        if (!alreadyReady && !BumpReady()) return false;
        Component who;
        if (!personOf.TryGetValue(c, out who))
        {
            if (personOf.Count > 400) personOf.Clear();
            who = c.GetComponentInParent<LundunRoyalGuard>();
            if (who == null)
            {
                Health h = c.GetComponentInParent<Health>();
                // a person, not a bin: they think (pedestrians, drivers, the crowds), they're in a gang, or they're police
                if (h != null && (h.GetComponent<NPCBrain>() != null || h.GetComponent<LundunGangMember>() != null || h.GetComponent<PoliceOfficer>() != null)) who = h;
            }
            personOf[c] = who;
        }
        return who != null && TouchedPerson(who, alreadyReady);
    }

    bool TouchedPerson(Component person, bool alreadyReady)
    {
        if (!alreadyReady && !BumpReady()) return false;
        GameObject who = person.gameObject;
        if (!who.activeInHierarchy) return false;
        Vector3 to = who.transform.position - bumpFrom; to.y = 0f;
        if (to.sqrMagnitude > 0.0001f && Vector3.Dot(to.normalized, bumpDir) < 0.25f) return false;      // beside or behind him
        if (bumpedUntil.TryGetValue(who, out float until) && Time.time < until) return false;
        if (bumpedUntil.Count > 64) { List<GameObject> old = new List<GameObject>(); foreach (var kv in bumpedUntil) if (kv.Key == null || kv.Value < Time.time) old.Add(kv.Key); foreach (GameObject g in old) bumpedUntil.Remove(g); }
        if (cameraFollow == null) cameraFollow = FindAnyObjectByType<CameraFollow>();

        LundunRoyalGuard guard = person as LundunRoyalGuard;
        if (guard != null) { BumpGuard(guard); return Done(); }
        Health h = who.GetComponent<Health>();
        if (h != null && h.IsDead) return false;
        if (LundunStagger.Busy(who)) return false;

        // L6: someone sitting or lying on the pavement: they're not knocked over; they wake up or tell James to watch it
        LundunHomelessPerson rough = who.GetComponent<LundunHomelessPerson>();
        if (rough != null && rough.OnTheGround) { bumpedUntil[who] = Time.time + 2f; Check(0); rough.Bumped(); return Done(); }
        PoliceOfficer cop = who.GetComponent<PoliceOfficer>();
        if (cop != null) { BumpOfficer(cop); return Done(); }
        LundunGangMember gm = who.GetComponent<LundunGangMember>();
        if (gm != null)
        {
            bumpedUntil[who] = Time.time + 1.5f;
            gm.Bumped(bumpFrom, bumpDir, bumpSpeed >= shoveSpeed, bumpSpeed >= sprintShoveSpeed);
            Check(bumpSpeed >= sprintShoveSpeed ? 2 : bumpSpeed >= shoveSpeed ? 1 : 0);
            return Done();
        }
        // someone walking the market or the Wheel's set paths: they become an ordinary pedestrian for a while (no panic)
        UnityEngine.AI.NavMeshAgent agent = who.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null && !agent.enabled && !LundunMarketCrowd.LetGo(who) && !LundunWheelCrowd.LetGo(who)) return false;
        if (agent == null || !agent.enabled) return false;
        Bump(who, bumpFrom, bumpDir, bumpSpeed);
        return Done();
    }

    bool Done() { nextShove = Time.time + 0.15f; return true; }

    /// James checks (0 brush, 1 stagger, 2 full stumble) and the camera gives a knock.
    void Check(int hard)
    {
        if (playerMove != null) playerMove.Bump(hard == 0 ? bumpSlow.x : hard == 1 ? bumpSlow.y : bumpSlow.z, hard == 0 ? 0.2f : hard == 1 ? 0.25f : 0.3f);
        if (cameraFollow != null && hard > 0) cameraFollow.AddShake(hard == 1 ? bumpShake.x : bumpShake.y);
    }

    void Say(string[] lines, float gap)
    {
        if (Time.time < nextLine || LundunNavigation.Instance == null) return;
        nextLine = Time.time + gap;
        LundunNavigation.Instance.ShowToast(lines[rng.Next(lines.Length)]);
    }

    static readonly string[] Shouts = { "\"Oi! Watch it!\"", "\"Do you MIND?\"", "\"Look where you're going, mate!\"", "\"Easy!\"", "\"What's your problem?\"" };
    static readonly string[] GuardLines = { "Guard: \"Mind yourself, sir.\"", "Guard: \"Step back, please.\"", "Guard: \"Keep your distance from the guard!\"" };
    static readonly string[] OfficerLines = { "Officer: \"Oi! Watch where you're going.\"", "Officer: \"Steady on, sunshine.\"", "Officer: \"Careful, mate.\"" };
    static readonly string[] OfficerShoved = { "Officer: \"Right, that's assault!\"", "Officer: \"You've just shoved a police officer!\"" };

    /// The royal guard doesn't budge: James bounces off, and gets told off.
    void BumpGuard(LundunRoyalGuard g)
    {
        bumpedUntil[g.gameObject] = Time.time + 2.5f;
        Check(bumpSpeed >= shoveSpeed ? 2 : 1);
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph != null && ph.Body != null) g.Alert(ph.Body, 4f);
        Say(GuardLines, 4f);
    }

    /// An officer on foot pushes back: walking or jogging into him, James is checked and told to watch it (a patrol stops
    /// and faces him). Sprinting into him is a shove: he staggers, and that's assaulting an officer.
    void BumpOfficer(PoliceOfficer cop)
    {
        GameObject who = cop.gameObject;
        bumpedUntil[who] = Time.time + 2f;
        if (bumpSpeed >= sprintShoveSpeed)
        {
            float slideTime = Mathf.Min(0.5f, staggerFor);
            LundunStagger.Play(who, "Hit", staggerFor, false, float.NaN, null,
                new LundunStagger.Options { slide = bumpDir * (staggerPush * 3f / slideTime), slideTime = slideTime });
            CrimeSystem.Report(CrimeType.AssaultOfficer, who.transform.position + Vector3.up * 1.5f);
            Check(2);
            Say(OfficerShoved, 3f);
            return;
        }
        if (playerMove != null) playerMove.Bump(0.3f, 0.35f);                 // he holds his ground and pushes back
        if (cameraFollow != null) cameraFollow.AddShake(bumpShake.x);
        cop.Warn(bumpFrom);
        Say(OfficerLines, 4f);
    }

    void Bump(GameObject who, Vector3 from, Vector3 dir, float speed)
    {
        if (speed >= shoveSpeed || Random.value < 0.6f) LundunBarks.Say(who, speed >= shoveSpeed ? LundunBarks.Moment.Shoved : LundunBarks.Moment.Bumped);   // G8.2b
        bool fighting = who.GetComponent<LundunAngryDriver>() != null;

        // walking: brush past
        if (speed < shoveSpeed)
        {
            bumpedUntil[who] = Time.time + 1.5f;
            Check(0);
            if (fighting) return;                                                      // squared up already: no step aside
            LundunBrush.Play(who, from, dir);
            return;
        }

        bumpedUntil[who] = Time.time + 2f;
        Vector3 pushedFrom = from;
        double roll = rng.NextDouble();
        if (!fighting) Say(Shouts, roll < shoveFightBack ? 1.5f : 5f);             // L3: some shout (the ones squaring up always do)
        System.Action after = () =>
        {
            if (fighting || who == null) return;                                       // already having a go at James
            if (roll < shoveFightBack) who.AddComponent<LundunAngryDriver>().Begin(false);
            else if (roll < shoveFightBack + shoveRunOff)
            {
                NPCBrain b = who.GetComponent<NPCBrain>();
                if (b != null) b.Panic(pushedFrom);
            }
        };

        if (speed < sprintShoveSpeed)
        {
            // jogging: a short stagger the way he was going, no turning round
            float slideTime = Mathf.Min(0.5f, staggerFor);
            LundunStagger.Play(who, "Hit", staggerFor, false, float.NaN, after,
                new LundunStagger.Options { slide = dir * (staggerPush * 3f / slideTime), slideTime = slideTime });   // eases out: covers staggerPush
            Check(1);
            return;
        }

        // sprinting: the full stumble
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg - ShoveClipYaw;          // stumble the way James pushed them
        LundunStagger.Play(who, "Shoved", Mathf.Min(stumbleFor, ShoveClip - stumbleSkip), true, yaw, after,
            new LundunStagger.Options { startAt = stumbleSkip, turnRate = 900f, blendOut = true });
        Check(2);
    }

    // ------------------------------------------------------------------ pedestrians
    void TickPedestrians(Vector3 player, int target)
    {
        Camera cam = Camera.main;
        activeCount = 0;
        for (int i = peds.Count - 1; i >= 0; i--)
        {
            Ped p = peds[i];
            if (p.go == null) { peds.RemoveAt(i); continue; }
            if (!p.active) continue;
            float d = Flat(p.go.transform.position, player);
            bool dead = p.health != null && p.health.IsDead;
            bool seen = Seen(p, cam);
            // dead bodies: remove once nobody's looking; the living: put away when far and unseen
            if (dead && !seen && d > 40f) { Destroy(p.go); peds.RemoveAt(i); continue; }
            if (!dead && d > pedDespawnBeyond && !seen) { p.go.SetActive(false); p.active = false; continue; }
            if (!dead) activeCount++;
        }
        // too many (budget shrank): put away the farthest unseen ones
        while (activeCount > target)
        {
            Ped far = null; float fd = 0f;
            foreach (Ped p in peds)
                if (p.active && (p.health == null || !p.health.IsDead) && !Seen(p, cam))
                {
                    float d = Flat(p.go.transform.position, player);
                    if (d > fd) { fd = d; far = p; }
                }
            if (far == null || fd < 30f) break;
            far.go.SetActive(false); far.active = false; activeCount--;
        }

        for (int n = 0; n < spawnsPerTick && activeCount < target; n++)
        {
            Vector3 pos;
            if (!FindPavementSpot(player, cam, out pos)) break;
            Ped p = GetPooled(pos);
            if (p == null) break;
            p.go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
            p.go.SetActive(true);        // NavMeshAgent snaps onto the NavMesh here
            p.active = true;
            activeCount++;
        }
    }

    Ped GetPooled(Vector3 at)
    {
        string look = rng.NextDouble() < districtFlavour ? LookFor(at) : null;
        if (look != null) foreach (Ped p in peds) if (!p.active && p.go != null && p.go.name.Contains(look)) return p;
        foreach (Ped p in peds) if (!p.active && p.go != null) return p;
        if (pedestrianPrefabs == null || pedestrianPrefabs.Length == 0) return null;
        // pool grows up to the High budget
        if (peds.Count >= Budgets[2, 0]) return null;
        GameObject prefab = null;
        if (look != null)
        {
            List<GameObject> match = new List<GameObject>();
            foreach (GameObject g in pedestrianPrefabs) if (g != null && g.name.Contains(look)) match.Add(g);
            if (match.Count > 0) prefab = match[rng.Next(match.Count)];
        }
        if (prefab == null) prefab = pedestrianPrefabs[rng.Next(pedestrianPrefabs.Length)];
        if (prefab == null) return null;
        GameObject go = Instantiate(prefab, transform);
        go.SetActive(false);
        LundunPeopleSizer.Normalize(go);                       // safety net: nobody at the wrong size
        go.name = prefab.name + "_" + peds.Count;
        foreach (Animator a in go.GetComponentsInChildren<Animator>(true))
        {
            a.cullingMode = AnimatorCullingMode.CullCompletely;   // off-screen = no animation work
            if (a.runtimeAnimatorController == null && peopleController != null) a.runtimeAnimatorController = peopleController;
        }
        Ped np = new Ped { go = go, health = go.GetComponent<Health>(), renderers = go.GetComponentsInChildren<Renderer>(true), agent = go.GetComponent<UnityEngine.AI.NavMeshAgent>() };
        peds.Add(np);
        return np;
    }

    /// E7b: a new person of their own for another system to look after (the Lundun Wheel's crowd), made under parent,
    /// switched off. Not part of this pool or its budget: the caller owns it.
    public GameObject NewPerson(Transform parent) { return NewPerson(parent, null); }

    /// R4a: the same, preferring a look (e.g. "Street": Ped_Street_*) when there is one.
    public GameObject NewPerson(Transform parent, string look)
    {
        if (pedestrianPrefabs == null || pedestrianPrefabs.Length == 0) return null;
        GameObject prefab = null;
        if (!string.IsNullOrEmpty(look))
        {
            List<GameObject> match = new List<GameObject>();
            foreach (GameObject g in pedestrianPrefabs) if (g != null && g.name.Contains(look)) match.Add(g);
            if (match.Count > 0) prefab = match[rng.Next(match.Count)];
        }
        if (prefab == null) prefab = pedestrianPrefabs[rng.Next(pedestrianPrefabs.Length)];
        if (prefab == null) return null;
        GameObject go = Instantiate(prefab, parent);
        go.SetActive(false);
        LundunPeopleSizer.Normalize(go);
        foreach (Animator a in go.GetComponentsInChildren<Animator>(true))
        {
            a.cullingMode = AnimatorCullingMode.CullCompletely;
            if (a.runtimeAnimatorController == null && peopleController != null) a.runtimeAnimatorController = peopleController;
        }
        return go;
    }

    /// S3: a car for a mission (Tayo's car, the swap car): one of the city's models in one of its colours (picked by
    /// 'look'), parked at pos facing rot, not part of the traffic: the caller owns it. Null if there are no car models.
    /// S6: which car look (for NewCar) has this in its name ("Van"), or -1.
    public int LookIndex(string nameHas)
    {
        if (carPrefabs == null) return -1;
        for (int i = 0; i < carPrefabs.Length; i++)
            if (carPrefabs[i] != null && carPrefabs[i].name.IndexOf(nameHas, System.StringComparison.OrdinalIgnoreCase) >= 0) return i;
        return -1;
    }

    public GameObject NewCar(Transform parent, Vector3 pos, Quaternion rot, int look)
    {
        if (carPrefabs == null || carPrefabs.Length == 0) return null;
        GameObject prefab = null;
        for (int i = 0; i < carPrefabs.Length && prefab == null; i++) prefab = carPrefabs[(System.Math.Abs(look) + i) % carPrefabs.Length];
        if (prefab == null) return null;
        GameObject go = Instantiate(prefab, parent);
        go.SetActive(false);
        go.name = "MissionCar_" + prefab.name;
        int ci = System.Math.Abs(look * 7 + 3) % paintColours.Length;
        Repaint(go, paintColours[ci], ci);
        LundunTrafficCar ai = go.GetComponent<LundunTrafficCar>();
        if (ai != null) DestroyImmediate(ai);
        Vector3 at = pos + Vector3.up * 0.6f;
        go.transform.SetPositionAndRotation(at, rot);
        go.SetActive(true);
        Rigidbody rb = go.GetComponent<Rigidbody>();
        if (rb != null) { rb.position = at; rb.rotation = rot; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        CarController cc = go.GetComponent<CarController>();
        if (cc != null) cc.SetTouchInput(0f, 0f);
        return go;
    }

    /// R4a: the nearest ordinary pedestrian out walking (alive, not busy, not fighting), within 'within' metres. Null if none.
    public GameObject NearestPedestrian(Vector3 at, float within)
    {
        GameObject best = null; float bd = within;
        foreach (Ped p in peds)
        {
            if (!p.active || p.go == null || (p.health != null && p.health.IsDead)) continue;
            if (LundunStagger.Busy(p.go) || p.go.GetComponent<LundunAngryDriver>() != null) continue;
            NPCBrain b = p.go.GetComponent<NPCBrain>();
            if (b == null || !b.enabled) continue;
            float d = Flat(p.go.transform.position, at);
            if (d < bd) { bd = d; best = p.go; }
        }
        return best;
    }

    /// G8.4a Pass 1: the town's own pedestrians within 'within' of 'at' who are out walking and free to react (alive,
    /// active, their brain on and calm, not stumbling or squaring up). Never anyone a mission or another system owns.
    public void CalmPedestrians(Vector3 at, float within, List<NPCBrain> into)
    {
        foreach (Ped p in peds)
        {
            if (!p.active || p.go == null || (p.health != null && p.health.IsDead)) continue;
            if (Flat(p.go.transform.position, at) > within) continue;
            if (LundunStagger.Busy(p.go) || p.go.GetComponent<LundunAngryDriver>() != null) continue;
            NPCBrain b = p.go.GetComponent<NPCBrain>();
            if (b != null && b.Calm) into.Add(b);
        }
    }

    /// G8.4a Pass 1: one of the town's own pedestrians (this pool), out and about, not fighting or stumbling.
    public bool IsAmbient(GameObject g)
    {
        if (g == null || LundunStagger.Busy(g) || g.GetComponent<LundunAngryDriver>() != null) return false;
        foreach (Ped p in peds) if (p.go == g) return p.active;
        return false;
    }

    /// G8.4a Pass 1: how many of the town's pedestrians are filming and watching right now.
    public void CountReacting(out int filming, out int watching)
    {
        filming = watching = 0;
        foreach (Ped p in peds)
        {
            if (!p.active || p.go == null) continue;
            NPCBrain b = p.go.GetComponent<NPCBrain>();
            if (b == null) continue;
            if (b.Filming) filming++; else if (b.Watching) watching++;
        }
    }

    /// R4b: trouble at 'at' (a gang fight, gunfire that isn't James's): ordinary pedestrians within 'radius' run from it.
    public void Scare(Vector3 at, float radius)
    {
        foreach (Ped p in peds)
        {
            if (!p.active || p.go == null || (p.health != null && p.health.IsDead)) continue;
            if (Flat(p.go.transform.position, at) > radius) continue;
            NPCBrain b = p.go.GetComponent<NPCBrain>();
            if (b != null && b.enabled) b.Panic(at);
        }
    }

    /// Puts a person at a specific spot right now (e.g. a driver pulled out of a car). Null if none free.
    public GameObject SpawnPersonAt(Vector3 near, float yaw)
    {
        if (!UnityEngine.AI.NavMesh.SamplePosition(near, out UnityEngine.AI.NavMeshHit hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) return null;
        Ped p = GetPooled(hit.position);
        if (p == null)
        {
            // pool full: borrow the farthest unseen person
            Camera cam = Camera.main; float fd = -1f;
            foreach (Ped q in peds)
                if (q.active && (q.health == null || !q.health.IsDead) && !Seen(q, cam))
                {
                    float d = Flat(q.go.transform.position, near);
                    if (d > fd) { fd = d; p = q; }
                }
            if (p == null) return null;
            p.go.SetActive(false);
        }
        p.go.transform.SetPositionAndRotation(hit.position, Quaternion.Euler(0f, yaw, 0f));
        p.go.SetActive(true);
        p.active = true;
        return p.go;
    }

    // ------------------------------------------------------------------ cars
    void TickCars(Vector3 player, int movingTarget, int parkedTarget)
    {
        if (carPrefabs == null || carPrefabs.Length == 0) return;
        Camera cam = Camera.main;
        movingCount = 0; parkedCount = 0;
        for (int i = cars.Count - 1; i >= 0; i--)
        {
            Car c = cars[i];
            if (c.go == null) { cars.RemoveAt(i); continue; }
            if (!c.active) continue;
            if (c.cc.IsDriven) continue;                                      // James's ride: never touch it
            float d = Flat(c.go.transform.position, player);
            bool seen = SeenCar(c, cam);
            bool damaged = c.health != null && (c.health.IsWrecked || c.health.IsBurning || c.health.Current < 60f);
            if (d > carDespawnBeyond - (c.bus ? 20f : 0f) && !seen)            // fix: buses go once they've moved on
            {
                if (damaged || c.go.transform.position.y < -5f) { Destroy(c.go); cars.RemoveAt(i); continue; }
                c.go.SetActive(false); c.active = false; continue;
            }
            if (c.health != null && c.health.IsWrecked) continue;            // wrecks don't count
            if (c.bus) continue;                                              // counted in TickBuses
            // too many standing cars (e.g. lots you've stolen and dumped): tidy the far, unseen ones away
            if (c.ai.CurrentMode != LundunTrafficCar.Mode.Driving && parkedCount >= parkedTarget && d > 60f && !seen)
            { if (damaged) { Destroy(c.go); cars.RemoveAt(i); } else { c.go.SetActive(false); c.active = false; } continue; }
            if (c.ai.CurrentMode == LundunTrafficCar.Mode.Driving) movingCount++; else parkedCount++;
        }

        int spawned = 0;
        while (spawned < 2 && movingCount < movingTarget && SpawnCar(player, cam, false)) { movingCount++; spawned++; }
        while (spawned < 2 && parkedCount < parkedTarget && SpawnCar(player, cam, true)) { parkedCount++; spawned++; }
    }

    bool SpawnCar(Vector3 player, Camera cam, bool parked)
    {
        // L3: parked cars go in the marked bays when the city has them (Lundun → 23)
        if (parked && LundunParking.Instance != null && LundunParking.Instance.SlotCount > 0) return SpawnInBay(player, cam);
        LundunNavigation nav = LundunNavigation.Instance;
        if (nav == null || nav.Graph == null) return false;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            NavPoint p, dir; double halfWidth, pave, along; int edge; string cls;
            if (!nav.Graph.RandomRoadSpot(new NavPoint(player.x, player.z), parked ? spawnNearest : carSpawnNearest, carSpawnFarthest, rng, false,
                                          parked ? ParkClasses : DriveClasses, out p, out dir, out halfWidth, out pave, out edge, out along, out cls)) return false;
            int a, b; nav.Graph.EdgeEnds(edge, out a, out b);
            NavPoint na = nav.Graph.NodePosition(a), nb = nav.Graph.NodePosition(b);
            if (NavPoint.Dist(p, na) < 18 || NavPoint.Dist(p, nb) < 18) continue;          // not in a junction
            if (InOldStreet(p)) continue;

            bool forward = rng.NextDouble() < 0.5;                                          // which way it faces
            Vector3 along3 = new Vector3((float)dir.x, 0f, (float)dir.z) * (forward ? 1f : -1f);
            Vector3 left = new Vector3(-along3.z, 0f, along3.x);
            float lateral = parked ? (float)halfWidth - 1.2f : LundunDriver.LaneOffset(halfWidth * 2, cls, nav.Graph.EdgeRoadName(a, b), false, false, 1f);   // V2c: in the kerb lane
            Vector3 pos = new Vector3((float)p.x, 0f, (float)p.z) + left * lateral;
            pos = LundunGround.On(pos);                                                    // G7b: on the hills, on the road
            if (cam != null && LundunView.CanSee(cam, pos)) continue;
            if (Physics.CheckSphere(pos + Vector3.up, parked ? parkedCarSpacing : movingCarSpacing, LayerMask.GetMask("Vehicle", "Player"), QueryTriggerInteraction.Ignore)) continue;

            Car c = GetPooledCar();
            if (c == null) return false;
            Quaternion rot = Quaternion.LookRotation(along3, Vector3.up);
            Vector3 at = pos + Vector3.up * 1.0f;
            c.go.transform.SetPositionAndRotation(at, rot);
            c.go.SetActive(true);
            c.rb.position = at; c.rb.rotation = rot;
            c.rb.linearVelocity = Vector3.zero; c.rb.angularVelocity = Vector3.zero;
            c.cc.SetTouchInput(0f, 0f);
            Fresh(c);
            c.active = true;
            if (parked) c.ai.BeginParked();
            else
            {
                float speed = cls == "ring" ? 16f : cls == "arterial" ? 12f : cls == "service" ? 6f : 9f;
                c.ai.BeginDriving(nav.Graph, forward ? a : b, forward ? b : a, speed * Random.Range(0.85f, 1.1f));
                c.rb.linearVelocity = along3 * speed * 0.6f;                               // already moving
            }
            return true;
        }
        return false;
    }

    /// L3: a real (stealable) parked car in a free bay.
    bool SpawnInBay(Vector3 player, Camera cam)
    {
        Vector3 pos; Quaternion rot;
        if (!LundunParking.Instance.TryGetSlot(player, spawnNearest, carSpawnFarthest, rng, cam, out pos, out rot)) return false;
        Car c = GetPooledCar();
        if (c == null) return false;
        Vector3 at = pos + Vector3.up * 1.0f;
        c.go.transform.SetPositionAndRotation(at, rot);
        c.go.SetActive(true);
        c.rb.position = at; c.rb.rotation = rot;
        c.rb.linearVelocity = Vector3.zero; c.rb.angularVelocity = Vector3.zero;
        c.cc.SetTouchInput(0f, 0f);
        Fresh(c);
        c.active = true;
        c.ai.BeginParked();
        return true;
    }

    // ------------------------------------------------------------------ buses
    void TickBuses(Vector3 player, int target)
    {
        busCount = 0;
        if (busPrefab == null) return;
        foreach (Car c in cars) if (c.bus && c.active && c.go != null && !(c.health != null && c.health.IsWrecked)) busCount++;
        if (busCount >= target) return;
        LundunNavigation nav = LundunNavigation.Instance;
        if (nav == null || nav.Graph == null) return;
        // fix: with real bus stops, buses are sent to the stops near James where people are waiting (from out of sight,
        // a little way back down the road), so you see them where they belong: pulling in, people on and off, away
        LundunBusPassengers stopsNear = LundunBusPassengers.Instance;
        if (stopsNear != null && LundunDressing.Instance != null && LundunDressing.Instance.BusStopCount > 0)
        {
            int index; Vector3 point, travel;
            if (Time.time >= nextBusTry && stopsNear.StopWantingBus(out index, out point, out travel))
            {
                nextBusTry = Time.time + 2f;
                if (SendBusTo(nav.Graph, point, travel, player)) stopsNear.Sent(index);
            }
            return;
        }
        if (busRoutes == null)
        {
            busRoutes = new List<List<int>>();
            foreach (float[] r in RouteStops)
            {
                NavPoint[] stops = new NavPoint[r.Length / 2];
                for (int i = 0; i < stops.Length; i++) stops[i] = new NavPoint(r[i * 2], r[i * 2 + 1]);
                List<int> loop = nav.Graph.LoopRoute(stops);
                if (loop.Count >= 3) busRoutes.Add(loop);
            }
        }
        if (busRoutes.Count == 0) return;

        Camera cam = Camera.main;
        List<int> route = busRoutes[nextRoute++ % busRoutes.Count];
        // a hop on this route 90–220 m from the player, out of sight
        int start = rng.Next(route.Count);
        for (int k = 0; k < route.Count; k++)
        {
            int i = (start + k) % route.Count;
            NavPoint a = nav.Graph.NodePosition(route[i]), b = nav.Graph.NodePosition(route[(i + 1) % route.Count]);
            double len = NavPoint.Dist(a, b);
            if (len < 40) continue;
            NavPoint p = new NavPoint(a.x + (b.x - a.x) * 20 / len, a.z + (b.z - a.z) * 20 / len);   // 20 m past the junction
            float d = Vector2.Distance(new Vector2((float)p.x, (float)p.z), new Vector2(player.x, player.z));
            if (d < 90f || d > 220f) continue;
            double w; string cls; nav.Graph.EdgeInfo(route[i], route[(i + 1) % route.Count], out w, out cls);
            Vector3 along = new Vector3((float)(b.x - a.x), 0f, (float)(b.z - a.z)).normalized;
            Vector3 left = new Vector3(-along.z, 0f, along.x);
            Vector3 pos = new Vector3((float)p.x, 0f, (float)p.z) + left * LundunDriver.LaneOffset(w, cls, null, false, true, 1f);   // V2c: in its lane
            pos = LundunGround.On(pos);                                                    // G7b: on the hills, on the road
            if (cam != null && LundunView.CanSee(cam, pos)) continue;
            if (Physics.CheckSphere(pos + Vector3.up * 1.5f, 6f, LayerMask.GetMask("Vehicle", "Player"), QueryTriggerInteraction.Ignore)) continue;

            Car c = GetPooledBus();
            if (c == null) return;
            Quaternion rot = Quaternion.LookRotation(along, Vector3.up);
            Vector3 at = pos + Vector3.up * 1.2f;
            c.go.transform.SetPositionAndRotation(at, rot);
            c.go.SetActive(true);
            c.rb.position = at; c.rb.rotation = rot;
            c.rb.linearVelocity = along * busSpeed * 0.5f; c.rb.angularVelocity = Vector3.zero;
            c.cc.SetTouchInput(0f, 0f);
            Fresh(c);
            c.active = true;
            c.ai.BeginRoute(nav.Graph, route, i, busSpeed);
            return;
        }
    }

    private float nextBusTry;
    private readonly List<int> busScratch = new List<int>();

    /// A bus on the road 70–120 m before this stop (back along the way buses come), out of sight, heading for it.
    bool SendBusTo(LundunRoadGraph g, Vector3 stop, Vector3 travel, Vector3 player)
    {
        NavPoint on = g.NearestOnRoad(new NavPoint(stop.x, stop.z), out int e, out double t, out double off);
        if (e < 0) return false;
        g.EdgeEnds(e, out int from, out int to);
        if (Vector3.Dot(Node(g, to) - Node(g, from), travel) < 0f) { int x = from; from = to; to = x; }
        Vector3 here = new Vector3((float)on.x, 0f, (float)on.z);
        float back = (float)(rng.NextDouble() * 50.0 + 70.0);
        bool found = false;
        for (int step = 0; step < 6 && !found; step++)
        {
            Vector3 F = Node(g, from);
            float d = Flat(here, F);
            if (back <= d - 8f) { here += (F - here).normalized * back; found = true; break; }
            back -= d; here = F;
            // the road that leads most straight into 'from'
            g.NextNodes(from, to, busScratch);
            Vector3 dirIn = (Node(g, to) - F).normalized;
            int bestP = -1; float bestA = 50f;
            foreach (int o in busScratch)
            {
                float ang = Vector3.Angle((F - Node(g, o)).normalized, dirIn);
                if (ang < bestA) { bestA = ang; bestP = o; }
            }
            if (bestP < 0) return false;
            to = from; from = bestP;
        }
        if (!found) return false;
        Vector3 along = (Node(g, to) - Node(g, from)).normalized;
        double w; string cls; g.EdgeInfo(from, to, out w, out cls);
        Vector3 pos = here + new Vector3(-along.z, 0f, along.x) * LundunDriver.LaneOffset(w, false, true);
        pos = LundunGround.On(pos);                                                        // G7b: on the hills, on the road
        float dp = Flat(pos, player);
        if (dp < 60f || dp > 190f) return false;
        Camera cam = Camera.main;
        if (cam != null && LundunView.CanSee(cam, pos)) return false;
        if (Physics.CheckSphere(pos + Vector3.up * 1.5f, 7f, LayerMask.GetMask("Vehicle", "Player"), QueryTriggerInteraction.Ignore)) return false;
        Car c = GetPooledBus();
        if (c == null) return false;
        Quaternion rot = Quaternion.LookRotation(along, Vector3.up);
        Vector3 at = pos + Vector3.up * 1.2f;
        c.go.transform.SetPositionAndRotation(at, rot);
        c.go.SetActive(true);
        c.rb.position = at; c.rb.rotation = rot;
        c.rb.linearVelocity = along * busSpeed * 0.5f; c.rb.angularVelocity = Vector3.zero;
        c.cc.SetTouchInput(0f, 0f);
        Fresh(c);
        c.active = true;
        c.ai.BeginDriving(g, from, to, busSpeed);
        return true;
    }

    static Vector3 Node(LundunRoadGraph g, int n) { NavPoint p = g.NodePosition(n); return new Vector3((float)p.x, 0f, (float)p.z); }

    Car GetPooledBus()
    {
        foreach (Car c in cars) if (c.bus && !c.active && c.go != null) return c;
        if (busPrefab == null) return null;
        GameObject go = Instantiate(busPrefab, transform);
        go.SetActive(false);
        go.name = busPrefab.name + "_" + cars.Count;
        LundunTrafficCar ai = go.GetComponent<LundunTrafficCar>();
        if (ai == null) ai = go.AddComponent<LundunTrafficCar>();
        Car nc = new Car { go = go, ai = ai, cc = go.GetComponent<CarController>(), rb = go.GetComponent<Rigidbody>(), bus = true,
                           health = go.GetComponent<VehicleHealth>(), renderers = go.GetComponentsInChildren<Renderer>(true) };
        cars.Add(nc);
        return nc;
    }

    /// V4a: a reused car comes back without the last owner's dents and smashed lamps.
    static void Fresh(Car c)
    {
        LundunCarDamage d = c.go.GetComponent<LundunCarDamage>();
        if (d != null) d.Repair();
    }

    Car GetPooledCar()
    {
        foreach (Car c in cars) if (!c.active && !c.bus && c.go != null) return c;
        int carsMade = 0; foreach (Car c in cars) if (!c.bus) carsMade++;
        if (carsMade >= Budgets[2, 1] + Budgets[2, 2]) return null;
        GameObject prefab = carPrefabs[rng.Next(carPrefabs.Length)];
        if (prefab == null) return null;
        return MakeCar(prefab);
    }

    Car MakeCar(GameObject prefab)
    {
        GameObject go = Instantiate(prefab, transform);
        go.SetActive(false);
        go.name = prefab.name + "_" + cars.Count;
        int ci = rng.Next(paintColours.Length);
        Repaint(go, paintColours[ci], ci);
        LundunTrafficCar ai = go.GetComponent<LundunTrafficCar>();
        if (ai == null) ai = go.AddComponent<LundunTrafficCar>();
        Car nc = new Car { model = prefab.name, go = go, ai = ai, cc = go.GetComponent<CarController>(), rb = go.GetComponent<Rigidbody>(),
                           health = go.GetComponent<VehicleHealth>(), renderers = go.GetComponentsInChildren<Renderer>(true) };
        cars.Add(nc);
        return nc;
    }

    // ------------------------------------------------------------------ v53: any parked car can be taken
    /// A real, drivable car of this model (a car prefab's name) parked exactly at pos / rot, wearing the same paint as
    /// 'like' (the static parked car it replaces). LundunParking calls this as James walks up to a parked car.
    /// Null if that model isn't one of the traffic's, or every car is in use.
    public GameObject ParkReal(string model, Vector3 pos, Quaternion rot, Renderer like)
    {
        if (carPrefabs == null) return null;
        GameObject prefab = null;
        foreach (GameObject p in carPrefabs) if (p != null && p.name == model) { prefab = p; break; }
        if (prefab == null) return null;
        Car c = null;
        foreach (Car k in cars) if (!k.active && !k.bus && k.go != null && k.model == model) { c = k; break; }
        if (c == null)
        {
            int made = 0; foreach (Car k in cars) if (!k.bus) made++;
            if (made < Budgets[2, 1] + Budgets[2, 2] + 6) c = MakeCar(prefab);        // a few extra, kept for this
            else
            {   // every car is out: take a parked one of this model that's far away and out of sight
                Camera cam = Camera.main; float far = 70f;
                foreach (Car k in cars)
                {
                    if (!k.active || k.bus || k.go == null || k.model != model || k.cc.IsDriven || k.ai.CurrentMode == LundunTrafficCar.Mode.Driving) continue;
                    float d = Flat(k.go.transform.position, pos);
                    if (d > far && !SeenCar(k, cam)) { far = d; c = k; }
                }
                if (c == null) return null;
                c.go.SetActive(false);
            }
        }
        if (c == null) return null;
        Vector3 at = pos + Vector3.up * 0.1f;
        c.go.transform.SetPositionAndRotation(at, rot);
        c.go.SetActive(true);
        c.rb.position = at; c.rb.rotation = rot;
        c.rb.linearVelocity = Vector3.zero; c.rb.angularVelocity = Vector3.zero;
        c.cc.SetTouchInput(0f, 0f);
        Fresh(c);
        c.active = true;
        c.ai.BeginParked();
        // the same paint as the car it replaces
        LundunCarPaint paint = c.go.GetComponent<LundunCarPaint>();
        if (paint != null && like != null && paint.Variants != null)
        {
            Material[] worn = like.sharedMaterials;
            for (int i = 0; i < paint.Variants.Length; i++)
                if (paint.Variants[i] != null && System.Array.IndexOf(worn, paint.Variants[i]) >= 0) { paint.Use(i); break; }
        }
        return c.go;
    }

    /// v53: is this car still standing parked where it was put (nobody has driven or damaged it)?
    public bool StillParkedAt(GameObject car, Vector3 pos)
    {
        foreach (Car c in cars)
            if (c.go == car)
                return c.active && !c.cc.IsDriven && c.ai.CurrentMode == LundunTrafficCar.Mode.Parked && Flat(car.transform.position, pos) < 0.8f
                       && !(c.health != null && (c.health.IsWrecked || c.health.IsBurning));
        return false;
    }

    /// v53: is this one of the traffic's cars, and out in the world right now?
    public bool IsOut(GameObject car)
    {
        foreach (Car c in cars) if (c.go == car) return c.active;
        return false;
    }

    /// v53: put a car made by ParkReal back in the pool (the static parked car is shown again in its place).
    public void TakeBack(GameObject car)
    {
        foreach (Car c in cars) if (c.go == car && !c.cc.IsDriven) { c.go.SetActive(false); c.active = false; return; }
    }

    /// Swaps paint materials (names containing "Paint" or "Roof") for a shared coloured copy — cheap to draw.
    void Repaint(GameObject go, Color colour, int colourIndex)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || !(m.name.Contains("Paint") || m.name.Contains("Roof"))) continue;
                Material[] set;
                if (!paintCache.TryGetValue(m, out set)) { set = new Material[paintColours.Length]; paintCache[m] = set; }
                if (set[colourIndex] == null)
                {
                    set[colourIndex] = new Material(m);
                    set[colourIndex].name = m.name + "_" + colourIndex;
                    set[colourIndex].SetColor("_BaseColor", colour);
                }
                mats[i] = set[colourIndex];
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    bool InOldStreet(NavPoint p)
    {
        LundunNavigation nav = LundunNavigation.Instance;
        if (nav == null || nav.World == null || nav.World.existingStreet == null) return false;
        LwExistingStreet e = nav.World.existingStreet;
        return Mathf.Abs((float)p.x - e.centreX) < e.sizeX / 2f + 12f && Mathf.Abs((float)p.z - e.centreZ) < e.sizeZ / 2f + 12f;
    }

    static bool SeenCar(Car c, Camera cam)
    {
        foreach (Renderer r in c.renderers) if (r != null && r.isVisible) return true;
        return false;
    }

    /// Which look suits this spot: "Suit" in Knightsbury, "Street" on the estate / in Peckam, "Work" at the warehouses.
    string LookFor(Vector3 at)
    {
        LundunNavigation nav = LundunNavigation.Instance;
        if (nav == null || nav.World == null || nav.World.districts == null) return null;
        foreach (LwPoly d in nav.World.districts)
        {
            if (!InPoly(at.x, at.z, d.polygon)) continue;
            switch (d.id)
            {
                case "D_KNIGHT": return "Suit";
                case "D_GILMOR": case "D_PECKAM": return "Street";
                case "D_CANARY": return "Work";
                default: return null;
            }
        }
        return null;
    }

    static bool InPoly(float x, float z, LwPoint[] p)
    {
        bool c = false;
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            if (((p[i].z > z) != (p[j].z > z)) && (x < (p[j].x - p[i].x) * (z - p[i].z) / (p[j].z - p[i].z) + p[i].x)) c = !c;
        return c;
    }

    // V2c: more people about when you're on a high street, fewer on the back streets and the Ring (eased, so the
    // crowd doesn't jump as you turn a corner). New people are also put down on the busy streets first (the road graph).
    float streetBusy = 1f, nextBusyLook;
    float StreetBusy(Vector3 player)
    {
        if (Time.time >= nextBusyLook)
        {
            nextBusyLook = Time.time + 1f;
            LundunNavigation nav = LundunNavigation.Instance;
            double f = nav != null && nav.Graph != null ? nav.Graph.FootfallNear(new NavPoint(player.x, player.z)) : 1;
            float want = f >= 3.5 ? 1.25f : f >= 1.5 ? 1.1f : f >= 0.9 ? 0.88f : 0.75f;
            streetBusy = Mathf.MoveTowards(streetBusy, want, 0.08f);
        }
        return streetBusy;
    }

    bool FindPavementSpot(Vector3 player, Camera cam, out Vector3 pos)
    {
        pos = Vector3.zero;
        LundunNavigation nav = LundunNavigation.Instance;
        if (nav == null || nav.Graph == null) return false;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            NavPoint p, dir; double halfWidth, pave;
            if (!nav.Graph.RandomRoadPoint(new NavPoint(player.x, player.z), pedSpawnNearest, pedSpawnFarthest, rng, true, out p, out dir, out halfWidth, out pave)) return false;
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            Vector3 left = new Vector3(-(float)dir.z, 0f, (float)dir.x);
            Vector3 c = new Vector3((float)p.x, 0.5f, (float)p.z) + left * side * (float)(halfWidth + pave * 0.5);
            c = LundunGround.On(c);                                                        // G7b: on the hills, on the pavement
            if (cam != null && LundunView.CanSee(cam, c)) continue;
            if (!UnityEngine.AI.NavMesh.SamplePosition(c, out UnityEngine.AI.NavMeshHit hit, 2f, 1 << 4)) continue;   // pavement area only
            pos = hit.position;
            return true;
        }
        return false;
    }

    static bool Seen(Ped p, Camera cam)
    {
        foreach (Renderer r in p.renderers) if (r != null && r.isVisible) return true;
        return false;
    }

    static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    // ------------------------------------------------------------------ budget helpers
    /// How busy the streets are at a given hour (0..1).
    /// G8.4a Pass 0: people on the pavements by hour (1 = the old daytime full). Rush hours 110%, the evening 110%
    /// (7pm to 11.30pm), midnight 100%, 1am 90%, 3–5am 50%, 6am 70%.
    public static float PeopleAt(float h)
    {
        float[] hours = { 0f, 1f, 3f, 5f, 6f, 8f, 9.5f, 16.5f, 17.5f, 19f, 23.5f, 24f };
        float[] dens = { 1f, 0.9f, 0.5f, 0.5f, 0.7f, 1.1f, 1f, 1f, 1.1f, 1.1f, 1.1f, 1f };
        h = Mathf.Repeat(h, 24f);
        for (int i = 0; i + 1 < hours.Length; i++)
            if (h <= hours[i + 1]) return Mathf.Lerp(dens[i], dens[i + 1], Mathf.InverseLerp(hours[i], hours[i + 1], h));
        return dens[0];
    }

    public static float DensityAt(float h)
    {
        float[] hours = { 0f, 3f, 5f, 7f, 9f, 12f, 17f, 19f, 22f, 24f };
        float[] dens = { 0.55f, 0.35f, 0.35f, 0.6f, 0.9f, 0.8f, 1f, 1f, 0.75f, 0.55f };
        for (int i = 0; i + 1 < hours.Length; i++)
            if (h <= hours[i + 1]) return Mathf.Lerp(dens[i], dens[i + 1], Mathf.InverseLerp(hours[i], hours[i + 1], h));
        return dens[0];
    }

    void Adapt()
    {
        if (!adaptive || Time.timeScale == 0f) return;
        if (frameAvg > slowFrame) { slowFor += tickEvery; fastFor = 0f; } else if (frameAvg < okFrame) { fastFor += tickEvery; slowFor = 0f; }
        if (slowFor >= 3f) { Scale = Mathf.Max(0.4f, Scale * 0.85f); slowFor = 0f; }
        if (fastFor >= 10f) { Scale = Mathf.Min(1f, Scale * 1.05f); fastFor = 0f; }
    }

    void MakeStats()
    {
        Canvas canvas = null;
        foreach (Canvas c in FindObjectsByType<Canvas>()) if (c.isRootCanvas) { canvas = c; break; }
        if (canvas == null) return;
        GameObject g = new GameObject("PopulationStats", typeof(RectTransform));
        g.transform.SetParent(canvas.transform, false);
        RectTransform rt = (RectTransform)g.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -8f); rt.sizeDelta = new Vector2(700f, 34f);
        stats = g.AddComponent<TextMeshProUGUI>();
        stats.fontSize = 22; stats.alignment = TextAlignmentOptions.Center;
        stats.color = new Color(1f, 1f, 1f, 0.75f); stats.raycastTarget = false;
    }
}

/// Shared "can the camera see this spot?" test: on screen and not hidden behind a building.
public static class LundunView
{
    static int mask = -1;
    public static bool CanSee(Camera cam, Vector3 p)
    {
        Vector3 v = cam.WorldToViewportPoint(p + Vector3.up);
        if (!(v.z > 0f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f)) return false;
        if (mask == -1) mask = LayerMask.GetMask("Default");
        return !Physics.Linecast(cam.transform.position, p + Vector3.up * 1.5f, mask, QueryTriggerInteraction.Ignore);
    }
}
