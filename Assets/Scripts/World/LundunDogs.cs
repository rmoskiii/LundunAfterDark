using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// G8.7a: Lundun's dogs, a parody of how many there are: roughly one on every other street. Like the people, they
/// only exist near James and appear out of view. Both modes. Settings → DOGS: FEW / NORMAL / SILLY.
///   walkers   a share of the ordinary people out walking have a dog on a lead (FEW 7%, NORMAL 16%, SILLY 38%):
///             staffies, labs, little terriers, the odd spaniel
///   sniffers  a share of the police foot patrols have a spaniel (FEW 30%, NORMAL 60%, SILLY every one)
///   K9        police shepherds with the cars at 2★ and up while James is on foot (more the higher it goes)
///   guards    14 "beware of the dog" yards (a kennel and a sign) on empty plots round the map, each with a
///             rottie or a shepherd (two in SILLY)
/// At most 4 / 8 / 14 dogs at once (police dogs in a chase can go two over). None inside a mission's set piece.
/// The sounds: Assets/Resources/Sfx/Dogs/<name>.mp3 if they've been made (Tools/LAD_Audio_Kit, --only dogs),
/// otherwise simple sounds made in code so it all works before then.
public class LundunDogs : MonoBehaviour
{
    public static LundunDogs Instance { get; private set; }

    // ------------------------------------------------------------------ the setting
    public enum Level { Few, Normal, Silly }
    const string Key = "LundunDogs";
    public static Level Setting
    {
        get { return (Level)Mathf.Clamp(PlayerPrefs.GetInt(Key, 1), 0, 2); }
        set { PlayerPrefs.SetInt(Key, (int)value); PlayerPrefs.Save(); }
    }
    static readonly int[] Cap = { 4, 8, 14 };
    static readonly float[] WalkerShare = { 0.07f, 0.16f, 0.38f };
    static readonly float[] SnifferShare = { 0.3f, 0.6f, 1f };
    static readonly int[,] K9Want = { { 0, 0, 1, 1, 1, 2 }, { 0, 0, 1, 2, 2, 3 }, { 0, 0, 2, 3, 3, 4 } };   // [level, stars]

    // ------------------------------------------------------------------ guard yards (empty plots, found offline like the fuel stations)
    static readonly Vector2[] Yards =
    {
        new Vector2(614f, 1699f), new Vector2(616f, 323f), new Vector2(1513f, 895f), new Vector2(122f, 535f), new Vector2(1312f, 722f),
        new Vector2(122f, 159f), new Vector2(1111f, 724f), new Vector2(1553f, -711f), new Vector2(915f, 170f), new Vector2(1581f, -321f),
        new Vector2(1398f, -180f), new Vector2(1286f, 421f), new Vector2(987f, -712f), new Vector2(1181f, -233f),
    };
    readonly int[] yardState = new int[Yards.Length];          // 0 not looked at, 1 built, -1 blocked
    readonly Vector3[] yardAt = new Vector3[Yards.Length];

    readonly List<LundunDog> dogs = new List<LundunDog>();
    readonly Dictionary<Transform, LundunDog> led = new Dictionary<Transform, LundunDog>();
    readonly System.Random rng = new System.Random(7070);
    NPCBrain[] people = new NPCBrain[0];
    PoliceOfficer[] officers = new PoliceOfficer[0];
    PoliceAI[] cars = new PoliceAI[0];
    float nextTick, nextScan, nextK9;

    // ------------------------------------------------------------------ attaching itself (both modes)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AfterFirstLoad()
    {
        SceneManager.sceneLoaded += (s, m) => Ensure();
        Ensure();
    }

    static void Ensure()
    {
        if (FindAnyObjectByType<VehicleSystem>() == null) return;
        if (FindAnyObjectByType<LundunNavigation>() == null) return;          // not the Prototype scene
        if (FindAnyObjectByType<LundunDogs>() != null) return;
        new GameObject("LundunDogs").AddComponent<LundunDogs>();
    }

