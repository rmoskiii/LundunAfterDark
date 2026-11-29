using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// G8.4a Pass 1: BYSTANDERS (both modes; LundunPopulation adds this). Decides who reacts to what; NPCBrain does the
/// reacting (Film, Watch, Cower). Only the town's own walking pedestrians (LundunPopulation's pool, calm, alive, not
/// fighting or stumbling) ever react: people a mission switched on or scripted, gangs, bus queues, rough sleepers,
/// the evening groups and anyone in a pub are left alone.
///   a fight        (assaulting or killing a pedestrian or an officer) about 35% of those 8–35 m away who can see it
///                  get their phones out
///   a big crash    (James's car, 12 m/s or more, as G8.0 counts it) and hit-and-runs: about 45% of those within 40 m
///                  come over to watch (6–9 m from it), about 30% film
///   a carjacking   about 35% of those 8–35 m away film
///   gunfire        within 25 m they run as before, except about 1 in 4 who cower if there's cover within 6 m; 25–45 m
///                  away, about 15% film from a distance (nobody else nearby reacts differently from before)
///   at most 4 filming and 6 watching at once, from the existing people (no extra spawns); 20–30 s each, or until
///   James is 50 m away. A filmer films James (or the spot, if he's gone from it).
/// G8.4a Pass 2: HAVE-A-GO. After a fight James started, a carjacking or a big crash he caused, now and then (about
///   1 in 5) one of the town's pedestrians 6–25 m away who saw it squares up to him: fists only, the existing angry-
///   driver fighter (20 s, gives up beyond 40 m or if he drives off fast). Up to 2 friends within 6 m may back them up
///   (about half the time each, a moment later). Never if James has a gun out or has fired in the last 30 s, never
///   during a story mission, at most one at a time, then 3 minutes before the next. Hitting them back is an ordinary
///   assault (the existing crime rules).
/// The police never hear about any of it (wanted levels unchanged). Each filmer is noted on the incident (G8.0) as
/// "filmed" = how many people filmed it, attached when the record closes, for the feed (G8.4b) and wanted 2.0 (G8.5).
public class LundunBystanders : MonoBehaviour
{
    public static LundunBystanders Instance { get; private set; }

    public const int MaxFilming = 4, MaxWatching = 6;
    public const float FightFilm = 0.35f, CrashWatch = 0.45f, CrashFilm = 0.30f, CarjackFilm = 0.35f, ShotFilm = 0.15f, Cowers = 0.25f;
    public const float CoverWithin = 6f, HearRun = 25f, HearFilm = 45f;
    // G8.4a Pass 2: have-a-go
    public const float HaveAGoChance = 0.2f, HaveAGoNearest = 6f, HaveAGoFarthest = 25f, HaveAGoCooldown = 180f, FriendsWithin = 6f, FriendChance = 0.5f, ShotQuiet = 30f;
    public const int MaxFriends = 2;
    private float nextHaveAGo = -1f, lastJamesShot = -99f;
    private readonly List<LundunAngryDriver> heroes = new List<LundunAngryDriver>();
    /// Someone (or their friends) is having a go right now.
    public bool HavingAGo { get { heroes.RemoveAll(h => h == null); return heroes.Count > 0; } }

    public enum Kind { Fight, Crash, Carjack, Gunfire }

    /// Where James is (the camera's target), for NPCBrain's "50 m away: stop".
    public static Vector3 JamesAt { get; private set; }
    public static bool HasJames { get; private set; }
    public int Filming { get; private set; }
    public int Watching { get; private set; }

    private readonly List<NPCBrain> near = new List<NPCBrain>();
    private readonly Dictionary<NPCBrain, string> filmedFor = new Dictionary<NPCBrain, string>();
    private readonly Dictionary<string, int> pending = new Dictionary<string, int>();   // filmers per open record
    private readonly Dictionary<string, int> filmed = new Dictionary<string, int>();    // per record, so far
    private readonly float[] lastEvent = new float[4];
    private VehicleSystem vehicles;
    private int sightMask;
    private readonly RaycastHit[] hits = new RaycastHit[8];

    struct Queued { public Kind kind; public Vector3 at; public LundunIncidentKind record; public float due; }
    private readonly List<Queued> queue = new List<Queued>();

    void Awake() { Instance = this; sightMask = LayerMask.GetMask("Default"); for (int i = 0; i < lastEvent.Length; i++) lastEvent[i] = -99f; }

