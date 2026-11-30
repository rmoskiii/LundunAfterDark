using System.Collections.Generic;
using UnityEngine;

/// G8.4c STREET OUTFITS (both modes). The look for the gangs (LundunGangs) and the young men in the evening corner
/// groups outside the chicken shops (LundunNightGroups): a dark tech-fleece-style tracksuit, a crossbody bag, the hood
/// up, a snood pulled over the face after dark. Original looks only: no logos, no brands.
///   tracksuit  Ped_Street_1 (hoodie, joggers and trainers are separate parts) repainted in black, charcoal, grey, navy
///              or olive, the top and bottoms matching seven times in ten; black or white trainers; a skin tone and a
///              slightly different height and build each, so a group never looks cloned. Ped_Street_2 is already
///              dressed dark, so it keeps its own clothes. (Ped_Street_3, a tee and shorts, isn't used: it's autumn.)
///   extras     made here, no models needed, and fixed to the skeleton so they move with the person:
///              bag    a sling pouch on the chest (or on the hip), its strap over the other shoulder (most of them)
///              hood   up over the head; their hair is hidden under it (about 40% at night, more after midnight)
///              snood  pulled up over the mouth and nose (about 25% in the evening, 40% after midnight; never by day)
///              cap    a rounded cap with a peak, when the hood's down
///   colours    a gang keeps ONE item in its own colour (the cap, the snood or the bag strap), so a group still reads
///              as teal, purple, orange or yellow, like their area on the map; the clothes themselves stay dark.
///              Corner groups have no colour.
/// Masks are only a look here: being harder to identify is for G8.5b. Ordinary pedestrians are never dressed like this.
/// Named story characters (LundunCast: Kingsley and the rest) keep their own clothes.
public static class LundunStreetLook
{
    // ------------------------------------------------------------------ the choices (tested in the harness)
    public enum Accent { None, Cap, Snood, Strap }

    public struct Outfit
    {
        public Color top, bottom, shoes, skin;
        public bool tintSkin, hood, snood, bag, bagOnHip, cap;
        public int bagSide;                       // +1: the pouch on their right, the strap over the left shoulder
        public Accent accent;                     // the one item in the gang's colour (None for corner groups)
        public Color capColour, snoodColour, strapColour;
        public float height, width;
    }

    public const float HoodByDay = 0.15f, HoodEvening = 0.4f, HoodLate = 0.45f;
    public const float SnoodEvening = 0.25f, SnoodLate = 0.4f;
    public const float BagChance = 0.75f, BagOnHip = 0.3f, MatchingSet = 0.7f, CornerCap = 0.25f;

    /// The tracksuit colours, with how often each comes up.
    static readonly Color[] Fleece =
    {
        Hex(0x141416), Hex(0x1c1d21), Hex(0x2b2d31), Hex(0x3a3c41), Hex(0x5d6066), Hex(0x1c2433), Hex(0x3d4232), Hex(0x8a8d92),
    };
    static readonly float[] FleeceWeight = { 4f, 2f, 3f, 2f, 1.5f, 1.5f, 1f, 0.5f };
    static readonly Color[] Bottoms = { Hex(0x141416), Hex(0x2b2d31) };
    static readonly Color[] Trainers = { Hex(0x161616), Hex(0xe6e6e4) };
    static readonly Color[] Skins = { Hex(0xd4c1b4), Hex(0xa58873), Hex(0x9a7d6a), Hex(0x86705f), Hex(0x7a5e4e), Hex(0x5f4a3e) };
    static readonly Color[] Plain = { Hex(0x121214), Hex(0x2b2d31), Hex(0xd9d9d6) };     // corner groups' caps and snoods

    /// Is it evening/night (the hood and the snood come out), and after midnight (more so)?
    public static bool Night(float hour) { hour = Mathf.Repeat(hour, 24f); return hour >= 18f || hour < 6f; }
    public static bool Late(float hour) { hour = Mathf.Repeat(hour, 24f); return hour < 6f; }