    void Awake() { Instance = this; }
    void OnEnable() { CrimeSystem.Reported += OnCrime; VehicleHealth.Exploded += OnBang; }
    void OnDisable() { CrimeSystem.Reported -= OnCrime; VehicleHealth.Exploded -= OnBang; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    public static void Forget(LundunDog d)
    {
        if (Instance == null || d == null) return;
        Instance.dogs.Remove(d);
        if (d.Handler != null) Instance.led.Remove(d.Handler);
    }

    void OnCrime(CrimeType t, Vector3 at)
    {
        if (t != CrimeType.Gunfire && t != CrimeType.KillPedestrian && t != CrimeType.KillOfficer) return;
        foreach (LundunDog d in dogs) if (d != null) d.Heard(at, true);
    }

    /// Something big went bang (a fuel station): the same as a car blowing up.
    public static void Bang(Vector3 at, float radius) { if (Instance != null) Instance.OnBang(at, radius); }

    void OnBang(Vector3 at, float radius)
    {
        foreach (LundunDog d in dogs.ToArray())
        {
            if (d == null) continue;
            float dist = Vector3.Distance(d.transform.position, at);
            if (dist < radius + 2f) d.Hurt(false, 0.7f, Vector3.zero);
            else d.Heard(at, true);
        }
    }

    // ------------------------------------------------------------------ every half second
    void Update()
    {
        if (Time.time < nextTick) return;
        nextTick = Time.time + 0.5f;
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph == null || ph.Body == null) return;
        WantedSystem w = WantedSystem.Instance;
        Vector3 me = w != null && w.PlayerTarget != null ? w.PlayerTarget.position : ph.Body.position;
        Camera cam = Camera.main;

        Tidy(me, cam);
        if (Time.time >= nextScan)
        {
            nextScan = Time.time + 2f;
            people = FindObjectsByType<NPCBrain>(FindObjectsSortMode.None);
            officers = FindObjectsByType<PoliceOfficer>(FindObjectsSortMode.None);
            cars = FindObjectsByType<PoliceAI>(FindObjectsSortMode.None);
        }
        if (VehicleSystem.Locked) return;                                      // a cutscene / a shop / the map

        int level = (int)Setting;
        int stars = w != null ? w.Stars : 0;
        K9s(me, ph.OnFoot, stars, level, cam);
        YardDogs(me, cam, level);
        if (Calm() >= Cap[level]) return;
        if (stars == 0) Sniffers(me, cam, level);
        Walkers(me, cam, level);
    }

    int Calm()
    {
        int n = 0;
        foreach (LundunDog d in dogs) if (d != null && d.role != LundunDog.Role.K9) n++;
        return n;
    }

    void Tidy(Vector3 me, Camera cam)
    {
        for (int i = dogs.Count - 1; i >= 0; i--)
        {
            LundunDog d = dogs[i];
            if (d == null) { dogs.RemoveAt(i); continue; }
            float dist = Vector3.Distance(d.transform.position, me);
            bool seen = d.Seen();
            bool gone = d.Leaving && !seen && dist > 25f;
            bool far = dist > 140f && !seen;
            bool lostOwner = (d.role == LundunDog.Role.Walker || d.role == LundunDog.Role.Sniffer) && (d.Handler == null || !d.Handler.gameObject.activeInHierarchy) && !seen;
            if (gone || far || lostOwner) Destroy(d.gameObject);
        }
    }

    // ------------------------------------------------------------------ walkers and sniffers
    static bool Roll(Object o, float share)
    {
        uint h = (uint)RuntimeHelpers.GetHashCode(o) * 2654435761u;
        return (h % 1000u) < share * 1000f;
    }

