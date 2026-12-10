using UnityEngine;
using UnityEngine.AI;

/// G8.7a: one dog (made and put away by LundunDogs). Four kinds:
///   Walker   on a lead beside an ordinary person. Stops to sniff, barks at James when he passes close, growls at a
///            gun, cowers at gunfire (and runs with its owner), and goes for James if he attacks its owner.
///   Sniffer  a police spaniel in a hi-vis harness beside an officer on the beat. Sniffs the people going by; if James
///            comes close it comes over to sniff him, and if he's got a gun out it sits and barks (an "indication"):
///            the officer calls it in (1★). With stars and James on foot nearby, it's let off the lead after him.
///   K9       a police shepherd that comes with the cars at 2★ and up while James is on foot: runs him down and bites
///            (damage, slows him, now and then knocks the wind out of him). Gives up if he drives off.
///   Guard    a yard dog (Lundun's "beware of the dog" yards): warns James off with barking (further at night), and
///            chases him if he comes in, or fires a gun nearby, until he's well clear of the yard.
/// No dog dies: shot, run over or caught in a blast, it yelps, hops, and limps off out of sight (then it's put away).
/// Hurting a police dog counts as assaulting an officer.
[DisallowMultipleComponent]
public class LundunDog : MonoBehaviour
{
    public enum Role { Walker, Sniffer, K9, Guard }
    enum Mode { Follow, Sniff, Investigate, Alert, Bark, Chase, Wander, Return, Flee }

    public Role role { get; private set; }
    public LundunDogModel Model { get; private set; }
    public Transform Handler { get; private set; }
    public Vector3 Home { get; private set; }
    public int Yard { get; private set; } = -1;
    /// Run off (hurt, its owner gone, the chase over): put away as soon as nobody's looking.
    public bool Leaving { get { return mode == Mode.Flee; } }
    public bool Chasing { get { return mode == Mode.Chase; } }

    Mode mode = Mode.Follow;
    NavMeshAgent agent;
    AudioSource voice;
    NPCBrain brain;
    PoliceOfficer cop;
    Health owner;
    Transform hand;
    LineRenderer lead;
    float side, walkSpeed, runSpeed, biteDamage;
    float nextThink, modeUntil, nextBark, nextBite, nextSniffStop, nextInvestigate, nextWander, scaredUntil, provokedUntil, protectUntil, pantUntil, ownerDeadAt = -1f;
    float barkKick, lungeKick, hopT = -1f, hopH, speedSmooth, carAway;
    int bites, frameSlot;
    bool hurt, limp, reported, letLoose;
    Vector3? look;
    static Material leadMat;

    // ------------------------------------------------------------------ making one
    public static LundunDog Create(Role role, LundunDogModel.Breed breed, int coat, LundunDogModel.Kit kit, int collar, Vector3 at, Quaternion rot, int seed)
    {
        GameObject g = new GameObject("Dog_" + role + "_" + breed);
        int npc = LayerMask.NameToLayer("NPC");
        g.layer = npc >= 0 ? npc : 0;
        g.transform.SetPositionAndRotation(at, rot);
        LundunDog d = g.AddComponent<LundunDog>();
        d.Setup(role, breed, coat, kit, collar, seed);
        return d;
    }

