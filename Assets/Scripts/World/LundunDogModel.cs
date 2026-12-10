using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

/// G8.7a: dogs, built in code. Real-world sizes (the town's people are normal adult height, hips at 0.97 m), so a
/// spaniel comes up to a man's knee and a shepherd to his upper thigh.
/// Each dog is a little rig of bones (body, head-and-neck, tail, four legs of two parts), every part a smooth lofted
/// shape (rings of an ellipse along a spine, like a modeller's "loft"), painted per triangle from one shared palette,
/// so every dog in the city draws with the same material. About 1,000 triangles a dog.
/// Pose() animates it in code each frame: a walk/trot, a gallop when running, sitting, sniffing (nose down, quick
/// little bobs), barking (a jerk of the head), a lunge for a bite, a limp, looking at things, a wagging or tucked tail,
/// panting (the tongue out after a run), and a hop when hit.
public class LundunDogModel : MonoBehaviour
{
    // ------------------------------------------------------------------ breeds
    public enum Breed { Spaniel, Shepherd, Rottie, Staffy, Labrador, Terrier }
    public enum Kit { None, Collar, SnifferHarness, PoliceHarness, GuardCollar }

    class Spec
    {
        public float H, L, D, W;          // withers height, body length, chest depth, body width (metres)
        public float neck, head, snout;   // lengths
        public float headW, snoutW;
        public float legR;                // leg thickness (radius at the top of the forearm)
        public int ears;                  // 0 floppy, 1 pricked, 2 rose (small, folded back)
        public float earLen;
        public int tail;                  // 0 straight/feathered, 1 long bushy (low), 2 short, 3 thin whip, 4 otter, 5 up-carried
        public float slope;               // the back sloping down to the rump (shepherds)
        public float tuck;                // the belly tucked up at the waist
        public float barkPitch;
    }

    /// Heads a touch bigger than life (they read from the game camera's distance).
    const float HeadScale = 1.18f;

    static Spec Of(Breed b)
    {
        Spec s = Raw(b);
        s.headW *= HeadScale; s.snoutW *= HeadScale; s.head *= HeadScale; s.snout *= HeadScale; s.earLen *= HeadScale;
        return s;
    }

    static Spec Raw(Breed b)
    {
        switch (b)
        {
            case Breed.Spaniel:  return new Spec { H = 0.49f, L = 0.60f, D = 0.25f, W = 0.20f, neck = 0.17f, head = 0.13f, snout = 0.10f, headW = 0.10f, snoutW = 0.055f, legR = 0.032f, ears = 0, earLen = 0.17f, tail = 0, slope = 0.01f, tuck = 0.07f, barkPitch = 1.15f };
            case Breed.Shepherd: return new Spec { H = 0.63f, L = 0.80f, D = 0.31f, W = 0.24f, neck = 0.23f, head = 0.15f, snout = 0.13f, headW = 0.12f, snoutW = 0.06f, legR = 0.040f, ears = 1, earLen = 0.12f, tail = 1, slope = 0.07f, tuck = 0.08f, barkPitch = 0.85f };
            case Breed.Rottie:   return new Spec { H = 0.62f, L = 0.72f, D = 0.35f, W = 0.30f, neck = 0.18f, head = 0.16f, snout = 0.085f, headW = 0.16f, snoutW = 0.085f, legR = 0.047f, ears = 2, earLen = 0.07f, tail = 2, slope = 0.01f, tuck = 0.04f, barkPitch = 0.75f };
            case Breed.Staffy:   return new Spec { H = 0.40f, L = 0.48f, D = 0.25f, W = 0.25f, neck = 0.12f, head = 0.13f, snout = 0.065f, headW = 0.14f, snoutW = 0.075f, legR = 0.038f, ears = 2, earLen = 0.06f, tail = 3, slope = 0f, tuck = 0.05f, barkPitch = 1f };
            case Breed.Labrador: return new Spec { H = 0.56f, L = 0.68f, D = 0.30f, W = 0.25f, neck = 0.18f, head = 0.14f, snout = 0.10f, headW = 0.13f, snoutW = 0.07f, legR = 0.040f, ears = 0, earLen = 0.10f, tail = 4, slope = 0f, tuck = 0.04f, barkPitch = 0.95f };
            default:             return new Spec { H = 0.29f, L = 0.36f, D = 0.16f, W = 0.14f, neck = 0.09f, head = 0.09f, snout = 0.06f, headW = 0.075f, snoutW = 0.04f, legR = 0.022f, ears = 1, earLen = 0.06f, tail = 5, slope = 0f, tuck = 0.04f, barkPitch = 1.5f };
        }
    }

