using UnityEngine;
using UnityEngine.AI;

/// G8.4a Pass 1: three reactions, started by LundunBystanders (only for the town's own pedestrians, never a mission's):
///   Film     a phone comes out (LundunBystanderPose): they keep 7–28 m from the action, turn with it and point the
///            phone at it; step back if it comes close, walk nearer if it gets far
///   Watch    rubberneck: walk to a spot 6–9 m from a crash and stand watching it
///   Cower    near gunfire: run to cover a few metres away, crouch with hands over the head, then run off
/// Each ends after its time, when James is 50 m away, when they're hurt or hear a shot (they panic as before), or
/// when they're switched off (put away by the town, or taken over by another system).
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Health))]
public class NPCBrain : MonoBehaviour
{
    private enum State { Wander, Flee, Dead, Film, Watch, Cower }

    [Header("Wandering")]
    [SerializeField] private float walkSpeed = 1.5f;
    [SerializeField] private float wanderRadius = 15f;
    [SerializeField] private Vector2 idleTimeRange = new Vector2(1f, 4f);

    [Header("Panic")]
    [SerializeField] private float runSpeed = 5.5f;
    [SerializeField] private float hearingRange = 25f;
    [SerializeField] private float fleeDistance = 20f;
    [SerializeField] private float panicDuration = 8f;

    [Header("Lundun: stay on pavements")]
    [SerializeField] private int pavementArea = 4;        // NavMesh area the greybox gives pavements
    [SerializeField] private int roadArea = 3;            // carriageways
    [SerializeField] private float roadCost = 6f;         // walking along a road "costs" 6x: they cross, but don't stroll down it

    private NavMeshAgent agent;
    private Animator animator;
    private Health health;