    void OnEnable()
    {
        CrimeSystem.Reported += OnCrime;
        CarCrash.Crashed += OnCrash;
        LundunTrafficCar.Carjacked += OnCarjack;
        PlayerCombat.GunshotFired += OnGunshot;
        LundunIncidents.Closed += OnRecordClosed;
    }

    void OnDisable()
    {
        CrimeSystem.Reported -= OnCrime;
        CarCrash.Crashed -= OnCrash;
        LundunTrafficCar.Carjacked -= OnCarjack;
        PlayerCombat.GunshotFired -= OnGunshot;
        LundunIncidents.Closed -= OnRecordClosed;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    // ------------------------------------------------------------------ what happened
    void OnCrime(CrimeType type, Vector3 at)
    {
        if (type == CrimeType.AssaultPedestrian || type == CrimeType.KillPedestrian || type == CrimeType.AssaultOfficer || type == CrimeType.KillOfficer)
            Queue(Kind.Fight, at, LundunIncidentKind.Street);
        else if (type == CrimeType.HitAndRun) Queue(Kind.Crash, at, LundunIncidentKind.Street);
    }

    void OnCrash(CarController car, float impact, Vector3 at) { if (impact >= LundunIncidentLog.BigCrash) Queue(Kind.Crash, at, LundunIncidentKind.Crash); }
    void OnCarjack(CarController car) { if (car != null) Queue(Kind.Carjack, car.transform.position, LundunIncidentKind.Carjack); }
    void OnGunshot(Vector3 at) { lastJamesShot = Time.time; Queue(Kind.Gunfire, at, LundunIncidentKind.Street); }

    /// Handled a moment later (next frame or so), once G8.0 has opened its record for it. One of each kind every 2 s.
    void Queue(Kind k, Vector3 at, LundunIncidentKind record)
    {
        if (Time.time - lastEvent[(int)k] < 2f) return;
        lastEvent[(int)k] = Time.time;
        queue.Add(new Queued { kind = k, at = at, record = record, due = Time.time + 0.2f });
    }

    void Update()
    {
        if (vehicles == null) vehicles = FindAnyObjectByType<VehicleSystem>();
        HasJames = vehicles != null && vehicles.PlayerTarget != null;
        if (HasJames) JamesAt = vehicles.PlayerTarget.position;
        if (LundunMissions.Running && heroes.Count > 0)                         // G8.4a Pass 2: a mission starts: they calm down
        { foreach (LundunAngryDriver h in heroes) if (h != null) Destroy(h); heroes.Clear(); }
        for (int i = queue.Count - 1; i >= 0; i--)
            if (Time.time >= queue[i].due) { Queued q = queue[i]; queue.RemoveAt(i); Happened(q.kind, q.at, q.record); }
    }

    void Happened(Kind kind, Vector3 at, LundunIncidentKind recordKind)
    {
        LundunPopulation pop = LundunPopulation.Instance;
        if (pop == null) return;
        Count();
        string record = RecordFor(recordKind, at);
        float reach = kind == Kind.Gunfire ? HearFilm : kind == Kind.Crash ? 40f : 35f;
        near.Clear();
        pop.CalmPedestrians(at, reach, near);
        Shuffle(near);
        if (kind != Kind.Gunfire) TryHaveAGo(at, near);                    // G8.4a Pass 2: first, so the hero isn't a filmer
        foreach (NPCBrain b in near)
        {
            if (b == null || !b.Calm) continue;
            float d = Flat(b.transform.position, at);
            if (kind == Kind.Crash && Watching < MaxWatching && d > 4f && Random.value < CrashWatch && Sees(b, at))
            {
                Vector3 spot;
                if (WatchSpot(at, b.transform.position, out spot)) { b.Rubberneck(spot, at, Random.Range(20f, 30f)); Watching++; continue; }
            }
            if (Filming >= MaxFilming) continue;
            float chance = kind == Kind.Fight ? FightFilm : kind == Kind.Crash ? CrashFilm : kind == Kind.Carjack ? CarjackFilm : ShotFilm;
            float closest = kind == Kind.Gunfire ? HearRun : kind == Kind.Crash ? 5f : 8f;
            if (d < closest || Random.value >= chance || !Sees(b, at)) continue;
            Transform target = HasJames && Flat(JamesAt, at) < 30f ? vehicles.PlayerTarget : null;
            b.Film(target, at, Random.Range(20f, 30f));
            if (b.Filming) { Filming++; Noted(b, record); }
        }
    }

    // ------------------------------------------------------------------ G8.4a Pass 2: have-a-go (fists only)
    /// Why not, right now (null = allowed). For the test menu's log and the simulation.
    public string HaveAGoBlocked()
    {
        if (LundunMissions.Running) return "a story mission is on";
        if (HavingAGo) return "someone's already having a go";
        if (Time.time < nextHaveAGo) return "cooling down (" + Mathf.CeilToInt(nextHaveAGo - Time.time) + " s)";
        if (LundunWeaponRig.Instance != null && LundunWeaponRig.Instance.CurrentGun != null) return "James has a gun out";
        if (Time.time - lastJamesShot < ShotQuiet) return "James fired in the last " + ShotQuiet + " s";
        if (PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead) return "James is down";
        return null;
    }

    void TryHaveAGo(Vector3 at, List<NPCBrain> candidates)
    {
        if (HaveAGoBlocked() != null || Random.value >= HaveAGoChance) return;
        NPCBrain hero = null;
        foreach (NPCBrain b in candidates)
        {
            if (b == null || !b.Calm) continue;
            float d = Flat(b.transform.position, at);
            if (d < HaveAGoNearest || d > HaveAGoFarthest || !Sees(b, at)) continue;
            hero = b; break;
        }
        if (hero == null) return;
        StartHaveAGo(hero, candidates);
    }

    void StartHaveAGo(NPCBrain hero, List<NPCBrain> candidates)
    {
        nextHaveAGo = Time.time + HaveAGoCooldown;
        LundunBarks.Say(hero.gameObject, LundunBarks.Moment.HaveAGo);                                            // G8.2b
        LundunAngryDriver a = hero.gameObject.AddComponent<LundunAngryDriver>();
        a.Begin(false);                                                     // fists only, 20 s, gives up beyond 40 m
        heroes.Add(a);
        int friends = 0;
        foreach (NPCBrain b in candidates)
        {
            if (friends >= MaxFriends) break;
            if (b == null || b == hero || !b.Calm) continue;
            if (Flat(b.transform.position, hero.transform.position) > FriendsWithin || Random.value >= FriendChance) continue;
            friends++;
            StartCoroutine(BackUp(b, a, Random.Range(0.6f, 1.4f)));
        }
        Debug.Log("[Bystanders] have-a-go" + (friends > 0 ? " with " + friends + (friends == 1 ? " friend" : " friends") : ""));
    }

    System.Collections.IEnumerator BackUp(NPCBrain b, LundunAngryDriver hero, float after)
    {
        yield return new WaitForSeconds(after);
        if (hero == null || b == null || !b.Calm || !b.gameObject.activeInHierarchy || LundunMissions.Running) yield break;   // the hero's already given up: so do they
        if (LundunWeaponRig.Instance != null && LundunWeaponRig.Instance.CurrentGun != null) yield break;   // he's drawn: they think better of it
        LundunBarks.Say(b.gameObject, LundunBarks.Moment.BackUp);                                                // G8.2b
        LundunAngryDriver a = b.gameObject.AddComponent<LundunAngryDriver>();
        a.Begin(false);
        heroes.Add(a);
    }

    // ------------------------------------------------------------------ gunfire up close: cower or run (NPCBrain asks)
    /// True if this one cowers (behind cover, back to the shots) instead of running. Only the town's own pedestrians.
    public bool TryCower(NPCBrain b, Vector3 shot)
    {
        if (b == null || LundunPopulation.Instance == null || !LundunPopulation.Instance.IsAmbient(b.gameObject)) return false;
        if (Random.value >= Cowers) return false;
        Vector3 spot;
        if (!CoverSpot(b.transform.position, shot, out spot)) return false;
        b.Cower(spot, shot, Random.Range(6f, 10f));
        return b.Cowering;
    }

    /// The far side of something solid within 6 m (a wall, a parked car, a bin, a bus shelter), away from the shot.
    bool CoverSpot(Vector3 from, Vector3 shot, out Vector3 spot)
    {
        spot = Vector3.zero;
        Collider[] cs = Physics.OverlapSphere(from + Vector3.up * 0.8f, CoverWithin, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        foreach (Collider c in cs)
        {
            if (c == null || c.GetComponentInParent<Health>() != null || c.GetComponentInParent<NPCBrain>() != null) continue;
            Bounds bb = c.bounds;
            if (bb.size.y < 0.8f || bb.size.x > 40f || bb.size.z > 40f) continue;                // too low, or the ground
            Vector3 away = bb.center - shot; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) continue;
            away.Normalize();
            float r = Mathf.Min(Mathf.Max(bb.extents.x, bb.extents.z), 6f);
            Vector3 p = new Vector3(bb.center.x, from.y, bb.center.z) + away * (r + 0.7f);
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(p, out hit, 1.2f, NavMesh.AllAreas)) continue;
            float d = Flat(hit.position, from);
            if (d > CoverWithin + 1f || d >= best) continue;
            best = d; spot = hit.position;
        }
        return best < float.MaxValue;
    }

