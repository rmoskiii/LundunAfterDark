using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// G8.8a Pass 2: walk-in rooms besides the pubs and the towers (both modes): the off-licences and FADEZ BARBERS.
/// Like the pubs: GO IN at the door fades to the room (made once, placed high above that shop so the map still shows
/// where you are); LEAVE at the door brings you back. Not on a story mission or with the police after you.
public static class LundunWalkInRooms
{
    /// James is in an off-licence or the barber's (the camera comes in closer, no rain).
    public static bool Inside { get; set; }
}

/// G8.8a Pass 2: the off-licences (RYE LANE OFF LICENCE, BELGRAVE WINES, GILMORE FOOD & WINE: their doors are places the
/// dressing records). Inside: shelves, fridges, the counter, the shopkeeper. At the counter:
///   MEAL DEAL £4 (+50 health) · ENERGY DRINK £2 (run 15% faster for 90 s) · CAN OF LAGER £2 (like a pint) ·
///   SCRATCH CARD £2 (1 in 4 wins £5–£500 in Story; just for fun in Free Roam, where there's no money). Free Roam: free.
public class LundunOffLicence : MonoBehaviour
{
    const float RoomY = 345f;
    const long MealPrice = 4, DrinkPrice = 2, LagerPrice = 2, CardPrice = 2;

    readonly List<LundunPlaces.Place> doors = new List<LundunPlaces.Place>();
    LundunPlaces.Place inShop;
    GameObject room;
    readonly List<GameObject> people = new List<GameObject>();
    Vector3 o;
    Quaternion rot;
    LundunWalkIn ui;
    bool busy, inside;
    float nextCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AfterFirstLoad() { SceneManager.sceneLoaded += (s, m) => Ensure(); Ensure(); }
    static void Ensure()
    {
        if (FindAnyObjectByType<VehicleSystem>() == null || FindAnyObjectByType<LundunOffLicence>() != null) return;
        new GameObject("LundunOffLicence").AddComponent<LundunOffLicence>();
    }

    IEnumerator Start()
    {
        ui = new LundunWalkIn(this, "OffLicence", 63);
        yield return null;
        LundunPlaces places = LundunPlaces.Instance;
        if (places != null && places.Places != null)
            foreach (LundunPlaces.Place p in places.Places) if (p != null && p.kind == "offlicence") doors.Add(p);
    }

    void Update()
    {
        if (busy || ui == null) return;
        if (inside)
        {
            PlayerHealth ph0 = PlayerHealth.Instance;
            if (ph0 != null && ph0.Body != null && ph0.Body.position.y < RoomY - 40f) { Eject(); return; }
        }
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 0.2f;
        if (ui.MenuOpen) { if (!LundunWalkIn.CanUse()) ui.HideMenu(); return; }
        if (!LundunWalkIn.CanUse()) { ui.NoPrompt(); return; }
        Vector3 j = PlayerHealth.Instance.Body.position;
        if (inside)
        {
            Vector3 l = Quaternion.Inverse(rot) * (j - o);
            if (l.z < -1.9f && Mathf.Abs(l.x) < 1.2f) ui.Prompt("LEAVE", inShop.name, LundunWalkIn.Blue, () => StartCoroutine(Leave()));
            else if (l.z > 0.4f && l.x > 0.2f) ui.Prompt("COUNTER", "snacks · drinks · scratch cards", LundunWalkIn.Green, Counter);
            else ui.NoPrompt();
            return;
        }
        foreach (LundunPlaces.Place p in doors)
        {
            Vector3 d = p.door - j; d.y = 0f;
            if (d.sqrMagnitude > 1.7f * 1.7f || Mathf.Abs(p.door.y - j.y) > 2.5f) continue;
            string why = LundunWalkIn.Blocked();
            LundunPlaces.Place pp = p;
            if (why != null) ui.Prompt("CLOSED", p.name + " · " + why, LundunWalkIn.Grey, () => LundunHaptics.Light());
            else ui.Prompt("GO IN", p.name, LundunWalkIn.Green, () => StartCoroutine(GoIn(pp)));
            return;
        }
        ui.NoPrompt();
    }

    // ------------------------------------------------------------------ the counter
    void Counter()
    {
        bool story = LundunGame.IsStory;
        List<LundunWalkIn.Choice> c = new List<LundunWalkIn.Choice>
        {
            Item("MEAL DEAL", "a sandwich, crisps, a drink · +50 health", MealPrice, () => { PlayerHealth ph = PlayerHealth.Instance; if (ph != null) ph.HealBy(50f); LundunWalkIn.Toast("Meal deal. Lovely."); }),
            Item("ENERGY DRINK", "run faster for a minute and a half", DrinkPrice, () => { PlayerController.BoostUntil = Time.time + 90f; LundunWalkIn.Toast("Wired. You'll run faster for a bit."); }),
            Item("CAN OF LAGER", "for the road", LagerPrice, () => { LundunDrunk.Drink(); LundunWalkIn.Toast("Cracked one open."); }),
            Item("SCRATCH CARD", story ? "1 in 4 wins up to £500" : "just for fun", CardPrice, Scratch),
            new LundunWalkIn.Choice { title = "CLOSE", colour = LundunWalkIn.Grey, pick = () => { } },
        };
        ui.ShowMenu(inShop != null ? inShop.name : "OFF LICENCE", c);
    }