    private State state = State.Wander;
    private float idleTimer;
    private float panicTimer;
    private Vector3 threatPosition;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.SetAreaCost(roadArea, roadCost);
        animator = GetComponentInChildren<Animator>();
        health = GetComponent<Health>();
        idleTimer = Random.Range(idleTimeRange.x, idleTimeRange.y);
        health.Died += OnDied;          // always listen for death, even while switched off (fighting James, stumbling)
    }

    void OnDestroy() { if (health != null) health.Died -= OnDied; }

    // Start listening when switched on, stop when switched off (like initState / dispose)
    void OnEnable()
    {
        health.Damaged += OnDamaged;
        PlayerCombat.GunshotFired += OnGunshot;
    }

    void OnDisable()
    {
        health.Damaged -= OnDamaged;
        PlayerCombat.GunshotFired -= OnGunshot;
        if (Reacting) EndReaction(false);                                   // G8.4a: put away or taken over mid-reaction
    }

    void Update()
    {
        if (state == State.Dead) return;

        if (state == State.Wander) Wander();
        else if (state == State.Flee) Flee();
        else React();                                                        // G8.4a

        LundunAnim.Float(animator, "Speed", agent.velocity.magnitude, 0.1f);
    }

    void Wander()
    {
        agent.speed = walkSpeed;
        if (KerbWait()) return;

        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.1f)
        {
            idleTimer -= Time.deltaTime;
            if (idleTimer <= 0f)
            {
                agent.SetDestination(RandomPointNear(transform.position, wanderRadius));
                idleTimer = Random.Range(idleTimeRange.x, idleTimeRange.y);
            }
        }
    }

    void Flee()
    {
        panicTimer -= Time.deltaTime;

        if (panicTimer <= 0f)
        {
            state = State.Wander;
            return;
        }

        // Reached the escape point but still scared? Keep running.
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.5f)
        {
            RunFrom(threatPosition);
        }
    }

    /// Run away from a spot (e.g. a carjacked driver running from James).
    public void Panic(Vector3 from) { if (state != State.Dead) StartPanic(from); }

    void StartPanic(Vector3 from)
    {
        if (state != State.Flee && Random.value < 0.35f) LundunBarks.Say(gameObject, LundunBarks.Moment.Panic);   // G8.2b
        if (Reacting) EndReaction(false);                                   // G8.4a: the phone goes away, they run
        if (waitingForMan) { waitingForMan = false; if (agent.isOnNavMesh) agent.isStopped = false; }    // L4: run, lights or not
        threatPosition = from;
        state = State.Flee;
        panicTimer = panicDuration;
        agent.speed = runSpeed;
        RunFrom(from);
    }

    void RunFrom(Vector3 from)
    {
        Vector3 away = transform.position - from;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere;
        away.y = 0f;

        Vector3 target = transform.position + away.normalized * fleeDistance;
        agent.SetDestination(RandomPointNear(target, 5f));
    }

    // ------------------------------------------------------------------ L4: the green man
    private float nextKerbCheck, waitedForMan;
    private bool waitingForMan;

    /// At a junction with traffic lights, someone about to step off the pavement into the road waits at the kerb while
    /// the red man shows, and goes on the green man (anyone already in the road carries on across). Never waits more
    /// than 45 s. Away from the lights people still cross where they like, as Londoners do.
    bool KerbWait()
    {
        if (Time.time >= nextKerbCheck)
        {
            nextKerbCheck = Time.time + 0.25f;
            bool wait = false;
            LundunTrafficLights lights = LundunTrafficLights.Instance;
            if (lights != null && agent.isOnNavMesh && agent.hasPath && lights.RedManAt(transform.position))
            {
                Vector3 to = agent.steeringTarget - transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.04f)
                    wait = OnRoad(transform.position + to.normalized * 1.3f) && !OnRoad(transform.position);
            }
            if (wait && waitedForMan > 45f) { wait = false; nextKerbCheck = Time.time + 6f; }    // fed up: crosses anyway
            if (wait) agent.isStopped = true;
            else if (waitingForMan && agent.isOnNavMesh) { agent.isStopped = false; waitedForMan = 0f; }
            waitingForMan = wait;
        }
        if (waitingForMan) waitedForMan += Time.deltaTime;
        return waitingForMan;
    }

    bool OnRoad(Vector3 p)
    {
        return NavMesh.SamplePosition(p, out NavMeshHit hit, 0.6f, NavMesh.AllAreas) && (hit.mask & (1 << roadArea)) != 0;
    }

    Vector3 RandomPointNear(Vector3 centre, float radius)
    {
        // pavements first, anywhere walkable second (e.g. the old high street, which has no pavement area)
        for (int pass = 0; pass < 2; pass++)
        {
            int mask = pass == 0 ? 1 << pavementArea : NavMesh.AllAreas;
            for (int i = 0; i < 8; i++)
            {
                Vector3 candidate = centre + Random.insideUnitSphere * radius;
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, mask))
                {
                    return hit.position;
                }
            }
        }
        return transform.position;
    }

    void OnGunshot(Vector3 shooterPosition)
    {
        if (state == State.Dead) return;

        if (Vector3.Distance(shooterPosition, transform.position) <= hearingRange)
        {
            // G8.4a: about 1 in 4 of the town's own pedestrians cower if there's cover close by; everyone else runs, as before
            if (state != State.Cower && LundunBystanders.Instance != null && LundunBystanders.Instance.TryCower(this, shooterPosition)) return;
            if (state == State.Cower) return;                                // already down behind something
            StartPanic(shooterPosition);
        }
    }

    // ------------------------------------------------------------------ G8.4a: reactions
    private Vector3 reactAt, reactThreat;
    private Transform reactTarget;
    private float reactUntil, nextReactPath;
    private bool reactArrived;
    private LundunBystanderPose pose;

    /// Out walking, not reacting, fleeing, waiting to be told what to do by something else.
    public bool Calm { get { return enabled && state == State.Wander; } }
    public bool Reacting { get { return state == State.Film || state == State.Watch || state == State.Cower; } }
    public bool Filming { get { return state == State.Film; } }
    public bool Watching { get { return state == State.Watch; } }
    public bool Cowering { get { return state == State.Cower; } }

    /// Film 'target' (James, or where it happened) for 'seconds'.
    public void Film(Transform target, Vector3 at, float seconds)
    {
        if (!Calm) return;
        Begin(State.Film, at, seconds);
        reactTarget = target;
        Pose().Phone(true);
        if (Random.value < 0.5f) LundunBarks.Say(gameObject, LundunBarks.Moment.Film);                          // G8.2b
    }

    /// Walk to 'spot' and stand watching 'at' for 'seconds'.
    public void Rubberneck(Vector3 spot, Vector3 at, float seconds)
    {
        if (!Calm) return;
        Begin(State.Watch, at, seconds);
        reactTarget = null;
        if (agent.isOnNavMesh) { agent.speed = walkSpeed * 1.6f; agent.SetDestination(spot); }
        if (Random.value < 0.5f) LundunBarks.Say(gameObject, LundunBarks.Moment.Watch);                         // G8.2b   // a brisk walk over
    }

    /// Run to 'spot' (behind cover from 'threat'), crouch there for 'seconds', then run off.
    public void Cower(Vector3 spot, Vector3 threat, float seconds)
    {
        if (state == State.Dead || !enabled) return;
        if (Reacting) EndReaction(false);
        if (waitingForMan) { waitingForMan = false; if (agent.isOnNavMesh) agent.isStopped = false; }
        Begin(State.Cower, threat, seconds);
        reactThreat = threat;
        agent.speed = runSpeed;
        if (Random.value < 0.5f) LundunBarks.Say(gameObject, LundunBarks.Moment.Cower);                         // G8.2b
        if (agent.isOnNavMesh) agent.SetDestination(spot);
    }

    void Begin(State s, Vector3 at, float seconds)
    {
        state = s; reactAt = at; reactUntil = Time.time + seconds; reactArrived = false; nextReactPath = 0f;
        if (agent.isOnNavMesh) agent.isStopped = false;
    }

    LundunBystanderPose Pose()
    {
        if (pose == null) pose = GetComponent<LundunBystanderPose>();
        if (pose == null) pose = gameObject.AddComponent<LundunBystanderPose>();
        return pose;
    }

    void EndReaction(bool runOff)
    {
        State was = state;
        state = State.Wander;
        if (pose != null) { pose.Phone(false); pose.Crouch(false); }
        reactTarget = null;
        if (agent != null && agent.enabled) { agent.updateRotation = true; if (agent.isOnNavMesh) { agent.isStopped = false; agent.ResetPath(); } }
        if (runOff && was == State.Cower && enabled) StartPanic(reactThreat);
        if (LundunBystanders.Instance != null) LundunBystanders.Instance.Ended(this);
    }

    void React()
    {
        Vector3 james = LundunBystanders.JamesAt;
        bool jamesFar = LundunBystanders.HasJames && Flat(james, transform.position) > 50f;
        if (Time.time >= reactUntil || jamesFar) { EndReaction(true); return; }
        if (!agent.isOnNavMesh) return;

        if (state == State.Film)
        {
            Vector3 look = reactTarget != null ? reactTarget.position : reactAt;
            float d = Flat(look, transform.position);
            if (Time.time >= nextReactPath)
            {
                nextReactPath = Time.time + 0.8f;
                if (d < 7f)                                                   // too close: step back
                {
                    Vector3 away = transform.position - look; away.y = 0f;
                    if (away.sqrMagnitude < 0.01f) away = transform.forward;
                    agent.isStopped = false; agent.speed = walkSpeed * 1.4f;
                    agent.SetDestination(RandomPointNear(transform.position + away.normalized * 5f, 1.5f));
                }
                else if (d > 28f)                                             // getting away: follow it
                {
                    agent.isStopped = false; agent.speed = walkSpeed * 1.6f;
                    agent.SetDestination(RandomPointNear(look + (transform.position - look).normalized * 18f, 2f));
                }
                else { agent.isStopped = true; }
            }
            bool still = agent.isStopped || agent.velocity.sqrMagnitude < 0.04f;
            agent.updateRotation = !still;
            if (still) Face(look);
            Pose().Phone(true, look);
        }
        else if (state == State.Watch)
        {
            if (!reactArrived && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.4f) { reactArrived = true; agent.isStopped = true; }
            agent.updateRotation = !reactArrived;
            if (reactArrived) Face(reactAt);
        }
        else if (state == State.Cower)
        {
            if (!reactArrived && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.4f) { reactArrived = true; agent.isStopped = true; }
            agent.updateRotation = !reactArrived;
            if (reactArrived) { Face(transform.position + (transform.position - reactThreat)); Pose().Crouch(true); }   // back to the shots
        }
    }

    void Face(Vector3 at)
    {
        Vector3 d = at - transform.position; d.y = 0f;
        if (d.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 240f * Time.deltaTime);
    }

    static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    void OnDamaged(Vector3 hitPoint)
    {
        if (state == State.Dead || health.IsDead) return;
        StartPanic(threatPosition);
        // flinch on the spot for a moment, then run (the reaction clip moves them a little)
        LundunStagger.Play(gameObject, "Hit", 0.8f, true);
    }

    void OnDied()
    {
        if (state == State.Dead) return;
        if (Reacting) EndReaction(false);                                   // G8.4a
        state = State.Dead;

        agent.isStopped = true;
        agent.enabled = false;

        // Shot dead: switch colliders off so bullets pass through the body.
        // Launched by a car: keep them, or the body falls through the road.
        if (!health.DiedFromPhysics)
        {
            foreach (Collider col in GetComponentsInChildren<Collider>())
            {
                col.enabled = false;
            }
        }

        if (animator != null) LundunDeaths.Play(animator, health, transform);      // G2: was always "Die"
    }
}