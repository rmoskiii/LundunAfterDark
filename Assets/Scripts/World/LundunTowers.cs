using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// G8.8a Pass 2: the residential towers you can go into (both modes).
///   every tower   GO IN at the lobby door (middle of the front, under the canopy) fades to its lobby: a concierge at the
///                 desk, sofas, letterboxes, two lifts. LIFT: up to the ROOF (stand on top of the tower, ~70–110 m up,
///                 and look over Lundun, or jump), back to the LOBBY, or out to the STREET.
///   James's flat  in THE AURELIA (the tallest Knightsbury tower with balconies), five floors from the top, built at its
///                 real height inside the tower, so the floor-to-ceiling windows show the actual city below, day and
///                 night. Living room (sofa, TV: WATCH shows the Lundun Feed), kitchen, bedroom (bed: SLEEP to the evening
///                 or the morning, back to full health, saved; the WARDROBE), BALCONY (step out onto the tower's own
///                 glass balcony), the lift by the front door.
///   Story         the flat's on the market once "Open For Business" is done: BUY THE FLAT for £15,000 in the lift; it's
///                 yours from then on (saved in the story). Free Roam: it's always yours.
///   not           on a mission or with the police after you (lobby doors say so), or in a car.
/// The towers come from Assets/Resources/LundunTowers.json, written by the building kit (Lundun → 21). No scene change.
public class LundunTowers : MonoBehaviour
{
    public static LundunTowers Instance { get; private set; }
    /// Inside a lobby or the flat (the camera comes in closer, no rain).
    public static bool Indoors { get; private set; }

    public const long FlatPrice = 15000;
    public const string OwnedFlag = "flat:owned";
    const string UnlockFlag = "done:m10_open_for_business";
    const float LobbyY = 330f;

    [Serializable] class Rec
    {
        public string district; public float cx, cz, rx, rz, nx, nz, tw, td, doorX, doorZ, baseTop, fh, top, roof, stackS;
        public int floors, skin; public bool balconies;
    }
    [Serializable] class RecFile { public Rec[] towers; }

    class Tower
    {
        public Rec r; public string name;
        public Vector3 c, right, fwd, door;           // the shaft's centre (ground), its axes, the lobby door (ground)
        public float ground;
        public bool home;
        public Quaternion Rot { get { return Quaternion.LookRotation(fwd, Vector3.up); } }
    }

    static readonly string[] Names =
    {
        "THE AURELIA", "MERIDIAN POINT", "THE SKYLARK", "LUMEN HOUSE", "THE QUILL", "ONE QUAYSIDE", "THE BEACON", "KNIGHTSBURY HEIGHTS",
        "THE ORCHID", "SOVEREIGN TOWER", "THE LANTERN", "HALCYON HOUSE", "THE ATRIUM", "PARAGON POINT", "THE VANTAGE", "ELARA TOWER",
        "THE ASCENT", "THE PRISM", "SKYLINE HOUSE", "THE CANOPY", "ALDER TOWER", "THE SPIRE", "CRESCENT HEIGHTS", "THE PAVILION",
        "HORIZON POINT", "THE COPPERWORKS", "ARC TOWER", "THE HERON", "LARK RISE", "THE OBSERVATORY", "MERCER TOWER", "THE KESTREL",
    };

    enum Where { Out, Lobby, Flat, Balcony, Roof }
    readonly List<Tower> towers = new List<Tower>();
    Tower home, at;
    Where where = Where.Out;
    bool busy;
    float nextCheck;
    LundunWalkIn ui;

    GameObject lobby, flat, roofHut;
    readonly List<GameObject> people = new List<GameObject>();
    Vector3 lobbyO;
    // the flat, in the tower's own frame (x across, z out of the front), its floor level in the world
    float flatY, side, xIn, xOut, zBack, zFront, doorU, bx;
    int flatFloor;

    // ------------------------------------------------------------------ start
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AfterFirstLoad()
    {
        SceneManager.sceneLoaded += (s, m) => Ensure();
        Ensure();
    }