    LundunWalkIn.Choice Item(string title, string sub, long price, Action got)
    {
        bool story = LundunGame.IsStory;
        bool can = !story || LundunWallet.CanAfford(price);
        return new LundunWalkIn.Choice
        {
            title = title, sub = (story ? "£" + price : "free") + " · " + sub, colour = LundunWalkIn.Green, off = !can,
            pick = () =>
            {
                if (story) { if (!LundunWallet.CanAfford(price)) return; LundunWallet.Pay(price, title.ToLowerInvariant()); }
                LundunHaptics.Light();
                got();
            }
        };
    }

    static void Scratch()
    {
        float r = UnityEngine.Random.value;
        long win = r < 0.75f ? 0 : r < 0.85f ? 5 : r < 0.925f ? 20 : r < 0.975f ? 100 : 500;
        if (win == 0) { LundunWalkIn.Toast("Scratch… scratch… nothing. Typical."); return; }
        if (LundunGame.IsStory) { LundunWallet.Earn(win, "Scratch card"); LundunWalkIn.Toast("WINNER! " + LundunWallet.Format(win)); }
        else LundunWalkIn.Toast("WINNER! £" + win + " (Free Roam: no money, just the feeling)");
        LundunHaptics.Medium();
    }

    // ------------------------------------------------------------------ in and out
    IEnumerator GoIn(LundunPlaces.Place p)
    {
        busy = true; ui.NoPrompt();
        yield return ui.Fade(1f);
        if (room == null) Build();
        inShop = p;
        rot = Quaternion.Euler(0f, p.doorYaw + 180f, 0f);
        o = new Vector3(p.door.x, RoomY, p.door.z);
        room.transform.SetPositionAndRotation(o, rot);
        room.SetActive(true);
        Physics.SyncTransforms();
        foreach (GameObject g in people) if (g != null) Destroy(g);
        people.Clear();
        LundunWalkIn.Person(o + rot * new Vector3(2.2f, 0f, 2.0f), (rot * Quaternion.Euler(0f, 180f, 0f)).eulerAngles.y, people);
        LundunWalkIn.Place(o + rot * new Vector3(0f, 0.1f, -1.6f), rot);
        inside = true; LundunWalkInRooms.Inside = true;
        yield return new WaitForSecondsRealtime(0.25f);
        yield return ui.Fade(0f);
        busy = false;
    }

    IEnumerator Leave()
    {
        busy = true; ui.NoPrompt(); ui.HideMenu();
        yield return ui.Fade(1f);
        LundunPlaces.Place p = inShop;
        Eject();
        if (p != null)
        {
            Vector3 out1 = Quaternion.Euler(0f, p.doorYaw, 0f) * Vector3.forward;
            LundunWalkIn.Place(p.door + out1 * 1.2f, Quaternion.LookRotation(out1));
        }
        yield return new WaitForSecondsRealtime(0.2f);
        yield return ui.Fade(0f);
        busy = false;
    }

    void Eject()
    {
        foreach (GameObject g in people) if (g != null) Destroy(g);
        people.Clear();
        if (room != null) room.SetActive(false);
        inside = false; LundunWalkInRooms.Inside = false;
        ui.NoPrompt(); ui.HideMenu();
    }