    void Setup(Role r, LundunDogModel.Breed breed, int coat, LundunDogModel.Kit kit, int collar, int seed)
    {
        role = r;
        Model = LundunDogModel.Make(transform, breed, coat, kit, collar, seed);
        float H = Model.Height;
        walkSpeed = 1.35f;
        runSpeed = breed == LundunDogModel.Breed.Shepherd ? 9.2f : breed == LundunDogModel.Breed.Terrier ? 6.8f : 8.3f;
        biteDamage = r == Role.K9 ? 9f : r == Role.Guard ? 8f : r == Role.Sniffer ? 6f : 5f;
        side = (seed & 1) == 0 ? -1f : 1f;

        Rigidbody rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true; rb.useGravity = false;
        CapsuleCollider col = gameObject.AddComponent<CapsuleCollider>();
        col.direction = 2; col.radius = Mathf.Max(0.12f, H * 0.3f); col.height = H * 1.7f; col.center = new Vector3(0f, H * 0.6f, H * 0.1f);

        agent = gameObject.AddComponent<NavMeshAgent>();
        agent.radius = Mathf.Max(0.18f, H * 0.35f); agent.height = H + 0.15f; agent.baseOffset = 0f;
        agent.speed = walkSpeed; agent.acceleration = 24f; agent.angularSpeed = 620f; agent.stoppingDistance = 0.15f;
        agent.autoBraking = true; agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        agent.avoidancePriority = 70;
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas)) agent.Warp(hit.position);

        voice = gameObject.AddComponent<AudioSource>();
        voice.spatialBlend = 1f; voice.minDistance = 2.5f; voice.maxDistance = 55f; voice.rolloffMode = AudioRolloffMode.Linear;
        voice.playOnAwake = false; voice.dopplerLevel = 0f;

        nextSniffStop = Time.time + Random.Range(5f, 14f);
        frameSlot = Random.Range(0, 3);
        nextThink = Time.time + Random.Range(0f, 0.2f);
        mode = r == Role.Guard ? Mode.Wander : r == Role.K9 ? Mode.Chase : Mode.Follow;
    }

    /// On a lead with this person (a walker's owner, or a police handler).
    public void LeadBy(GameObject person)
    {
        Handler = person.transform;
        brain = person.GetComponent<NPCBrain>();
        cop = person.GetComponent<PoliceOfficer>();
        owner = person.GetComponent<Health>();
        if (owner != null) owner.Damaged += OwnerHurt;
        Animator a = person.GetComponentInChildren<Animator>();
        if (a != null && a.isHuman) hand = a.GetBoneTransform(side < 0f ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        if (leadMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            leadMat = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            Color c = new Color(0.14f, 0.11f, 0.09f);
            if (leadMat.HasProperty("_BaseColor")) leadMat.SetColor("_BaseColor", c);
            leadMat.color = c;
        }
        lead = gameObject.AddComponent<LineRenderer>();
        lead.sharedMaterial = leadMat; lead.positionCount = 5; lead.useWorldSpace = true;
        lead.startWidth = 0.014f; lead.endWidth = 0.014f; lead.numCapVertices = 1;
        lead.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (role == Role.Sniffer) lead.startColor = lead.endColor = Color.white;
    }

    public void GuardYard(int yard, Vector3 home)
    {
        Yard = yard; Home = home; mode = Mode.Wander;
    }

    void OnDestroy()
    {
        if (owner != null) owner.Damaged -= OwnerHurt;
        LundunDogs.Forget(this);
    }

    // ------------------------------------------------------------------ the world tells it things
    void OwnerHurt(Vector3 at)
    {
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph == null || hurt) return;
        if (Vector3.Distance(ph.Body.position, transform.position) < 15f) protectUntil = Time.time + 12f;    // James did that
    }

    /// Gunfire (or a bang) heard at 'at'.
    public void Heard(Vector3 at, bool loud)
    {
        if (hurt) return;
        float d = Vector3.Distance(at, transform.position);
        if (d > 40f) return;
        switch (role)
        {
            case Role.Walker: scaredUntil = Time.time + 10f; if (Time.time > nextBark) { Say(LundunDogs.Sound.Whine); nextBark = Time.time + 3f; } break;
            case Role.Guard: if (d < 30f) provokedUntil = Time.time + 15f; break;
            default: if (Time.time > nextBark) Bark(); break;
        }
    }

    /// A player bullet hit this collider (LundunBreakable.HitAt passes every shot on).
    public static void HitAt(Collider c, Vector3 point)
    {
        if (c == null) return;
        LundunDog d = c.GetComponentInParent<LundunDog>();
        if (d != null) d.Hurt(true, 0.35f, Vector3.zero);
    }

    void OnTriggerEnter(Collider other)
    {
        // a car's bumper (the same trigger that knocks people down)
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null || rb.isKinematic) return;
        CarController car = rb.GetComponent<CarController>();
        if (car == null) return;
        Vector3 v = rb.linearVelocity; v.y = 0f;
        if (v.magnitude < 3f) return;
        Vector3 away = transform.position - rb.position; away.y = 0f;
        Vector3 aside = Vector3.Cross(Vector3.up, v.normalized);
        if (Vector3.Dot(aside, away) < 0f) aside = -aside;
        Hurt(car.IsDriven, 0.8f, aside * 1.6f + v.normalized * 0.8f);
    }

    /// Hurt (never killed): a yelp, a hop, and it limps off.
    public void Hurt(bool byJames, float hop, Vector3 knock)
    {
        if (byJames && !reported && (role == Role.Sniffer || role == Role.K9))
        {
            reported = true;
            CrimeSystem.Report(CrimeType.AssaultOfficer, transform.position);
        }
        if (brain != null && byJames) brain.Panic(transform.position);
        Say(LundunDogs.Sound.Yelp);
        Hop(hop);
        if (knock.sqrMagnitude > 0.01f && agent != null && agent.enabled && NavMesh.SamplePosition(transform.position + knock, out NavMeshHit h, 2f, NavMesh.AllAreas))
            agent.Warp(h.position);
        hurt = true; limp = true;
        Flee();
    }

    void Hop(float h) { hopT = 0f; hopH = h; }

    // ------------------------------------------------------------------ every frame
    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (Time.time >= nextThink) { nextThink = Time.time + 0.2f; Think(); }

        barkKick = Mathf.MoveTowards(barkKick, 0f, dt * 5f);
        lungeKick = Mathf.MoveTowards(lungeKick, 0f, dt * 4f);
        float hop = 0f;
        if (hopT >= 0f)
        {
            hopT += dt / 0.45f;
            hop = hopH * 4f * hopT * (1f - hopT);
            if (hopT >= 1f) hopT = -1f;
        }
        Vector3 v = agent != null && agent.enabled ? agent.velocity : Vector3.zero; v.y = 0f;
        speedSmooth = Mathf.Lerp(speedSmooth, v.magnitude, 1f - Mathf.Exp(-10f * dt));
        if (speedSmooth > 4.5f) pantUntil = Time.time + 8f;

        LundunDogModel.Pose p = new LundunDogModel.Pose
        {
            speed = speedSmooth,
            sit = mode == Mode.Alert && role == Role.Sniffer,
            sniff = mode == Mode.Sniff || (mode == Mode.Investigate && Time.time < modeUntil - 0.3f && speedSmooth < 0.6f),
            limp = limp,
            pant = Time.time < pantUntil,
            cower = (Time.time < scaredUntil && role == Role.Walker) || (hurt && speedSmooth < 1f),
            bark = barkKick,
            lunge = lungeKick,
            wag = Wag(),
            lookAt = look,
            hop = hop,
        };

        // far away: pose less often (and not at all when nobody could see it)
        Camera cam = Camera.main;
        float camD = cam != null ? Vector3.Distance(cam.transform.position, transform.position) : 0f;
        Model.SetVisible(camD < 150f);
        if (camD < 45f || (Time.frameCount % 3) == frameSlot) Model.Apply(p, camD < 45f ? dt : dt * 3f);
    }

    float Wag()
    {
        switch (mode)
        {
            case Mode.Investigate: return 0.85f;                    // working dogs love their job
            case Mode.Chase: return 0.15f;
            case Mode.Alert: return role == Role.Sniffer ? 0.7f : 0.05f;
            case Mode.Flee: return 0f;
            default: return role == Role.Guard ? 0.1f : role == Role.Walker ? 0.55f : 0.45f;
        }
    }

    void LateUpdate()
    {
        if (lead == null) return;
        bool on = Handler != null && Handler.gameObject.activeInHierarchy && !letLoose && mode != Mode.Flee && Model.Collar != null
                  && (owner == null || !owner.IsDead);
        lead.enabled = on;
        if (!on) return;
        Vector3 a = hand != null ? hand.position : Handler.position + Vector3.up * 0.85f + Handler.right * side * 0.25f;
        Vector3 b = Model.Collar.position;
        float d = Vector3.Distance(a, b);
        float slack = Mathf.Max(0f, 1.7f - d) * 0.45f;
        for (int i = 0; i < 5; i++)
        {
            float t = i / 4f;
            Vector3 q = Vector3.Lerp(a, b, t);
            q.y -= slack * 4f * t * (1f - t);
            lead.SetPosition(i, q);
        }
    }

    // ------------------------------------------------------------------ deciding (5 times a second)
    void Think()
    {
        PlayerHealth ph = PlayerHealth.Instance;
        WantedSystem w = WantedSystem.Instance;
        if (ph == null) return;
        Transform target = w != null && w.PlayerTarget != null ? w.PlayerTarget : ph.Body;
        bool onFoot = ph.OnFoot;
        Vector3 me = transform.position;
        Vector3 jamesAt = onFoot ? ph.Body.position : target.position;
        float dJ = Flat(jamesAt, me);
        int stars = w != null ? w.Stars : 0;
        bool gunOut = onFoot && LundunWeapons.Instance != null && !LundunWeapons.Instance.IsFists;
        look = null;

        DodgeCars(me);
        if (mode == Mode.Flee) { FleeStep(jamesAt); return; }

        switch (role)
        {
            case Role.Walker: ThinkWalker(onFoot, jamesAt, dJ, gunOut); break;
            case Role.Sniffer: ThinkSniffer(onFoot, jamesAt, dJ, gunOut, stars); break;
            case Role.K9: ThinkK9(onFoot, jamesAt, dJ, stars); break;
            case Role.Guard: ThinkGuard(onFoot, jamesAt, dJ); break;
        }
    }

    void ThinkWalker(bool onFoot, Vector3 jamesAt, float dJ, bool gunOut)
    {
        if (Handler == null || !Handler.gameObject.activeInHierarchy) { Flee(); return; }
        if (owner != null && owner.IsDead)
        {
            if (ownerDeadAt < 0f) { ownerDeadAt = Time.time; Say(LundunDogs.Sound.Whine); }
            Go(Handler.position, walkSpeed, 0.8f);
            look = Handler.position;
            if (Time.time - ownerDeadAt > 7f) Flee();
            return;
        }
        if (Time.time < protectUntil && onFoot && dJ < 25f) { letLoose = true; mode = Mode.Chase; ChaseStep(jamesAt, dJ, onFoot); return; }
        letLoose = false;
        if (mode == Mode.Chase) mode = Mode.Follow;
        if (mode == Mode.Bark && Time.time < modeUntil) { Stop(); look = jamesAt + Vector3.up; return; }
        if (gunOut && dJ < 9f) { look = jamesAt + Vector3.up; if (Time.time > nextBark) { Say(LundunDogs.Sound.Growl); nextBark = Time.time + 4f; } }
        else if (onFoot && dJ < 3.5f && Time.time > nextBark && Random.value < 0.35f && Time.time >= scaredUntil)
        {
            mode = Mode.Bark; modeUntil = Time.time + 1.3f; Bark(); nextBark = Time.time + 12f; Stop(); return;
        }
        FollowHandler(Time.time < scaredUntil);
    }

    void ThinkSniffer(bool onFoot, Vector3 jamesAt, float dJ, bool gunOut, int stars)
    {
        if (Handler == null || !Handler.gameObject.activeInHierarchy || (cop != null && cop.IsDown)) { Flee(); return; }
        // a chase: off the lead after him while he's on foot and close
        if (stars > 0 && onFoot && (dJ < 35f || mode == Mode.Chase))
        {
            if (dJ > 60f) { mode = Mode.Follow; letLoose = false; }
            else { letLoose = true; mode = Mode.Chase; ChaseStep(jamesAt, dJ, onFoot); return; }
        }
        letLoose = false;
        if (mode == Mode.Chase) mode = Mode.Follow;

        if (mode == Mode.Alert)
        {
            Stop(); look = jamesAt + Vector3.up * 0.8f;
            if (Time.time > nextBark) { Bark(); nextBark = Time.time + 0.8f; }
            if (Time.time >= modeUntil) { mode = Mode.Follow; nextInvestigate = Time.time + 30f; }
            return;
        }
        if (mode == Mode.Investigate)
        {
            if (!onFoot || dJ > 7f) { mode = Mode.Follow; nextInvestigate = Time.time + 12f; }
            else
            {
                look = jamesAt + Vector3.up * 0.5f;
                if (dJ > 1.1f) Go(jamesAt, 2.2f, 0.9f); else Stop();
                if (Time.time >= modeUntil)
                {
                    if (gunOut || stars > 0) Indicate(jamesAt);
                    else { mode = Mode.Follow; nextInvestigate = Time.time + 25f; Say(LundunDogs.Sound.Sniff); }
                }
                return;
            }
        }
        if (onFoot && dJ < 4.5f && Time.time >= nextInvestigate && stars == 0)
        {
            mode = Mode.Investigate; modeUntil = Time.time + 2.6f; Say(LundunDogs.Sound.Sniff);
            return;
        }
        // sniff whoever goes by
        LundunPopulation pop = LundunPopulation.Instance;
        if (pop != null)
        {
            GameObject near = pop.NearestPedestrian(transform.position, 2.6f);
            if (near != null && near.transform != Handler) look = near.transform.position + Vector3.up * 0.5f;
        }
        FollowHandler(false);
    }

    void Indicate(Vector3 jamesAt)
    {
        mode = Mode.Alert; modeUntil = Time.time + 3f; nextBark = Time.time;
        WantedSystem w = WantedSystem.Instance;
        if (w != null && w.Stars == 0) w.RaiseTo(1, jamesAt, true);
        LundunMissions.Toast("THE DOG'S INDICATED\nThe officer wants a word");
        LundunHaptics.Medium();
    }

    void ThinkK9(bool onFoot, Vector3 jamesAt, float dJ, int stars)
    {
        if (stars == 0) { Flee(); return; }
        if (!onFoot)
        {
            carAway = dJ > 25f ? carAway + 0.2f : 0f;
            if (carAway > 6f) { Flee(); return; }
        }
        mode = Mode.Chase;
        ChaseStep(jamesAt, dJ, onFoot);
    }

    void ThinkGuard(bool onFoot, Vector3 jamesAt, float dJ)
    {
        const float YardR = 7f;
        float fromHome = Flat(jamesAt, Home);
        bool night = IsNight();
        if (mode == Mode.Chase)
        {
            if (!onFoot || fromHome > YardR + 28f || dJ > 45f) { mode = Mode.Return; }
            else { ChaseStep(jamesAt, dJ, onFoot); return; }
        }
        if (onFoot && (fromHome < YardR + 2f || (Time.time < provokedUntil && dJ < 30f)))
        {
            mode = Mode.Chase; Say(LundunDogs.Sound.Growl); ChaseStep(jamesAt, dJ, onFoot); return;
        }
        if (mode == Mode.Return)
        {
            Go(Home, 3.5f, 1f);
            if (Flat(transform.position, Home) < 2.5f) mode = Mode.Wander;
            return;
        }
        if (dJ < (night ? 26f : 17f))
        {
            mode = Mode.Alert; Stop(); look = jamesAt + Vector3.up;
            if (Time.time > nextBark) { if (Random.value < 0.3f) Say(LundunDogs.Sound.Growl); else Bark(); nextBark = Time.time + Random.Range(1.2f, 2.6f); }
            return;
        }
        mode = Mode.Wander;
        if (Time.time >= nextWander)
        {
            nextWander = Time.time + Random.Range(5f, 11f);
            Vector2 r = Random.insideUnitCircle * (YardR - 1f);
            Go(Home + new Vector3(r.x, 0f, r.y), walkSpeed * 0.8f, 0.3f);
        }
    }

    // ------------------------------------------------------------------ moving
    void FollowHandler(bool hurry)
    {
        if (Handler == null) return;
        if (mode == Mode.Sniff && Time.time < modeUntil) { Stop(); return; }
        if (mode == Mode.Sniff) mode = Mode.Follow;
        Vector3 hv = Handler.forward; hv.y = 0f; hv.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, hv);
        Vector3 spot = Handler.position + right * side * 0.75f + hv * 0.25f;
        float gap = Flat(spot, transform.position);
        // a sniff stop now and then (it catches up after)
        if (!hurry && Time.time >= nextSniffStop && gap < 1.2f)
        {
            nextSniffStop = Time.time + Random.Range(7f, 18f);
            mode = Mode.Sniff; modeUntil = Time.time + Random.Range(1.2f, 2.2f); Stop();
            return;
        }
        if (gap > 14f && !Seen()) { if (NavMesh.SamplePosition(spot, out NavMeshHit h, 2f, NavMesh.AllAreas)) agent.Warp(h.position); return; }
        float speed = Mathf.Clamp(gap * 1.8f, walkSpeed * 0.6f, hurry ? runSpeed * 0.8f : 5f);
        Go(spot, speed, 0.1f);
    }

    void ChaseStep(Vector3 jamesAt, float dJ, bool onFoot)
    {
        look = jamesAt + Vector3.up * 0.9f;
        if (!onFoot)
        {
            // he's in a car: run alongside it, barking, keeping clear
            Go(jamesAt, runSpeed, 3f);
            if (Time.time > nextBark) { Bark(); nextBark = Time.time + 1.1f; }
            return;
        }
        Go(jamesAt, runSpeed, 0.9f);
        if (dJ < 1.6f && Time.time >= nextBite) Bite();
        else if (Time.time > nextBark && dJ > 5f) { if (Random.value < 0.5f) Bark(); else Say(LundunDogs.Sound.Growl); nextBark = Time.time + Random.Range(1.5f, 3f); }
    }

    void Bite()
    {
        nextBite = Time.time + 1.25f;
        lungeKick = 1f;
        bites++;
        Say(LundunDogs.Sound.Growl);
        PlayerHealth ph = PlayerHealth.Instance;
        if (ph == null || !ph.OnFoot) return;
        ph.TakeDamage(biteDamage);
        PlayerController pc = ph.Body.GetComponent<PlayerController>();
        if (pc != null)
        {
            pc.Bump(0.35f, 0.8f);
            if (bites % 3 == 0 && !pc.IsStunned) pc.Stun(0.7f, 2.5f);
        }
        LundunHaptics.Medium();
    }

    void DodgeCars(Vector3 me)
    {
        if (hopT >= 0f || agent == null || !agent.enabled) return;
        int mask = LayerMask.GetMask("Vehicle");
        Collider[] near = Physics.OverlapSphere(me, 7f, mask, QueryTriggerInteraction.Ignore);
        foreach (Collider c in near)
        {
            Rigidbody rb = c.attachedRigidbody;
            if (rb == null || rb.isKinematic) continue;
            Vector3 v = rb.linearVelocity; v.y = 0f;
            if (v.magnitude < 6f) continue;
            Vector3 to = me - rb.position; to.y = 0f;
            if (Vector3.Dot(v.normalized, to.normalized) < 0.85f) continue;           // not coming at it
            Vector3 aside = Vector3.Cross(Vector3.up, v.normalized);
            if (Vector3.Dot(aside, to) < 0f) aside = -aside;
            if (NavMesh.SamplePosition(me + aside * 1.6f, out NavMeshHit h, 1.5f, NavMesh.AllAreas)) { agent.Warp(h.position); Hop(0.35f); Say(LundunDogs.Sound.Yelp); }
            return;
        }
    }

    void Flee()
    {
        if (mode == Mode.Flee) return;
        mode = Mode.Flee; letLoose = true;
        modeUntil = Time.time + 25f;
        PlayerHealth ph = PlayerHealth.Instance;
        Vector3 from = ph != null ? ph.Body.position : transform.position;
        Vector3 away = transform.position - from; away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = transform.forward;
        Vector3 to = transform.position + away.normalized * 40f + Random.insideUnitSphere * 8f;
        if (NavMesh.SamplePosition(to, out NavMeshHit h, 12f, NavMesh.AllAreas)) Go(h.position, limp ? 3.6f : 6f, 0.5f);
    }

    void FleeStep(Vector3 jamesAt)
    {
        if (agent != null && agent.enabled && !agent.pathPending && agent.remainingDistance < 1f)
        {
            Vector3 away = transform.position - jamesAt; away.y = 0f;
            Vector3 to = transform.position + away.normalized * 30f;
            if (NavMesh.SamplePosition(to, out NavMeshHit h, 12f, NavMesh.AllAreas)) Go(h.position, limp ? 3.6f : 6f, 0.5f);
        }
    }

    void Go(Vector3 to, float speed, float stopAt)
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
        agent.speed = speed; agent.stoppingDistance = stopAt; agent.isStopped = false;
        if ((agent.destination - to).sqrMagnitude > 0.09f) agent.SetDestination(to);
    }

    void Stop()
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.velocity = Vector3.zero; }
    }

    // ------------------------------------------------------------------ voice
    void Bark()
    {
        barkKick = 1f;
        Say(LundunDogs.Sound.Bark);
    }

    void Say(LundunDogs.Sound s)
    {
        if (voice == null) return;
        AudioClip c = LundunDogs.Clip(s, Model.breed);
        if (c == null) return;
        voice.pitch = LundunDogs.Pitch(Model.breed) * Random.Range(0.95f, 1.05f);
        voice.PlayOneShot(c, s == LundunDogs.Sound.Sniff ? 0.5f : 0.9f);
        if (s == LundunDogs.Sound.Bark) barkKick = 1f;
    }

    // ------------------------------------------------------------------ helpers
    static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    public bool Seen()
    {
        Camera cam = Camera.main;
        return cam != null && LundunView.CanSee(cam, transform.position + Vector3.up * 0.4f);
    }

    static bool IsNight()
    {
        float h = LundunClock.Instance != null ? LundunClock.Instance.Hour : 12f;
        return h >= 20f || h < 6f;
    }
}