    /// What one person wears. gangColour null: a corner group (no colour).
    public static Outfit Pick(System.Random r, Color? gangColour, float hour)
    {
        Outfit o = new Outfit();
        o.top = Weighted(r, Fleece, FleeceWeight);
        if (r.NextDouble() < MatchingSet) o.bottom = o.top;
        else { o.bottom = Bottoms[r.Next(Bottoms.Length)]; if (o.bottom == o.top) o.bottom = Bottoms[0] == o.top ? Bottoms[1] : Bottoms[0]; }
        o.shoes = Trainers[r.Next(Trainers.Length)];
        o.tintSkin = r.NextDouble() < 0.85;
        o.skin = Skins[r.Next(Skins.Length)];
        o.height = 0.97f + (float)r.NextDouble() * 0.08f;                   // 0.97–1.05
        o.width = 0.97f + (float)r.NextDouble() * 0.09f;                    // 0.97–1.06
        bool night = Night(hour), late = Late(hour);
        o.hood = r.NextDouble() < (!night ? HoodByDay : late ? HoodLate : HoodEvening);
        o.snood = night && r.NextDouble() < (late ? SnoodLate : SnoodEvening);
        o.bag = r.NextDouble() < BagChance;
        o.bagOnHip = o.bag && r.NextDouble() < BagOnHip;
        o.bagSide = r.NextDouble() < 0.5 ? 1 : -1;
        Color dark = Hex(0x141416);
        o.capColour = Plain[r.Next(Plain.Length)];
        o.snoodColour = r.NextDouble() < 0.7 ? dark : o.top;
        o.strapColour = dark;

        if (gangColour.HasValue)
        {
            Color g = gangColour.Value;
            // the one coloured item: a cap (hood down), the snood, or the bag strap; if there's none, add one
            List<Accent> can = new List<Accent>(); List<float> w = new List<float>();
            if (!o.hood) { can.Add(Accent.Cap); w.Add(1f); }
            if (o.snood) { can.Add(Accent.Snood); w.Add(0.8f); }
            if (o.bag) { can.Add(Accent.Strap); w.Add(0.6f); }
            if (can.Count == 0) { o.bag = true; o.bagOnHip = r.NextDouble() < BagOnHip; can.Add(Accent.Strap); w.Add(1f); }
            float total = 0f; foreach (float x in w) total += x;
            float pick = (float)r.NextDouble() * total; int i = 0;
            for (; i < can.Count - 1; i++) { pick -= w[i]; if (pick < 0f) break; }
            o.accent = can[i];
            o.cap = o.accent == Accent.Cap;
            if (o.accent == Accent.Cap) o.capColour = g;
            if (o.accent == Accent.Snood) o.snoodColour = g;
            if (o.accent == Accent.Strap) o.strapColour = g;
        }
        else
        {
            o.accent = Accent.None;
            o.cap = !o.hood && r.NextDouble() < CornerCap;
        }
        return o;
    }

    static Color Weighted(System.Random r, Color[] c, float[] w)
    {
        float t = 0f; foreach (float x in w) t += x;
        float p = (float)r.NextDouble() * t;
        for (int i = 0; i < c.Length; i++) { p -= w[i]; if (p < 0f) return c[i]; }
        return c[c.Length - 1];
    }