    // ------------------------------------------------------------------ the room: 7 × 5 m; the door at −z, the counter at the back right
    void Build()
    {
        room = new GameObject("OffLicenceRoom");
        room.transform.SetParent(transform, false);
        LundunMeshKit k = new LundunMeshKit(12);
        const float X = 3.5f, Z = 2.5f, Y = 3.0f;
        k.Box(0, new Vector3(0, -0.1f, 0), new Vector3(2 * X, 0.2f, 2 * Z));
        k.Box(1, new Vector3(0, Y + 0.1f, 0), new Vector3(2 * X, 0.2f, 2 * Z));
        k.Box(1, new Vector3(0, Y / 2, Z + 0.1f), new Vector3(2 * X, Y, 0.2f));
        k.Box(1, new Vector3(0, Y / 2, -Z - 0.1f), new Vector3(2 * X, Y, 0.2f));
        k.Box(1, new Vector3(X + 0.1f, Y / 2, 0), new Vector3(0.2f, Y, 2 * Z));
        k.Box(1, new Vector3(-X - 0.1f, Y / 2, 0), new Vector3(0.2f, Y, 2 * Z));
        k.Box(2, new Vector3(0, 1.1f, -Z + 0.03f), new Vector3(1.2f, 2.2f, 0.05f));                       // the door
        k.Box(10, new Vector3(-2.2f, 1.6f, -Z + 0.03f), new Vector3(1.8f, 1.6f, 0.04f));                 // the shop window, from inside
        // fridges along the left wall, lit
        for (int i = 0; i < 4; i++)
        {
            float z = -1.5f + i * 1.0f;
            k.Box(2, new Vector3(-X + 0.35f, 1.05f, z), new Vector3(0.7f, 2.1f, 0.96f));
            k.Box(9, new Vector3(-X + 0.71f, 1.1f, z), new Vector3(0.02f, 1.8f, 0.86f));
            for (int s = 0; s < 4; s++) for (int b = 0; b < 5; b++)
                k.Box(3 + ((i + s + b) % 4), new Vector3(-X + 0.55f, 0.45f + s * 0.42f, z - 0.34f + b * 0.17f), new Vector3(0.12f, 0.24f, 0.09f));
        }
        // shelves along the back wall and an island of crisps and sweets
        for (int s = 0; s < 4; s++)
        {
            k.Box(2, new Vector3(-1.0f, 0.35f + s * 0.5f, Z - 0.25f), new Vector3(3.6f, 0.04f, 0.45f));
            for (int b = 0; b < 16; b++) k.Box(3 + ((b + s) % 5), new Vector3(-2.65f + b * 0.22f, 0.5f + s * 0.5f, Z - 0.28f), new Vector3(0.18f, 0.26f, 0.2f));
        }
        k.Box(2, new Vector3(-0.6f, 0.5f, 0.2f), new Vector3(1.6f, 1.0f, 0.7f));
        for (int b = 0; b < 7; b++) k.Box(3 + b % 5, new Vector3(-1.2f + b * 0.2f, 1.1f, 0.2f), new Vector3(0.16f, 0.2f, 0.5f));
        // the counter, the till, the scratch cards, the cigarette gantry behind (shuttered)
        k.Box(2, new Vector3(2.2f, 0.5f, 1.1f), new Vector3(2.4f, 1.0f, 0.7f));
        k.Box(0, new Vector3(2.2f, 1.02f, 1.1f), new Vector3(2.5f, 0.04f, 0.8f));
        k.Box(8, new Vector3(1.6f, 1.2f, 1.1f), new Vector3(0.35f, 0.3f, 0.3f));
        k.Box(7, new Vector3(2.8f, 1.25f, 0.85f), new Vector3(0.5f, 0.4f, 0.08f));
        k.Box(8, new Vector3(2.2f, 1.6f, Z - 0.12f), new Vector3(2.2f, 1.2f, 0.2f));
        for (int i = 0; i < 3; i++) k.Box(11, new Vector3(-1.5f + i * 2.0f, Y - 0.03f, 0f), new Vector3(1.4f, 0.04f, 0.25f));     // strip lights
        GameObject body = new GameObject("Room");
        body.transform.SetParent(room.transform, false);
        body.AddComponent<MeshFilter>().sharedMesh = k.Build("OffLicence");
        body.AddComponent<MeshRenderer>().sharedMaterials = new[]
        {
            LundunMeshKit.Mat("OffFloor", new Color(0.6f, 0.58f, 0.55f), 0.35f, Color.black),
            LundunMeshKit.Mat("OffWall", new Color(0.88f, 0.88f, 0.85f), 0.1f, Color.black),
            LundunMeshKit.Mat("OffFixture", new Color(0.25f, 0.27f, 0.3f), 0.4f, Color.black),
            LundunMeshKit.Mat("OffRed", new Color(0.8f, 0.12f, 0.1f), 0.4f, Color.black),
            LundunMeshKit.Mat("OffBlue", new Color(0.12f, 0.3f, 0.75f), 0.4f, Color.black),
            LundunMeshKit.Mat("OffYellow", new Color(0.95f, 0.78f, 0.1f), 0.4f, Color.black),
            LundunMeshKit.Mat("OffGreen", new Color(0.1f, 0.55f, 0.25f), 0.4f, Color.black),
            LundunMeshKit.Mat("OffPurple", new Color(0.45f, 0.15f, 0.55f), 0.4f, Color.black),
            LundunMeshKit.Mat("OffDark", new Color(0.08f, 0.08f, 0.09f), 0.5f, Color.black),
            LundunMeshKit.Mat("OffFridgeLight", new Color(0.8f, 0.9f, 1f), 0.9f, new Color(0.7f, 0.85f, 1f) * 0.9f),
            LundunMeshKit.Mat("OffWindowIn", new Color(0.5f, 0.55f, 0.6f), 0.9f, new Color(0.5f, 0.55f, 0.6f) * 0.5f),
            LundunMeshKit.Mat("OffStrip", Color.white, 0.2f, new Color(0.95f, 0.98f, 1f) * 2.4f),
        };
        LundunWalkIn.Words(room.transform, "SCRATCHCARDS", new Vector3(2.8f, 1.55f, 0.8f), 180f, new Vector2(0.9f, 0.2f), 1.1f, new Color(1f, 0.85f, 0.1f));
        LundunWalkIn.Solid(room, new Vector3(0, -0.1f, 0), new Vector3(2 * X, 0.2f, 2 * Z));
        LundunWalkIn.Solid(room, new Vector3(0, Y + 0.1f, 0), new Vector3(2 * X, 0.2f, 2 * Z));
        LundunWalkIn.Solid(room, new Vector3(0, Y / 2, Z + 0.1f), new Vector3(2 * X, Y, 0.2f));
        LundunWalkIn.Solid(room, new Vector3(0, Y / 2, -Z - 0.1f), new Vector3(2 * X, Y, 0.2f));
        LundunWalkIn.Solid(room, new Vector3(X + 0.1f, Y / 2, 0), new Vector3(0.2f, Y, 2 * Z));
        LundunWalkIn.Solid(room, new Vector3(-X - 0.1f, Y / 2, 0), new Vector3(0.2f, Y, 2 * Z));
        LundunWalkIn.Solid(room, new Vector3(-X + 0.35f, 1.05f, 0f), new Vector3(0.7f, 2.1f, 4f));
        LundunWalkIn.Solid(room, new Vector3(-0.6f, 0.5f, 0.2f), new Vector3(1.6f, 1.0f, 0.7f));
        LundunWalkIn.Solid(room, new Vector3(2.2f, 0.5f, 1.1f), new Vector3(2.4f, 1.0f, 0.7f));
        LundunWalkIn.Lamp(room.transform, new Vector3(0f, Y - 0.5f, 0f), 7f, 1.6f, new Color(0.95f, 0.97f, 1f));
        foreach (Transform t in room.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
        room.SetActive(false);
    }
}

/// G8.8a Pass 2: FADEZ BARBERS on Rye Lane (the story's barber's, where Tayo waits): GO IN, sit in the chair, and the
/// barber does James's hair (what shows under his cap: TWISTS, LOCS, BRAIDS, a PUFF, or NONE) and his beard (CLEAN,
/// STUBBLE, GOATEE, BOXED, FULL). £10 a go in Story, free in Free Roam; kept per mode (LundunHairstyle).
public class LundunBarber : MonoBehaviour
{
    const float RoomY = 360f;
    const long Price = 10;
    LundunPlaces.Place shop;
    GameObject room;
    readonly List<GameObject> people = new List<GameObject>();
    Vector3 o;
    Quaternion rot;
    LundunWalkIn ui;
    bool busy, inside;
    float nextCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AfterFirstLoad() { SceneManager.sceneLoaded += (s, m) => Ensure(); Ensure(); }
    static void Ensure()
    {
        if (FindAnyObjectByType<VehicleSystem>() == null || FindAnyObjectByType<LundunBarber>() != null) return;
        new GameObject("LundunBarber").AddComponent<LundunBarber>();
    }