    static void Ensure()
    {
        if (FindAnyObjectByType<VehicleSystem>() == null || FindAnyObjectByType<LundunTowers>() != null) return;
        new GameObject("LundunTowers").AddComponent<LundunTowers>();
    }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) { Instance = null; Indoors = false; LundunWardrobe.ExtraSpot = null; } }

    void Start()
    {
        ui = new LundunWalkIn(this, "Towers", 63);
        TextAsset ta = Resources.Load<TextAsset>("LundunTowers");
        if (ta == null) { Debug.Log("[Towers] no LundunTowers.json yet (run Lundun → 21)"); return; }
        RecFile f = null;
        try { f = JsonUtility.FromJson<RecFile>(ta.text); } catch (Exception e) { Debug.LogException(e); }
        if (f == null || f.towers == null) return;
        int i = 0;
        foreach (Rec r in f.towers)
        {
            Tower t = new Tower { r = r, name = Names[i % Names.Length] };
            t.right = new Vector3(r.rx, 0f, r.rz).normalized; t.fwd = new Vector3(r.nx, 0f, r.nz).normalized;
            Vector3 d = LundunPlaces.Ground(new Vector3(r.doorX, 0f, r.doorZ));
            t.door = d; t.ground = d.y;
            t.c = new Vector3(r.cx, t.ground, r.cz);
            towers.Add(t);
            i++;
        }
        // James's: the tallest in Knightsbury with balconies on the front
        foreach (Tower t in towers)
            if (t.r.district == "D_KNIGHT" && t.r.balconies && (home == null || t.r.floors > home.r.floors)) home = t;
        if (home == null) foreach (Tower t in towers) if (t.r.balconies && (home == null || t.r.floors > home.r.floors)) home = t;
        if (home != null)
        {
            int k = towers.IndexOf(home);
            string tmp = home.name; home.name = Names[0]; towers[0].name = k == 0 ? Names[0] : tmp;
            home.home = true;
        }
        Debug.Log("[Towers] " + towers.Count + " towers" + (home != null ? ", James's flat in " + home.name : ""));
    }

    // ------------------------------------------------------------------ every frame
    void Update()
    {
        if (busy || ui == null) return;
        if (where != Where.Out && Lost()) { Eject(); return; }
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 0.2f;
        if (ui.MenuOpen) { if (!LundunWalkIn.CanUse()) ui.HideMenu(); return; }
        if (!LundunWalkIn.CanUse()) { ui.NoPrompt(); return; }
        Vector3 j = PlayerHealth.Instance.Body.position;
        switch (where)
        {
            case Where.Out: PromptOutside(j); break;
            case Where.Lobby: PromptLobby(j); break;
            case Where.Flat: PromptFlat(j); break;
            case Where.Balcony:
                if (Flat(j, Balcony()) < 2.4f) ui.Prompt("GO IN", "back inside", LundunWalkIn.Blue, () => StartCoroutine(Go(Where.Flat, at, true)));
                else ui.NoPrompt();
                break;
            case Where.Roof:
                if (roofHut != null && Flat(j, roofHut.transform.position + roofHut.transform.forward * 1.6f) < 2f) ui.Prompt("LIFT", at.name, LundunWalkIn.Blue, LiftMenu);
                else ui.NoPrompt();
                break;
        }
    }

    void PromptOutside(Vector3 j)
    {
        foreach (Tower t in towers)
        {
            Vector3 d = t.door + t.fwd * 0.6f - j; d.y = 0f;
            if (d.sqrMagnitude > 1.8f * 1.8f || Mathf.Abs(t.door.y - j.y) > 2.5f) continue;
            string why = LundunWalkIn.Blocked();
            if (why != null) { ui.Prompt("CLOSED", t.name + " · " + why, LundunWalkIn.Grey, () => LundunHaptics.Light()); return; }
            Tower tt = t;
            ui.Prompt("GO IN", t.name + (t.home && Owned() ? " · home" : ""), LundunWalkIn.Red, () => StartCoroutine(Go(Where.Lobby, tt, false)));
            return;
        }
        ui.NoPrompt();
    }

    void PromptLobby(Vector3 j)
    {
        Vector3 l = Quaternion.Inverse(LobbyRot) * (j - lobbyO);
        if (l.z < -3.6f && Mathf.Abs(l.x) < 1.4f) { ui.Prompt("LEAVE", at.name, LundunWalkIn.Blue, () => StartCoroutine(Go(Where.Out, at, false))); return; }
        if (l.z > 2.9f && Mathf.Abs(l.x) < 2.6f) { ui.Prompt("LIFT", at.name, LundunWalkIn.Blue, LiftMenu); return; }
        ui.NoPrompt();
    }

    void PromptFlat(Vector3 j)
    {
        Vector3 u = ToFlat(j);                                       // x = across from the inner wall, z = from the back wall
        float W = Mathf.Abs(xOut - xIn);
        LundunWardrobe.ExtraSpot = FromFlat(W - 3.4f, 0f, 2.8f);
        if (Near(u, 1.3f, 0.7f, 1.4f)) { ui.Prompt("LIFT", "your front door", LundunWalkIn.Blue, LiftMenu); return; }
        if (Near(u, doorU, 7.3f, 1.4f)) { ui.Prompt("BALCONY", "step outside", LundunWalkIn.Green, () => StartCoroutine(Go(Where.Balcony, at, true))); return; }
        if (Near(u, W - 2.1f, 2.7f, 1.6f))
        {
            float h = LundunClock.Instance != null ? LundunClock.Instance.Hour : 12f;
            bool day = h >= 6f && h < 19f;
            ui.Prompt("SLEEP", (day ? "till the evening" : "till the morning") + " · saves", LundunWalkIn.Gold, () => StartCoroutine(Sleep(day ? 21f : 7f)));
            return;
        }
        if (Near(u, 3.6f, 5.7f, 1.7f)) { ui.Prompt("WATCH", "the Lundun Feed", LundunWalkIn.Red, Watch); return; }
        ui.NoPrompt();
    }

    static bool Near(Vector3 u, float x, float z, float r) { return (new Vector2(u.x - x, u.z - z)).sqrMagnitude < r * r; }

    // ------------------------------------------------------------------ the lift
    void LiftMenu()
    {
        if (at == null) return;
        List<LundunWalkIn.Choice> c = new List<LundunWalkIn.Choice>();
        if (at.home)
        {
            string floor = Ordinal(flatFloorFor(at) + 1) + " floor";
            if (where != Where.Flat)
            {
                if (Owned()) c.Add(new LundunWalkIn.Choice { title = "YOUR FLAT", sub = floor, colour = LundunWalkIn.Gold, pick = () => StartCoroutine(Go(Where.Flat, at, false)) });
                else if (Unlocked())
                {
                    bool can = LundunWallet.CanAfford(FlatPrice);
                    c.Add(new LundunWalkIn.Choice { title = "BUY THE FLAT", sub = LundunWallet.Format(FlatPrice) + " · " + floor + (can ? "" : " · you've " + LundunWallet.Format(LundunWallet.Cash)), colour = LundunWalkIn.Gold, off = !can, pick = Buy });
                }
                else c.Add(new LundunWalkIn.Choice { title = "THE FLAT", sub = "on the market after \"Open For Business\"", colour = LundunWalkIn.Grey, off = true });
            }
        }
        if (where != Where.Lobby) c.Add(new LundunWalkIn.Choice { title = "LOBBY", sub = "ground floor", colour = LundunWalkIn.Blue, pick = () => StartCoroutine(Go(Where.Lobby, at, false)) });
        if (where != Where.Roof) c.Add(new LundunWalkIn.Choice { title = "ROOF", sub = Mathf.RoundToInt(at.r.roof) + " m up", colour = LundunWalkIn.Red, pick = () => StartCoroutine(Go(Where.Roof, at, false)) });
        c.Add(new LundunWalkIn.Choice { title = "STREET", sub = "out the front", colour = LundunWalkIn.Blue, pick = () => StartCoroutine(Go(Where.Out, at, false)) });
        c.Add(new LundunWalkIn.Choice { title = "CLOSE", colour = LundunWalkIn.Grey, pick = () => { } });
        ui.ShowMenu(at.name, c);
    }

    static string Ordinal(int n)
    {
        int t = n % 100;
        string s = (t >= 11 && t <= 13) ? "th" : (n % 10) == 1 ? "st" : (n % 10) == 2 ? "nd" : (n % 10) == 3 ? "rd" : "th";
        return n + s;
    }

    static bool Owned()
    {
        if (!LundunGame.IsStory) return true;
        return LundunStory.Data.flags.Contains(OwnedFlag);
    }

    static bool Unlocked() { return LundunGame.IsStory && LundunStory.Data.flags.Contains(UnlockFlag); }

    void Buy()
    {
        if (!LundunWallet.CanAfford(FlatPrice)) { LundunHaptics.Light(); return; }
        LundunWallet.Pay(FlatPrice, "The flat");
        LundunStory.Data.flags.Add(OwnedFlag);
        LundunStory.MarkDirty();
        LundunStory.Write();
        LundunHaptics.Medium();
        LundunWalkIn.Toast("THE FLAT IS YOURS\n" + at.name + ", " + Ordinal(flatFloorFor(at) + 1) + " floor");
        StartCoroutine(Go(Where.Flat, at, false));
    }

    // ------------------------------------------------------------------ the flat's other things
    IEnumerator Sleep(float until)
    {
        busy = true; ui.NoPrompt();
        yield return ui.Fade(1f);
        LundunClock clock = LundunClock.Instance;
        if (clock != null) clock.SetHour(until);
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph != null) ph.Heal();
        if (clock != null) clock.Save(); else LundunSave.Save();
        if (LundunGame.IsStory) LundunStory.Write();
        yield return new WaitForSecondsRealtime(0.8f);
        yield return ui.Fade(0f);
        LundunWalkIn.Toast((until < 12f ? "Morning." : "Evening.") + " Slept till " + Mathf.RoundToInt(until) + ":00 · saved");
        busy = false;
    }

    void Watch()
    {
        LundunHaptics.Light();
        if (LundunSettings.Instance != null) LundunSettings.Instance.OpenFeed();
    }

    // ------------------------------------------------------------------ moving between places
    IEnumerator Go(Where to, Tower t, bool quick)
    {
        busy = true; ui.NoPrompt(); ui.HideMenu();
        yield return ui.Fade(1f);
        Where from = where;
        at = t;
        // tidy what we're leaving
        if (from == Where.Lobby && to != Where.Lobby) { ClearPeople(); if (lobby != null) lobby.SetActive(false); }
        if ((from == Where.Flat || from == Where.Balcony) && to != Where.Flat && to != Where.Balcony) { if (flat != null) Destroy(flat); flat = null; LundunWardrobe.ExtraSpot = null; }
        if (from == Where.Roof && to != Where.Roof && roofHut != null) { Destroy(roofHut); roofHut = null; }
        switch (to)
        {
            case Where.Out:
                LundunWalkIn.Place(t.door + t.fwd * 1.8f, Quaternion.LookRotation(t.fwd));
                break;
            case Where.Lobby:
                OpenLobby(t);
                LundunWalkIn.Place(lobbyO + LobbyRot * new Vector3(0f, 0.1f, -3f), LobbyRot);
                if (from == Where.Out) LundunWalkIn.Toast(t.home && Owned() ? "Welcome home." : "Welcome to " + Title(t.name) + ".");
                break;
            case Where.Flat:
                if (flat == null) BuildFlat(t);
                if (from == Where.Balcony) LundunWalkIn.Place(FromFlat(doorU, 0.05f, 6.9f), Quaternion.LookRotation(-t.fwd));
                else LundunWalkIn.Place(FromFlat(1.3f, 0.05f, 1.3f), Quaternion.LookRotation(t.fwd));
                break;
            case Where.Balcony:
                LundunWalkIn.Place(Balcony() + Vector3.up * 0.05f, Quaternion.LookRotation(t.fwd));
                break;
            case Where.Roof:
                OpenRoof(t);
                break;
        }
        where = to;
        Indoors = to == Where.Lobby || to == Where.Flat;
        yield return new WaitForSecondsRealtime(quick ? 0.1f : 0.3f);
        yield return ui.Fade(0f);
        busy = false;
        nextCheck = Time.time + 0.4f;
    }

    static string Title(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        string[] w = s.ToLowerInvariant().Split(' ');
        for (int i = 0; i < w.Length; i++) if (w[i].Length > 0) w[i] = char.ToUpperInvariant(w[i][0]) + w[i].Substring(1);
        return string.Join(" ", w);
    }

    /// Taken out some other way (wasted, busted, a mission's teleport): forget where we were.
    bool Lost()
    {
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph == null || ph.Body == null) return false;
        Vector3 j = ph.Body.position, anchor;
        switch (where)
        {
            case Where.Lobby: anchor = lobbyO; break;
            case Where.Flat: anchor = FromFlat(Mathf.Abs(xOut - xIn) / 2f, 0f, 4f); break;
            case Where.Balcony: anchor = Balcony(); break;
            case Where.Roof: anchor = at.c + Vector3.up * at.r.roof; break;
            default: return false;
        }
        return (j - anchor).magnitude > (where == Where.Roof ? 60f : 25f);     // (off the roof: falling, not lost, for a bit)
    }

    public void Eject()
    {
        ClearPeople();
        if (lobby != null) lobby.SetActive(false);
        if (flat != null) Destroy(flat); flat = null;
        if (roofHut != null) Destroy(roofHut); roofHut = null;
        where = Where.Out; Indoors = false; LundunWardrobe.ExtraSpot = null;
        ui.NoPrompt(); ui.HideMenu();
    }

    void ClearPeople() { foreach (GameObject g in people) if (g != null) Destroy(g); people.Clear(); }

    static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    // ------------------------------------------------------------------ the lobby (one room, high above the tower you went into)
    Quaternion LobbyRot { get { return at != null ? Quaternion.LookRotation(-at.fwd, Vector3.up) : Quaternion.identity; } }

    void OpenLobby(Tower t)
    {
        if (lobby == null) BuildLobby();
        lobbyO = new Vector3(t.door.x, LobbyY, t.door.z);
        lobby.transform.SetPositionAndRotation(lobbyO, LobbyRot);
        lobby.SetActive(true);
        Physics.SyncTransforms();
        ClearPeople();
        LundunWalkIn.Person(lobbyO + LobbyRot * new Vector3(-3.6f, 0f, 1.1f), (LobbyRot * Quaternion.Euler(0f, 90f, 0f)).eulerAngles.y, people);   // the concierge
        if (UnityEngine.Random.value < 0.6f)
            LundunWalkIn.Person(lobbyO + LobbyRot * new Vector3(3.4f, 0f, -0.6f), (LobbyRot * Quaternion.Euler(0f, -70f, 0f)).eulerAngles.y, people);
    }

    void BuildLobby()
    {
        lobby = new GameObject("TowerLobby");
        lobby.transform.SetParent(transform, false);
        LundunMeshKit k = new LundunMeshKit(10);
        const float X = 5.5f, Z = 4.5f, Y = 3.8f;
        k.Box(0, new Vector3(0, -0.1f, 0), new Vector3(2 * X, 0.2f, 2 * Z));                     // stone floor
        k.Box(9, new Vector3(0, 0.005f, -0.5f), new Vector3(4.5f, 0.01f, 3.2f));                // rug
        k.Box(1, new Vector3(0, Y + 0.1f, 0), new Vector3(2 * X, 0.2f, 2 * Z));                  // ceiling
        k.Box(1, new Vector3(0, Y / 2, Z + 0.1f), new Vector3(2 * X, Y, 0.2f));
        k.Box(2, new Vector3(-X - 0.1f, Y / 2, 0), new Vector3(0.2f, Y, 2 * Z));                 // timber wall behind the desk
        k.Box(1, new Vector3(X + 0.1f, Y / 2, 0), new Vector3(0.2f, Y, 2 * Z));
        k.Box(1, new Vector3(0, Y / 2, -Z - 0.1f), new Vector3(2 * X, Y, 0.2f));
        // the glass front you came in through, the door
        k.Box(6, new Vector3(0, 1.9f, -Z + 0.02f), new Vector3(2 * X - 0.4f, 3.4f, 0.04f));
        k.Box(3, new Vector3(0, 1.2f, -Z + 0.05f), new Vector3(1.6f, 2.4f, 0.04f));
        // two lifts: steel doors, a lit floor number
        foreach (float x in new[] { -1.4f, 1.4f })
        {
            k.Box(4, new Vector3(x, 1.15f, Z - 0.02f), new Vector3(1.1f, 2.3f, 0.06f));
            k.Box(3, new Vector3(x, 1.15f, Z - 0.04f), new Vector3(0.02f, 2.3f, 0.04f));
            k.Box(7, new Vector3(x, 2.55f, Z - 0.04f), new Vector3(0.4f, 0.14f, 0.03f));
            k.Box(4, new Vector3(x + 0.75f, 1.2f, Z - 0.04f), new Vector3(0.08f, 0.18f, 0.03f));
        }
        // the concierge desk, its top; a sofa, a low table, plants, letterboxes
        k.Box(2, new Vector3(-3.2f, 0.55f, 1.0f), new Vector3(0.8f, 1.1f, 3.0f));
        k.Box(0, new Vector3(-3.2f, 1.12f, 1.0f), new Vector3(0.95f, 0.05f, 3.1f));
        k.Box(8, new Vector3(2.4f, 0.25f, -1.2f), new Vector3(2.6f, 0.5f, 0.9f));
        k.Box(8, new Vector3(2.4f, 0.65f, -1.6f), new Vector3(2.6f, 0.5f, 0.2f));
        k.Box(2, new Vector3(2.4f, 0.22f, -0.1f), new Vector3(1.2f, 0.44f, 0.6f));
        foreach (Vector3 p in new[] { new Vector3(-4.6f, 0, -3.7f), new Vector3(4.6f, 0, -3.7f), new Vector3(4.6f, 0, 3.6f) })
        {
            k.Cyl(3, p + new Vector3(0, 0.3f, 0), 0.32f, 0.6f);
            k.Cyl(5, p + new Vector3(0, 1.1f, 0), 0.5f, 1.1f, Quaternion.identity, 8);
        }
        for (int r = 0; r < 4; r++) for (int c2 = 0; c2 < 8; c2++)
            k.Box(4, new Vector3(X - 0.04f, 1.0f + r * 0.32f, -2.4f + c2 * 0.42f), new Vector3(0.03f, 0.26f, 0.36f));
        for (int i = 0; i < 3; i++) k.Box(7, new Vector3(-2.5f + i * 2.5f, Y - 0.03f, 0), new Vector3(1.6f, 0.04f, 0.5f));   // light panels
        Finish(lobby, k, "TowerLobby", new[]
        {
            LundunMeshKit.Mat("LobbyStone", new Color(0.82f, 0.8f, 0.76f), 0.6f, Color.black),
            LundunMeshKit.Mat("LobbyWall", new Color(0.88f, 0.86f, 0.82f), 0.15f, Color.black),
            LundunMeshKit.Mat("LobbyTimber", new Color(0.42f, 0.28f, 0.17f), 0.45f, Color.black),
            LundunMeshKit.Mat("LobbyDark", new Color(0.12f, 0.12f, 0.13f), 0.5f, Color.black),
            LundunMeshKit.Mat("LobbySteel", new Color(0.62f, 0.64f, 0.66f), 0.8f, Color.black),
            LundunMeshKit.Mat("LobbyPlant", new Color(0.18f, 0.38f, 0.16f), 0.2f, Color.black),
            LundunMeshKit.Mat("LobbyGlassIn", new Color(0.3f, 0.36f, 0.4f), 0.9f, new Color(0.25f, 0.3f, 0.34f)),
            LundunMeshKit.Mat("LobbyLight", Color.white, 0.2f, new Color(1f, 0.92f, 0.8f) * 2.4f),
            LundunMeshKit.Mat("LobbySofa", new Color(0.24f, 0.3f, 0.34f), 0.2f, Color.black),
            LundunMeshKit.Mat("LobbyRug", new Color(0.55f, 0.5f, 0.42f), 0.05f, Color.black),
        });
        LundunWalkIn.Words(lobby.transform, "CONCIERGE", new Vector3(-2.79f, 0.75f, 1.0f), -90f, new Vector2(2.4f, 0.4f), 2.4f, new Color(0.85f, 0.75f, 0.5f));
        Solid(lobby, 0, -0.1f, 0, 2 * X, 0.2f, 2 * Z); Solid(lobby, 0, Y + 0.1f, 0, 2 * X, 0.2f, 2 * Z);
        Solid(lobby, 0, Y / 2, Z + 0.1f, 2 * X, Y, 0.2f); Solid(lobby, 0, Y / 2, -Z - 0.1f, 2 * X, Y, 0.2f);
        Solid(lobby, X + 0.1f, Y / 2, 0, 0.2f, Y, 2 * Z); Solid(lobby, -X - 0.1f, Y / 2, 0, 0.2f, Y, 2 * Z);
        Solid(lobby, -3.2f, 0.55f, 1.0f, 0.95f, 1.1f, 3.1f); Solid(lobby, 2.4f, 0.4f, -1.2f, 2.6f, 0.8f, 1.0f);
        LundunWalkIn.Lamp(lobby.transform, new Vector3(-1.5f, Y - 0.6f, 0f), 9f, 1.8f, new Color(1f, 0.88f, 0.72f));
        LundunWalkIn.Lamp(lobby.transform, new Vector3(2f, Y - 0.6f, 1.5f), 8f, 1.4f, new Color(1f, 0.88f, 0.72f));
        lobby.SetActive(false);
    }

    void Finish(GameObject room, LundunMeshKit k, string name, Material[] mats)
    {
        GameObject body = new GameObject("Room");
        body.transform.SetParent(room.transform, false);
        body.AddComponent<MeshFilter>().sharedMesh = k.Build(name);
        body.AddComponent<MeshRenderer>().sharedMaterials = mats;
        foreach (Transform t in room.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
    }

    static void Solid(GameObject room, float x, float y, float z, float sx, float sy, float sz) { LundunWalkIn.Solid(room, new Vector3(x, y, z), new Vector3(sx, sy, sz)); }

    // ------------------------------------------------------------------ the roof
    void OpenRoof(Tower t)
    {
        float top = t.ground + t.r.roof;
        // the roof's real height (the tower's lid), from above
        Vector3 probe = t.c + Vector3.up * (top + 8f);
        if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore)) top = hit.point.y;
        // a lift housing near one corner, its door facing the middle
        Vector3 corner = t.c + t.right * (t.r.tw * 0.5f - 2.2f) - t.fwd * (t.r.td * 0.5f - 2.2f);
        Vector3 toMid = t.c - corner; toMid.y = 0f;
        roofHut = new GameObject("RoofLift");
        roofHut.transform.SetPositionAndRotation(new Vector3(corner.x, top, corner.z), Quaternion.LookRotation(toMid.normalized));
        LundunMeshKit k = new LundunMeshKit(3);
        k.Box(0, new Vector3(0, 1.35f, -0.2f), new Vector3(2.4f, 2.7f, 2.0f));
        k.Box(1, new Vector3(0, 1.1f, 0.82f), new Vector3(1.0f, 2.2f, 0.04f));
        k.Box(2, new Vector3(0, 2.4f, 0.83f), new Vector3(0.6f, 0.12f, 0.03f));
        Finish(roofHut, k, "RoofLift", new[]
        {
            LundunMeshKit.Mat("RoofHut", new Color(0.55f, 0.56f, 0.57f), 0.2f, Color.black),
            LundunMeshKit.Mat("RoofDoor", new Color(0.62f, 0.64f, 0.66f), 0.8f, Color.black),
            LundunMeshKit.Mat("RoofSign", new Color(0.2f, 0.9f, 0.4f), 0.4f, new Color(0.2f, 1f, 0.4f) * 1.5f),
        });
        Solid(roofHut, 0, 1.35f, -0.2f, 2.4f, 2.7f, 2.0f);
        LundunWalkIn.Place(roofHut.transform.position + roofHut.transform.forward * 1.8f + Vector3.up * 0.1f, roofHut.transform.rotation);
        LundunWalkIn.Toast(Title(t.name) + " · " + Mathf.RoundToInt(top - t.ground) + " m up");
    }

    // ------------------------------------------------------------------ the flat (built at its real height, inside the tower)
    int flatFloorFor(Tower t) { return Mathf.Clamp(t.r.floors - 5, 1, Mathf.Max(1, t.r.floors - 1)); }

    /// The flat's frame: x across (from the inner wall, 0, to the outer glass, W), z from the back wall (0) to the front
    /// glass (8), y up from its floor.
    Vector3 FromFlat(float u, float y, float v)
    {
        if (at == null) return Vector3.zero;
        float x = xIn + side * u, z = zBack + v;
        return at.c + at.right * x + at.fwd * z + Vector3.up * (flatY + y);
    }

    Vector3 ToFlat(Vector3 w)
    {
        Vector3 d = w - at.c;
        float x = Vector3.Dot(d, at.right), z = Vector3.Dot(d, at.fwd);
        return new Vector3((x - xIn) * side, d.y - flatY, z - zBack);
    }

    /// The tower's own glass balcony in front of the living room (its slab, the middle of it).
    Vector3 Balcony()
    {
        if (at == null) return Vector3.zero;
        return at.c + at.right * bx + at.fwd * (at.r.td * 0.5f + 0.75f) + Vector3.up * flatY;
    }

    void BuildFlat(Tower t)
    {
        at = t;
        flatFloor = flatFloorFor(t);
        Rec r = t.r;
        // the floor: the tower's balcony slab on that storey (exact, hills and all), or worked out from the record
        bx = r.stackS;
        float guess = t.ground + r.baseTop + flatFloor * r.fh;
        Vector3 slab = t.c + t.right * bx + t.fwd * (r.td * 0.5f + 0.75f);
        flatY = guess - t.ground;
        if (Physics.Raycast(new Vector3(slab.x, guess + 1.6f, slab.z), Vector3.down, out RaycastHit hit, 3.5f, ~0, QueryTriggerInteraction.Ignore))
            flatY = hit.point.y - t.ground;
        // from the balcony's stack to the tower's outer edge, the front glass 0.3 m inside the facade
        side = Mathf.Sign(bx == 0f ? 1f : bx);
        xIn = bx - side * 5.2f;
        xOut = side * (r.tw * 0.5f - 0.35f);
        zFront = r.td * 0.5f - 0.3f;
        zBack = zFront - 8f;
        float W = Mathf.Abs(xOut - xIn);
        doorU = Mathf.Abs(bx - xIn);

        flat = new GameObject("JamesFlat");
        flat.transform.SetPositionAndRotation(FromFlat(0f, 0f, 0f), Quaternion.LookRotation(t.fwd, Vector3.up));
        // the flat's own frame: local x = across (towards the outer glass), z = towards the front
        float sx = Mathf.Sign(Vector3.Dot(t.right * side, flat.transform.right));
        Func<float, float, float, Vector3> L = (u, y, v) => new Vector3(u * sx, y, v);
        Func<float, float, float, Vector3> S = (a, b, c) => new Vector3(a, b, c);
        LundunMeshKit k = new LundunMeshKit(14);
        const float H = 2.85f, Dp = 8f;
        float BedU = W - 2.1f, PartU = W - 4.2f;
        // floor, ceiling, recessed lights
        k.Box(0, L(W / 2, -0.06f, Dp / 2), S(W, 0.12f, Dp));
        k.Box(1, L(W / 2, H + 0.06f, Dp / 2), S(W, 0.12f, Dp));
        foreach (Vector3 lp in new[] { L(2.2f, H - 0.01f, 5.5f), L(3.6f, H - 0.01f, 2.0f), L(BedU, H - 0.01f, 2.0f), L(5.5f, H - 0.01f, 5.5f) })
            k.Box(9, lp, S(0.5f, 0.02f, 0.5f));
        // walls: inner and back (white), the bedroom's partitions; glass at the front and the outer side
        k.Box(1, L(-0.06f, H / 2, Dp / 2), S(0.12f, H, Dp));
        k.Box(1, L(W / 2, H / 2, -0.06f), S(W, H, 0.12f));
        k.Box(1, L(PartU, H / 2, 2.0f), S(0.1f, H, 4.0f));
        k.Box(1, L((PartU + 1.2f + W) / 2f, H / 2, 4.0f), S(W - PartU - 1.2f, H, 0.1f));
        for (float u = 0f; u <= W + 0.01f; u += Mathf.Max(1.2f, W / Mathf.Round(W / 1.6f)))
            k.Box(3, L(u, H / 2, Dp - 0.02f), S(0.06f, H, 0.08f));                               // mullions, front
        for (float v = 0f; v <= Dp + 0.01f; v += 1.6f) k.Box(3, L(W - 0.02f, H / 2, v), S(0.08f, H, 0.06f));   // and the corner side
        k.Box(3, L(doorU, 2.2f, Dp - 0.02f), S(1.1f, 0.06f, 0.1f));                                 // the balcony door's head
        // the front door (the lift lobby's beyond it)
        k.Box(2, L(1.3f, 1.05f, 0.02f), S(1.0f, 2.1f, 0.06f));
        k.Box(3, L(1.68f, 1.0f, 0.07f), S(0.04f, 0.18f, 0.04f));
        // kitchen: a tall unit by the door, a run of units on the back wall up to the bedroom, an island, stools
        float k0 = 2.6f, k1 = Mathf.Max(k0 + 1.4f, PartU - 0.25f), kc = (k0 + k1) / 2f, kw = k1 - k0;
        float iw = Mathf.Min(2.5f, kw - 0.2f);
        k.Box(4, L(2.2f, 1.1f, 0.33f), S(0.7f, 2.2f, 0.66f));
        k.Box(4, L(kc, 0.45f, 0.32f), S(kw, 0.9f, 0.64f));
        k.Box(5, L(kc, 0.93f, 0.33f), S(kw + 0.05f, 0.05f, 0.67f));
        k.Box(4, L(kc, 1.85f, 0.18f), S(kw, 0.7f, 0.36f));
        k.Box(3, L(k0 + 0.6f, 0.97f, 0.35f), S(0.5f, 0.03f, 0.4f));                              // hob
        k.Box(4, L(kc, 0.45f, 2.25f), S(iw, 0.9f, 0.9f));
        k.Box(5, L(kc, 0.93f, 2.25f), S(iw + 0.1f, 0.05f, 1.0f));
        foreach (float du in new[] { -0.8f, 0f, 0.8f }) if (Mathf.Abs(du) < iw / 2f) { float u = kc + du; k.Cyl(3, L(u, 0.36f, 2.95f), 0.17f, 0.06f); k.Cyl(3, L(u, 0.18f, 2.95f), 0.03f, 0.36f); }
        // living: the TV on the inner wall, a sofa facing it, a low table, a rug, a floor lamp, a plant by the glass
        k.Box(6, L(0.04f, 1.35f, 5.7f), S(0.04f, 0.8f, 1.4f));
        k.Box(4, L(0.25f, 0.25f, 5.7f), S(0.5f, 0.5f, 2.0f));
        k.Box(7, L(3.6f, 0.22f, 5.7f), S(0.95f, 0.44f, 2.6f));
        k.Box(7, L(4.0f, 0.6f, 5.7f), S(0.2f, 0.45f, 2.6f));
        k.Box(7, L(3.6f, 0.38f, 4.35f), S(0.95f, 0.2f, 0.2f));
        k.Box(7, L(3.6f, 0.38f, 7.05f), S(0.95f, 0.2f, 0.2f));
        k.Box(5, L(2.0f, 0.38f, 5.7f), S(0.8f, 0.05f, 1.3f));
        k.Box(4, L(2.0f, 0.18f, 5.7f), S(0.7f, 0.36f, 1.2f));
        k.Box(8, L(2.4f, 0.006f, 5.7f), S(3.0f, 0.012f, 3.2f));
        k.Cyl(3, L(4.6f, 0.8f, 7.3f), 0.02f, 1.6f); k.Cyl(9, L(4.6f, 1.6f, 7.3f), 0.18f, 0.3f);
        k.Cyl(4, L(0.5f, 0.25f, 7.5f), 0.25f, 0.5f); k.Cyl(10, L(0.5f, 0.95f, 7.5f), 0.4f, 0.9f, Quaternion.identity, 8);
        // bedroom: the bed against the back wall, bedside tables and lamps, the wardrobe on the partition
        k.Box(4, L(BedU, 0.2f, 1.15f), S(1.7f, 0.4f, 2.2f));
        k.Box(11, L(BedU, 0.48f, 1.2f), S(1.6f, 0.16f, 2.05f));
        k.Box(12, L(BedU, 0.52f, 1.75f), S(1.62f, 0.12f, 1.1f));
        k.Box(13, L(BedU, 0.65f, 0.35f), S(1.3f, 0.18f, 0.35f));
        k.Box(4, L(BedU, 0.75f, 0.06f), S(1.8f, 1.1f, 0.08f));
        foreach (float du in new[] { -1.25f, 1.25f }) { k.Box(4, L(BedU + du, 0.25f, 0.3f), S(0.45f, 0.5f, 0.4f)); k.Cyl(9, L(BedU + du, 0.65f, 0.3f), 0.1f, 0.25f); }
        k.Box(2, L(PartU + 0.33f, 1.1f, 2.8f), S(0.6f, 2.2f, 1.6f));
        k.Box(3, L(PartU + 0.64f, 1.1f, 2.8f), S(0.02f, 2.15f, 0.02f));
        Mesh mesh = k.Build("JamesFlat");
        GameObject body = new GameObject("Room");
        body.transform.SetParent(flat.transform, false);
        body.AddComponent<MeshFilter>().sharedMesh = mesh;
        body.AddComponent<MeshRenderer>().sharedMaterials = new[]
        {
            LundunMeshKit.Mat("FlatOak", new Color(0.62f, 0.48f, 0.33f), 0.45f, Color.black),
            LundunMeshKit.Mat("FlatWall", new Color(0.93f, 0.92f, 0.9f), 0.1f, Color.black),
            LundunMeshKit.Mat("FlatDoor", new Color(0.25f, 0.25f, 0.27f), 0.35f, Color.black),
            LundunMeshKit.Mat("FlatFrame", new Color(0.16f, 0.16f, 0.17f), 0.5f, Color.black),
            LundunMeshKit.Mat("FlatUnits", new Color(0.86f, 0.86f, 0.84f), 0.55f, Color.black),
            LundunMeshKit.Mat("FlatWorktop", new Color(0.2f, 0.2f, 0.21f), 0.7f, Color.black),
            LundunMeshKit.Mat("FlatTV", new Color(0.03f, 0.04f, 0.06f), 0.9f, new Color(0.1f, 0.18f, 0.35f) * 0.8f),
            LundunMeshKit.Mat("FlatSofa", new Color(0.32f, 0.35f, 0.38f), 0.15f, Color.black),
            LundunMeshKit.Mat("FlatRug", new Color(0.72f, 0.66f, 0.56f), 0.05f, Color.black),
            LundunMeshKit.Mat("FlatLight", Color.white, 0.2f, new Color(1f, 0.9f, 0.75f) * 2.2f),
            LundunMeshKit.Mat("FlatPlant", new Color(0.18f, 0.4f, 0.16f), 0.2f, Color.black),
            LundunMeshKit.Mat("FlatSheets", new Color(0.9f, 0.9f, 0.88f), 0.1f, Color.black),
            LundunMeshKit.Mat("FlatDuvet", new Color(0.2f, 0.26f, 0.36f), 0.1f, Color.black),
            LundunMeshKit.Mat("FlatPillow", new Color(0.95f, 0.95f, 0.94f), 0.1f, Color.black),
        };
        // the glass: the front and the corner side, floor to ceiling (see-through)
        Pane(flat.transform, L(W / 2, H / 2, Dp), S(W, H, 0.02f));
        Pane(flat.transform, L(W, H / 2, Dp / 2), S(0.02f, H, Dp));
        // solid: floor, ceiling, walls, the glass, furniture
        BoxL(L(W / 2, -0.06f, Dp / 2), S(W, 0.12f, Dp)); BoxL(L(W / 2, H + 0.06f, Dp / 2), S(W, 0.12f, Dp));
        BoxL(L(-0.06f, H / 2, Dp / 2), S(0.12f, H, Dp)); BoxL(L(W / 2, H / 2, -0.06f), S(W, H, 0.12f));
        BoxL(L(W / 2, H / 2, Dp + 0.05f), S(W, H, 0.1f)); BoxL(L(W + 0.05f, H / 2, Dp / 2), S(0.1f, H, Dp));
        BoxL(L(PartU, H / 2, 2.0f), S(0.1f, H, 4.0f)); BoxL(L((PartU + 1.2f + W) / 2f, H / 2, 4.0f), S(W - PartU - 1.2f, H, 0.1f));
        BoxL(L(kc, 0.45f, 0.33f), S(kw, 0.9f, 0.66f)); BoxL(L(2.2f, 1.1f, 0.33f), S(0.7f, 2.2f, 0.66f)); BoxL(L(kc, 0.45f, 2.25f), S(iw + 0.1f, 0.9f, 1.0f));
        BoxL(L(3.7f, 0.35f, 5.7f), S(1.0f, 0.7f, 2.7f)); BoxL(L(2.0f, 0.2f, 5.7f), S(0.8f, 0.4f, 1.3f));
        BoxL(L(BedU, 0.3f, 1.15f), S(1.7f, 0.6f, 2.2f)); BoxL(L(PartU + 0.33f, 1.1f, 2.8f), S(0.6f, 2.2f, 1.6f));
        LundunWalkIn.Lamp(flat.transform, L(2.5f, H - 0.5f, 5.0f), 8f, 1.5f, new Color(1f, 0.88f, 0.72f));
        LundunWalkIn.Lamp(flat.transform, L(BedU, H - 0.5f, 2.0f), 6f, 1.1f, new Color(1f, 0.85f, 0.68f));
        LundunWalkIn.Lamp(flat.transform, L(kc, H - 0.5f, 1.6f), 6f, 1.1f, new Color(1f, 0.92f, 0.82f));
        foreach (Transform tr in flat.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = gameObject.layer;
        Physics.SyncTransforms();
    }

    void BoxL(Vector3 c, Vector3 s) { LundunWalkIn.Solid(flat, c, s); }

    static void Pane(Transform parent, Vector3 c, Vector3 s)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(g.GetComponent<Collider>());
        g.name = "Glass";
        g.transform.SetParent(parent, false);
        g.transform.localPosition = c; g.transform.localScale = s;
        MeshRenderer mr = g.GetComponent<MeshRenderer>();
        mr.sharedMaterial = LundunWalkIn.Glass();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