    static Color Hex(int h) { return new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f, 1f); }

    // ------------------------------------------------------------------ making the person
    public static readonly System.Random Rng = new System.Random();

    /// A new, switched-off person for the street look: mostly Ped_Street_1 (the one whose clothes can be repainted),
    /// sometimes Ped_Street_2.
    public static GameObject NewPerson(LundunPopulation pop, Transform parent, System.Random r)
    {
        if (pop == null) return null;
        return pop.NewPerson(parent, (r ?? Rng).NextDouble() < 0.75 ? "Street_1" : "Street_2");
    }

    /// Dress 'go' (a person from the city's people models) in the street look. gangColour null: a corner group.
    /// build false: keep their height and build (re-dressing someone who's already been dressed).
    public static Outfit Apply(GameObject go, Color? gangColour, float hour, System.Random r, bool build = true)
    {
        Outfit o = Pick(r ?? Rng, gangColour, hour);
        if (go == null) return o;
        Strip(go);
        if (build)
        {
            Vector3 s = go.transform.localScale;
            go.transform.localScale = new Vector3(s.x * o.width, s.y * o.height, s.z * o.width);
        }
        bool ownClothes = !Paint(go, o);
        if (ownClothes) o.top = Hex(0x1a1a1f);                             // Ped_Street_2: its hood matches its own dark top
        Extras(go, o);
        Health h = go.GetComponent<Health>();
        if (h != null) h.RefreshColour();
        return o;
    }

    /// The clothes, by part name. Models with no separate parts (Ped_Street_2: one part) keep their own picture.
    static readonly string[] TopParts = { "hood", "shirt", "tops", "cloth", "coat", "suit", "vest", "jacket" };
    static readonly string[] BottomParts = { "pants", "shorts", "bottoms", "trousers" };
    static readonly string[] ShoeParts = { "sneaker", "shoe", "boot", "heel" };
    static readonly string[] HideParts = { "helmet", "tie", "belt" };

    public enum Part { None, Top, Bottom, Shoes, Skin, Hair, Hide }

    /// Which part of the outfit a model's part is, from its name (e.g. "Ch28_Hoody" is the top).
    public static Part PartOf(string name)
    {
        string n = name.ToLowerInvariant();
        if (n.Contains("eyelash") || n.Contains("eyes")) return Part.None;
        if (n.Contains("hair")) return Part.Hair;
        foreach (string k in HideParts) if (n.Contains(k)) return Part.Hide;
        foreach (string k in TopParts) if (n.Contains(k)) return Part.Top;
        foreach (string k in BottomParts) if (n.Contains(k)) return Part.Bottom;
        foreach (string k in ShoeParts) if (n.Contains(k)) return Part.Shoes;
        if (n.Contains("body")) return Part.Skin;
        return Part.None;
    }

    /// True if the model's top could be repainted.
    static bool Paint(GameObject go, Outfit o)
    {
        bool top = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r is LineRenderer) continue;
            if (r.gameObject.name.StartsWith(Prefix)) continue;
            Part p = PartOf(r.gameObject.name);
            switch (p)
            {
                case Part.Top: Recolour(r, o.top, true); top = true; break;
                case Part.Bottom: Recolour(r, o.bottom, true); break;
                case Part.Shoes: Recolour(r, o.shoes, true); break;
                case Part.Skin: if (o.tintSkin) Recolour(r, o.skin, false); break;
                case Part.Hide: r.enabled = false; break;
                case Part.Hair: if (o.hood) { r.enabled = false; Hidden(go).Add(r); } break;
            }
        }
        return top;
    }

    /// A flat colour in place of the clothing's picture (its folds stay, from the normal map), or a tint over it (skin).
    /// Each person gets their own copies of the materials, so nobody else changes.
    static void Recolour(Renderer r, Color c, bool flat)
    {
        Material[] ms = r.materials;
        foreach (Material m in ms)
        {
            if (m == null) continue;
            if (flat)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Texture2D.whiteTexture);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", Texture2D.whiteTexture);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);           // fleece, not plastic
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }
        r.materials = ms;
    }

    // ------------------------------------------------------------------ the extras
    public const string Prefix = "SL_";
    static readonly Dictionary<GameObject, List<Renderer>> hiddenHair = new Dictionary<GameObject, List<Renderer>>();
    static List<Renderer> Hidden(GameObject go)
    {
        List<Renderer> l;
        if (!hiddenHair.TryGetValue(go, out l)) { l = new List<Renderer>(); hiddenHair[go] = l; }
        return l;
    }

    /// Take off a previous street look's extras (and the old gang cap), and give back hidden hair.
    public static void Strip(GameObject go)
    {
        List<GameObject> off = new List<GameObject>();
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            if (t != go.transform && (t.name.StartsWith(Prefix) || t.name == "GangCap")) off.Add(t.gameObject);
        foreach (GameObject g in off) { g.transform.SetParent(null, false); Object.Destroy(g); }
        List<Renderer> hair;
        if (hiddenHair.TryGetValue(go, out hair)) { foreach (Renderer r in hair) if (r != null) r.enabled = true; hiddenHair.Remove(go); }
        // forget anyone who's gone
        List<GameObject> gone = null;
        foreach (GameObject k in hiddenHair.Keys) if (k == null) (gone = gone ?? new List<GameObject>()).Add(k);
        if (gone != null) foreach (GameObject k in gone) hiddenHair.Remove(k);
    }

    /// The body's frame: where the head, neck, chest and hips are, which way is forward and up, and the head's size.
    public struct Frame
    {
        public Transform head, neck, chest, hips;
        public Vector3 fwd, up, right;
        public float h;                           // the head's height (Head bone to the top of the head), in metres
        public string model;                      // the model's parts' prefix (e.g. "Ch28"), for sharing strap shapes
        public Quaternion rot { get { return Quaternion.LookRotation(fwd, up); } }
    }

    public static bool FindFrame(GameObject go, out Frame f)
    {
        f = new Frame();
        Animator a = go.GetComponentInChildren<Animator>(true);
        if (a != null && a.isHuman)
        {
            f.head = a.GetBoneTransform(HumanBodyBones.Head);
            f.neck = a.GetBoneTransform(HumanBodyBones.Neck);
            f.chest = a.GetBoneTransform(HumanBodyBones.UpperChest);
            if (f.chest == null) f.chest = a.GetBoneTransform(HumanBodyBones.Chest);
            f.hips = a.GetBoneTransform(HumanBodyBones.Hips);
        }
        Transform top = null;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (f.head == null && (n == "Head" || n.EndsWith(":Head"))) f.head = t;
            else if (f.neck == null && (n == "Neck" || n.EndsWith(":Neck"))) f.neck = t;
            else if (f.chest == null && (n.EndsWith(":Spine2") || n == "Spine2")) f.chest = t;
            else if (f.hips == null && (n == "Hips" || n.EndsWith(":Hips"))) f.hips = t;
            if (n.EndsWith("HeadTop_End")) top = t;
        }
        if (f.head == null) return false;
        f.model = "";
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            if (r is SkinnedMeshRenderer) { string n = r.gameObject.name; int u = n.IndexOf('_'); f.model = u > 0 ? n.Substring(0, u) : n; break; }
        Transform root = go.transform;
        f.fwd = root.forward; f.up = root.up; f.right = root.right;
        float stature = Vector3.Dot(f.head.position - root.position, f.up);
        float k = Mathf.Clamp(stature / 1.58f, 0.6f, 1.4f);                // the Head bone sits ~1.58 m up on an adult
        f.h = top != null ? Vector3.Dot(top.position - f.head.position, f.up) : 0f;
        if (f.h < 0.12f * k || f.h > 0.3f * k) f.h = 0.2f * k;                 // no (sensible) top-of-head bone
        if (f.neck == null) f.neck = f.head;
        if (f.chest == null) f.chest = f.neck;
        if (f.hips == null) f.hips = f.chest;
        return true;
    }

    // Where the extras sit, as multiples of the head's height (h ≈ 0.2 m), from the Head bone, in the body's frame
    // (x right, y up, z forward). Tweak here if they sit wrong on a model.
    static readonly Vector3 HoodCentre = new Vector3(0f, 0.5f, -0.02f), HoodRadii = new Vector3(0.63f, 0.74f, 0.7f);
    static readonly Vector3 CapCentre = new Vector3(0f, 0.62f, 0.02f), CapRadii = new Vector3(0.56f, 0.4f, 0.6f);
    // the bag, in metres (scaled with the person), from the chest (or the hips)
    const float ChestFront = 0.155f, HipSide = 0.2f, PouchW = 0.11f, PouchH = 0.06f, PouchD = 0.032f, StrapW = 0.032f;

    static void Extras(GameObject go, Outfit o)
    {
        Frame f;
        if (!FindFrame(go, out f)) return;
        float h = f.h, k = h / 0.2f;
        if (o.hood) Piece("SL_Hood", f.head, f.head.position + f.rot * (HoodCentre * h), f.rot, h, HoodMesh(), Fabric(o.top), false);
        if (o.cap)
        {
            Piece("SL_Cap", f.head, f.head.position + f.rot * (CapCentre * h), f.rot, h, CapMesh(), Fabric(o.capColour), false);
            // the peak: a thin, slightly drooping slab out the front, its back edge just inside the crown's front
            Quaternion pr = f.rot * Quaternion.Euler(10f, 0f, 0f);
            Vector3 at = f.head.position + f.rot * (new Vector3(0f, CapCentre.y - 0.02f, CapRadii.z - 0.06f) * h);
            Piece("SL_CapPeak", f.head, at, pr, h, PeakMesh(), Fabric(o.capColour), false);
        }
        if (o.snood) Piece("SL_Snood", f.head, f.head.position, f.rot, h, SnoodMesh(), Fabric(o.snoodColour), false);
        if (o.bag) Bag(f, o, k);
    }

    static void Bag(Frame f, Outfit o, float k)
    {
        int s = o.bagSide;
        Vector3 c = f.chest.position, n = f.neck.position;
        Vector3 R = f.right * s, F = f.fwd, U = f.up;
        Vector3 pouch; Quaternion pr; Transform onto;
        float front = ChestFront * k, side = HipSide * k;
        if (!o.bagOnHip)
        {
            // across the chest, a little low and to their side, tilted up towards the far shoulder
            pouch = c + F * (front + PouchD * k * 0.6f) + R * (0.035f * k) - U * (0.06f * k);
            pr = Quaternion.LookRotation(F, U) * Quaternion.Euler(0f, 0f, -18f * s);
            onto = f.chest;
        }
        else
        {
            Vector3 hp = f.hips.position;
            pouch = hp + R * (side + PouchD * k * 0.6f) + F * (0.03f * k) - U * (0.02f * k);
            pr = Quaternion.LookRotation(R, U);
            onto = f.hips;
        }
        Piece("SL_Bag", onto, pouch, pr, k, PouchMesh(), Fabric(Hex(0x101012), 0.3f), true);

        // the strap: from the pouch, up over the far shoulder, down the back, round to the pouch again
        Vector3 shoulderTop = n - R * (0.1f * k) - U * (0.015f * k);
        Vector3 shFront = n - R * (0.12f * k) - U * (0.08f * k) + F * (0.1f * k);
        Vector3 shBack = n - R * (0.12f * k) - U * (0.08f * k) - F * (0.11f * k);
        List<Vector3> pts = new List<Vector3>(); List<Vector3> outs = new List<Vector3>();
        if (!o.bagOnHip)
        {
            Vector3 near = pouch + (pr * Vector3.right) * (s * PouchW * k * 0.9f);  // the pouch's end on their side
            Vector3 far = pouch - (pr * Vector3.right) * (s * PouchW * k * 0.9f);   // ...and the end towards the far shoulder
            Vector3 sideMid = c + R * (0.175f * k) - U * (0.07f * k);
            Vector3 backLow = c - F * (front - 0.01f * k) + R * (0.1f * k) - U * (0.06f * k);
            Add(pts, outs, far, F); Add(pts, outs, shFront, F); Add(pts, outs, shoulderTop, U);
            Add(pts, outs, shBack, -F); Add(pts, outs, backLow, -F); Add(pts, outs, sideMid, R); Add(pts, outs, near, F);
        }
        else
        {
            Vector3 top = pouch + U * (PouchH * k);
            Vector3 chestFront = c + F * (front + 0.005f * k) - U * (0.05f * k);
            Vector3 backMid = c - F * (front - 0.01f * k) - U * (0.05f * k);
            Add(pts, outs, top + F * (0.04f * k), R); Add(pts, outs, chestFront, F); Add(pts, outs, shFront, F); Add(pts, outs, shoulderTop, U);
            Add(pts, outs, shBack, -F); Add(pts, outs, backMid, -F); Add(pts, outs, top - F * (0.04f * k), R);
        }
        // the band's shape is in the body's own frame, so people of the same model and size share one mesh
        GameObject strap = new GameObject("SL_Strap");
        strap.transform.SetPositionAndRotation(f.chest.position, f.rot);
        string key = f.model + (o.bagOnHip ? "H" : "C") + s + "_" + Mathf.RoundToInt(k * 40f) + "_" + Mathf.RoundToInt(o.width * 20f);
        Mesh band;
        if (!straps.TryGetValue(key, out band) || band == null)
        {
            Quaternion inv = Quaternion.Inverse(f.rot);
            Vector3[] local = new Vector3[pts.Count], lo = new Vector3[pts.Count];
            for (int i = 0; i < pts.Count; i++) { local[i] = inv * (pts[i] - f.chest.position); lo[i] = inv * outs[i]; }
            band = RibbonMesh(local, lo, StrapW * k);
            straps[key] = band;
        }
        Finish(strap, f.chest, band, Fabric(o.strapColour, 0.2f));
    }

    static readonly Dictionary<string, Mesh> straps = new Dictionary<string, Mesh>();
    /// How many strap shapes have been made (they're shared; the harness checks this stays small).
    public static int StrapShapes { get { return straps.Count; } }

    static void Add(List<Vector3> p, List<Vector3> o, Vector3 at, Vector3 outward) { p.Add(at); o.Add(outward.normalized); }

    /// A piece: its mesh at a world position, rotation and uniform size, then fixed to the bone (keeping where it is).
    static GameObject Piece(string name, Transform bone, Vector3 at, Quaternion rot, float size, Mesh mesh, Material m, bool shadow)
    {
        GameObject g = new GameObject(name);
        g.transform.SetPositionAndRotation(at, rot);
        g.transform.localScale = Vector3.one * size;
        Finish(g, bone, mesh, m, shadow);
        return g;
    }

    static void Finish(GameObject g, Transform bone, Mesh mesh, Material m, bool shadow = false)
    {
        MeshFilter mf = g.AddComponent<MeshFilter>(); mf.sharedMesh = mesh;
        MeshRenderer mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = m;
        mr.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        g.transform.SetParent(bone, true);
    }

    // ------------------------------------------------------------------ materials (shared, one per colour)
    static readonly Dictionary<int, Material> fabrics = new Dictionary<int, Material>();
    static Material Fabric(Color c, float smooth = 0.12f)
    {
        Color32 q = c;
        int key = (q.r << 24) ^ (q.g << 16) ^ (q.b << 8) ^ Mathf.RoundToInt(smooth * 100f);
        Material m;
        if (fabrics.TryGetValue(key, out m) && m != null) return m;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Simple Lit");
        m = new Material(sh) { name = "StreetLook" };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        m.color = c;
        fabrics[key] = m;
        return m;
    }

    // ------------------------------------------------------------------ meshes (made once, shared)
    static Mesh hood, cap, peak, snood, pouch;

    /// The hood, for a head 1 unit tall: a shell over the top, sides and back of the head, open at the face and the
    /// neck, falling a little lower at the back. Both sides are drawn (you see its inside round the face).
    public static Mesh HoodMesh()
    {
        if (hood != null) return hood;
        hood = Shell("SL_Hood", HoodRadii, -62f, 90f, 24, 12, 0.93f,
            (lat, lon) => !(Mathf.Abs(lon) < 56f && lat < 26f),
            p => { float back = Mathf.Clamp01(-p.z / HoodRadii.z); if (p.y < 0f) p.y *= 1f + 0.4f * back; return p; });
        return hood;
    }

    /// The cap's crown, for a head 1 unit tall: the top of a flattened dome.
    public static Mesh CapMesh()
    {
        if (cap != null) return cap;
        cap = Shell("SL_Cap", CapRadii, -6f, 90f, 24, 8, 0f, (lat, lon) => true, null);
        return cap;
    }

    /// The cap's peak, for a head 1 unit tall: a thin rounded slab, its back edge at the origin.
    public static Mesh PeakMesh()
    {
        if (peak != null) return peak;
        peak = Slab("SL_CapPeak", 0.82f, 0.4f, 0.035f);
        return peak;
    }

    /// The snood, for a head 1 unit tall, from the Head bone: a tube round the neck pulled up over the mouth and nose
    /// at the front, lower at the back.
    public static Mesh SnoodMesh()
    {
        if (snood != null) return snood;
        const int around = 26, rows = 5;
        List<Vector3> v = new List<Vector3>(); List<Vector3> n = new List<Vector3>();
        for (int side = 0; side < 2; side++)
            for (int j = 0; j <= rows; j++)
            {
                float t = j / (float)rows;
                for (int i = 0; i <= around; i++)
                {
                    float lon = i * 360f / around - 180f, a = lon * Mathf.Deg2Rad;
                    float front = Mathf.Max(0f, Mathf.Cos(a));
                    float y = Mathf.Lerp(-0.32f, 0.2f + 0.22f * front * front, t);
                    float rx = Mathf.Lerp(0.36f, 0.46f, t), rz = Mathf.Lerp(0.37f, 0.53f, t), cz = Mathf.Lerp(0.0f, 0.06f, t);
                    if (side == 1) { rx *= 0.93f; rz *= 0.93f; }
                    Vector3 p = new Vector3(Mathf.Sin(a) * rx, y, cz + Mathf.Cos(a) * rz);
                    Vector3 nn = new Vector3(Mathf.Sin(a) / rx, 0f, Mathf.Cos(a) / rz).normalized;
                    v.Add(p); n.Add(side == 0 ? nn : -nn);
                }
            }
        List<int> tri = new List<int>();
        int ring = around + 1, half = ring * (rows + 1);
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < around; i++)
            {
                int a0 = j * ring + i, a1 = a0 + 1, b0 = a0 + ring, b1 = b0 + 1;
                Quad(v, tri, a0, a1, b0, b1, 0);
                Quad(v, tri, a0, a1, b0, b1, half, true);
            }
        snood = Build("SL_Snood", v, n, tri);
        return snood;
    }

    /// The bag's pouch, 1 unit = 1 metre for an adult: a soft, flattened pill.
    public static Mesh PouchMesh()
    {
        if (pouch != null) return pouch;
        pouch = Shell("SL_Bag", new Vector3(PouchW, PouchH, PouchD), -90f, 90f, 20, 10, 0f, (lat, lon) => true,
            p => { float sq = Mathf.Abs(p.x) / PouchW; p.y *= 1f + 0.25f * (1f - sq * sq); return p; });
        return pouch;
    }

    /// The strap: a flat band through the points (each with the way out from the body there), both sides drawn.
    public static Mesh RibbonMesh(Vector3[] pts, Vector3[] outward, float width)
    {
        List<Vector3> v = new List<Vector3>(); List<Vector3> n = new List<Vector3>(); List<int> tri = new List<int>();
        int c = pts.Length;
        for (int side = 0; side < 2; side++)
            for (int i = 0; i < c; i++)
            {
                Vector3 along = (pts[Mathf.Min(c - 1, i + 1)] - pts[Mathf.Max(0, i - 1)]).normalized;
                Vector3 o = Vector3.ProjectOnPlane(outward[i], along).normalized;
                if (o.sqrMagnitude < 0.5f) o = outward[i];
                Vector3 across = Vector3.Cross(along, o).normalized * (width * 0.5f);
                Vector3 lift = o * (side == 0 ? 0.003f : 0f);
                v.Add(pts[i] - across + lift); v.Add(pts[i] + across + lift);
                n.Add(side == 0 ? o : -o); n.Add(side == 0 ? o : -o);
            }
        int half = c * 2;
        for (int i = 0; i < c - 1; i++)
        {
            int a = i * 2, b = a + 2;
            tri.Add(a); tri.Add(a + 1); tri.Add(b); tri.Add(b); tri.Add(a + 1); tri.Add(b + 1);
            tri.Add(half + a); tri.Add(half + b); tri.Add(half + a + 1); tri.Add(half + b); tri.Add(half + b + 1); tri.Add(half + a + 1);
        }
        return Build("SL_Strap", v, n, tri);
    }

    /// An ellipsoid shell between two latitudes (degrees, −90 bottom to 90 top; longitude 0 = straight ahead), keeping
    /// the quads 'keep' says. inner > 0: also an inside surface at that fraction of the size (drawn from inside).
    static Mesh Shell(string name, Vector3 r, float latMin, float latMax, int lons, int lats, float inner,
                      System.Func<float, float, bool> keep, System.Func<Vector3, Vector3> shape)
    {
        List<Vector3> v = new List<Vector3>(); List<Vector3> n = new List<Vector3>(); List<int> tri = new List<int>();
        int sides = inner > 0f ? 2 : 1, ring = lons + 1, half = ring * (lats + 1);
        for (int side = 0; side < sides; side++)
        {
            float sc = side == 0 ? 1f : inner;
            for (int j = 0; j <= lats; j++)
            {
                float lat = Mathf.Lerp(latMin, latMax, j / (float)lats) * Mathf.Deg2Rad;
                for (int i = 0; i <= lons; i++)
                {
                    float lon = (i * 360f / lons - 180f) * Mathf.Deg2Rad;
                    Vector3 u = new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon));
                    Vector3 p = new Vector3(u.x * r.x, u.y * r.y, u.z * r.z) * sc;
                    Vector3 nn = new Vector3(u.x / r.x, u.y / r.y, u.z / r.z).normalized;
                    if (shape != null) p = shape(p);
                    v.Add(p); n.Add(side == 0 ? nn : -nn);
                }
            }
        }
        for (int j = 0; j < lats; j++)
            for (int i = 0; i < lons; i++)
            {
                float latC = Mathf.Lerp(latMin, latMax, (j + 0.5f) / lats), lonC = (i + 0.5f) * 360f / lons - 180f;
                if (!keep(latC, lonC)) continue;
                int a0 = j * ring + i, a1 = a0 + 1, b0 = a0 + ring, b1 = b0 + 1;
                Quad(v, tri, a0, a1, b0, b1, 0);                                                     // outside (clockwise, as Unity draws)
                if (sides == 2) Quad(v, tri, a0, a1, b0, b1, half, true);                            // inside
            }
        return Build(name, v, n, tri);
    }

    /// Two triangles for the quad a0 a1 (a row) / b0 b1 (the row above), facing out (or in); a corner squeezed to a
    /// point (a pole) gives one triangle, not a flat one.
    static void Quad(List<Vector3> v, List<int> tri, int a0, int a1, int b0, int b1, int off, bool inward = false)
    {
        Tri(v, tri, off + a0, off + (inward ? b0 : a1), off + (inward ? a1 : b0));
        Tri(v, tri, off + a1, off + (inward ? b0 : b1), off + (inward ? b1 : b0));
    }

    static void Tri(List<Vector3> v, List<int> tri, int a, int b, int c)
    {
        if (Vector3.Cross(v[b] - v[a], v[c] - v[a]).sqrMagnitude < 1e-14f) return;
        tri.Add(a); tri.Add(b); tri.Add(c);
    }

    /// A thin slab with rounded front corners (the cap's peak), lying flat, its back edge on the origin.
    static Mesh Slab(string name, float w, float d, float t)
    {
        List<Vector3> outline = new List<Vector3>();
        const int arc = 8;
        for (int i = 0; i <= arc; i++)
        {
            float a = Mathf.Lerp(180f, 0f, i / (float)arc) * Mathf.Deg2Rad;
            outline.Add(new Vector3(Mathf.Cos(a) * w * 0.5f, 0f, Mathf.Sin(a) * d));      // a half-ellipse out the front
        }
        List<Vector3> v = new List<Vector3>(); List<Vector3> n = new List<Vector3>(); List<int> tri = new List<int>();
        int c = outline.Count;
        // top and bottom faces (fans from the back edge's middle)
        for (int f = 0; f < 2; f++)
        {
            float y = f == 0 ? t * 0.5f : -t * 0.5f;
            int baseI = v.Count;
            v.Add(new Vector3(0f, y, 0f)); n.Add(f == 0 ? Vector3.up : Vector3.down);
            foreach (Vector3 p in outline) { v.Add(new Vector3(p.x, y, p.z)); n.Add(f == 0 ? Vector3.up : Vector3.down); }
            for (int i = 0; i < c - 1; i++)
            {
                if (f == 0) { tri.Add(baseI); tri.Add(baseI + 1 + i); tri.Add(baseI + 1 + i + 1); }
                else { tri.Add(baseI); tri.Add(baseI + 1 + i + 1); tri.Add(baseI + 1 + i); }
            }
        }
        // the rim
        int rim = v.Count;
        for (int i = 0; i < c; i++)
        {
            Vector3 p = outline[i];
            Vector3 o = new Vector3(p.x, 0f, p.z).normalized; if (o.sqrMagnitude < 0.5f) o = Vector3.forward;
            v.Add(new Vector3(p.x, t * 0.5f, p.z)); n.Add(o);
            v.Add(new Vector3(p.x, -t * 0.5f, p.z)); n.Add(o);
        }
        for (int i = 0; i < c - 1; i++)
        {
            int a = rim + i * 2, b = a + 2;
            tri.Add(a); tri.Add(a + 1); tri.Add(b); tri.Add(b); tri.Add(a + 1); tri.Add(b + 1);
        }
        return Build(name, v, n, tri);
    }

    static Mesh Build(string name, List<Vector3> v, List<Vector3> n, List<int> tri)
    {
        Mesh m = new Mesh { name = name };
        m.vertices = v.ToArray();
        m.normals = n.ToArray();
        m.triangles = tri.ToArray();
        m.RecalculateBounds();
        return m;
    }
}