    IEnumerator Start()
    {
        ui = new LundunWalkIn(this, "Barber", 63);
        yield return null;
        LundunPlaces places = LundunPlaces.Instance;
        if (places != null && places.Places != null)
            foreach (LundunPlaces.Place p in places.Places) if (p != null && p.id == "FADEZ_BARBERS") shop = p;
        LundunHairstyle.ApplyNow();
    }

    void Update()
    {
        LundunHairstyle.Keep();
        if (busy || ui == null || shop == null) return;
        if (inside)
        {
            PlayerHealth ph0 = PlayerHealth.Instance;
            if (ph0 != null && ph0.Body != null && ph0.Body.position.y < RoomY - 40f) { Eject(); return; }
        }
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 0.2f;
        if (ui.MenuOpen) { if (!LundunWalkIn.CanUse()) ui.HideMenu(); return; }
        if (!LundunWalkIn.CanUse()) { ui.NoPrompt(); return; }
        Vector3 j = PlayerHealth.Instance.Body.position;
        if (inside)
        {
            Vector3 l = Quaternion.Inverse(rot) * (j - o);
            if (l.z < -1.9f && Mathf.Abs(l.x) < 1.2f) ui.Prompt("LEAVE", shop.name, LundunWalkIn.Blue, () => StartCoroutine(Leave()));
            else if (l.z > 0.2f && l.x < 0.6f) ui.Prompt("SIT DOWN", "a trim · " + (LundunGame.IsStory ? "£" + Price : "free"), LundunWalkIn.Gold, Chair);
            else ui.NoPrompt();
            return;
        }
        Vector3 d = shop.door - j; d.y = 0f;
        if (d.sqrMagnitude < 1.7f * 1.7f && Mathf.Abs(shop.door.y - j.y) < 2.5f)
        {
            string why = LundunWalkIn.Blocked();
            if (why != null) ui.Prompt("CLOSED", shop.name + " · " + why, LundunWalkIn.Grey, () => LundunHaptics.Light());
            else ui.Prompt("GO IN", shop.name, LundunWalkIn.Gold, () => StartCoroutine(GoIn()));
            return;
        }
        ui.NoPrompt();
    }

    // ------------------------------------------------------------------ the chair
    void Chair()
    {
        List<LundunWalkIn.Choice> c = new List<LundunWalkIn.Choice>
        {
            new LundunWalkIn.Choice { title = "HAIR", sub = "now: " + LundunHairstyle.HairName(LundunHairstyle.Hair), colour = LundunWalkIn.Gold, pick = () => Pick(true) },
            new LundunWalkIn.Choice { title = "BEARD", sub = "now: " + LundunHairstyle.BeardName(LundunHairstyle.Beard), colour = LundunWalkIn.Gold, pick = () => Pick(false) },
            new LundunWalkIn.Choice { title = "CLOSE", colour = LundunWalkIn.Grey, pick = () => { } },
        };
        ui.ShowMenu("FADEZ BARBERS", c);
    }

    void Pick(bool hair)
    {
        List<LundunWalkIn.Choice> c = new List<LundunWalkIn.Choice>();
        int n = hair ? LundunHairstyle.HairStyles : LundunHairstyle.BeardStyles;
        int now = hair ? LundunHairstyle.Hair : LundunHairstyle.Beard;
        bool story = LundunGame.IsStory;
        for (int i = 0; i < n; i++)
        {
            int k = i;
            bool same = k == now;
            bool can = same || !story || LundunWallet.CanAfford(Price);
            c.Add(new LundunWalkIn.Choice
            {
                title = hair ? LundunHairstyle.HairName(k) : LundunHairstyle.BeardName(k),
                sub = same ? "what you've got" : story ? "£" + Price : "free",
                colour = same ? LundunWalkIn.Blue : LundunWalkIn.Gold, off = !can,
                pick = () =>
                {
                    if (same) return;
                    if (story) LundunWallet.Pay(Price, "Barber");
                    if (hair) LundunHairstyle.Hair = k; else LundunHairstyle.Beard = k;
                    LundunHaptics.Medium();
                    string[] lines = { "Fresh.", "Sharp, bruv.", "Looking clean.", "That's the one." };
                    LundunWalkIn.Toast(lines[UnityEngine.Random.Range(0, lines.Length)]);
                }
            });
        }
        c.Add(new LundunWalkIn.Choice { title = "BACK", colour = LundunWalkIn.Grey, pick = Chair });
        ui.ShowMenu(hair ? "HAIR" : "BEARD", c);
    }

