using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// G8.8a Pass 4: the dockless hire scooters (ZIPR, VOLTA, SKOOT) are real now: walk up to one → RIDE (£1 to unlock in
/// Story, free in Free Roam), joystick up to go, down to brake, left/right to steer. GET OFF leaves it standing where
/// you stopped. A knocked-over one is picked up when you ride it. A car hitting you, or riding hard into a wall,
/// throws you off and leaves it on its side.
/// Where they stand is written by the dressing (Lundun → 13 / 21, and the Brixtun and Kingsmere builds) to
/// Resources/LundunScooters_City / _Brixtun / _Kingsmere. Only the ones near James are made (up to 28 at once);
/// one you leave somewhere stays there until you're far away, then goes back to the pool.
public class LundunScooters : MonoBehaviour
{
    public static LundunScooters Instance { get; private set; }
    /// James is riding one (LundunBikes.Riding counts this too, so every "on a bike?" check covers scooters).
    public static bool RidingAny { get { return Instance != null && Instance.riding != null && Instance.riding.Ridden; } }

    const float SpawnWithin = 85f, ClearBeyond = 105f, Reach = 2.0f, CrashDamagePerMs = 2.5f, MaxCrashDamage = 45f;
    const int MaxLive = 28;
    const long UnlockPrice = 1;
    static readonly string[] Brands = { "ZIPR", "VOLTA", "SKOOT" };
    static readonly Color[] BrandColours = { new Color(0.88f, 0.1f, 0.49f), new Color(0.95f, 0.42f, 0.11f), new Color(0.12f, 0.42f, 1f) };

    [Serializable] class Rec { public float x, z, fx, fz; public int brand; public bool fallen; }
    [Serializable] class RecFile { public Rec[] scooters; }
    class Spot { public Vector3 pos; public float yaw; public int brand; public bool fallen; public LundunScooter live; }