    void Walkers(Vector3 me, Camera cam, int level)
    {
        LundunPopulation pop = LundunPopulation.Instance;
        foreach (NPCBrain b in people)
        {
            if (b == null || !b.isActiveAndEnabled || !b.Calm) continue;
            GameObject g = b.gameObject;
            if (led.ContainsKey(g.transform)) continue;
            if (pop != null && !pop.IsAmbient(g)) continue;
            float d = Vector3.Distance(g.transform.position, me);
            if (d < 22f || d > 85f) continue;
            if (!Roll(g, WalkerShare[level])) continue;
            Vector3 spot = g.transform.position - g.transform.forward * 1.2f;
            if (!Free(spot, cam, d)) continue;
            LundunDogModel.Breed breed = PickWalker();
            int coat = LundunDogModel.RandomCoat(breed, rng);
            int[] collars = { LundunDogModel.CollarRed, LundunDogModel.CollarBlue, LundunDogModel.CollarGreen, LundunDogModel.CollarPink, LundunDogModel.Black };
            LundunDog dog = LundunDog.Create(LundunDog.Role.Walker, breed, coat, LundunDogModel.Kit.Collar, collars[rng.Next(collars.Length)], spot, g.transform.rotation, rng.Next());
            dog.LeadBy(g);
            Add(dog, g.transform);
            return;                                                             // one at a time
        }
    }

    LundunDogModel.Breed PickWalker()
    {
        int r = rng.Next(100);
        if (r < 40) return LundunDogModel.Breed.Staffy;
        if (r < 66) return LundunDogModel.Breed.Labrador;
        if (r < 88) return LundunDogModel.Breed.Terrier;
        if (r < 96) return LundunDogModel.Breed.Spaniel;
        return LundunDogModel.Breed.Shepherd;
    }

    void Sniffers(Vector3 me, Camera cam, int level)
    {
        foreach (PoliceOfficer o in officers)
        {
            if (o == null || !o.isActiveAndEnabled || o.IsDown || !o.OnBeat) continue;
            if (led.ContainsKey(o.transform)) continue;
            float d = Vector3.Distance(o.transform.position, me);
            if (d < 15f || d > 110f) continue;
            if (!Roll(o.gameObject, SnifferShare[level])) continue;
            bool partnerHasOne = false;
            foreach (KeyValuePair<Transform, LundunDog> kv in led)
                if (kv.Key != null && kv.Value != null && kv.Value.role == LundunDog.Role.Sniffer && Vector3.Distance(kv.Key.position, o.transform.position) < 4f) { partnerHasOne = true; break; }
            if (partnerHasOne) continue;
            Vector3 spot = o.transform.position - o.transform.forward * 1.1f;
            if (!Free(spot, cam, d)) continue;
            int coat = rng.Next(4) == 0 ? LundunDogModel.Black : LundunDogModel.Liver;
            LundunDog dog = LundunDog.Create(LundunDog.Role.Sniffer, LundunDogModel.Breed.Spaniel, coat, LundunDogModel.Kit.SnifferHarness, 0, spot, o.transform.rotation, rng.Next());
            dog.LeadBy(o.gameObject);
            Add(dog, o.transform);
            return;
        }
    }