    // ------------------------------------------------------------------ in and out
    IEnumerator GoIn()
    {
        busy = true; ui.NoPrompt();
        yield return ui.Fade(1f);
        if (room == null) Build();
        rot = Quaternion.Euler(0f, shop.doorYaw + 180f, 0f);
        o = new Vector3(shop.door.x, RoomY, shop.door.z);
        room.transform.SetPositionAndRotation(o, rot);
        room.SetActive(true);
        Physics.SyncTransforms();
        foreach (GameObject g in people) if (g != null) Destroy(g);
        people.Clear();
        LundunWalkIn.Person(o + rot * new Vector3(0.9f, 0f, 1.1f), (rot * Quaternion.Euler(0f, -100f, 0f)).eulerAngles.y, people);    // the barber
        if (UnityEngine.Random.value < 0.7f) LundunWalkIn.Person(o + rot * new Vector3(2.6f, 0f, -0.4f), (rot * Quaternion.Euler(0f, -90f, 0f)).eulerAngles.y, people);
        LundunWalkIn.Place(o + rot * new Vector3(0f, 0.1f, -1.6f), rot);
        inside = true; LundunWalkInRooms.Inside = true;
        yield return new WaitForSecondsRealtime(0.25f);
        yield return ui.Fade(0f);
        busy = false;
    }

    IEnumerator Leave()
    {
        busy = true; ui.NoPrompt(); ui.HideMenu();
        yield return ui.Fade(1f);
        Eject();
        Vector3 out1 = Quaternion.Euler(0f, shop.doorYaw, 0f) * Vector3.forward;
        LundunWalkIn.Place(shop.door + out1 * 1.2f, Quaternion.LookRotation(out1));
        yield return new WaitForSecondsRealtime(0.2f);
        yield return ui.Fade(0f);
        busy = false;
    }

    void Eject()
    {
        foreach (GameObject g in people) if (g != null) Destroy(g);
        people.Clear();
        if (room != null) room.SetActive(false);
        inside = false; LundunWalkInRooms.Inside = false;
        ui.NoPrompt(); ui.HideMenu();
    }

