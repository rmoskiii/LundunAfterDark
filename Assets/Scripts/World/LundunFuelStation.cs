using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// G8.5b: TOPUP fuel stations (a made-up brand) on empty corners by the roads, and they blow up.
///   where     a fixed list of empty roadside plots (found offline from the city's own geometry: bare ground, at
///             least 20 × 26 m, beside a road, spread out). On load each one is checked for anything in the way
///             (parked cars, furniture, a later building) and skipped if it isn't clear; up to MaxStations are built.
///   look      a concrete forecourt, a white canopy with a red TOPUP fascia and lit panels underneath, two pump
///             islands with two pumps each, a kiosk shop at the back and a price totem at the front corner.
///   boom      a car hitting a pump or pump island at 13 m/s (about 30 mph) or more, enough player bullets in a pump
///             (it catches fire, then goes ~2.5 s later), or a car blowing up next to the pumps. The forecourt goes
///             up in a chain (the pump, the canopy, the other island): the car that hit it explodes with it (James
///             too, if he's at the wheel), cars nearby blow up, people are thrown, the canopy drops and burns.
///   after     it burns for a while, smokes, then is quietly put back a few minutes later when James is well away
///             and not looking.
/// Built in code (no prefab, no scene change). Both modes. Far stations are switched off (their colliders too).
public class LundunFuelStation : MonoBehaviour
{
    // ------------------------------------------------------------------ the sites (x, z, which way the road is)
    struct Site { public float x, z, yaw; public Site(float x, float z, float yaw) { this.x = x; this.z = z; this.yaw = yaw; } }
    static readonly Site[] Sites =
    {
        new Site(1005f, -458f, 180f),   // Ferndale Retail Park, by the roundabout
        new Site(88f, 1185f, 90f),      // north-west, by the park
        new Site(1154f, 17f, 0f),       // the ring road, south side
        new Site(1369f, 792f, 270f),    // east, among the terraces
        new Site(115f, 12f, 0f),        // the ring road, south-west corner
        new Site(480f, 1680f, 180f),    // the far north, by the roundabout
        new Site(726f, -713f, 0f),      // Brixtun
        new Site(851f, 542f, 180f),     // south of the river
        new Site(1584f, 1166f, 270f),   // north-east, on the ring road
        new Site(1585f, -421f, 270f),   // the retail park's east edge
        new Site(1521f, 17f, 0f),       // the ring road, south-east
        new Site(91f, 1629f, 90f),      // the far north-west
        new Site(1220f, -713f, 0f),     // the retail park, south
        new Site(1220f, 559f, 180f),    // by the river, east
        new Site(811f, 212f, 270f),     // the island loop
    };
    const int MaxStations = 10;
    const float MinApart = 250f;

    public const string Brand = "TOPUP";
    static readonly Color Red = new Color(0.78f, 0.08f, 0.09f);
    static readonly Color White = new Color(0.93f, 0.93f, 0.92f);
    static readonly Color Concrete = new Color(0.56f, 0.56f, 0.55f);
    static readonly Color DarkGrey = new Color(0.16f, 0.17f, 0.19f);
    static readonly Color Glass = new Color(0.12f, 0.2f, 0.3f);
    static readonly Color Burnt = new Color(0.07f, 0.065f, 0.06f);

    // ------------------------------------------------------------------ tuning
    const float HitSpeed = 13f;            // m/s into a pump or island
    const int ShotsToIgnite = 6;
    const float ShotFuse = 2.5f, ChainFuse = 1.2f;
    const float BlastRadius = 22f, BlastDamage = 260f, BlastPush = 18f;
    const float CarsGoWithin = 11f;        // cars this close to the blast explode outright
    const float BurnFor = 22f, SmokeFor = 70f, RestoreAfter = 240f, RestoreAway = 150f;
    const float DrawWithin = 430f;

    static readonly List<LundunFuelStation> all = new List<LundunFuelStation>();
    public static IReadOnlyList<LundunFuelStation> All { get { return all; } }
    static Material mRed, mWhite, mConcrete, mDark, mGlass, mPanel, mBurnt;