    // ------------------------------------------------------------------ police dogs in a chase
    void K9s(Vector3 me, bool onFoot, int stars, int level, Camera cam)
    {
        if (stars < 2 || !onFoot || Time.time < nextK9) return;
        int want = K9Want[level, Mathf.Clamp(stars, 0, 5)];
        int have = 0;
        foreach (LundunDog d in dogs) if (d != null && d.role == LundunDog.Role.K9 && !d.Leaving) have++;
        if (have >= want) return;
        // out of a police car that's pulled up nearby, or else from round a corner out of view
        Vector3 spot = Vector3.zero; bool found = false;
        foreach (PoliceAI c in cars)
        {
            if (c == null || !c.enabled) continue;
            float d = Vector3.Distance(c.transform.position, me);
            if (d > 90f || d < 8f) continue;
            Rigidbody rb = c.GetComponent<Rigidbody>();
            if (rb != null && rb.linearVelocity.magnitude > 2f) continue;
            Vector3 s = c.transform.position + c.transform.right * (rng.Next(2) == 0 ? 1.8f : -1.8f);
            if (NavMesh.SamplePosition(s, out NavMeshHit h, 2.5f, NavMesh.AllAreas)) { spot = h.position; found = true; break; }
        }
        if (!found)
        {
            for (int i = 0; i < 6 && !found; i++)
            {
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(45f, 70f);
                Vector3 s = me + new Vector3(r.x, 0f, r.y);
                if (NavMesh.SamplePosition(s, out NavMeshHit h, 4f, NavMesh.AllAreas) && (cam == null || !LundunView.CanSee(cam, h.position + Vector3.up * 0.4f)) && !LundunMissionZones.Inside(h.position))
                { spot = h.position; found = true; }
            }
        }
        if (!found) return;
        nextK9 = Time.time + 4f;
        Vector3 look = me - spot; look.y = 0f;
        LundunDog dog = LundunDog.Create(LundunDog.Role.K9, LundunDogModel.Breed.Shepherd, 0, LundunDogModel.Kit.PoliceHarness, 0, spot,
                                         Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward), rng.Next());
        Add(dog, null);
    }

    // ------------------------------------------------------------------ guard yards
    void YardDogs(Vector3 me, Camera cam, int level)
    {
        for (int i = 0; i < Yards.Length; i++)
        {
            float d = Vector2.Distance(Yards[i], new Vector2(me.x, me.z));
            if (d > 250f || yardState[i] < 0) continue;
            if (yardState[i] == 0) BuildYard(i);
            if (yardState[i] != 1 || d > 170f) continue;
            int want = level == 2 ? 2 : 1, have = 0;
            foreach (LundunDog g in dogs) if (g != null && g.role == LundunDog.Role.Guard && g.Yard == i) have++;
            if (have >= want) continue;
            Vector3 spot = yardAt[i] + new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f));
            if (cam != null && d < 60f && LundunView.CanSee(cam, spot + Vector3.up * 0.4f)) continue;
            if (!NavMesh.SamplePosition(spot, out NavMeshHit h, 3f, NavMesh.AllAreas)) { yardState[i] = -1; continue; }
            LundunDogModel.Breed breed = rng.Next(10) < 7 ? LundunDogModel.Breed.Rottie : LundunDogModel.Breed.Shepherd;
            LundunDog dog = LundunDog.Create(LundunDog.Role.Guard, breed, 0, LundunDogModel.Kit.GuardCollar, LundunDogModel.CollarRed, h.position,
                                             Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), rng.Next());
            dog.GuardYard(i, yardAt[i]);
            Add(dog, null);
            return;
        }
    }

    void BuildYard(int i)
    {
        Vector3 at = LundunPlaces.Ground(new Vector3(Yards[i].x, 0f, Yards[i].y));
        int mask = ~LayerMask.GetMask("Player", "NPC", "Vehicle", "UI");
        if (Physics.CheckBox(at + Vector3.up * 1.5f, new Vector3(3f, 1.1f, 3f), Quaternion.identity, mask, QueryTriggerInteraction.Ignore) ||
            !NavMesh.SamplePosition(at, out NavMeshHit h, 3f, NavMesh.AllAreas))
        { yardState[i] = -1; return; }
        yardAt[i] = h.position;
        yardState[i] = 1;
        GameObject root = new GameObject("DogYard_" + i);
        root.transform.position = at;
        root.transform.rotation = Quaternion.Euler(0f, (i * 73) % 360, 0f);
        Material wood = Solid(new Color(0.42f, 0.3f, 0.19f)), roof = Solid(new Color(0.2f, 0.21f, 0.23f)), sign = Solid(new Color(0.95f, 0.8f, 0.1f)), post = Solid(new Color(0.25f, 0.25f, 0.27f));
        // a kennel
        Cube(root.transform, new Vector3(2.2f, 0.5f, 0f), new Vector3(1.1f, 0.9f, 1.3f), wood, true);
        Transform r1 = Cube(root.transform, new Vector3(1.92f, 1.08f, 0f), new Vector3(0.75f, 0.06f, 1.45f), roof, false);
        r1.localRotation = Quaternion.Euler(0f, 0f, 38f);
        Transform r2 = Cube(root.transform, new Vector3(2.48f, 1.08f, 0f), new Vector3(0.75f, 0.06f, 1.45f), roof, false);
        r2.localRotation = Quaternion.Euler(0f, 0f, -38f);
        Cube(root.transform, new Vector3(1.64f, 0.38f, 0f), new Vector3(0.02f, 0.5f, 0.42f), Solid(new Color(0.05f, 0.05f, 0.05f)), false);   // the doorway
        // a bowl
        Cube(root.transform, new Vector3(1.4f, 0.04f, 0.8f), new Vector3(0.22f, 0.07f, 0.22f), Solid(new Color(0.75f, 0.12f, 0.1f)), false);
        // the sign
        Cube(root.transform, new Vector3(-2.6f, 0.75f, 0f), new Vector3(0.08f, 1.5f, 0.08f), post, true);
        Cube(root.transform, new Vector3(-2.6f, 1.45f, 0f), new Vector3(0.05f, 0.5f, 0.75f), sign, false);
        for (int s = -1; s <= 1; s += 2)
        {
            GameObject t = new GameObject("Beware");
            t.transform.SetParent(root.transform, false);
            t.transform.localPosition = new Vector3(-2.6f + s * 0.03f, 1.45f, 0f);
            t.transform.localRotation = Quaternion.Euler(0f, s > 0 ? -90f : 90f, 0f);
            TextMeshPro tm = t.AddComponent<TextMeshPro>();
            if (LundunHud.Instance != null && LundunHud.Instance.FontAsset != null) tm.font = LundunHud.Instance.FontAsset;
            tm.text = "BEWARE\nOF THE DOG"; tm.fontSize = 1.1f; tm.color = new Color(0.08f, 0.08f, 0.08f); tm.fontStyle = FontStyles.Bold;
            tm.alignment = TextAlignmentOptions.Center; tm.textWrappingMode = TextWrappingModes.NoWrap;
            tm.rectTransform.sizeDelta = new Vector2(0.7f, 0.45f);
            MeshRenderer mr = t.GetComponent<MeshRenderer>(); if (mr != null) mr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    static readonly Dictionary<Color, Material> solids = new Dictionary<Color, Material>();
    static Material Solid(Color c)
    {
        if (solids.TryGetValue(c, out Material m) && m != null) return m;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        m = new Material(sh != null ? sh : Shader.Find("Standard")) { enableInstancing = true };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
        solids[c] = m;
        return m;
    }

    static Transform Cube(Transform parent, Vector3 at, Vector3 size, Material m, bool collider)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (!collider) Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at; g.transform.localScale = size;
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
        return g.transform;
    }

    // ------------------------------------------------------------------ helpers
    bool Free(Vector3 spot, Camera cam, float dist)
    {
        if (LundunMissionZones.Inside(spot)) return false;
        if (cam != null && dist < 60f && LundunView.CanSee(cam, spot + Vector3.up * 0.4f)) return false;   // not popping up in view
        return NavMesh.SamplePosition(spot, out NavMeshHit h, 2f, NavMesh.AllAreas);
    }

    void Add(LundunDog d, Transform handler)
    {
        dogs.Add(d);
        if (handler != null) led[handler] = d;
    }

    // ------------------------------------------------------------------ sounds
    public enum Sound { Bark, Growl, Yelp, Whine, Sniff }
    static readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();

    static string Size(LundunDogModel.Breed b)
    {
        switch (b)
        {
            case LundunDogModel.Breed.Shepherd: case LundunDogModel.Breed.Rottie: case LundunDogModel.Breed.Labrador: return "BIG";
            case LundunDogModel.Breed.Terrier: return "SMALL";
            default: return "MID";
        }
    }

    /// A little higher or lower within its size group.
    public static float Pitch(LundunDogModel.Breed b)
    {
        switch (b)
        {
            case LundunDogModel.Breed.Rottie: return 0.9f;
            case LundunDogModel.Breed.Labrador: return 1.06f;
            case LundunDogModel.Breed.Staffy: return 0.94f;
            case LundunDogModel.Breed.Spaniel: return 1.08f;
            default: return 1f;
        }
    }

    public static AudioClip Clip(Sound s, LundunDogModel.Breed b)
    {
        string name = s == Sound.Bark ? "BARK_" + Size(b) : s.ToString().ToUpperInvariant();
        if (!clips.TryGetValue(name, out AudioClip[] set))
        {
            List<AudioClip> found = new List<AudioClip>();
            for (int i = 1; i <= 4; i++) { AudioClip c = Resources.Load<AudioClip>("Sfx/Dogs/" + name + "_" + i); if (c != null) found.Add(c); }
            if (found.Count == 0) found.Add(Synth(s, Size(b)));
            set = found.ToArray();
            clips[name] = set;
        }
        return set.Length == 0 ? null : set[Random.Range(0, set.Length)];
    }

    /// Stand-in sounds, made in code (until the real ones are made with the audio kit).
    static AudioClip Synth(Sound s, string size)
    {
        const int rate = 22050;
        float baseF = size == "BIG" ? 300f : size == "SMALL" ? 720f : 470f;
        float len = s == Sound.Bark ? 0.24f : s == Sound.Growl ? 1.1f : s == Sound.Yelp ? 0.32f : s == Sound.Whine ? 0.8f : 0.45f;
        int n = Mathf.CeilToInt(len * rate);
        float[] d = new float[n];
        System.Random r = new System.Random((int)s * 97 + size.Length);
        float ph = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate, u = t / len;
            float noise = (float)(r.NextDouble() * 2.0 - 1.0);
            float x = 0f, f;
            switch (s)
            {
                case Sound.Bark:
                    f = baseF * (1.25f - 0.45f * u);
                    ph += 2f * Mathf.PI * f / rate;
                    x = (Mathf.Sin(ph) + 0.6f * Mathf.Sin(2f * ph) + 0.35f * Mathf.Sin(3f * ph)) * 0.55f + noise * 0.35f;
                    x *= Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-u * 4.5f);
                    break;
                case Sound.Growl:
                    f = baseF * 0.3f * (1f + 0.04f * Mathf.Sin(t * 30f));
                    ph += 2f * Mathf.PI * f / rate;
                    x = (Mathf.Sin(ph) * 0.5f + noise * 0.7f) * (0.55f + 0.45f * Mathf.Sin(t * 2f * Mathf.PI * 26f));
                    x *= Mathf.Min(1f, t / 0.08f) * Mathf.Min(1f, (len - t) / 0.15f);
                    break;
                case Sound.Yelp:
                    f = baseF * 2.2f * (1f + 0.6f * Mathf.Sin(u * Mathf.PI));
                    ph += 2f * Mathf.PI * f / rate;
                    x = (Mathf.Sin(ph) + 0.3f * Mathf.Sin(2f * ph)) * 0.7f * Mathf.Min(1f, t / 0.01f) * Mathf.Exp(-u * 3f);
                    break;
                case Sound.Whine:
                    f = baseF * 1.7f * (1f + 0.15f * u + 0.03f * Mathf.Sin(t * 40f));
                    ph += 2f * Mathf.PI * f / rate;
                    x = Mathf.Sin(ph) * 0.35f * Mathf.Sin(Mathf.PI * u);
                    break;
                default:                                                           // sniffing: three quick snorts
                    float k = Mathf.Repeat(t, 0.15f);
                    x = noise * 0.4f * (k < 0.06f ? Mathf.Sin(k / 0.06f * Mathf.PI) : 0f);
                    break;
            }
            float a = s == Sound.Sniff ? 0.6f : s == Sound.Growl ? 0.08f : 0.35f;    // a simple low-pass
            lp += (x - lp) * a;
            d[i] = Mathf.Clamp(lp * 0.9f, -1f, 1f);
        }
        AudioClip c = AudioClip.Create("Dog_" + s + "_" + size, n, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }
}
