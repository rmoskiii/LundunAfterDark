using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// G8.4a Pass 0: EVENING GROUPS (both modes; LundunPopulation adds this). From 6.30pm to 2.30am, small groups of 2–4
/// people stand chatting on the pavement outside the pubs (LundunPubs: the other side of the door from the two with
/// pints) and the chicken shops (LundunChicken), facing each other. Busiest 9pm to 1am; some sway after midnight.
///   where     venues 25–70 m from James; a group appears only where the camera can't see, and is put away once it's
///             more than 95 m away and out of sight (or the evening's over, or a story mission starts)
///   how many  about one group per 7 people in the budget (Medium: 4 groups, about 12 people), times the frame-rate
///             safety net (LundunPopulation.Scale); they count towards the pedestrian budget (Active)
///   reactions they stand still (no walking: cheap), but a gunshot within 35 m, or anyone in the group getting hurt,
///             and the whole group scatters: they become ordinary running pedestrians (NPCBrain.Panic) and are put
///             away later once far and unseen
///   G8.4c     about one chicken-shop group in three is young men in the street look (LundunStreetLook: dark
///             tracksuits, bags, hoods, snoods; no gang colour and no gang behaviour: they're just hanging about)
/// Not during a story mission (mission scenes keep their own people).
public class LundunNightGroups : MonoBehaviour
{
    public static LundunNightGroups Instance { get; private set; }
    /// People standing in groups, or scattered from one and still about: they share the pedestrian budget.
    public static int Active { get; private set; }

    const int RoadArea = 1 << 3;                                           // the carriageway's NavMesh area (as NPCBrain)
    const float Nearest = 25f, Farthest = 70f, PutAwayBeyond = 95f, ScatterHear = 35f, Tick = 1f;
    /// G8.4c: the share of chicken-shop groups that are a street-corner group.
    public const float CornerShare = 1f / 3f;

    class Group
    {
        public object venue;
        public Vector3 centre;
        public readonly List<GameObject> people = new List<GameObject>();
    }

    private readonly List<Group> groups = new List<Group>();
    private readonly List<GameObject> loose = new List<GameObject>();      // scattered: ordinary pedestrians now
    private float nextTick;

    void Awake() { Instance = this; }

