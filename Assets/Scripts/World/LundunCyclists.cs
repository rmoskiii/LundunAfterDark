using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// Cyclists (LundunPopulation adds this): people riding Lundun Cycles hire bikes around James (each one a
/// LundunCyclist), so the docks get used.
///   when      busiest at the rush hours (7–9:30 and 16:30–19), steady through the day, a couple in the evening, the odd
///             one late, none from midnight to 6 (times the phone's performance scale)
///   where     on the roads within about 160 m of James: some set off from a docking station near him, the rest are
///             already riding along a road; they only appear where the camera can't see, and are put away once
///             they're well away (or a crashed one's out of sight)
/// They count towards the pedestrian budget (they're people on bikes).
/// G8.8a Pass 3: delivery riders too: the same riding, a bit quicker, on a darker bike, with an insulated delivery box
/// on their back (SCOFF, GRUBR, DASHA, made up). Busiest at lunch (11:30–14) and in the evening (17:30–23), still a
/// couple out till 1:30, none from 1:30 to 7 (times the phone's performance scale), never setting off from a dock.
public class LundunCyclists : MonoBehaviour
{
    public static LundunCyclists Instance { get; private set; }
    public static int Active { get; private set; }

    private readonly List<LundunCyclist> riders = new List<LundunCyclist>();
    private readonly System.Random rng = new System.Random();
    private Transform holder;
    private float nextLook;
    private Mesh frame, wheel;
    private Material mat, courierMat;
    private readonly HashSet<LundunCyclist> couriers = new HashSet<LundunCyclist>();
    private static readonly string[] CourierNames = { "SCOFF", "GRUBR", "DASHA" };
    private static readonly Color[] CourierColours = { new Color(0.07f, 0.64f, 0.63f), new Color(1f, 0.54f, 0f), new Color(0.91f, 0.09f, 0.23f) };
    private Material[] boxMats;
    private Mesh boxMesh;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; Active = 0; }

    void Start()
    {
        holder = new GameObject("Cyclists").transform;
        holder.SetParent(transform, false);
    }

    int Wanted()
    {
        float h = LundunClock.Instance != null ? LundunClock.Instance.Hour : 22f;
        int n;
        if ((h >= 7f && h < 9.5f) || (h >= 16.5f && h < 19f)) n = 4;          // rush hour
        else if (h >= 9.5f && h < 16.5f) n = 3;
        else if (h >= 19f && h < 22f) n = 2;
        else if (h >= 6f || h >= 22f) n = 1;
        else n = 0;                                                         // midnight to 6
        float scale = LundunPopulation.Instance != null ? LundunPopulation.Instance.Scale : 1f;
        return Mathf.RoundToInt(n * scale);
    }

    int WantedCouriers()
    {
        float h = LundunClock.Instance != null ? LundunClock.Instance.Hour : 22f;
        int n;
        if (h >= 11.5f && h < 14f) n = 2;                                   // lunch
        else if (h >= 17.5f && h < 23f) n = 3;                              // tea
        else if (h >= 23f || h < 1.5f) n = 2;                               // late night munchies
        else if (h >= 7f) n = 1;
        else n = 0;                                                         // 1:30 to 7
        float scale = LundunPopulation.Instance != null ? LundunPopulation.Instance.Scale : 1f;
        return Mathf.RoundToInt(n * scale);
    }

    void Update()
    {
        if (Time.time < nextLook) return;
        nextLook = Time.time + 1f;
        LundunBikes bikes = LundunBikes.Instance;
        LundunNavigation nav = LundunNavigation.Instance;
        if (bikes == null || nav == null || nav.Graph == null) return;
        if (frame == null && !bikes.Parts(out frame, out wheel, out mat)) return;

        Vector3 james = LundunHomeless.JamesAt();
        Camera cam = Camera.main;
        int riding = 0, delivering = 0;
        couriers.RemoveWhere(x => x == null);
        for (int i = riders.Count - 1; i >= 0; i--)
        {
            LundunCyclist c = riders[i];
            if (c == null) { riders.RemoveAt(i); continue; }
            Vector3 at = c.transform.position;
            bool seen = cam != null && (LundunView.CanSee(cam, at) || (c.Person != null && LundunView.CanSee(cam, c.Person.position)));
            float d = Flat(at, james);
            bool done = (d > 200f || (c.Crashed && d > 60f) || (c.Stuck && d > 25f)) && !seen;
            if (done) { couriers.Remove(c); Remove(c); riders.RemoveAt(i); continue; }
            if (c.Crashed) continue;
            riding++;
            if (couriers.Contains(c)) delivering++;
        }
        Active = riding;
        if (riding - delivering < Wanted()) Spawn(nav.Graph, bikes, james, cam, false);
        else if (delivering < WantedCouriers()) Spawn(nav.Graph, bikes, james, cam, true);
    }

    void Remove(LundunCyclist c)
    {
        // the rider goes with the bike (on it, lying there, or up and about as an ordinary pedestrian: they were ours)
        if (c.Person != null) Destroy(c.Person.gameObject);
        Destroy(c.gameObject);
    }

    /// A cyclist out of sight: setting off from a dock near James now and then, otherwise riding along a road.
    void Spawn(LundunRoadGraph g, LundunBikes bikes, Vector3 james, Camera cam, bool courier)
    {
        Vector3 pos = Vector3.zero, facing = Vector3.forward;
        int from = -1, to = -1;
        bool ok = false;
        if (!courier && rng.NextDouble() < 0.4 && bikes.DockCount > 0)
        {
            for (int tries = 0; tries < 6 && !ok; tries++)
            {
                int i = rng.Next(bikes.DockCount);
                Vector3 d = bikes.DockAt(i);
                float dist = Flat(d, james);
                if (dist < 45f || dist > 160f || (cam != null && LundunView.CanSee(cam, d))) continue;
                NavPoint on = g.NearestOnRoad(new NavPoint(d.x, d.z), out int e, out double t, out double off);
                if (e < 0 || off > 25.0) continue;
                g.EdgeEnds(e, out from, out to);
                if (rng.NextDouble() < 0.5) { int x = from; from = to; to = x; }
                pos = d;
                Vector3 road = new Vector3((float)on.x, d.y, (float)on.z);
                facing = road - d; facing.y = 0f;
                if (facing.sqrMagnitude < 0.01f) facing = Dir(g, from, to);
                ok = true;
            }
        }
        if (!ok)
        {
            NavPoint p, dir; double half;
            if (!g.RandomRoadPoint(new NavPoint(james.x, james.z), 80, 160, rng, out p, out dir, out half)) return;
            g.NearestOnRoad(p, out int e, out double t, out double off);
            if (e < 0) return;
            g.EdgeEnds(e, out from, out to);
            if (rng.NextDouble() < 0.5) { int x = from; from = to; to = x; }
            double w; string cls; g.EdgeInfo(from, to, out w, out cls);
            if (cls == "service") return;
            facing = Dir(g, from, to);
            Vector3 left = new Vector3(-facing.z, 0f, facing.x);
            pos = LundunGround.On(new Vector3((float)p.x, 0f, (float)p.z) + left * Mathf.Max(1.2f, (float)(w * 0.5) - 1.1f));   // G7b: on the hills too
            if (cam != null && LundunView.CanSee(cam, pos)) return;
        }
        if (LundunMissionZones.Inside(pos)) return;                              // S1: a mission's set piece
        if (!NavMesh.SamplePosition(pos + Vector3.up, out NavMeshHit hit, 3f, NavMesh.AllAreas)) return;
        pos = hit.position;
        if (Physics.CheckSphere(pos + Vector3.up * 0.8f, 2.5f, LayerMask.GetMask("Vehicle", "Player"), QueryTriggerInteraction.Ignore)) return;

        LundunPopulation pop = LundunPopulation.Instance;
        GameObject person = pop != null ? pop.NewPerson(holder, rng.NextDouble() < 0.5 ? "Casual" : null) : null;
        if (person == null) return;
        NPCBrain brain = person.GetComponent<NPCBrain>(); if (brain != null) brain.enabled = false;
        NavMeshAgent agent = person.GetComponent<NavMeshAgent>(); if (agent != null) agent.enabled = false;
        person.SetActive(true);

        GameObject g2 = new GameObject("Cyclist");
        g2.transform.SetParent(holder, false);
        g2.transform.SetPositionAndRotation(pos + Vector3.up * 0.05f, Quaternion.LookRotation(facing));
        g2.AddComponent<CharacterController>();
        LundunBike bike = g2.AddComponent<LundunBike>();
        bike.Build(frame, wheel, courier ? CourierMat() : mat);
        int npc = LayerMask.NameToLayer("NPC");
        if (npc >= 0) g2.layer = npc;                                  // traffic still brakes for them (cars look for people too)
        LundunCyclist c = g2.AddComponent<LundunCyclist>();
        c.Begin(g, from, to, person, courier ? (float)(rng.NextDouble() * 1.8 + 5.8) : (float)(rng.NextDouble() * 2.0 + 4.5));
        riders.Add(c);
        if (courier) { couriers.Add(c); Backpack(person, rng.Next(CourierNames.Length)); }
    }

    /// The hire bike's material, darkened (a courier's own e-bike).
    Material CourierMat()
    {
        if (courierMat != null) return courierMat;
        courierMat = new Material(mat) { name = "CourierBike" };
        Color c = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat.color;
        Color dark = new Color(c.r * 0.28f, c.g * 0.28f, c.b * 0.3f, c.a);
        if (courierMat.HasProperty("_BaseColor")) courierMat.SetColor("_BaseColor", dark);
        courierMat.color = dark;
        return courierMat;
    }

    /// The insulated box on a courier's back: the brand's colour with a white band round it, fixed to the chest bone
    /// (so it leans with them, and stays on if they come off and get up).
    void Backpack(GameObject person, int brand)
    {
        LundunStreetLook.Frame f;
        Animator a = person.GetComponentInChildren<Animator>(true);
        if (!LundunStreetLook.FindFrame(a != null ? a.gameObject : person, out f) || f.chest == null) return;
        if (boxMesh == null)
        {
            LundunMeshKit k = new LundunMeshKit(2);
            k.Box(0, new Vector3(0f, 0f, 0f), new Vector3(0.42f, 0.42f, 0.36f));
            k.Box(1, new Vector3(0f, 0.08f, 0f), new Vector3(0.43f, 0.07f, 0.37f));            // the band
            k.Box(1, new Vector3(0f, 0.23f, 0.02f), new Vector3(0.2f, 0.03f, 0.05f));          // the handle
            boxMesh = k.Build("CourierBox");
            boxMats = new Material[CourierNames.Length * 2];
            for (int i = 0; i < CourierNames.Length; i++)
            {
                boxMats[i * 2] = LundunMeshKit.Mat("Box_" + CourierNames[i], CourierColours[i], 0.35f, Color.black);
                boxMats[i * 2 + 1] = LundunMeshKit.Mat("BoxBand", new Color(0.95f, 0.95f, 0.93f), 0.3f, Color.black);
            }
        }
        GameObject box = new GameObject("CourierBox_" + CourierNames[brand]);
        box.transform.SetPositionAndRotation(f.chest.position - f.fwd * 0.3f + f.up * 0.06f, f.rot);
        box.AddComponent<MeshFilter>().sharedMesh = boxMesh;
        box.AddComponent<MeshRenderer>().sharedMaterials = new[] { boxMats[brand * 2], boxMats[brand * 2 + 1] };
        box.transform.SetParent(f.chest, true);
        box.layer = person.layer;
    }

    static Vector3 Dir(LundunRoadGraph g, int from, int to)
    {
        NavPoint a = g.NodePosition(from), b = g.NodePosition(to);
        Vector3 d = new Vector3((float)(b.x - a.x), 0f, (float)(b.z - a.z));
        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
    }

    static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
}