    readonly List<Spot> spots = new List<Spot>();
    readonly List<Spot> live = new List<Spot>();
    Mesh body, wheel;
    Material[] mats;
    LundunScooter riding;
    Spot ridingSpot, offered;
    Transform james;
    VehicleSystem vehicles;
    CameraFollow cam;
    GameObject buttonGo;
    TextMeshProUGUI buttonText;
    Image buttonImg;
    float nextCheck;
    bool toldHow;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AfterFirstLoad() { SceneManager.sceneLoaded += (s, m) => Ensure(); Ensure(); }
    static void Ensure()
    {
        if (FindAnyObjectByType<VehicleSystem>() == null || FindAnyObjectByType<LundunScooters>() != null) return;
        new GameObject("LundunScooters").AddComponent<LundunScooters>();
    }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }
    void OnEnable() { VehicleSystem.Entering += OnEnteringCar; VehicleSystem.Respawned += OnRespawned; }
    void OnDisable() { VehicleSystem.Entering -= OnEnteringCar; VehicleSystem.Respawned -= OnRespawned; }

    void Start()
    {
        vehicles = FindAnyObjectByType<VehicleSystem>();
        cam = FindAnyObjectByType<CameraFollow>();
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc != null) james = pc.transform;
        foreach (string file in new[] { "LundunScooters_City", "LundunScooters_Brixtun", "LundunScooters_Kingsmere" })
        {
            TextAsset t = Resources.Load<TextAsset>(file);
            if (t == null) continue;
            RecFile f = JsonUtility.FromJson<RecFile>(t.text);
            if (f == null || f.scooters == null) continue;
            foreach (Rec r in f.scooters)
                spots.Add(new Spot { pos = new Vector3(r.x, 0f, r.z), yaw = Mathf.Atan2(r.fx, r.fz) * Mathf.Rad2Deg, brand = Mathf.Clamp(r.brand, 0, Brands.Length - 1), fallen = r.fallen });
        }
        BuildMeshes();
        BuildButton();
    }

    // ------------------------------------------------------------------ the pool and the button
    void Update()
    {
        if (riding != null && riding.Ridden && (VehicleSystem.Locked || (PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead))) GetOff();
        if (Time.time < nextCheck || james == null) return;
        nextCheck = Time.time + 0.25f;
        Vector3 p = riding != null && riding.Ridden ? riding.transform.position : james.position;

        // put back the far ones, make the near ones
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Spot s = live[i];
            if (s.live == null) { live.RemoveAt(i); continue; }
            if (s.live.Ridden) continue;
            if (Flat(s.live.transform.position - p) > ClearBeyond) { Destroy(s.live.gameObject); s.live = null; live.RemoveAt(i); }
        }
        if (live.Count < MaxLive)
            foreach (Spot s in spots)
            {
                if (s.live != null || Flat(s.pos - p) > SpawnWithin) continue;
                Make(s);
                if (live.Count >= MaxLive) break;
            }

        // what the button offers
        offered = null;
        bool onScooter = riding != null && riding.Ridden;
        if (!onScooter && CanGetOn())
        {
            float best = Reach;
            foreach (Spot s in live)
            {
                if (s.live == null || s.live.Ridden) continue;
                float d = Flat(s.live.transform.position - p);
                if (d < best) { best = d; offered = s; }
            }
        }
        Show(onScooter);
    }

    bool CanGetOn()
    {
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph == null || ph.IsDead || !ph.OnFoot || VehicleSystem.Locked) return false;
        if (vehicles != null && vehicles.IsDriving) return false;
        if (LundunBikes.Instance != null && LundunBikes.Instance.OnBike) return false;
        if (LundunTowers.Indoors || LundunWalkInRooms.Inside || LundunPubs.InsidePub) return false;
        return true;
    }

    void Make(Spot s)
    {
        Vector3 at = s.pos;
        if (!Physics.Raycast(new Vector3(at.x, LundunGround.On(at).y + 40f, at.z), Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore)) return;   // that area isn't built
        at.y = hit.point.y + 0.02f;
        GameObject g = new GameObject("Scooter_" + Brands[s.brand]);
        g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, s.yaw, 0f));
        g.AddComponent<CharacterController>();
        LundunScooter sc = g.AddComponent<LundunScooter>();
        sc.Build(body, wheel, new[] { mats[s.brand], mats[Brands.Length], mats[Brands.Length + 1] }, s.fallen);
        s.live = sc;
        live.Add(s);
    }

    void OnButton()
    {
        if (riding != null && riding.Ridden) { GetOff(); return; }
        if (offered == null || offered.live == null) return;
        if (LundunGame.IsStory)
        {
            if (!LundunWallet.CanAfford(UnlockPrice)) { Toast("£1 to unlock. You're skint."); return; }
            LundunWallet.Pay(UnlockPrice, Brands[offered.brand] + " scooter");
        }
        riding = offered.live; ridingSpot = offered;
        riding.Mount(james);
        if (cam != null) cam.SetTarget(riding.transform, true);
        if (!toldHow) { toldHow = true; Toast(Brands[offered.brand] + "\nJoystick up to go. Hold on."); }
        nextCheck = 0f;
    }

    void GetOff()
    {
        if (riding == null) return;
        Transform j = riding.Dismount(false);
        if (cam != null && j != null) cam.SetTarget(j, false);
        Leave(false);
    }

    /// Knocked off (LundunScooter.Crash).
    public void ThrownOff(LundunScooter s, float impact)
    {
        Transform j = s.Dismount(true);
        if (cam != null && j != null) cam.SetTarget(j, false);
        // at car speeds a wall would otherwise be instant death: it hurts, it doesn't kill from full health
        if (PlayerHealth.Instance != null) PlayerHealth.Instance.TakeDamage(Mathf.Min(impact * CrashDamagePerMs, MaxCrashDamage));
        LundunPlayerReact.Punched();
        Leave(true);
    }

    void Leave(bool fallen)
    {
        if (ridingSpot != null && riding != null)
        {
            ridingSpot.pos = riding.transform.position;                  // it stays where you left it
            ridingSpot.yaw = riding.transform.eulerAngles.y;
            ridingSpot.fallen = fallen;
        }
        riding = null; ridingSpot = null;
        nextCheck = 0f;
    }

    void OnEnteringCar(CarController c) { if (riding != null && riding.Ridden) GetOff(); }
    void OnRespawned() { if (riding != null && riding.Ridden) GetOff(); }

    static void Toast(string s) { if (LundunNavigation.Instance != null) LundunNavigation.Instance.ShowToast(s); }

    void Show(bool onScooter)
    {
        if (buttonGo == null) return;
        bool on = onScooter || offered != null;
        buttonGo.SetActive(on);
        if (!on) return;
        int brand = onScooter && ridingSpot != null ? ridingSpot.brand : offered != null ? offered.brand : 0;
        buttonImg.color = BrandColours[brand] * new Color(0.85f, 0.85f, 0.85f, 0.95f);
        buttonText.text = onScooter ? "GET OFF" : LundunGame.IsStory ? "RIDE  <size=24>£1</size>" : "RIDE";
    }

    void BuildButton()
    {
        GameObject cg = new GameObject("ScooterUI", typeof(RectTransform));
        cg.transform.SetParent(transform, false);
        Canvas c = cg.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 59;
        CanvasScaler sc = cg.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        cg.AddComponent<GraphicRaycaster>();
        buttonGo = new GameObject("ScooterButton", typeof(RectTransform));
        buttonGo.transform.SetParent(cg.transform, false);
        RectTransform rt = (RectTransform)buttonGo.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(-220f, 805f); rt.sizeDelta = new Vector2(260f, 100f);     // just above the bike button (by a dock both can show)
        buttonImg = buttonGo.AddComponent<Image>();
        Button b = buttonGo.AddComponent<Button>(); b.targetGraphic = buttonImg; b.onClick.AddListener(OnButton);
        GameObject tg = new GameObject("Text", typeof(RectTransform));
        tg.transform.SetParent(buttonGo.transform, false);
        RectTransform trt = (RectTransform)tg.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        buttonText = tg.AddComponent<TextMeshProUGUI>();
        buttonText.fontSize = 34; buttonText.alignment = TextAlignmentOptions.Center; buttonText.color = Color.white;
        buttonText.fontStyle = FontStyles.Bold; buttonText.raycastTarget = false; buttonText.richText = true;
        buttonGo.SetActive(false);
    }

    // ------------------------------------------------------------------ the scooter, made in code (x right, y up, z forward)
    void BuildMeshes()
    {
        LundunMeshKit k = new LundunMeshKit(3);                       // 0 the brand's colour, 1 dark grey, 2 the light
        k.Box(0, new Vector3(0f, 0.13f, -0.02f), new Vector3(0.17f, 0.06f, 0.9f));               // deck
        k.Box(1, new Vector3(0f, 0.165f, -0.05f), new Vector3(0.15f, 0.012f, 0.7f));              // grip tape
        k.Box(0, new Vector3(0f, 0.2f, -0.5f), new Vector3(0.08f, 0.05f, 0.18f));                 // rear mudguard
        k.Box(0, new Vector3(0f, 0.63f, 0.47f), new Vector3(0.05f, 0.95f, 0.06f), Quaternion.Euler(-8f, 0f, 0f));   // stem
        k.Box(1, new Vector3(0f, 1.09f, 0.53f), new Vector3(0.52f, 0.035f, 0.035f));             // handlebar
        k.Box(1, new Vector3(0.23f, 1.09f, 0.53f), new Vector3(0.1f, 0.045f, 0.045f));           // grips
        k.Box(1, new Vector3(-0.23f, 1.09f, 0.53f), new Vector3(0.1f, 0.045f, 0.045f));
        k.Box(2, new Vector3(0f, 0.95f, 0.555f), new Vector3(0.07f, 0.05f, 0.02f));              // headlight
        k.Box(1, new Vector3(0f, 0.12f, 0.47f), new Vector3(0.05f, 0.14f, 0.05f));               // fork
        body = k.Build("Scooter");
        LundunMeshKit w = new LundunMeshKit(1);
        w.Cyl(0, Vector3.zero, 0.11f, 0.05f, Quaternion.Euler(0f, 0f, 90f), 10);
        wheel = w.Build("ScooterWheel");
        mats = new Material[Brands.Length + 2];
        for (int i = 0; i < Brands.Length; i++) mats[i] = LundunMeshKit.Mat("Scooter_" + Brands[i], BrandColours[i], 0.45f, Color.black);
        mats[Brands.Length] = LundunMeshKit.Mat("ScooterDark", new Color(0.09f, 0.09f, 0.1f), 0.3f, Color.black);
        mats[Brands.Length + 1] = LundunMeshKit.Mat("ScooterLight", Color.white, 0.6f, new Color(1f, 0.97f, 0.9f) * 1.6f);
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
}