    // ------------------------------------------------------------------ the palette (one texture, one material for every dog)
    public const int White = 0, Liver = 1, Tan = 2, Black = 3, Rust = 4, Brindle = 5, BlueGrey = 6, Fawn = 7, YellowLab = 8, Chocolate = 9,
        Wheaten = 10, TerrierGrey = 11, Nose = 12, Eye = 13, Tongue = 14, HiVis = 15, Silver = 16, HarnessBlack = 17, CollarRed = 18,
        CollarBlue = 19, CollarGreen = 20, CollarPink = 21, Leash = 22, DarkMuzzle = 23, Wood = 24, PoliceBlue = 25, BrindleDark = 26, Pad = 27;
    static readonly Color[] Palette =
    {
        new Color(0.92f, 0.90f, 0.86f), new Color(0.36f, 0.17f, 0.10f), new Color(0.71f, 0.47f, 0.24f), new Color(0.075f, 0.068f, 0.062f),
        new Color(0.56f, 0.29f, 0.12f), new Color(0.38f, 0.27f, 0.17f), new Color(0.37f, 0.39f, 0.43f), new Color(0.79f, 0.61f, 0.39f),
        new Color(0.87f, 0.73f, 0.47f), new Color(0.31f, 0.19f, 0.12f), new Color(0.86f, 0.79f, 0.62f), new Color(0.56f, 0.56f, 0.54f),
        new Color(0.03f, 0.03f, 0.03f), new Color(0.06f, 0.035f, 0.02f), new Color(0.86f, 0.42f, 0.47f), new Color(0.84f, 0.95f, 0.08f),
        new Color(0.78f, 0.8f, 0.83f), new Color(0.10f, 0.10f, 0.12f), new Color(0.70f, 0.10f, 0.10f), new Color(0.16f, 0.32f, 0.76f),
        new Color(0.10f, 0.55f, 0.30f), new Color(0.86f, 0.36f, 0.60f), new Color(0.16f, 0.12f, 0.10f), new Color(0.13f, 0.11f, 0.09f),
        new Color(0.45f, 0.32f, 0.20f), new Color(0.10f, 0.20f, 0.50f), new Color(0.17f, 0.12f, 0.08f), new Color(0.12f, 0.10f, 0.10f),
    };
    const int PalW = 8, PalH = 4;
    static Texture2D palette;
    static Material shared;

    public static Material SharedMaterial
    {
        get
        {
            if (shared != null) return shared;
            palette = new Texture2D(PalW, PalH, TextureFormat.RGBA32, false, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "DogPalette" };
            Color[] px = new Color[PalW * PalH];
            for (int i = 0; i < px.Length; i++) px[i] = i < Palette.Length ? Palette[i] : Color.magenta;
            palette.SetPixels(px); palette.Apply(false, true);
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            shared = new Material(sh != null ? sh : Shader.Find("Standard")) { name = "Dog", enableInstancing = true };
            if (shared.HasProperty("_BaseMap")) shared.SetTexture("_BaseMap", palette);
            shared.mainTexture = palette;
            if (shared.HasProperty("_BaseColor")) shared.SetColor("_BaseColor", Color.white);
            if (shared.HasProperty("_Smoothness")) shared.SetFloat("_Smoothness", 0.28f);
            return shared;
        }
    }

    public static Vector2 UV(int c) { return new Vector2((c % PalW + 0.5f) / PalW, (c / PalW + 0.5f) / PalH); }

    // ------------------------------------------------------------------ a dog
    public Breed breed { get; private set; }
    public int coat { get; private set; }            // the main colour (breeds with variants)
    public float Height { get { return spec.H; } }
    public float BarkPitch { get { return spec.barkPitch; } }
    public Transform Collar { get; private set; }    // where a lead clips on
    public Transform Mouth { get; private set; }

    Spec spec;
    Transform model, body, head, tail, tongue;
    readonly Transform[] upper = new Transform[4], lower = new Transform[4];   // FL, FR, BL, BR
    float upperLen, lowerLen;
    Vector3 bodyRest, headRest, tailRest;
    readonly float[] hindRestU = { 0f, 0f, 14f, 14f }, hindRestL = { 0f, 0f, -22f, -22f };
    readonly List<Renderer> rends = new List<Renderer>();

    public static LundunDogModel Make(Transform parent, Breed b, int coatColour, Kit kit, int collarColour, int seed)
    {
        GameObject g = new GameObject("Model");
        g.transform.SetParent(parent, false);
        LundunDogModel m = g.AddComponent<LundunDogModel>();
        m.Build(b, coatColour, kit, collarColour, seed);
        return m;
    }

    /// A coat for this breed (the variants people actually walk round London).
    public static int RandomCoat(Breed b, System.Random r)
    {
        switch (b)
        {
            case Breed.Staffy: { int[] c = { Brindle, BlueGrey, Black, Fawn, Brindle, Black }; return c[r.Next(c.Length)]; }
            case Breed.Labrador: { int[] c = { YellowLab, YellowLab, Black, Chocolate }; return c[r.Next(c.Length)]; }
            case Breed.Terrier: { int[] c = { White, Wheaten, TerrierGrey }; return c[r.Next(c.Length)]; }
            case Breed.Spaniel: return r.Next(4) == 0 ? Black : Liver;
            default: return 0;
        }
    }

    // ------------------------------------------------------------------ building
    int seed;
    float noiseX, noiseZ;

