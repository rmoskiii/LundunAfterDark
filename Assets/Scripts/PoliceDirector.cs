// W1: some tuning fields below are kept (so nothing in the prefabs/scene is lost) but the wanted level now drives
// them through PoliceTiers. This hides the "assigned but never used" warnings for those.
#pragma warning disable 0414
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// Sends police cars. W1: how many, how quickly and from how far comes from the wanted level (PoliceTiers):
///   • new units appear on a road out of sight, around where the police THINK you are (last sighting / the
///     reported crime), never around where you really are — and never right next to you
///   • from 3★ some of them are armed response units
///   • only from 3★ are cars left far behind recalled and sent in again (low stars: lose them and they stay lost)
///   • G8.5a, 4★ and up: half the new units are cut-offs, sent to a road AHEAD of where you're heading (10–15 s
///     ahead at your speed), still never on camera and never closer than 60 m; and cars left more than 180 m
///     behind are recalled (300 m below 4★)
/// Prototype scene (no road network): falls back to the old fixed spawn points.
public class PoliceDirector : MonoBehaviour
{
    [SerializeField] private PoliceAI policeCarPrefab;

    [Header("Spawning near you (Lundun)")]
    [SerializeField] private int maxCars = 4;                 // 1★ = 1 car … 4★ = 4 cars
    [SerializeField] private float spawnNearest = 90f;
    [SerializeField] private float spawnFarthest = 160f;
    [SerializeField] private float firstCarDelay = 1.5f;      // after you first get a star
    [SerializeField] private float spawnDelay = 2.5f;         // between further cars
    [SerializeField] private float recallDistance = 300f;     // further than this and unseen = sent in again

    [Header("Cut-offs (G8.5a, 4★ and up)")]
    [SerializeField] private int cutOffFromStars = 4;
    [Tooltip("Share of new units sent ahead of you instead of behind")]
    [Range(0f, 1f)] [SerializeField] private float cutOffShare = 0.5f;
    [Tooltip("How far ahead: this many seconds at your current speed")]
    [SerializeField] private Vector2 cutOffLead = new Vector2(10f, 15f);
    [Tooltip("The point ahead is at least / at most this far from you")]
    [SerializeField] private Vector2 cutOffAhead = new Vector2(70f, 220f);
    [Tooltip("A cut-off never appears closer to you than this")]
    [SerializeField] private float cutOffNotWithin = 60f;
    [Tooltip("4★ and up: unseen cars further than this from both you and the search area are recalled")]
    [SerializeField] private float recallDistanceHigh = 180f;

    [Header("Fallback: fixed spawn points (Prototype scene)")]
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private float minSpawnDistance = 30f;
    [SerializeField] private float maxSpawnDistance = 260f;

    private readonly List<PoliceAI> units = new List<PoliceAI>();
    private static PoliceDirector instance;