    // ------------------------------------------------------------------ per station
    readonly List<Transform> pumps = new List<Transform>();
    readonly List<Collider> pumpColliders = new List<Collider>();
    readonly List<KeyValuePair<Renderer, Material>> look = new List<KeyValuePair<Renderer, Material>>();
    Transform canopy, body;
    Vector3 canopyPos; Quaternion canopyRot;
    int shots;
    bool lit, blown;
    float blownAt, fuseAt = -1f;
    Vector3 fuseFrom;
    VehicleHealth fuseCar;
    readonly List<GameObject> fx = new List<GameObject>();
    int tickOffset;

    public bool Blown { get { return blown; } }

    // ------------------------------------------------------------------ building them
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AfterFirstLoad()
    {
        SceneManager.sceneLoaded += (s, m) => BuildAll();
        VehicleHealth.Exploded += OnCarExploded;
        BuildAll();
    }

    static void BuildAll()
    {
        all.RemoveAll(f => f == null);
        if (FindAnyObjectByType<VehicleSystem>() == null) return;              // not a city scene
        if (all.Count > 0) return;
        if (LundunNavigation.Instance == null && FindAnyObjectByType<LundunNavigation>() == null) return;   // the Prototype scene
        Materials();
        GameObject root = new GameObject("LundunFuelStations");
        int built = 0;
        List<Vector3> placed = new List<Vector3>();
        foreach (Site s in Sites)
        {
            if (built >= MaxStations) break;
            Vector3 ground = LundunPlaces.Ground(new Vector3(s.x, 0f, s.z));
            bool apart = true;
            foreach (Vector3 p in placed) if ((p - ground).sqrMagnitude < MinApart * MinApart) { apart = false; break; }
            if (!apart) continue;
            Quaternion rot = Quaternion.Euler(0f, s.yaw, 0f);
            if (!Clear(ground, rot)) continue;
            GameObject g = new GameObject("TOPUP_" + built);
            g.transform.SetParent(root.transform, false);
            g.transform.SetPositionAndRotation(ground, rot);
            LundunFuelStation st = g.AddComponent<LundunFuelStation>();
            st.Build();
            placed.Add(ground);
            built++;
        }
        Debug.Log("[TOPUP] " + built + " fuel stations");
    }

    /// Nothing in the way: no building, wall, parked car, tree or post where the forecourt goes (ground and kerbs ok).
    static bool Clear(Vector3 at, Quaternion rot)
    {
        int mask = ~LayerMask.GetMask("Player", "NPC", "UI");
        Collider[] hits = Physics.OverlapBox(at + Vector3.up * 1.7f, new Vector3(10.5f, 1.3f, 9.5f), rot, mask, QueryTriggerInteraction.Ignore);
        foreach (Collider c in hits)
        {
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;   // a moving car passing: fine
            return false;
        }
        return true;
    }

    static Material Mat(Color c, float smooth, Color emission)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        Material m = new Material(sh != null ? sh : Shader.Find("Standard"));
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (emission.maxColorComponent > 0f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        m.enableInstancing = true;
        return m;
    }

    static void Materials()
    {
        if (mRed != null) return;
        mRed = Mat(Red, 0.45f, Color.black);
        mWhite = Mat(White, 0.35f, Color.black);
        mConcrete = Mat(Concrete, 0.12f, Color.black);
        mDark = Mat(DarkGrey, 0.3f, Color.black);
        mGlass = Mat(Glass, 0.85f, new Color(0.25f, 0.32f, 0.36f));
        mPanel = Mat(Color.white, 0.2f, new Color(1.6f, 1.6f, 1.5f));
        mBurnt = Mat(Burnt, 0.05f, Color.black);
    }