    void OnEnable() { PlayerCombat.GunshotFired += OnGunshot; }
    void OnDisable() { PlayerCombat.GunshotFired -= OnGunshot; }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        foreach (Group g in groups) foreach (GameObject p in g.people) if (p != null) Destroy(p);
        foreach (GameObject p in loose) if (p != null) Destroy(p);
        groups.Clear(); loose.Clear(); Active = 0;
    }

    /// 0 outside the evening; up to 1 at its height (9pm to 1am).
    public static float Evening(float h)
    {
        h = Mathf.Repeat(h, 24f);
        if (h >= 18.5f && h < 21f) return Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(18.5f, 21f, h));
        if (h >= 21f || h < 1f) return 1f;
        if (h >= 1f && h < 2.5f) return Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(1f, 2.5f, h));
        return 0f;
    }

    /// How many groups at once: one per 7 people in the budget, by the hour and the safety net.
    public static int MaxGroups(int pedestrianBudget, float scale, float evening)
    {
        if (evening <= 0f) return 0;
        return Mathf.Max(1, Mathf.RoundToInt(pedestrianBudget / 7f * Mathf.Clamp01(scale) * evening));
    }

    void Update()
    {
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + Tick;
        LundunPopulation pop = LundunPopulation.Instance;
        PlayerHealth ph = PlayerHealth.Instance;
        if (pop == null || ph == null || ph.Body == null) return;
        Vector3 j = ph.Body.position;
        float hour = LundunClock.Instance != null ? LundunClock.Instance.Hour : 22f;
        float evening = Evening(hour);
        bool allowed = evening > 0f && !LundunMissions.Running;

        // put away: far and unseen, or the evening's over / a mission started (as soon as unseen)
        for (int i = groups.Count - 1; i >= 0; i--)
        {
            Group g = groups[i];
            g.people.RemoveAll(p => p == null);
            if (g.people.Count == 0) { groups.RemoveAt(i); continue; }
            bool far = Flat(g.centre, j) > PutAwayBeyond;
            if ((far || !allowed) && !Seen(g.centre)) { foreach (GameObject p in g.people) Destroy(p); groups.RemoveAt(i); }
        }
        for (int i = loose.Count - 1; i >= 0; i--)
        {
            GameObject p = loose[i];
            if (p == null) { loose.RemoveAt(i); continue; }
            if (Flat(p.transform.position, j) > PutAwayBeyond && !Seen(p.transform.position)) { Destroy(p); loose.RemoveAt(i); }
        }

        // make one new group per tick, if there's room
        if (allowed && groups.Count < MaxGroups(pop.PedestrianBudget, pop.Scale, evening))
        {
            Vector3 centre, outward; object venue;
            if (FindVenue(j, out centre, out outward, out venue)) Make(pop, venue, centre, outward, hour);
        }
        Count();
    }

    void Count()
    {
        int n = 0;
        foreach (Group g in groups) foreach (GameObject p in g.people) if (p != null) n++;
        foreach (GameObject p in loose) if (p != null) { Health h = p.GetComponent<Health>(); if (h == null || !h.IsDead) n++; }
        Active = n;
    }

    // ------------------------------------------------------------------ where
    bool FindVenue(Vector3 j, out Vector3 centre, out Vector3 outward, out object venue)
    {
        centre = outward = Vector3.zero; venue = null;
        List<object> keys = new List<object>(); List<Vector3> spots = new List<Vector3>(); List<Vector3> outs = new List<Vector3>();
        if (LundunPubs.Instance != null)
            foreach (LundunPubs.Pub p in LundunPubs.Instance.All)
                // the other side of the door from the two with pints (they stand at +2.2 m along)
                { keys.Add(p); spots.Add(p.at + p.outward * 1.9f - p.along * 2.4f); outs.Add(p.outward); }
        if (LundunChicken.Instance != null)
            foreach (LundunChicken.Shop s in LundunChicken.Instance.All)
                { keys.Add(s); spots.Add(s.at + s.outward * 1.9f - s.along * 0.6f); outs.Add(s.outward); }
        int best = -1; float bestScore = float.MaxValue;
        for (int i = 0; i < keys.Count; i++)
        {
            float d = Flat(spots[i], j);
            if (d < Nearest || d > Farthest) continue;
            if (Taken(keys[i]) || Seen(spots[i])) continue;
            float score = d + Random.value * 20f;                              // nearer first, with some variety
            if (score < bestScore) { bestScore = score; best = i; }
        }
        if (best < 0) return false;
        venue = keys[best]; centre = spots[best]; outward = outs[best];
        return true;
    }

    bool Taken(object venue) { foreach (Group g in groups) if (g.venue == venue) return true; return false; }

    // ------------------------------------------------------------------ who
    void Make(LundunPopulation pop, object venue, Vector3 centre, Vector3 outward, float hour)
    {
        NavMeshHit hit;
        if (!NavMesh.SamplePosition(centre + Vector3.up, out hit, 2f, NavMesh.AllAreas) || (hit.mask & RoadArea) != 0) return;
        centre = hit.position;
        bool peak = Evening(hour) >= 1f;
        int size = Random.Range(2, peak ? 5 : 4);                             // 2–4 at the height of the evening, else 2–3
        bool late = Mathf.Repeat(hour, 24f) < 3f;
        Group g = new Group { venue = venue, centre = centre };
        bool corner = venue is LundunChicken.Shop && Random.value < CornerShare;   // G8.4c
        float turn = Random.value * 360f;
        for (int k = 0; k < size; k++)
        {
            float a = (turn + k * 360f / size + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            float r = size == 2 ? 0.55f : 0.75f;
            Vector3 at = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            if (!NavMesh.SamplePosition(at + Vector3.up, out hit, 1.5f, NavMesh.AllAreas)) continue;
            if ((hit.mask & RoadArea) != 0) continue;                         // never standing in the road
            GameObject p = corner ? LundunStreetLook.NewPerson(pop, null, LundunStreetLook.Rng) : pop.NewPerson(null);
            if (p == null) break;
            Still(p);
            Vector3 face = centre - hit.position; face.y = 0f;
            p.transform.SetPositionAndRotation(hit.position, face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : Quaternion.identity);
            if (corner) LundunStreetLook.Apply(p, null, hour, LundunStreetLook.Rng);
            p.SetActive(true);
            if (late && Random.value < 0.4f) p.AddComponent<LundunSway>().amount = Random.Range(0.4f, 0.8f);
            Health h = p.GetComponent<Health>();
            if (h != null) { Group gg = g; GameObject pp = p; h.Damaged += _ => Scatter(gg, pp.transform.position); h.Died += () => Scatter(gg, pp.transform.position); }
            g.people.Add(p);
        }
        if (g.people.Count > 0) groups.Add(g);
    }

    static void Still(GameObject g)
    {
        NPCBrain b = g.GetComponent<NPCBrain>(); if (b != null) b.enabled = false;
        NavMeshAgent a = g.GetComponent<NavMeshAgent>(); if (a != null) a.enabled = false;
        Animator an = g.GetComponentInChildren<Animator>(); if (an != null) LundunAnim.Float(an, "Speed", 0f);
    }

    // ------------------------------------------------------------------ reactions
    void OnGunshot(Vector3 from)
    {
        for (int i = groups.Count - 1; i >= 0; i--)
            if (i < groups.Count && Flat(groups[i].centre, from) <= ScatterHear) Scatter(groups[i], from);
    }

    /// Everyone in the group becomes an ordinary pedestrian and runs from 'hitFrom'.
    void Scatter(Group g, Vector3 hitFrom)
    {
        if (!groups.Remove(g)) return;
        foreach (GameObject p in g.people)
        {
            if (p == null) continue;
            LundunSway s = p.GetComponent<LundunSway>(); if (s != null) Destroy(s);
            Health h = p.GetComponent<Health>();
            loose.Add(p);
            if (h != null && h.IsDead) continue;
            NavMeshAgent a = p.GetComponent<NavMeshAgent>(); if (a != null) a.enabled = true;
            NPCBrain b = p.GetComponent<NPCBrain>();
            if (b != null) { b.enabled = true; b.Panic(hitFrom); }
        }
        Count();
    }

    static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
    static bool Seen(Vector3 p) { Camera c = Camera.main; return c != null && LundunView.CanSee(c, p + Vector3.up); }
}