    void Build(Breed b, int coatColour, Kit kit, int collarColour, int sd)
    {
        breed = b; coat = coatColour; spec = Of(b); seed = sd;
        System.Random r = new System.Random(sd);
        noiseX = (float)r.NextDouble() * 100f; noiseZ = (float)r.NextDouble() * 100f;
        float H = spec.H, L = spec.L, D = spec.D, W = spec.W;
        model = transform;

        // bones
        body = Bone("Body", model, new Vector3(0f, H - D * 0.5f, 0f));
        float attachY = D * 0.5f - D * 0.36f;                                      // shoulders and hips, in body space
        float legLen = H - D * 0.36f;
        upperLen = legLen * 0.5f; lowerLen = legLen * 0.5f;
        float fz = L * 0.5f - D * 0.32f, bz = -L * 0.5f + D * 0.30f, lx = W * 0.5f - spec.legR * 1.1f;
        Vector3[] at = { new Vector3(-lx, attachY, fz), new Vector3(lx, attachY, fz), new Vector3(-lx, attachY, bz), new Vector3(lx, attachY, bz) };
        for (int i = 0; i < 4; i++)
        {
            upper[i] = Bone(i < 2 ? "ArmUpper" : "LegUpper", body, at[i]);
            lower[i] = Bone(i < 2 ? "ArmLower" : "LegLower", upper[i], new Vector3(0f, -upperLen, 0f));
        }
        head = Bone("Head", body, new Vector3(0f, D * 0.26f, L * 0.5f - D * 0.16f));
        tail = Bone("Tail", body, new Vector3(0f, D * 0.36f, -L * 0.5f + 0.01f));
        bodyRest = body.localPosition; headRest = head.localPosition; tailRest = tail.localPosition;

        // shapes
        Part(body, BodyShape(kit), true);
        Part(head, HeadShape(kit, collarColour), true);
        Part(tail, TailShape(), false);
        for (int i = 0; i < 4; i++)
        {
            Part(upper[i], LegShape(i, true), i >= 2);
            Part(lower[i], LegShape(i, false), false);
        }
        // the tongue (shown when panting)
        tongue = new GameObject("Tongue").transform;
        tongue.SetParent(head, false);
        Part(tongue, TongueShape(), false);
        tongue.gameObject.SetActive(false);

        if (kit == Kit.PoliceHarness || kit == Kit.SnifferHarness) HarnessText(kit);
        for (int i = 0; i < 4; i++) Rest(i);
    }