    bool WatchSpot(Vector3 at, Vector3 from, out Vector3 spot)
    {
        Vector3 dir = from - at; dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Random.insideUnitSphere;
        dir.y = 0f; dir.Normalize();
        for (int k = 0; k < 4; k++)
        {
            Vector3 p = at + Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * dir * Random.Range(6f, 9f);
            NavMeshHit hit;
            if (NavMesh.SamplePosition(p, out hit, 2.5f, 1 << 4)) { spot = hit.position; return true; }   // pavement first
            if (NavMesh.SamplePosition(p, out hit, 2.5f, NavMesh.AllAreas)) { spot = hit.position; return true; }
        }
        spot = Vector3.zero;
        return false;
    }

    /// Nothing big in the way (people and cars don't block the view).
    bool Sees(NPCBrain b, Vector3 at)
    {
        Vector3 eye = b.transform.position + Vector3.up * 1.6f, there = at + Vector3.up * 1.2f;
        Vector3 d = there - eye; float len = d.magnitude;
        if (len < 0.5f) return true;
        int n = Physics.RaycastNonAlloc(eye, d / len, hits, len, sightMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.GetComponentInParent<Health>() != null || c.GetComponentInParent<CarController>() != null) continue;
            return false;
        }
        return true;
    }

    // ------------------------------------------------------------------ the incident note (G8.0)
    string RecordFor(LundunIncidentKind kind, Vector3 at)
    {
        LundunIncident r = LundunIncidents.Chase;
        if (r == null)
        {
            r = LundunIncidents.Latest(kind);
            if (r != null && (Flat(r.startPos, at) > 60f && Flat(r.endPos, at) > 60f)) r = null;   // not this one
        }
        return r != null ? r.id : null;
    }

    void Noted(NPCBrain b, string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        filmedFor[b] = id;
        int n; filmed.TryGetValue(id, out n); n++; filmed[id] = n;
        LundunIncident r = LundunIncidents.Get(id);
        if (r != null && r.closed) LundunIncidents.Attach(id, "filmed", n, null);
        else pending[id] = n;
    }

    void OnRecordClosed(LundunIncident r)
    {
        int n;
        if (r != null && pending.TryGetValue(r.id, out n)) { pending.Remove(r.id); LundunIncidents.Attach(r.id, "filmed", n, null); }
    }

    /// NPCBrain: a reaction ended.
    public void Ended(NPCBrain b) { filmedFor.Remove(b); Count(); }

    void Count()
    {
        LundunPopulation pop = LundunPopulation.Instance;
        if (pop == null) { Filming = Watching = 0; return; }
        int f, w; pop.CountReacting(out f, out w);
        Filming = f; Watching = w;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // testing: as if it happened where James is (no crime is reported, the police don't hear of it)
    [ContextMenu("Test: a fight here")] void TestFight() { lastEvent[(int)Kind.Fight] = -99f; if (HasJames) Queue(Kind.Fight, JamesAt, LundunIncidentKind.Street); }
    [ContextMenu("Test: a have-a-go now (ignores the chance and the cooldown)")] void TestHaveAGo()
    {
        if (!HasJames || LundunPopulation.Instance == null) return;
        nextHaveAGo = -1f;
        string why = HaveAGoBlocked();
        if (why != null) { Debug.Log("[Bystanders] no have-a-go: " + why); return; }
        near.Clear(); LundunPopulation.Instance.CalmPedestrians(JamesAt, HaveAGoFarthest, near); Shuffle(near);
        foreach (NPCBrain b in near) if (b != null && b.Calm && Flat(b.transform.position, JamesAt) >= HaveAGoNearest) { StartHaveAGo(b, near); return; }
        Debug.Log("[Bystanders] no have-a-go: nobody 6–25 m away");
    }
    [ContextMenu("Test: a big crash here")] void TestCrash() { lastEvent[(int)Kind.Crash] = -99f; if (HasJames) Queue(Kind.Crash, JamesAt, LundunIncidentKind.Crash); }
#endif

    static void Shuffle(List<NPCBrain> l) { for (int i = l.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); NPCBrain t = l[i]; l[i] = l[j]; l[j] = t; } }
    static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
}