/// One hire scooter (G8.8a Pass 4): ridden standing, like the hire bike but electric, so no pedalling: joystick up is
/// the throttle. James stands on the deck (left foot forward), hands on the grips, leaning into corners.
[RequireComponent(typeof(CharacterController))]
public class LundunScooter : MonoBehaviour
{
    // as fast as a car you're driving (CarController's 31 m/s, about 70 mph), and quicker off the line: daft on purpose
    const float TopSpeed = 31f, Accel = 9f, Brake = 14f, Coast = 1.6f, SteerRate = 125f, MaxLean = 22f, Gravity = -20f;
    const float CarHitSpeed = 5f, WallCrashSpeed = 5.2f;
    static readonly Vector3 FeetOn = new Vector3(0f, 0.17f, -0.08f);         // where James's feet-origin goes
    static readonly Vector3 Grip = new Vector3(0.23f, 1.09f, 0.53f);         // right grip (the left mirrored)
    static readonly Vector3 FrontFoot = new Vector3(-0.04f, 0.24f, 0.12f), BackFoot = new Vector3(0.06f, 0.24f, -0.28f);

    public bool Ridden { get { return rider != null; } }
    public bool Crashed { get; private set; }

    CharacterController cc;
    Transform bodyT, frontWheel, backWheel, rider;
    Animator anim;
    Transform bSpine;
    readonly Transform[] bThigh = new Transform[2], bShin = new Transform[2], bFoot = new Transform[2];
    readonly Transform[] bArm = new Transform[2], bForearm = new Transform[2], bHand = new Transform[2];
    Collider[] riderColliders = new Collider[0];
    InputAction move;
    float speed, yaw, lean, wheelAngle, vertical, riderFeet;
    static readonly Collider[] hits = new Collider[8];
    int vehicleMask;