    void Awake()
    {
        instance = this;
        // W1b: everyday foot and car patrols live alongside the director
        if (GetComponent<LundunPatrols>() == null) gameObject.AddComponent<LundunPatrols>();
        // W3: roadblocks (4★+, while driving)
        if (GetComponent<LundunRoadblocks>() == null) gameObject.AddComponent<LundunRoadblocks>();
        // E3: the expansion areas' own fixed spawn points join the fallback list
        List<Transform> all = new List<Transform>();
        if (spawnPoints != null) all.AddRange(spawnPoints);
        int before = all.Count;
        foreach (LundunExpansionArea area in FindObjectsByType<LundunExpansionArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (Transform t in area.PoliceSpawns) if (t != null && !all.Contains(t)) all.Add(t);
        if (all.Count > before) spawnPoints = all.ToArray();
    }

    void OnDestroy() { if (instance == this) instance = null; }

    /// The car prefab police are sent in (W1b patrols use it too).
    public static PoliceAI CarPrefab => instance != null ? instance.policeCarPrefab : null;

    /// Phase 5: a mission sends one police car to a spot (M02: one pulling up at Basketful as James comes out). It comes
    /// from a road 50–110 m away that the camera can't see, and joins this level's units like any other.
    public static bool SendCarTo(Vector3 where)
    {
        if (instance == null || instance.policeCarPrefab == null) return false;
        WantedSystem w = WantedSystem.Instance;
        int stars = w != null ? Mathf.Max(1, w.Stars) : 1;
        PoliceTiers.Tier tier = PoliceTiers.For(stars);
        Vector3 player = w != null && w.PlayerTarget != null ? w.PlayerTarget.position : where;
        Vector3 pos; Quaternion rot;
        if (!instance.FindRoadSpot(where, player, tier, out pos, out rot)) return false;
        PoliceAI car = Instantiate(instance.policeCarPrefab, pos, rot);
        car.Armed = false;
        instance.units.Add(car);
        return true;
    }

    /// W1b: a patrol car joining the chase counts as one of this level's units (so fewer are sent in).
    public static void Adopt(PoliceAI car)
    {
        if (instance == null || car == null || instance.units.Contains(car)) return;
        instance.units.Add(car);
    }
    private float nextSpawnTime;
    private float nextRecall;
    private int lastStars;
    private readonly System.Random rng = new System.Random();
    // G8.5a: where James is heading (smoothed), for cut-offs
    private Vector3 lastPlayerPos, playerVel;
    private bool havePlayerPos;
    private float cutOffDebt;

    void Update()
    {
        WantedSystem wanted = WantedSystem.Instance;
        if (wanted == null || VehicleSystem.Locked) return;

        units.RemoveAll(u => u == null);
        int stars = wanted.Stars;
        if (stars == 0) units.RemoveAll(u => u.IsPatrolCar);       // W1b: patrols are back on their beat
        if (stars > 0 && lastStars == 0) nextSpawnTime = Time.time + (PoliceTiers.Instance != null ? PoliceTiers.For(stars).responseTime : firstCarDelay);
        else if (stars > lastStars) OnStarsUp(stars);
        lastStars = stars;

        Vector3 player = wanted.PlayerTarget.position;
        TrackPlayer(player);
        if (stars > 0 && PoliceTiers.For(stars).recall && Time.time >= nextRecall) { nextRecall = Time.time + 2f; Recall(wanted.LastKnownPosition, player, stars); }

        if (stars == 0) return;
        Helicopter(stars, wanted);
        PoliceTiers.Tier tier = PoliceTiers.For(stars);
        int armed = 0;
        foreach (PoliceAI u in units) if (u.Armed) armed++;
        bool needArmed = armed < tier.armedCars;
        bool needAny = units.Count < tier.cars;
        if ((needArmed || needAny) && Time.time >= nextSpawnTime)
        {
            // full up but short of armed response: the next car sent is armed (the oldest patrol stands down)
            if (!needAny && needArmed) StandDownOnePatrol(player);
            bool sent = false;
            // G8.5a: 4★+, a share of units (half: every other one) go ahead of you, if you're on the move and they've
            // had a fix on you lately; otherwise (or if there's no road ahead) the usual spot round the search area
            float due = stars >= cutOffFromStars ? cutOffDebt + cutOffShare : 0f;
            if (due >= 0.999f && wanted.SinceSeen < 10f && SpawnAhead(player, tier, needArmed)) { sent = true; cutOffDebt = due - 1f; }
            if (!sent && Spawn(wanted.LastKnownPosition, player, tier, needArmed)) { sent = true; cutOffDebt = Mathf.Min(due, 1f); }
            if (sent) nextSpawnTime = Time.time + tier.spawnGap;
            else nextSpawnTime = Time.time + 0.5f;     // no good spot this time; try again shortly
        }
    }

    // ------------------------------------------------------------------ W3: the helicopter (4★ and up)
    [Header("Helicopter (W3)")]
    [SerializeField] private int helicopterFromStars = 4;
    [Tooltip("Seconds after reaching the level before it arrives (it also flies in from far off)")]
    [SerializeField] private float helicopterDelay = 4f;
    [Tooltip("If it's shot down, how long before another comes")]
    [SerializeField] private float helicopterReplace = 60f;
    private LundunHeli heli;
    private float heliAt = -1f;

    void Helicopter(int stars, WantedSystem wanted)
    {
        if (stars < helicopterFromStars) { heliAt = -1f; return; }
        if (heli != null && !heli.Leaving) return;
        if (heliAt < 0f) heliAt = Time.time + helicopterDelay;
        if (Time.time < heliAt) return;
        VehicleHealth template = policeCarPrefab != null ? policeCarPrefab.GetComponent<VehicleHealth>() : null;
        heli = LundunHeli.Spawn(wanted.LastKnownPosition, template);
        heliAt = Time.time + helicopterReplace;               // used if this one is lost
    }

    /// W1: called when the stars go up, so the next level's response (e.g. armed units at 3★) is on its way.
    void OnStarsUp(int stars)
    {
        nextSpawnTime = Mathf.Min(nextSpawnTime, Time.time + PoliceTiers.For(stars).responseTime);
    }

    /// G8.5a: James's velocity on the ground, smoothed (teleports — a Tube ride, a respawn — reset it).
    void TrackPlayer(Vector3 player)
    {
        float dt = Time.deltaTime;
        if (!havePlayerPos || dt <= 0f) { lastPlayerPos = player; havePlayerPos = true; return; }
        Vector3 v = (player - lastPlayerPos) / dt; v.y = 0f;
        lastPlayerPos = player;
        if (v.magnitude > 80f) { playerVel = Vector3.zero; return; }
        playerVel = Vector3.Lerp(playerVel, v, 1f - Mathf.Exp(-2f * dt));
    }

    /// G8.5a: a cut-off: a road ahead of where James is heading, out of sight, the car facing back towards him.
    bool SpawnAhead(Vector3 player, PoliceTiers.Tier tier, bool armed)
    {
        Vector3 v = playerVel; v.y = 0f;
        if (v.magnitude < 2f) return false;                                   // standing about: nothing to cut off
        float lead = Mathf.Lerp(cutOffLead.x, cutOffLead.y, (float)rng.NextDouble());
        float ahead = Mathf.Clamp(v.magnitude * lead, cutOffAhead.x, cutOffAhead.y);
        Vector3 at = player + v.normalized * ahead;
        Vector3 pos; Quaternion rot;
        if (!FindRoadSpot(at, player, 0f, 45f, cutOffNotWithin, player, out pos, out rot)) return false;
        PoliceAI car = Instantiate(policeCarPrefab, pos, rot);
        car.Armed = armed;
        units.Add(car);
        return true;
    }

    bool Spawn(Vector3 around, Vector3 player, PoliceTiers.Tier tier, bool armed)
    {
        Vector3 pos; Quaternion rot;
        if (!FindRoadSpot(around, player, tier, out pos, out rot) && !FindFixedSpot(player, out pos, out rot)) return false;
        PoliceAI car = Instantiate(policeCarPrefab, pos, rot);
        car.Armed = armed;
        units.Add(car);
        return true;
    }

    /// Make room for an armed unit: the patrol car furthest from you (and out of sight, with nobody out) leaves.
    void StandDownOnePatrol(Vector3 player)
    {
        PoliceAI best = null; float bestD = -1f;
        Camera cam = Camera.main;
        foreach (PoliceAI u in units)
        {
            if (u.Armed || u.OfficersOut || u.CanSeeTarget) continue;
            if (cam != null && CanCameraSee(cam, u.transform.position)) continue;
            float d = Vector3.Distance(u.transform.position, player);
            if (d > bestD) { bestD = d; best = u; }
        }
        if (best == null) return;
        units.Remove(best);
        Destroy(best.gameObject);
    }

    /// A spot on a road around where the police think you are, that the camera can't see and not near you, facing that way.
    bool FindRoadSpot(Vector3 around, Vector3 player, PoliceTiers.Tier tier, out Vector3 pos, out Quaternion rot)
    {
        float near = PoliceTiers.Instance != null ? tier.spawnNearest : spawnNearest;
        float far = PoliceTiers.Instance != null ? tier.spawnFarthest : spawnFarthest;
        return FindRoadSpot(around, player, near, far, near * 0.6f, around, out pos, out rot);
    }

    /// G8.5a: the same, with the ring, the keep-away distance from James and where the car should face spelled out.
    bool FindRoadSpot(Vector3 around, Vector3 player, float near, float far, float notWithin, Vector3 faceTowards, out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero; rot = Quaternion.identity;
        LundunNavigation nav = LundunNavigation.Instance;
        if (nav == null || nav.Graph == null) return false;
        Camera cam = Camera.main;
        for (int attempt = 0; attempt < 16; attempt++)
        {
            NavPoint p, dir; double halfWidth;
            if (!nav.Graph.RandomRoadPoint(new NavPoint(around.x, around.z), near, far, rng, out p, out dir, out halfWidth)) return false;
            Vector3 flat = new Vector3((float)p.x, 0f, (float)p.z);
            Vector3 me = player; me.y = 0f;
            if (Vector3.Distance(flat, me) < notWithin) continue;                                   // never pops up near you
            Vector3 along = new Vector3((float)dir.x, 0f, (float)dir.z);
            Vector3 toward = faceTowards; toward.y = 0f;
            if (Vector3.Dot(along, toward - flat) < 0f) along = -along;                              // drive towards the search area (cut-offs: towards you)
            Vector3 left = new Vector3(-along.z, 0f, along.x);
            Vector3 candidate = LundunGround.On(new Vector3((float)p.x, 1f, (float)p.z) + left * (float)(halfWidth * 0.5));       // UK: left lane (G7b: on the hills too)
            if (cam != null && CanCameraSee(cam, candidate)) continue;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 4f, NavMesh.AllAreas)) continue;
            pos = hit.position + Vector3.up * 0.8f;
            rot = Quaternion.LookRotation(along, Vector3.up);
            return true;
        }
        return false;
    }

    static bool CanCameraSee(Camera cam, Vector3 p)
    {
        Vector3 v = cam.WorldToViewportPoint(p + Vector3.up);
        bool onScreen = v.z > 0f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
        if (!onScreen) return false;
        // on screen, but hidden behind a building is fine
        return !Physics.Linecast(cam.transform.position, p + Vector3.up * 1.5f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore);
    }

    bool FindFixedSpot(Vector3 player, out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero; rot = Quaternion.identity;
        if (spawnPoints == null) return false;
        List<Transform> options = new List<Transform>();
        foreach (Transform point in spawnPoints)
        {
            if (point == null) continue;
            float d = Vector3.Distance(point.position, player);
            if (d >= minSpawnDistance && d <= maxSpawnDistance) options.Add(point);
        }
        if (options.Count == 0) return false;
        options.Sort((a, b) => Vector3.Distance(a.position, player).CompareTo(Vector3.Distance(b.position, player)));
        Transform chosen = options[Random.Range(0, Mathf.Min(3, options.Count))];
        pos = chosen.position; rot = chosen.rotation;
        return true;
    }

    /// 3★ and up: cars stuck far from the search area (and not visible, nobody out on foot) are removed;
    /// Update sends a new one in, around the search area (not around you).
    void Recall(Vector3 searchArea, Vector3 player, int stars)
    {
        Camera cam = Camera.main;
        float limit = stars >= cutOffFromStars ? Mathf.Min(recallDistance, recallDistanceHigh) : recallDistance;   // G8.5a
        for (int i = units.Count - 1; i >= 0; i--)
        {
            PoliceAI u = units[i];
            if (u == null || u.OfficersOut || u.CanSeeTarget) continue;
            if (Vector3.Distance(u.transform.position, searchArea) < limit) continue;
            if (stars >= cutOffFromStars && Vector3.Distance(u.transform.position, player) < limit) continue;   // still near you: keep it
            if (cam != null && CanCameraSee(cam, u.transform.position)) continue;
            units.RemoveAt(i);
            Destroy(u.gameObject);
        }
    }
}