    // ------------------------------------------------------------------ the room: 6 × 5 m; two chairs on the left before a mirror wall
    void Build()
    {
        room = new GameObject("BarberRoom");
        room.transform.SetParent(transform, false);
        LundunMeshKit k = new LundunMeshKit(10);
        const float X = 3f, Z = 2.5f, Y = 3.0f;
        k.Box(0, new Vector3(0, -0.1f, 0), new Vector3(2 * X, 0.2f, 2 * Z));
        k.Box(1, new Vector3(0, Y + 0.1f, 0), new Vector3(2 * X, 0.2f, 2 * Z));
        k.Box(1, new Vector3(0, Y / 2, Z + 0.1f), new Vector3(2 * X, Y, 0.2f));
        k.Box(1, new Vector3(0, Y / 2, -Z - 0.1f), new Vector3(2 * X, Y, 0.2f));
        k.Box(1, new Vector3(X + 0.1f, Y / 2, 0), new Vector3(0.2f, Y, 2 * Z));
        k.Box(2, new Vector3(-X - 0.1f, Y / 2, 0), new Vector3(0.2f, Y, 2 * Z));
        k.Box(3, new Vector3(0, 1.1f, -Z + 0.03f), new Vector3(1.2f, 2.2f, 0.05f));
        // the mirror wall (left), its bulbs, the counter under it; two chairs facing it
        k.Box(4, new Vector3(-X + 0.02f, 1.6f, 0.6f), new Vector3(0.02f, 1.2f, 3.2f));
        for (int i = 0; i < 9; i++) k.Box(9, new Vector3(-X + 0.05f, 2.28f, -0.9f + i * 0.375f), new Vector3(0.06f, 0.06f, 0.06f));
        k.Box(3, new Vector3(-X + 0.25f, 0.85f, 0.6f), new Vector3(0.5f, 0.06f, 3.2f));
        k.Box(3, new Vector3(-X + 0.25f, 0.42f, 0.6f), new Vector3(0.5f, 0.84f, 3.2f));
        foreach (float z in new[] { -0.2f, 1.4f })
        {
            k.Cyl(5, new Vector3(-1.6f, 0.15f, z), 0.3f, 0.06f);
            k.Cyl(5, new Vector3(-1.6f, 0.35f, z), 0.06f, 0.4f);
            k.Box(6, new Vector3(-1.6f, 0.6f, z), new Vector3(0.6f, 0.14f, 0.6f));
            k.Box(6, new Vector3(-1.35f, 1.0f, z), new Vector3(0.12f, 0.8f, 0.55f));
            k.Box(5, new Vector3(-1.6f, 0.78f, z - 0.32f), new Vector3(0.5f, 0.05f, 0.06f));
            k.Box(5, new Vector3(-1.6f, 0.78f, z + 0.32f), new Vector3(0.5f, 0.05f, 0.06f));
        }
        // a waiting bench on the right, a TV, style posters
        k.Box(6, new Vector3(X - 0.3f, 0.45f, -0.3f), new Vector3(0.5f, 0.15f, 2.4f));
        k.Box(3, new Vector3(X - 0.3f, 0.2f, -0.3f), new Vector3(0.45f, 0.4f, 2.3f));
        k.Box(7, new Vector3(X - 0.04f, 1.9f, 1.4f), new Vector3(0.04f, 0.6f, 1.0f));
        for (int i = 0; i < 3; i++) k.Box(8, new Vector3(-1.2f + i * 1.0f, 1.8f, Z - 0.02f), new Vector3(0.7f, 0.9f, 0.03f));
        GameObject body = new GameObject("Room");
        body.transform.SetParent(room.transform, false);
        body.AddComponent<MeshFilter>().sharedMesh = k.Build("Barber");
        body.AddComponent<MeshRenderer>().sharedMaterials = new[]
        {
            LundunMeshKit.Mat("BarberFloor", new Color(0.12f, 0.12f, 0.13f), 0.55f, Color.black),
            LundunMeshKit.Mat("BarberWall", new Color(0.92f, 0.92f, 0.9f), 0.1f, Color.black),
            LundunMeshKit.Mat("BarberTile", new Color(0.08f, 0.08f, 0.09f), 0.7f, Color.black),
            LundunMeshKit.Mat("BarberWood", new Color(0.3f, 0.2f, 0.12f), 0.45f, Color.black),
            LundunMeshKit.Mat("BarberMirror", new Color(0.62f, 0.66f, 0.7f), 1f, new Color(0.1f, 0.12f, 0.14f)),
            LundunMeshKit.Mat("BarberChrome", new Color(0.78f, 0.8f, 0.82f), 0.9f, Color.black),
            LundunMeshKit.Mat("BarberLeather", new Color(0.5f, 0.06f, 0.06f), 0.55f, Color.black),
            LundunMeshKit.Mat("BarberTV", new Color(0.03f, 0.04f, 0.06f), 0.9f, new Color(0.25f, 0.3f, 0.5f) * 0.8f),
            LundunMeshKit.Mat("BarberPoster", new Color(0.95f, 0.82f, 0.1f), 0.2f, Color.black),
            LundunMeshKit.Mat("BarberBulb", Color.white, 0.3f, new Color(1f, 0.95f, 0.85f) * 3f),
        };
        string[] posters = { "FADES", "TWISTS", "LINE-UPS" };
        for (int i = 0; i < 3; i++) LundunWalkIn.Words(room.transform, posters[i], new Vector3(-1.2f + i * 1.0f, 1.8f, Z - 0.04f), 180f, new Vector2(0.65f, 0.3f), 1.1f, new Color(0.08f, 0.08f, 0.08f));
        LundunWalkIn.Words(room.transform, "FADEZ", new Vector3(0f, 2.6f, Z - 0.03f), 180f, new Vector2(2.4f, 0.5f), 3.2f, new Color(0.95f, 0.82f, 0.1f));
        LundunWalkIn.Solid(room, new Vector3(0, -0.1f, 0), new Vector3(2 * X, 0.2f, 2 * Z));
        LundunWalkIn.Solid(room, new Vector3(0, Y + 0.1f, 0), new Vector3(2 * X, 0.2f, 2 * Z));
        LundunWalkIn.Solid(room, new Vector3(0, Y / 2, Z + 0.1f), new Vector3(2 * X, Y, 0.2f));
        LundunWalkIn.Solid(room, new Vector3(0, Y / 2, -Z - 0.1f), new Vector3(2 * X, Y, 0.2f));
        LundunWalkIn.Solid(room, new Vector3(X + 0.1f, Y / 2, 0), new Vector3(0.2f, Y, 2 * Z));
        LundunWalkIn.Solid(room, new Vector3(-X - 0.1f, Y / 2, 0), new Vector3(0.2f, Y, 2 * Z));
        LundunWalkIn.Solid(room, new Vector3(-X + 0.25f, 0.45f, 0.6f), new Vector3(0.5f, 0.9f, 3.2f));
        LundunWalkIn.Solid(room, new Vector3(X - 0.3f, 0.3f, -0.3f), new Vector3(0.5f, 0.6f, 2.4f));
        LundunWalkIn.Lamp(room.transform, new Vector3(0f, Y - 0.5f, 0.3f), 7f, 1.7f, new Color(1f, 0.95f, 0.88f));
        foreach (Transform t in room.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
        room.SetActive(false);
    }
}

/// G8.8a Pass 2: James's hair (what shows below his cap) and beard, made in code and fixed to his head bone (like the
/// gang caps and hoods in LundunStreetLook). Saved per mode (LundunSave: Free Roam in PlayerPrefs, Story in the story).
/// In first person they go with his head (it's shrunk away, and the view model draws him as a shadow).
/// Where the pieces sit is in one block (HeadC, HeadR, CapLine): tweak there if they sit wrong on the model.
public static class LundunHairstyle
{
    const string HairKey = "LundunHair", BeardKey = "LundunBeard";
    public const int HairStyles = 5, BeardStyles = 5;
    static readonly string[] HairNames = { "NONE", "TWISTS", "LOCS", "BRAIDS", "PUFF" };
    static readonly string[] BeardNames = { "CLEAN", "STUBBLE", "GOATEE", "BOXED", "FULL" };
    public static string HairName(int i) { return HairNames[Mathf.Clamp(i, 0, HairStyles - 1)]; }
    public static string BeardName(int i) { return BeardNames[Mathf.Clamp(i, 0, BeardStyles - 1)]; }

    // the head, as multiples of its height (h ≈ 0.2 m) from the Head bone, in the body's frame (x right, y up, z forward)
    static readonly Vector3 HeadC = new Vector3(0f, 0.48f, 0.06f), HeadR = new Vector3(0.43f, 0.56f, 0.5f);
    const float CapLine = 0.56f;                       // the cap's lower edge, up from the Head bone (× h)
    static readonly Color HairCol = new Color(0.045f, 0.035f, 0.03f);

    public static int Hair { get { return Mathf.Clamp(LundunSave.GetInt(HairKey, 0), 0, HairStyles - 1); } set { LundunSave.SetInt(HairKey, value); LundunSave.Save(); ApplyNow(); } }
    public static int Beard { get { return Mathf.Clamp(LundunSave.GetInt(BeardKey, 0), 0, BeardStyles - 1); } set { LundunSave.SetInt(BeardKey, value); LundunSave.Save(); ApplyNow(); } }

    static Animator lastModel;
    static int lastHair = -1, lastBeard = -1;
    static float nextKeep;