    Transform Box(string name, Transform parent, Vector3 centre, Vector3 size, Material m, bool collider)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        if (!collider) Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = centre;
        g.transform.localScale = size;
        MeshRenderer r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = size.y > 0.3f ? ShadowCastingMode.On : ShadowCastingMode.Off;
        look.Add(new KeyValuePair<Renderer, Material>(r, m));
        return g.transform;
    }

    void Label(Transform parent, string text, Vector3 at, float yaw, float size, Color c, float width)
    {
        GameObject g = new GameObject("Label");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at;
        g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        TextMeshPro t = g.AddComponent<TextMeshPro>();
        if (LundunHud.Instance != null && LundunHud.Instance.FontAsset != null) t.font = LundunHud.Instance.FontAsset;
        t.text = text; t.fontSize = size; t.color = c; t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(width, size * 0.2f);
        MeshRenderer r = g.GetComponent<MeshRenderer>();
        if (r != null) { r.shadowCastingMode = ShadowCastingMode.Off; look.Add(new KeyValuePair<Renderer, Material>(r, null)); }
    }

    /// Local frame: +z towards the road. The forecourt is 20 m along the road and 18 m deep.
    void Build()
    {
        all.Add(this);
        tickOffset = Random.Range(0, 30);
        body = new GameObject("Body").transform;
        body.SetParent(transform, false);

        Box("Forecourt", body, new Vector3(0f, 0.04f, 0f), new Vector3(20f, 0.08f, 18f), mConcrete, false);
        // the kiosk at the back
        Box("Kiosk", body, new Vector3(0f, 1.75f, -6.6f), new Vector3(11f, 3.5f, 4.4f), mWhite, true);
        Box("KioskGlass", body, new Vector3(0f, 1.35f, -4.37f), new Vector3(7.5f, 2.3f, 0.06f), mGlass, false);
        Box("KioskBand", body, new Vector3(0f, 3.15f, -4.36f), new Vector3(11.1f, 0.6f, 0.1f), mRed, false);
        Box("KioskRoof", body, new Vector3(0f, 3.55f, -6.6f), new Vector3(11.3f, 0.12f, 4.7f), mDark, false);
        Label(body, Brand + "  SHOP", new Vector3(0f, 3.15f, -4.3f), 180f, 4f, White, 10f);
        // the canopy over the pumps
        canopy = new GameObject("Canopy").transform;
        canopy.SetParent(body, false);
        canopy.localPosition = new Vector3(0f, 5.3f, 2.2f);
        canopyPos = canopy.localPosition; canopyRot = canopy.localRotation;
        Box("Roof", canopy, Vector3.zero, new Vector3(14f, 0.45f, 8f), mWhite, false);
        Box("FasciaFront", canopy, new Vector3(0f, 0f, 4.02f), new Vector3(14.1f, 0.75f, 0.08f), mRed, false);
        Box("FasciaBack", canopy, new Vector3(0f, 0f, -4.02f), new Vector3(14.1f, 0.75f, 0.08f), mRed, false);
        Box("FasciaLeft", canopy, new Vector3(-7.02f, 0f, 0f), new Vector3(0.08f, 0.75f, 8.1f), mRed, false);
        Box("FasciaRight", canopy, new Vector3(7.02f, 0f, 0f), new Vector3(0.08f, 0.75f, 8.1f), mRed, false);
        Label(canopy, Brand, new Vector3(0f, 0f, 4.08f), 180f, 7f, White, 12f);
        Label(canopy, Brand, new Vector3(0f, 0f, -4.08f), 0f, 7f, White, 12f);
        for (int i = 0; i < 4; i++)
            Box("Panel", canopy, new Vector3(i < 2 ? -3f : 3f, -0.25f, i % 2 == 0 ? -1.8f : 1.8f), new Vector3(2.2f, 0.04f, 1.4f), mPanel, false);
        // two pump islands (perpendicular to the road: you drive in from it), columns at their ends
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 3f;
            Transform island = Box("Island", body, new Vector3(x, 0.14f, 2.2f), new Vector3(1.3f, 0.28f, 5.4f), mConcrete, true);
            pumpColliders.Add(island.GetComponent<Collider>());
            Box("Column", body, new Vector3(x, 2.75f, -0.35f), new Vector3(0.35f, 5.2f, 0.35f), mWhite, true);
            Box("Column", body, new Vector3(x, 2.75f, 4.75f), new Vector3(0.35f, 5.2f, 0.35f), mWhite, true);
            for (int k = 0; k < 2; k++)
            {
                Transform pump = new GameObject("Pump").transform;
                pump.SetParent(body, false);
                pump.localPosition = new Vector3(x, 0.28f, k == 0 ? 1.1f : 3.3f);
                Transform p = Box("PumpBody", pump, new Vector3(0f, 0.85f, 0f), new Vector3(0.75f, 1.7f, 0.5f), mWhite, true);
                Box("PumpTop", pump, new Vector3(0f, 1.62f, 0f), new Vector3(0.8f, 0.25f, 0.55f), mRed, false);
                Box("PumpScreen", pump, new Vector3(0f, 1.15f, 0f), new Vector3(0.5f, 0.35f, 0.52f), mGlass, false);
                Box("Nozzle", pump, new Vector3(side * 0.42f, 0.95f, 0f), new Vector3(0.1f, 0.5f, 0.12f), mDark, false);
                pumps.Add(pump);
                pumpColliders.Add(p.GetComponent<Collider>());
            }
        }
        foreach (Collider c in pumpColliders) c.gameObject.AddComponent<Hit>().station = this;
        // the price totem by the road
        Transform totem = new GameObject("Totem").transform;
        totem.SetParent(body, false);
        totem.localPosition = new Vector3(8.8f, 0f, 7.6f);
        totem.localRotation = Quaternion.Euler(0f, 90f, 0f);                    // face the traffic
        Box("TotemPole", totem, new Vector3(0f, 1.2f, 0f), new Vector3(0.3f, 2.4f, 0.3f), mDark, true);
        Box("TotemPanel", totem, new Vector3(0f, 3.4f, 0f), new Vector3(1.6f, 2.4f, 0.3f), mRed, false);
        Label(totem, Brand, new Vector3(0f, 4.2f, 0.17f), 180f, 3.4f, White, 1.6f);
        Label(totem, "UNL  1.49\nDSL  1.56", new Vector3(0f, 3.15f, 0.17f), 180f, 2.4f, White, 1.6f);
        Label(totem, Brand, new Vector3(0f, 4.2f, -0.17f), 0f, 3.4f, White, 1.6f);
    }

    // ------------------------------------------------------------------ what sets it off
    /// A car into a pump or island (Hit, on their colliders).
    class Hit : MonoBehaviour
    {
        public LundunFuelStation station;
        void OnCollisionEnter(Collision c)
        {
            if (station == null || station.blown || c.rigidbody == null) return;
            if (c.relativeVelocity.magnitude < HitSpeed) return;
            VehicleHealth car = c.rigidbody.GetComponentInParent<VehicleHealth>();
            if (car == null) return;                                           // people, bins: no
            station.Go(c.GetContact(0).point, car);
        }
    }

    /// A player bullet hit this collider (LundunBreakable.HitAt passes every shot on).
    public static void HitAt(Collider c, Vector3 point)
    {
        if (c == null) return;
        Hit h = c.GetComponent<Hit>();
        if (h == null || h.station == null || h.station.blown) return;
        h.station.Shot(point);
    }

    void Shot(Vector3 point)
    {
        shots++;
        if (shots < ShotsToIgnite || lit) return;
        Ignite(point, ShotFuse, null);
    }

    static void OnCarExploded(Vector3 at, float radius)
    {
        foreach (LundunFuelStation f in all)
        {
            if (f == null || f.blown || f.lit) continue;
            foreach (Transform p in f.pumps)
                if ((p.position - at).sqrMagnitude < (radius + 3f) * (radius + 3f)) { f.Ignite(p.position + Vector3.up, ChainFuse, null); break; }
        }
    }

    void Ignite(Vector3 at, float fuse, VehicleHealth car)
    {
        lit = true;
        fuseAt = Time.time + fuse; fuseFrom = at; fuseCar = car;
        fx.Add(Fire(at, 0.9f, 25f));
    }

    void Update()
    {
        if (lit && !blown && fuseAt > 0f && Time.time >= fuseAt) Go(fuseFrom, fuseCar);
        if ((Time.frameCount + tickOffset) % 30 == 0) Tick();
    }

    void Tick()
    {
        Camera cam = Camera.main;
        Vector3 me = cam != null ? cam.transform.position : transform.position;
        float d = Vector3.Distance(me, transform.position);
        bool show = d < DrawWithin;
        if (body.gameObject.activeSelf != show && !blown) body.gameObject.SetActive(show);
        if (blown && Time.time - blownAt > RestoreAfter && d > RestoreAway && !Seen(cam)) Restore();
    }

    bool Seen(Camera cam)
    {
        if (cam == null) return false;
        Vector3 v = cam.WorldToViewportPoint(transform.position + Vector3.up * 3f);
        return v.z > 0f && v.x > -0.2f && v.x < 1.2f && v.y > -0.2f && v.y < 1.2f;
    }

    // ------------------------------------------------------------------ the boom
    void Go(Vector3 at, VehicleHealth car)
    {
        if (blown) return;
        blown = true; lit = true; blownAt = Time.time;
        body.gameObject.SetActive(true);
        StartCoroutine(Chain(at, car));
    }

    IEnumerator Chain(Vector3 at, VehicleHealth car)
    {
        AudioClip bang = car != null ? car.ExplosionSound : null;
        if (bang == null) { VehicleHealth any = FindAnyObjectByType<VehicleHealth>(); if (any != null) bang = any.ExplosionSound; }
        if (car != null) car.ExplodeNow();                                     // the car that hit it goes first (James with it)
        Blast(at, 0.7f, bang);
        yield return new WaitForSeconds(0.3f);
        Vector3 mid = canopy.position;
        Blast(mid - Vector3.up * 3f, 1f, bang);
        Wreck();
        yield return new WaitForSeconds(0.35f);
        // the far island
        Vector3 far = at; float best = -1f;
        foreach (Transform p in pumps) { float dd = (p.position - at).sqrMagnitude; if (dd > best) { best = dd; far = p.position; } }
        Blast(far + Vector3.up, 0.8f, bang);
        // burning
        fx.Add(Fire(transform.TransformPoint(new Vector3(-3f, 0.3f, 2.2f)), 2.2f, 60f));
        fx.Add(Fire(transform.TransformPoint(new Vector3(3f, 0.3f, 2.2f)), 2.2f, 60f));
        fx.Add(Fire(transform.TransformPoint(new Vector3(0f, 3.6f, -6.6f)), 1.6f, 30f));
        GameObject smoke = Smoke(transform.TransformPoint(new Vector3(0f, 4f, 1f)));
        fx.Add(smoke);
        yield return new WaitForSeconds(BurnFor);
        foreach (GameObject g in fx) if (g != null && g != smoke) { ParticleSystem ps = g.GetComponent<ParticleSystem>(); if (ps != null) ps.Stop(); }
        yield return new WaitForSeconds(SmokeFor - BurnFor);
        if (smoke != null) { ParticleSystem ps = smoke.GetComponent<ParticleSystem>(); if (ps != null) ps.Stop(); }
    }

    void Blast(Vector3 centre, float scale, AudioClip bang)
    {
        float radius = BlastRadius * scale;
        var pushed = new HashSet<Rigidbody>();
        var cars = new HashSet<VehicleHealth>();
        var people = new HashSet<Health>();
        foreach (Collider hit in Physics.OverlapSphere(centre, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            Rigidbody rb = hit.attachedRigidbody;
            if (rb != null && !rb.isKinematic && pushed.Add(rb)) rb.AddExplosionForce(BlastPush, centre, radius, 1.5f, ForceMode.VelocityChange);
            VehicleHealth v = hit.GetComponentInParent<VehicleHealth>();
            if (v != null && cars.Add(v) && !v.IsWrecked)
            {
                if (Vector3.Distance(v.transform.position, centre) < CarsGoWithin * scale) v.ExplodeNow();
                else v.TakeDamage(BlastDamage * Falloff(v.transform.position, centre, radius));
            }
            Health h = hit.GetComponentInParent<Health>();
            if (h != null && !h.IsDead && people.Add(h))
            {
                Vector3 pos = h.transform.position;
                float f = Falloff(pos, centre, radius);
                h.TakeDamage(BlastDamage * f, pos + Vector3.up, ((pos - centre).normalized + Vector3.up) * 18f * f);
            }
        }
        PlayerHealth player = PlayerHealth.Instance;
        if (player != null && player.OnFoot) player.TakeDamage(BlastDamage * 0.6f * Falloff(player.Body.position, centre, radius));

        LundunDogs.Bang(centre, radius);                                     // G8.7a: dogs nearby
        Fireball(centre, scale);
        StartCoroutine(Flash(centre, scale));
        if (bang != null)
        {
            AudioSource a = new GameObject("TOPUP_Bang").AddComponent<AudioSource>();
            a.transform.position = centre; a.clip = bang; a.spatialBlend = 0.75f; a.minDistance = 25f; a.maxDistance = 320f;
            a.pitch = Random.Range(0.72f, 0.85f); a.volume = 1f; a.Play();
            Destroy(a.gameObject, bang.length / a.pitch + 0.3f);
        }
        if (Camera.main != null && Vector3.Distance(Camera.main.transform.position, centre) < 80f) LundunHaptics.Heavy();
    }

    static float Falloff(Vector3 p, Vector3 c, float r) { return Mathf.Clamp01(1f - Vector3.Distance(p, c) / r); }

    /// Burnt out: everything dark, the pumps gone, the canopy dropped at one end.
    void Wreck()
    {
        foreach (KeyValuePair<Renderer, Material> kv in look)
        {
            if (kv.Key == null) continue;
            if (kv.Value == null) { kv.Key.enabled = false; continue; }       // the lettering
            kv.Key.sharedMaterial = mBurnt;
        }
        foreach (Transform p in pumps) p.gameObject.SetActive(false);
        canopy.localPosition = canopyPos + new Vector3(0f, -1.6f, 0f);
        canopy.localRotation = Quaternion.Euler(9f, 0f, -11f);
    }

    void Restore()
    {
        StopAllCoroutines();
        foreach (GameObject g in fx) if (g != null) Destroy(g);
        fx.Clear();
        foreach (KeyValuePair<Renderer, Material> kv in look)
        {
            if (kv.Key == null) continue;
            if (kv.Value == null) kv.Key.enabled = true; else kv.Key.sharedMaterial = kv.Value;
        }
        foreach (Transform p in pumps) p.gameObject.SetActive(true);
        canopy.localPosition = canopyPos; canopy.localRotation = canopyRot;
        blown = false; lit = false; shots = 0; fuseAt = -1f; fuseCar = null;
    }

    // ------------------------------------------------------------------ effects (built in code, like the cars')
    static Material FireMat()
    {
        VehicleHealth v = FindAnyObjectByType<VehicleHealth>();
        return v != null ? v.FireMaterial : null;
    }
    static Material SmokeMat()
    {
        VehicleHealth v = FindAnyObjectByType<VehicleHealth>();
        return v != null ? v.SmokeMaterial : null;
    }

    GameObject Fire(Vector3 at, float size, float rate)
    {
        Material m = FireMat();
        if (m == null) return null;
        GameObject g = new GameObject("TOPUP_Fire");
        g.transform.position = at;
        g.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startColor = new Color(1f, 0.55f, 0.15f, 1f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;
        var em = ps.emission; em.rateOverTime = rate;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 15f; sh.radius = size * 0.6f;
        Fade(ps, 1.6f);
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>(); r.material = m;
        ps.Play();
        return g;
    }

    GameObject Smoke(Vector3 at)
    {
        Material m = SmokeMat();
        if (m == null) return null;
        GameObject g = new GameObject("TOPUP_Smoke");
        g.transform.position = at;
        g.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(4f, 7f);
        main.startColor = new Color(0.09f, 0.09f, 0.09f, 0.75f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 160;
        var em = ps.emission; em.rateOverTime = 14f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 10f; sh.radius = 4f;
        Fade(ps, 3f);
        g.GetComponent<ParticleSystemRenderer>().material = m;
        ps.Play();
        return g;
    }

    void Fireball(Vector3 at, float scale)
    {
        Material fire = FireMat(), smoke = SmokeMat();
        Burst(at, fire, new Color(1f, 0.62f, 0.22f, 1f), 7f * scale, 1.1f, 14f * scale, 70);
        Burst(at + Vector3.up * 2f, fire, new Color(1f, 0.85f, 0.4f, 1f), 4f * scale, 0.6f, 20f * scale, 30);
        Burst(at + Vector3.up, smoke, new Color(0.12f, 0.12f, 0.12f, 0.85f), 8f * scale, 4f, 6f * scale, 40);
    }

    static void Burst(Vector3 at, Material m, Color c, float size, float life, float speed, int count)
    {
        if (m == null) return;
        GameObject g = new GameObject("TOPUP_Burst");
        g.transform.position = at;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false; main.duration = 0.1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startColor = c;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.15f;
        var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 1.5f;
        var drag = ps.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 3f;
        Fade(ps, 2f);
        g.GetComponent<ParticleSystemRenderer>().material = m;
        ps.Play();
        Destroy(g, life + 0.6f);
    }

    static void Fade(ParticleSystem ps, float growTo)
    {
        var col = ps.colorOverLifetime; col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        var sz = ps.sizeOverLifetime; sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, growTo));
    }

    IEnumerator Flash(Vector3 at, float scale)
    {
        Light l = new GameObject("TOPUP_Flash").AddComponent<Light>();
        l.transform.position = at + Vector3.up * 3f;
        l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.25f); l.range = 45f * scale;
        for (float t = 0f; t < 0.8f; t += Time.deltaTime) { l.intensity = Mathf.Lerp(60f, 0f, t / 0.8f); yield return null; }
        Destroy(l.gameObject);
    }

    void OnDestroy() { all.Remove(this); }
}