    public void Build(Mesh body, Mesh wheel, Material[] mats, bool fallen)
    {
        cc = GetComponent<CharacterController>();
        cc.radius = 0.3f; cc.height = 1.2f; cc.center = new Vector3(0f, 0.65f, 0f); cc.stepOffset = 0.2f; cc.slopeLimit = 40f;
        bodyT = new GameObject("Body").transform; bodyT.SetParent(transform, false);
        Part("Frame", bodyT, body, mats, Vector3.zero);
        frontWheel = Part("FrontWheel", bodyT, wheel, new[] { mats[1] }, new Vector3(0f, 0.11f, 0.47f));
        backWheel = Part("BackWheel", bodyT, wheel, new[] { mats[1] }, new Vector3(0f, 0.11f, -0.47f));
        yaw = transform.eulerAngles.y;
        vehicleMask = LayerMask.GetMask("Vehicle");
        Crashed = fallen;
        lean = fallen ? 78f : 4f;                                        // on its stand it leans a touch
        bodyT.localRotation = Quaternion.Euler(0f, 0f, lean);
        cc.enabled = false;                                              // parked: no collider (cars mustn't stop dead on one)
    }

    static Transform Part(string name, Transform parent, Mesh mesh, Material[] mats, Vector3 at)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterials = mats;
        return g.transform;
    }

    // ------------------------------------------------------------------ on and off
    public void Mount(Transform james)
    {
        rider = james;
        Crashed = false;
        cc.enabled = true;
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        yaw = transform.eulerAngles.y;
        int player = LayerMask.NameToLayer("Player");
        if (player >= 0) gameObject.layer = player;                      // traffic brakes for it like for James
        riderFeet = LundunPlaces.FeetOffset(james);
        CharacterController jc = james.GetComponent<CharacterController>();
        if (jc != null) jc.enabled = false;
        PlayerController pc = james.GetComponent<PlayerController>();
        if (pc != null) pc.enabled = false;
        riderColliders = james.GetComponentsInChildren<Collider>();
        foreach (Collider c in riderColliders) if (c != null && c != jc && c.enabled) Physics.IgnoreCollision(cc, c, true);
        james.SetParent(bodyT, false);
        james.localPosition = FeetOn + Vector3.up * riderFeet;
        james.localRotation = Quaternion.identity;
        anim = james.GetComponentInChildren<Animator>();
        bSpine = null;
        if (anim != null && anim.isHuman && anim.avatar != null)
        {
            bSpine = anim.GetBoneTransform(HumanBodyBones.Spine);
            for (int s = 0; s < 2; s++)
            {
                bool l = s == 0;
                bThigh[s] = anim.GetBoneTransform(l ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                bShin[s] = anim.GetBoneTransform(l ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                bFoot[s] = anim.GetBoneTransform(l ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                bArm[s] = anim.GetBoneTransform(l ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                bForearm[s] = anim.GetBoneTransform(l ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                bHand[s] = anim.GetBoneTransform(l ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            }
        }
        if (move == null && InputSystem.actions != null) move = InputSystem.actions.FindAction("Move");
    }

    public Transform Dismount(bool thrown)
    {
        Transform james = rider;
        if (james == null) return null;
        rider = null; bSpine = null;
        james.SetParent(null, true);
        foreach (Collider c in riderColliders) if (c != null && cc != null) Physics.IgnoreCollision(cc, c, false);
        riderColliders = new Collider[0];
        Vector3 at = transform.position + transform.right * (thrown ? 1.3f : 0.7f) + Vector3.up * (0.15f + riderFeet);
        james.SetPositionAndRotation(at, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        CharacterController jc = james.GetComponent<CharacterController>();
        if (jc != null) jc.enabled = true;
        PlayerController pc = james.GetComponent<PlayerController>();
        if (pc != null && !VehicleSystem.Locked) pc.enabled = true;
        gameObject.layer = 0;
        cc.enabled = false;
        if (thrown) Crashed = true;
        speed = 0f;
        return james;
    }

    // ------------------------------------------------------------------ riding
    void Update()
    {
        float dt = Time.deltaTime;
        Vector2 input = rider != null && move != null && !VehicleSystem.Locked ? move.ReadValue<Vector2>() : Vector2.zero;
        float top = TopSpeed * (Time.time < PlayerController.BoostUntil ? 1.1f : 1f);      // an energy drink helps a bit
        if (!Crashed)
        {
            if (rider != null && input.y > 0.15f) speed = Mathf.MoveTowards(speed, top * input.y, Accel * dt);
            else if (rider != null && input.y < -0.3f) speed = Mathf.MoveTowards(speed, 0f, Brake * dt);
            else speed = Mathf.MoveTowards(speed, 0f, Coast * dt);
            float turn = rider != null && speed > 0.3f ? input.x * SteerRate * Mathf.Lerp(1f, 0.35f, speed / TopSpeed) : 0f;
            yaw += turn * dt;
            float targetLean = rider != null ? -input.x * Mathf.Clamp01(speed / 6f) * MaxLean : 4f;
            lean = Mathf.Lerp(lean, targetLean, 6f * dt);
        }
        else lean = Mathf.Lerp(lean, 78f, 8f * dt);                    // on its side
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        bodyT.localRotation = Quaternion.Euler(0f, 0f, lean);
        if (rider == null) return;                                       // parked: nothing to move
        vertical = cc.isGrounded ? -1f : vertical + Gravity * dt;
        CollisionFlags flags = cc.Move((transform.forward * speed + Vector3.up * vertical) * dt);
        wheelAngle += speed / 0.11f * Mathf.Rad2Deg * dt;
        frontWheel.localRotation = Quaternion.Euler(wheelAngle, input.x * 20f, 0f);
        backWheel.localRotation = Quaternion.Euler(wheelAngle, 0f, 0f);
        CheckCrash(flags);
    }

    void CheckCrash(CollisionFlags flags)
    {
        int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 0.6f, 1.0f, hits, vehicleMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Rigidbody rb = hits[i].attachedRigidbody;
            if (rb == null) continue;
            Vector3 rel = rb.linearVelocity - transform.forward * speed;
            if (rel.magnitude > CarHitSpeed) { Crash(rel.magnitude); return; }
        }
        if ((flags & CollisionFlags.Sides) != 0 && speed > WallCrashSpeed) Crash(speed);
    }

    void Crash(float impact)
    {
        if (LundunScooters.Instance != null) LundunScooters.Instance.ThrownOff(this, impact);
        else Dismount(true);
    }

    // ------------------------------------------------------------------ James's pose: standing on the deck, hands on the bars
    void LateUpdate()
    {
        if (rider == null || bSpine == null) return;
        Transform b = bodyT;
        bSpine.rotation = Quaternion.AngleAxis(8f, b.right) * bSpine.rotation;
        for (int s = 0; s < 2; s++)
        {
            float side = s == 0 ? -1f : 1f;
            Vector3 foot = s == 0 ? FrontFoot : BackFoot;
            Vector3 kneePole = b.forward + b.right * (side * 0.2f);
            if (bThigh[s] != null && bShin[s] != null && bFoot[s] != null) TwoBone(bThigh[s], bShin[s], bFoot[s], b.TransformPoint(foot), kneePole);
            Vector3 grip = b.TransformPoint(new Vector3(side * Grip.x, Grip.y, Grip.z));
            Vector3 elbowPole = -b.up * 0.6f + b.right * (side * 0.6f) - b.forward * 0.2f;
            if (bArm[s] != null && bForearm[s] != null && bHand[s] != null) TwoBone(bArm[s], bForearm[s], bHand[s], grip, elbowPole);
        }
    }

    /// Two-bone IK (as LundunBike): upper → lower → end, the end on target, the middle joint bending towards pole.
    static void TwoBone(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole)
    {
        Vector3 a = upper.position, m = lower.position, e = end.position;
        float la = (m - a).magnitude, lb = (e - m).magnitude;
        if (la < 1e-4f || lb < 1e-4f) return;
        Vector3 toT = target - a;
        float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(la - lb) + 0.001f, la + lb - 0.001f);
        Vector3 dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : (e - a).normalized;
        Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(m - a, dir);
        bend.Normalize();
        float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
        float ang = Mathf.Acos(cosA);
        Vector3 joint = a + dir * (Mathf.Cos(ang) * la) + bend * (Mathf.Sin(ang) * la);
        upper.rotation = Quaternion.FromToRotation(m - a, joint - a) * upper.rotation;
        m = lower.position; e = end.position;
        lower.rotation = Quaternion.FromToRotation(e - m, a + dir * d - m) * lower.rotation;
    }
}