    /// Puts them back if James's model changed (a character swap, a respawn) or they went missing.
    public static void Keep()
    {
        if (Time.unscaledTime < nextKeep) return;
        nextKeep = Time.unscaledTime + 1f;
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph == null || ph.Body == null || !ph.OnFoot) return;
        Animator a = ph.Body.GetComponentInChildren<Animator>(true);
        int h = Hair, b = Beard;
        if (a != lastModel || h != lastHair || b != lastBeard) ApplyNow();
    }

    public static void ApplyNow()
    {
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph == null || ph.Body == null) return;
        Animator a = ph.Body.GetComponentInChildren<Animator>(true);
        GameObject model = a != null ? a.gameObject : ph.Body.gameObject;
        LundunStreetLook.Frame f;
        if (!LundunStreetLook.FindFrame(model, out f)) return;
        // the old ones off
        List<GameObject> old = new List<GameObject>();
        foreach (Transform t in f.head.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("LH_")) old.Add(t.gameObject);
        foreach (GameObject g in old) UnityEngine.Object.Destroy(g);
        lastModel = a; lastHair = Hair; lastBeard = Beard;
        float h = f.h;
        Material m = Mat();
        int hair = lastHair, beard = lastBeard;
        if (hair > 0) Piece("LH_Hair", f, HairMesh(hair), m);
        if (beard > 0) Piece("LH_Beard", f, BeardMesh(beard), m);
    }

    static void Piece(string name, LundunStreetLook.Frame f, Mesh mesh, Material m)
    {
        if (mesh == null) return;
        GameObject g = new GameObject(name);
        g.transform.SetPositionAndRotation(f.head.position, f.rot);
        g.transform.localScale = Vector3.one * f.h;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = g.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        g.transform.SetParent(f.head, true);
        g.layer = f.head.gameObject.layer;
    }

    static Material mat;
    static Material Mat()
    {
        if (mat != null) return mat;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        mat = new Material(sh != null ? sh : Shader.Find("Standard")) { name = "JamesHair" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", HairCol);
        mat.color = HairCol;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.22f);
        return mat;
    }

    // ------------------------------------------------------------------ the shapes (for a head 1 unit tall), made once
    static readonly Dictionary<int, Mesh> cache = new Dictionary<int, Mesh>();

    /// A point on the head's surface (lat −90 chin … 90 crown, lon 0 = straight ahead, + to his right), pushed out by k.
    static Vector3 OnHead(float lat, float lon, float k)
    {
        float la = lat * Mathf.Deg2Rad, lo = lon * Mathf.Deg2Rad;
        Vector3 d = new Vector3(Mathf.Cos(la) * Mathf.Sin(lo), Mathf.Sin(la), Mathf.Cos(la) * Mathf.Cos(lo));
        return HeadC + Vector3.Scale(d, HeadR) * k;
    }

    static Vector3 Out(float lat, float lon) { return (OnHead(lat, lon, 1.1f) - OnHead(lat, lon, 1f)).normalized; }

    /// The latitude of the cap's lower edge at a given longitude (it rides a little lower at the back).
    static float CapLat(float lon) { float y = CapLine - 0.05f * Mathf.Abs(Mathf.Cos(lon * Mathf.Deg2Rad * 0.5f)); return Mathf.Asin(Mathf.Clamp((y - HeadC.y) / HeadR.y, -1f, 1f)) * Mathf.Rad2Deg; }

    static Mesh HairMesh(int style)
    {
        Mesh cached;
        if (cache.TryGetValue(100 + style, out cached) && cached != null) return cached;
        Tube t = new Tube();
        System.Random r = new System.Random(77 + style);
        switch (style)
        {
            case 1:   // twists: short, two rows round the sides and the back
                for (int row = 0; row < 2; row++)
                    for (float lon = 62f + row * 6f; lon <= 298f; lon += 11f)
                    {
                        float lat = CapLat(lon) - 3f - row * 9f;
                        Vector3 root = OnHead(lat, lon, 1.01f), o = Out(lat, lon);
                        Vector3 dir = (o * 0.75f + Vector3.down * 0.65f).normalized;
                        float len = 0.22f + (float)r.NextDouble() * 0.1f;
                        t.Strand(new[] { root - o * 0.04f, root + dir * len * 0.5f, root + dir * len }, 0.04f, 0.026f, 6);
                    }
                break;
            case 2:   // locs: long, hanging to the shoulders
                for (float lon = 66f; lon <= 294f; lon += 8.5f)
                {
                    float lat = CapLat(lon) - 4f;
                    Vector3 root = OnHead(lat, lon, 1.01f), o = Out(lat, lon);
                    float len = 0.85f + (float)r.NextDouble() * 0.4f;
                    Vector3 a = root + o * 0.12f + Vector3.down * 0.15f;
                    Vector3 b = a + Vector3.down * len * 0.5f + o * 0.06f;
                    Vector3 c = b + Vector3.down * len * 0.5f + o * 0.02f + Vector3.back * 0.05f;
                    t.Strand(new[] { root - o * 0.04f, a, b, c }, 0.045f, 0.035f, 6);
                }
                break;
            case 3:   // braids: thinner, down the back, a bead at each end
                for (float lon = 118f; lon <= 242f; lon += 10f)
                {
                    float lat = CapLat(lon) - 3f;
                    Vector3 root = OnHead(lat, lon, 1.01f), o = Out(lat, lon);
                    float len = 1.0f + (float)r.NextDouble() * 0.25f;
                    Vector3 a = root + o * 0.08f + Vector3.down * 0.12f, b = a + Vector3.down * len;
                    t.Strand(new[] { root - o * 0.03f, a, b }, 0.032f, 0.026f, 5);
                    t.Blob(b + Vector3.down * 0.03f, 0.04f, 6);
                }
                break;
            case 4:   // a puff: a round bun behind, under the cap's back edge
                t.Blob(HeadC + new Vector3(0f, 0.02f, -HeadR.z - 0.18f), 0.33f, 12);
                break;
        }
        Mesh m = t.Build("LH_Hair" + style);
        cache[100 + style] = m;
        return m;
    }