    static Transform Bone(string name, Transform parent, Vector3 at)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = at;
        return t;
    }

    void Part(Transform bone, Mesh mesh, bool shadows)
    {
        if (mesh == null) return;
        bone.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = bone.gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = SharedMaterial;
        mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = true;
        rends.Add(mr);
    }

    void HarnessText(Kit kit)
    {
        float D = spec.D, W = spec.W, L = spec.L;
        for (int s = -1; s <= 1; s += 2)
        {
            GameObject g = new GameObject("PoliceTag");
            g.transform.SetParent(body, false);
            g.transform.localPosition = new Vector3(s * (W * 0.5f + 0.012f), D * 0.08f, L * 0.12f);
            g.transform.localRotation = Quaternion.Euler(0f, s > 0 ? -90f : 90f, 0f);
            TextMeshPro t = g.AddComponent<TextMeshPro>();
            if (LundunHud.Instance != null && LundunHud.Instance.FontAsset != null) t.font = LundunHud.Instance.FontAsset;
            t.text = "POLICE"; t.fontSize = 0.55f; t.fontStyle = FontStyles.Bold;
            t.color = kit == Kit.SnifferHarness ? new Color(0.05f, 0.05f, 0.1f) : Color.white;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(0.3f, 0.08f);
            MeshRenderer mr = g.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    // ------------------------------------------------------------------ colouring
    float Noise(float a, float b, float scale) { return Mathf.PerlinNoise(noiseX + a * scale, noiseZ + b * scale); }

    /// The colour of a body triangle: p in body space, n its normal.
    int BodyColour(Vector3 p, Vector3 n, Kit kit)
    {
        float L = spec.L, D = spec.D;
        float zf = p.z / L + 0.5f;                       // 0 rump … 1 chest
        // harnesses and their straps first
        if (kit == Kit.SnifferHarness || kit == Kit.PoliceHarness)
        {
            bool girth = zf > 0.58f && zf < 0.74f;
            bool saddle = zf > 0.5f && zf < 0.8f && p.y > D * 0.05f;
            bool chest = zf > 0.9f && p.y < D * 0.1f && p.y > -D * 0.3f;
            if (girth || saddle || chest)
            {
                if (kit == Kit.SnifferHarness) return (zf > 0.64f && zf < 0.68f) ? Silver : HiVis;
                return (saddle && Mathf.Abs(p.y - D * 0.08f) < D * 0.1f && Mathf.Abs(n.x) > 0.6f) ? PoliceBlue : HarnessBlack;
            }
        }
        switch (breed)
        {
            case Breed.Spaniel:
                if (p.y > -D * 0.05f && Noise(p.x * 0.5f, p.z, 6f) + Noise(p.z, p.y, 3f) * 0.4f > 0.68f) return coat;
                if (zf < 0.22f && p.y > 0f) return coat;                               // the patch over the rump
                return White;
            case Breed.Shepherd:
                if (n.y > 0.12f && zf > 0.08f && zf < 0.82f) return Black;              // the saddle
                return Tan;
            case Breed.Rottie:
                if (zf > 0.84f && p.y < -D * 0.05f && Mathf.Abs(p.x) < spec.W * 0.3f) return Rust;   // chest markings
                return Black;
            case Breed.Staffy:
                if (zf > 0.8f && p.y < D * 0.05f && Mathf.Abs(p.x) < spec.W * 0.28f) return White;  // the blaze down the chest
                if (coat == Brindle) return Stripe(p) ? BrindleDark : Brindle;
                return coat;
            case Breed.Labrador:
                return coat;
            default:
                if (coat == White && n.y > 0.3f && zf > 0.25f && zf < 0.6f && Noise(p.x, p.z, 8f) > 0.6f) return Wheaten;
                return coat;
        }
    }

    bool Stripe(Vector3 p) { return Mathf.Sin(p.z * 90f + p.y * 30f + Noise(p.x, p.y, 9f) * 4f) > 0.35f; }

    int HeadColour(Vector3 p, Vector3 n, int part)        // part: 0 neck, 1 skull, 2 snout, 3 ears
    {
        bool lowerSnout = part == 2 && p.y < -0.0f;
        switch (breed)
        {
            case Breed.Spaniel:
                if (part == 3) return coat;
                if (part == 1 && Mathf.Abs(p.x) < spec.headW * 0.18f && n.y > 0.3f) return White;    // the blaze
                if (part == 2) return Mathf.Abs(p.x) < spec.snoutW * 0.6f && n.y > 0.2f ? White : (p.y < 0f ? White : coat);
                if (part == 1) return coat;
                return Noise(p.x, p.y, 7f) > 0.55f ? coat : White;
            case Breed.Shepherd:
                if (part == 2) return Black;                                                   // black muzzle
                if (part == 3) return n.z > 0.5f ? Tan : Black;
                if (part == 1 && n.y > 0.6f) return Black;
                return Tan;
            case Breed.Rottie:
                if (part == 2 && (lowerSnout || Mathf.Abs(n.x) > 0.55f)) return Rust;
                return Black;
            case Breed.Staffy:
                if (part == 2 && p.y < 0f) return coat == Fawn ? DarkMuzzle : White;
                if (part == 0 && p.y < -0.02f) return White;
                if (coat == Brindle) return Stripe(p) ? BrindleDark : Brindle;
                return coat;
            case Breed.Labrador:
                return coat;
            default:
                if (part == 3 && coat == White) return Wheaten;
                return coat;
        }
    }

    int LegColour(int leg, Vector3 p, bool top)
    {
        float frac = top ? 0f : Mathf.Clamp01(-p.y / Mathf.Max(0.01f, lowerLen));
        switch (breed)
        {
            case Breed.Spaniel: return White;
            case Breed.Shepherd: return Tan;
            case Breed.Rottie: return !top && frac > 0.35f ? Rust : Black;
            case Breed.Staffy:
                if (!top && frac > 0.7f && (seed % 3 == 0)) return White;                     // white socks, sometimes
                return coat == Brindle ? (Stripe(p) ? BrindleDark : Brindle) : coat;
            default: return coat;
        }
    }

    int TailColour(Vector3 p, Vector3 n, float t)
    {
        switch (breed)
        {
            case Breed.Spaniel: return t > 0.6f ? White : coat;
            case Breed.Shepherd: return n.y > 0f || t > 0.75f ? Black : Tan;
            case Breed.Rottie: return Black;
            default: return coat == Brindle ? BrindleDark : coat;
        }
    }

    // ------------------------------------------------------------------ the shapes
    class Builder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<int> tri = new List<int>();
        public readonly List<int> col = new List<int>();         // per triangle
        public System.Func<Vector3, Vector3, int> paint;

        /// A smooth tube through rings (centre, half-width, half-height), each ring square to the spine.
        public void Loft(Vector3[] c, float[] rx, float[] ry, int seg, bool capStart, bool capEnd, System.Func<Vector3, Vector3, int> p)
        {
            int baseIndex = v.Count, n = c.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 t = i == 0 ? c[1] - c[0] : i == n - 1 ? c[n - 1] - c[n - 2] : c[i + 1] - c[i - 1];
                t.Normalize();
                Vector3 right = Vector3.right;
                if (Mathf.Abs(Vector3.Dot(t, right)) > 0.95f) right = Vector3.forward;
                Vector3 up = Vector3.Cross(t, right).normalized;
                right = Vector3.Cross(up, t).normalized;
                for (int k = 0; k < seg; k++)
                {
                    float a = (k / (float)seg) * Mathf.PI * 2f;
                    v.Add(c[i] + right * Mathf.Cos(a) * rx[i] + up * Mathf.Sin(a) * ry[i]);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < seg; k++)
                {
                    int a = baseIndex + i * seg + k, b = baseIndex + i * seg + (k + 1) % seg;
                    int c2 = a + seg, d = b + seg;
                    Add(a, b, c2, p); Add(b, d, c2, p);            // clockwise from outside (Unity's front faces)
                }
            if (capStart) { int ci = v.Count; v.Add(c[0]); for (int k = 0; k < seg; k++) Add(ci, baseIndex + (k + 1) % seg, baseIndex + k, p); }
            if (capEnd) { int ci = v.Count; v.Add(c[n - 1]); int r0 = baseIndex + (n - 1) * seg; for (int k = 0; k < seg; k++) Add(ci, r0 + k, r0 + (k + 1) % seg, p); }
        }

        void Add(int a, int b, int c, System.Func<Vector3, Vector3, int> p)
        {
            tri.Add(a); tri.Add(b); tri.Add(c);
            Vector3 cen = (v[a] + v[b] + v[c]) / 3f;
            Vector3 nrm = Vector3.Cross(v[b] - v[a], v[c] - v[a]).normalized;
            col.Add(p(cen, nrm));
        }

        /// An ellipsoid (a loft of rings).
        public void Blob(Vector3 centre, Vector3 r, int rings, int seg, System.Func<Vector3, Vector3, int> p)
        {
            Vector3[] c = new Vector3[rings]; float[] rx = new float[rings], ry = new float[rings];
            for (int i = 0; i < rings; i++)
            {
                float t = (i + 0.5f) / rings * 2f - 1f;                       // -1..1 along z
                float s = Mathf.Sqrt(Mathf.Max(0.02f, 1f - t * t));
                c[i] = centre + new Vector3(0f, 0f, t * r.z); rx[i] = r.x * s; ry[i] = r.y * s;
            }
            Loft(c, rx, ry, seg, true, true, p);
        }

        /// Outward smooth normals on the welded shape, then every triangle gets its own three corners (so each can
        /// take one palette colour with no blending), keeping the smooth normals.
        public Mesh ToMesh(string name)
        {
            Vector3[] nrm = new Vector3[v.Count];
            for (int i = 0; i < tri.Count; i += 3)
            {
                Vector3 f = Vector3.Cross(v[tri[i + 1]] - v[tri[i]], v[tri[i + 2]] - v[tri[i]]);
                nrm[tri[i]] += f; nrm[tri[i + 1]] += f; nrm[tri[i + 2]] += f;
            }
            var pos = new List<Vector3>(tri.Count); var nn = new List<Vector3>(tri.Count); var uv = new List<Vector2>(tri.Count);
            var idx = new int[tri.Count];
            for (int i = 0; i < tri.Count; i++)
            {
                pos.Add(v[tri[i]]); nn.Add(nrm[tri[i]].sqrMagnitude > 0f ? nrm[tri[i]].normalized : Vector3.up);
                uv.Add(UV(col[i / 3])); idx[i] = i;
            }
            Mesh m = new Mesh { name = name };
            m.SetVertices(pos); m.SetNormals(nn); m.SetUVs(0, uv); m.SetTriangles(idx, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    Mesh BodyShape(Kit kit)
    {
        float L = spec.L, D = spec.D, W = spec.W;
        // the barrel, rump to chest: (along 0..1, half-width ×, half-depth ×, centre lift × D)
        float[,] prof =
        {
            { 0.00f, 0.55f, 0.55f, 0.06f }, { 0.07f, 0.85f, 0.80f, 0.04f }, { 0.18f, 0.93f, 0.86f, 0.03f },
            { 0.34f, 0.84f, 0.74f, 0.08f }, { 0.50f, 0.88f, 0.86f, 0.04f }, { 0.66f, 0.96f, 0.97f, 0.00f },
            { 0.80f, 1.00f, 1.00f, -0.02f }, { 0.91f, 0.92f, 0.90f, -0.01f }, { 0.98f, 0.70f, 0.66f, 0.02f }, { 1.00f, 0.40f, 0.40f, 0.04f },
        };
        int n = prof.GetLength(0);
        Vector3[] c = new Vector3[n]; float[] rx = new float[n], ry = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = prof[i, 0];
            float tuckLift = i == 3 ? spec.tuck : i == 2 || i == 4 ? spec.tuck * 0.5f : 0f;           // the waist tucks up
            float slopeDrop = (1f - t) * spec.slope;                                                     // the back slopes to the rump
            c[i] = new Vector3(0f, prof[i, 3] * D + tuckLift * 0.5f - slopeDrop, (t - 0.5f) * L);
            rx[i] = W * 0.5f * prof[i, 1];
            ry[i] = D * 0.5f * prof[i, 2] - tuckLift * 0.5f;
        }
        Builder b = new Builder();
        b.Loft(c, rx, ry, 12, true, true, (p, nn) => BodyColour(p, nn, kit));
        // the haunches (rounder thighs at the top of the back legs) and the shoulders
        for (int s = -1; s <= 1; s += 2)
        {
            b.Blob(new Vector3(s * W * 0.33f, -D * 0.06f - spec.slope * 0.8f, -L * 0.5f + D * 0.32f), new Vector3(W * 0.2f, D * 0.36f, D * 0.32f), 5, 8, (p, nn) => BodyColour(p, nn, kit));
            b.Blob(new Vector3(s * W * 0.36f, -D * 0.04f, L * 0.5f - D * 0.34f), new Vector3(W * 0.16f, D * 0.32f, D * 0.24f), 5, 8, (p, nn) => BodyColour(p, nn, kit));
        }
        return b.ToMesh("DogBody");
    }

    Mesh HeadShape(Kit kit, int collarColour)
    {
        float D = spec.D, hw = spec.headW, sw = spec.snoutW, hl = spec.head, sl = spec.snout;
        Builder b = new Builder();
        // the neck: up and forward from the chest
        Vector3 neckTop = new Vector3(0f, spec.neck * 0.62f, spec.neck * 0.7f);
        b.Loft(new[] { new Vector3(0f, -D * 0.12f, -D * 0.12f), Vector3.zero, neckTop * 0.55f, neckTop },
               new[] { spec.W * 0.38f, spec.W * 0.34f, hw * 0.56f, hw * 0.5f }, new[] { D * 0.4f, D * 0.36f, hw * 0.66f, hw * 0.55f }, 10, false, false,
               (p, nn) => HeadColour(p, nn, 0));
        // collar (or the harness's neck strap)
        if (kit != Kit.None)
        {
            int cc = kit == Kit.SnifferHarness ? HiVis : kit == Kit.PoliceHarness ? HarnessBlack : collarColour;
            Vector3 cp = neckTop * 0.42f;
            Vector3 dir = neckTop.normalized * 0.012f;
            b.Loft(new[] { cp - dir, cp + dir }, new[] { spec.W * 0.33f, spec.W * 0.33f }, new[] { hw * 0.56f, hw * 0.56f }, 10, false, false, (p, nn) => cc);
            Collar = Bone("CollarPoint", head, cp + new Vector3(0f, hw * 0.5f, 0f));
        }
        else Collar = Bone("CollarPoint", head, neckTop * 0.42f);
        // the skull
        Vector3 skull = neckTop + new Vector3(0f, hw * 0.16f, hl * 0.32f);
        b.Blob(skull, new Vector3(hw * 0.56f, hw * 0.52f, hl * 0.62f), 6, 10, (p, nn) => HeadColour(p, nn, 1));
        // the muzzle, tapering to the nose
        Vector3 s0 = skull + new Vector3(0f, -hw * 0.12f, hl * 0.42f), s1 = s0 + new Vector3(0f, -hw * 0.06f, sl);
        b.Loft(new[] { s0, Vector3.Lerp(s0, s1, 0.45f), s1 }, new[] { sw * 0.62f, sw * 0.55f, sw * 0.42f }, new[] { sw * 0.55f, sw * 0.5f, sw * 0.4f }, 10, false, true,
               (p, nn) => HeadColour(p - skull, nn, 2));
        b.Blob(s1 + new Vector3(0f, sw * 0.18f, 0.005f), new Vector3(sw * 0.3f, sw * 0.22f, sw * 0.18f), 3, 8, (p, nn) => Nose);
        Mouth = Bone("MouthPoint", head, s1 - new Vector3(0f, sw * 0.3f, sw * 0.1f));
        // eyes
        for (int s = -1; s <= 1; s += 2)
            b.Blob(skull + new Vector3(s * hw * 0.32f, hw * 0.12f, hl * 0.38f), new Vector3(hw * 0.07f, hw * 0.07f, hw * 0.05f), 3, 6, (p, nn) => Eye);
        // ears
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 root = skull + new Vector3(s * hw * 0.38f, hw * 0.36f, -hl * 0.12f);
            float e = spec.earLen;
            if (spec.ears == 0)            // floppy: hanging down the side of the head
            {
                Vector3 a = root + new Vector3(s * hw * 0.12f, 0f, 0f), m = a + new Vector3(s * hw * 0.06f, -e * 0.5f, -e * 0.05f), z = a + new Vector3(s * hw * 0.04f, -e, -e * 0.08f);
                b.Loft(new[] { a, m, z }, new[] { 0.014f, 0.014f, 0.01f }, new[] { e * 0.28f, e * 0.34f, e * 0.2f }, 8, true, true, (p, nn) => HeadColour(p, nn, 3));
            }
            else if (spec.ears == 1)       // pricked: up and a little out
            {
                Vector3 a = root, z = root + new Vector3(s * e * 0.28f, e, -e * 0.1f);
                b.Loft(new[] { a, Vector3.Lerp(a, z, 0.5f), z }, new[] { e * 0.36f, e * 0.24f, 0.004f }, new[] { 0.012f, 0.01f, 0.004f }, 6, true, false, (p, nn) => HeadColour(p, nn, 3));
            }
            else                           // rose: small, folded back
            {
                Vector3 a = root, z = root + new Vector3(s * e * 0.6f, e * 0.45f, -e * 0.7f);
                b.Loft(new[] { a, z }, new[] { e * 0.45f, 0.004f }, new[] { 0.012f, 0.004f }, 6, true, false, (p, nn) => HeadColour(p, nn, 3));
            }
        }
        return b.ToMesh("DogHead");
    }

    Mesh TongueShape()
    {
        Builder b = new Builder();
        Vector3 s = Mouth != null ? Mouth.localPosition : Vector3.zero;
        b.Loft(new[] { s + new Vector3(0f, 0.005f, -0.02f), s + new Vector3(0f, -0.03f, 0.005f), s + new Vector3(0f, -0.06f, 0f) },
               new[] { spec.snoutW * 0.3f, spec.snoutW * 0.32f, spec.snoutW * 0.22f }, new[] { 0.006f, 0.006f, 0.005f }, 6, false, true, (p, nn) => Tongue);
        return b.ToMesh("DogTongue");
    }

    Mesh TailShape()
    {
        float D = spec.D;
        Vector3[] c; float[] r;
        switch (spec.tail)
        {
            case 1:  c = new[] { Vector3.zero, new Vector3(0f, -0.08f, -0.12f), new Vector3(0f, -0.22f, -0.2f), new Vector3(0f, -0.33f, -0.2f), new Vector3(0f, -0.38f, -0.15f) };
                     r = new[] { 0.035f, 0.05f, 0.055f, 0.045f, 0.015f }; break;                            // long and bushy, carried low
            case 2:  c = new[] { Vector3.zero, new Vector3(0f, 0.02f, -0.05f), new Vector3(0f, 0.03f, -0.08f) }; r = new[] { 0.03f, 0.025f, 0.012f }; break;
            case 3:  c = new[] { Vector3.zero, new Vector3(0f, -0.04f, -0.1f), new Vector3(0f, -0.1f, -0.18f), new Vector3(0f, -0.16f, -0.22f) }; r = new[] { 0.022f, 0.016f, 0.01f, 0.004f }; break;
            case 4:  c = new[] { Vector3.zero, new Vector3(0f, -0.03f, -0.12f), new Vector3(0f, -0.1f, -0.25f), new Vector3(0f, -0.18f, -0.33f) }; r = new[] { 0.035f, 0.03f, 0.02f, 0.008f }; break;
            case 5:  c = new[] { Vector3.zero, new Vector3(0f, 0.06f, -0.03f), new Vector3(0f, 0.11f, -0.03f) }; r = new[] { 0.015f, 0.012f, 0.005f }; break;
            default: c = new[] { Vector3.zero, new Vector3(0f, 0.01f, -0.1f), new Vector3(0f, -0.02f, -0.2f), new Vector3(0f, -0.06f, -0.27f) }; r = new[] { 0.025f, 0.03f, 0.028f, 0.01f }; break;
        }
        float k = spec.H / 0.6f;
        for (int i = 0; i < c.Length; i++) { c[i] *= k; r[i] *= Mathf.Max(0.6f, k); }
        Builder b = new Builder();
        int n = c.Length;
        b.Loft(c, r, r, 8, true, true, (p, nn) => TailColour(p, nn, Mathf.Clamp01(p.magnitude / Mathf.Max(0.01f, c[n - 1].magnitude))));
        return b.ToMesh("DogTail");
    }

    Mesh LegShape(int leg, bool top)
    {
        float R = spec.legR;
        bool hind = leg >= 2;
        Builder b = new Builder();
        if (top)
        {
            float rt = hind ? R * 1.9f : R * 1.45f;                // thigh / upper arm, thick at the top
            b.Loft(new[] { new Vector3(0f, 0.03f, 0f), new Vector3(0f, -upperLen * 0.35f, hind ? -R * 0.4f : 0f), new Vector3(0f, -upperLen, 0f) },
                   new[] { rt * 0.9f, rt, R * 1.05f }, new[] { rt * 1.2f, rt * 1.25f, R * 1.15f }, 8, true, true, (p, nn) => LegColour(leg, p, true));
        }
        else
        {
            b.Loft(new[] { new Vector3(0f, 0.01f, 0f), new Vector3(0f, -lowerLen * 0.5f, 0f), new Vector3(0f, -lowerLen + R * 0.8f, 0f) },
                   new[] { R * 1.0f, R * 0.82f, R * 0.78f }, new[] { R * 1.1f, R * 0.88f, R * 0.82f }, 8, true, false, (p, nn) => LegColour(leg, p, false));
            // the paw, a little forward
            b.Blob(new Vector3(0f, -lowerLen + R * 0.55f, R * 0.45f), new Vector3(R * 1.05f, R * 0.6f, R * 1.35f), 4, 8, (p, nn) => nn.y < -0.7f ? Pad : LegColour(leg, p, false));
        }
        return b.ToMesh(top ? "DogLegTop" : "DogLegLow");
    }

    // ------------------------------------------------------------------ posing (every frame)
    public struct Pose
    {
        public float speed;          // m/s along the ground
        public bool sit, sniff, limp, pant, cower;
        public float bark;           // 0..1: a bark's jerk (1 at the bark, falling)
        public float lunge;          // 0..1
        public float wag;            // 0 still … 1 mad wagging
        public Vector3? lookAt;      // world point
        public float hop;            // metres up (hit, jumping aside)
    }

    float phase, sitBlend, sniffBlend, cowerBlend, gallopBlend, wagT, lookYaw, lookPitch, bob;
    bool culled;

    void Rest(int i)
    {
        upper[i].localRotation = Quaternion.Euler(hindRestU[i], 0f, 0f);
        lower[i].localRotation = Quaternion.Euler(hindRestL[i], 0f, 0f);
    }

    /// Show or hide the whole dog (far away: skip the posing and the drawing).
    public void SetVisible(bool on)
    {
        if (culled == !on) return;
        culled = !on;
        foreach (Renderer r in rends) if (r != null) r.enabled = on;
    }

    public void Apply(Pose p, float dt)
    {
        if (culled) return;
        float H = spec.H;
        float stride = H * (p.speed > H * 6f ? 2.6f : 1.5f);
        phase = Mathf.Repeat(phase + p.speed / Mathf.Max(0.1f, stride) * dt, 1f);
        float moving = Mathf.Clamp01(p.speed / 0.4f);
        gallopBlend = Mathf.MoveTowards(gallopBlend, p.speed > H * 7f ? 1f : 0f, dt * 3f);
        sitBlend = Mathf.MoveTowards(sitBlend, p.sit && p.speed < 0.3f ? 1f : 0f, dt * 3.5f);
        sniffBlend = Mathf.MoveTowards(sniffBlend, p.sniff ? 1f : 0f, dt * 4f);
        cowerBlend = Mathf.MoveTowards(cowerBlend, p.cower ? 1f : 0f, dt * 4f);

        // legs: a trot (diagonal pairs) blending into a rotary gallop
        float[] trot = { 0f, 0.5f, 0.5f, 0f }, gallop = { 0f, 0.12f, 0.52f, 0.64f };
        float amp = Mathf.Lerp(24f, 42f, gallopBlend) * moving;
        for (int i = 0; i < 4; i++)
        {
            float off = Mathf.Lerp(trot[i], gallop[i], gallopBlend);
            float a = (phase + off) * Mathf.PI * 2f;
            float legAmp = (p.limp && i == 1) ? amp * 0.3f : amp;
            float swing = -legAmp * Mathf.Sin(a);
            float knee = (i < 2 ? 45f : 38f) * moving * Mathf.Max(0f, Mathf.Cos(a));
            if (p.limp && i == 1) knee = 70f;                                            // holds the sore leg up
            float u = hindRestU[i] + swing, l = hindRestL[i] + knee * (i < 2 ? 1f : -0.6f);
            // sitting: the back legs fold under, the front legs stay straight under a raised chest
            if (i >= 2) { u = Mathf.Lerp(u, -62f, sitBlend); l = Mathf.Lerp(l, 118f, sitBlend); }
            else u = Mathf.Lerp(u, 30f, sitBlend);
            if (i >= 2) u = Mathf.Lerp(u, u - 18f * cowerBlend, cowerBlend);
            upper[i].localRotation = Quaternion.Euler(u, 0f, 0f);
            lower[i].localRotation = Quaternion.Euler(l, 0f, 0f);
        }

        // the body: a bob, the gallop's flex, sitting back, crouching when scared, the lunge, the hop, a limp's lurch
        bob = moving * Mathf.Lerp(0.012f, 0.04f, gallopBlend) * H * Mathf.Sin(phase * Mathf.PI * 4f);
        float pitch = gallopBlend * moving * 6f * Mathf.Sin(phase * Mathf.PI * 2f) - sitBlend * 30f + cowerBlend * 4f;
        float roll = p.limp ? 6f * Mathf.Sin(phase * Mathf.PI * 2f) : 0f;
        float breathe = Mathf.Sin(Time.time * (p.pant ? 9f : 1.6f)) * (p.pant ? 0.006f : 0.002f) * H;
        Vector3 bp = bodyRest + new Vector3(0f, bob + breathe - sitBlend * spec.D * 0.45f - cowerBlend * spec.D * 0.35f + p.hop, p.lunge * spec.L * 0.35f);
        body.localPosition = bp;
        body.localRotation = Quaternion.Euler(pitch, 0f, roll);

        // the head: look at things, sniff the ground, jerk up to bark
        float wantYaw = 0f, wantPitch = 0f;
        if (p.lookAt.HasValue)
        {
            Vector3 local = body.InverseTransformPoint(p.lookAt.Value) - headRest;
            wantYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -70f, 70f);
            wantPitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -35f, 30f);
        }
        float sniffJig = Mathf.Sin(Time.time * 47f) * 3f + Mathf.Sin(Time.time * 13f) * 4f;
        wantPitch = Mathf.Lerp(wantPitch, 52f + sniffJig, sniffBlend);
        wantYaw = Mathf.Lerp(wantYaw, Mathf.Sin(Time.time * 1.7f) * 20f, sniffBlend);
        wantPitch += -22f * p.bark + cowerBlend * 18f + p.lunge * 12f - sitBlend * -10f;
        wantPitch += gallopBlend * moving * 10f;                                            // head lower and out when galloping
        lookYaw = Mathf.LerpAngle(lookYaw, wantYaw, 1f - Mathf.Exp(-8f * dt));
        lookPitch = Mathf.LerpAngle(lookPitch, wantPitch, 1f - Mathf.Exp(-10f * dt));
        head.localRotation = Quaternion.Euler(lookPitch - pitch * 0.5f, lookYaw, 0f);
        head.localPosition = headRest + new Vector3(0f, 0f, p.lunge * spec.L * 0.1f);

        // the tail
        wagT += dt * Mathf.Lerp(3f, 16f, p.wag);
        float tailUp = Mathf.Lerp(-12f, -38f, p.wag) + cowerBlend * 55f - sitBlend * -30f;
        if (spec.tail == 1) tailUp += 10f;
        tail.localRotation = Quaternion.Euler(tailUp, Mathf.Sin(wagT) * Mathf.Lerp(8f, 40f, p.wag), 0f);
        tail.localPosition = tailRest;

        if (tongue != null && tongue.gameObject.activeSelf != p.pant) tongue.gameObject.SetActive(p.pant);
    }
}