    static Mesh BeardMesh(int style)
    {
        Mesh cached;
        if (cache.TryGetValue(200 + style, out cached) && cached != null) return cached;
        Tube t = new Tube();
        switch (style)
        {
            case 1: t.Shell(-78f, -18f, -95f, 95f, 1.012f); break;                                    // stubble: a close shadow
            case 2: t.Shell(-82f, -42f, -32f, 32f, 1.05f); t.Shell(-26f, -16f, -40f, 40f, 1.04f); break;  // goatee: chin and moustache
            case 3: t.Shell(-80f, -20f, -100f, 100f, 1.05f); t.Shell(-26f, -16f, -42f, 42f, 1.06f); break;  // boxed: short, neat
            case 4:                                                                                   // full: longer, down past the chin
                t.Shell(-82f, -20f, -102f, 102f, 1.07f); t.Shell(-26f, -16f, -44f, 44f, 1.07f);
                t.Blob(OnHead(-78f, 0f, 1.08f) + new Vector3(0f, -0.06f, -0.02f), 0.2f, 10);
                break;
        }
        Mesh m = t.Build("LH_Beard" + style);
        cache[200 + style] = m;
        return m;
    }

    /// Builds the pieces: strands (tubes along a few points), blobs (spheres), and shells (a patch of the head's
    /// surface, pushed out a little).
    class Tube
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<int> t = new List<int>();

        public void Strand(Vector3[] pts, float r0, float r1, int seg)
        {
            int b0 = v.Count, rings = pts.Length;
            for (int i = 0; i < rings; i++)
            {
                Vector3 dir = (i == rings - 1 ? pts[i] - pts[i - 1] : pts[i + 1] - pts[i]).normalized;
                Vector3 a = Vector3.Cross(dir, Vector3.right).sqrMagnitude > 0.01f ? Vector3.Cross(dir, Vector3.right).normalized : Vector3.Cross(dir, Vector3.forward).normalized;
                Vector3 b = Vector3.Cross(dir, a);
                float r = Mathf.Lerp(r0, r1, i / (float)Mathf.Max(1, rings - 1));
                for (int k = 0; k < seg; k++)
                {
                    float ang = k / (float)seg * Mathf.PI * 2f;
                    Vector3 d = a * Mathf.Cos(ang) + b * Mathf.Sin(ang);
                    v.Add(pts[i] + d * r); n.Add(d);
                }
            }
            for (int i = 0; i < rings - 1; i++)
                for (int k = 0; k < seg; k++)
                {
                    int p0 = b0 + i * seg + k, p1 = b0 + i * seg + (k + 1) % seg, q0 = p0 + seg, q1 = p1 + seg;
                    Tri(p0, p1, q0); Tri(p1, q1, q0);              // clockwise from outside
                }
            int tip = v.Count; v.Add(pts[rings - 1] + (pts[rings - 1] - pts[rings - 2]).normalized * r1); n.Add((pts[rings - 1] - pts[rings - 2]).normalized);
            int last = b0 + (rings - 1) * seg;
            for (int k = 0; k < seg; k++) Tri(last + k, last + (k + 1) % seg, tip);
        }

        public void Blob(Vector3 c, float r, int seg)
        {
            int b0 = v.Count, rows = seg / 2 + 1;
            for (int i = 0; i < rows; i++)
            {
                float la = Mathf.Lerp(-90f, 90f, i / (float)(rows - 1)) * Mathf.Deg2Rad;
                for (int k = 0; k < seg; k++)
                {
                    float lo = k / (float)seg * Mathf.PI * 2f;
                    Vector3 d = new Vector3(Mathf.Cos(la) * Mathf.Cos(lo), Mathf.Sin(la), Mathf.Cos(la) * Mathf.Sin(lo));
                    v.Add(c + d * r); n.Add(d);
                }
            }
            for (int i = 0; i < rows - 1; i++)
                for (int k = 0; k < seg; k++)
                {
                    int p0 = b0 + i * seg + k, p1 = b0 + i * seg + (k + 1) % seg, q0 = p0 + seg, q1 = p1 + seg;
                    Tri(p0, q0, p1); Tri(p1, q0, q1);              // clockwise from outside
                }
        }

        /// A patch of the head's surface between two latitudes and two longitudes, pushed out by k.
        public void Shell(float lat0, float lat1, float lon0, float lon1, float k)
        {
            int rows = 7, cols = 14, b0 = v.Count;
            for (int i = 0; i <= rows; i++)
                for (int j = 0; j <= cols; j++)
                {
                    float la = Mathf.Lerp(lat0, lat1, i / (float)rows), lo = Mathf.Lerp(lon0, lon1, j / (float)cols);
                    v.Add(OnHead(la, lo, k)); n.Add(Out(la, lo));
                }
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                {
                    int p0 = b0 + i * (cols + 1) + j, p1 = p0 + 1, q0 = p0 + cols + 1, q1 = q0 + 1;
                    Tri(p0, p1, q0); Tri(p1, q1, q0);
                }
        }

        void Tri(int a, int b, int c) { t.Add(a); t.Add(b); t.Add(c); }

        public Mesh Build(string name)
        {
            Mesh m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
