using System.Collections.Generic;
using MoreMountains.Feedbacks;
using UnityEngine;
using UnityEngine.AI;

public class ImpController : MonoBehaviour
{
    private enum Mode { Wander, Pause, Alert, Taunt, Flee, Cornered, Held, Escape, Gone, Fled }

    public static readonly List<ImpController> All = new List<ImpController>();

    private static readonly int SpeedParam = Animator.StringToHash("Speed");
    private static readonly int TauntParam = Animator.StringToHash("Taunt");
    private static readonly int AlertParam = Animator.StringToHash("Alert");
    private static readonly int CaughtParam = Animator.StringToHash("Caught");
    private static readonly int EscapeParam = Animator.StringToHash("Escape");

    [SerializeField] private Animator animator;
    [SerializeField] private Collider bodyCollider;
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private MMF_Player grabFeedback;
    [SerializeField] private MMF_Player escapeFeedback;
    [SerializeField] private MMF_Player ambientSound;
    [SerializeField] private PlayerController hunter;
    [SerializeField] private Transform[] corners;
    [SerializeField] private int soulCount = 3;
    [SerializeField] private float captureTime = 12f;
    [SerializeField] private float walkSpeed = 0.6f;
    [SerializeField] private float runSpeed = 2f;
    [SerializeField] private float walkAcceleration = 4f;
    [SerializeField] private float runAcceleration = 12f;
    [SerializeField] private float wanderRadius = 4f;
    [SerializeField] private float noticeRange = 9f;
    [SerializeField] private float fleeRange = 3.2f;
    [SerializeField] private float turnSpeed = 9f;
    [SerializeField] private float eyeHeight = 0.6f;
    [SerializeField] private float sampleRange = 1.5f;

    private Mode mode;
    private float timer;
    private float speed;
    private Vector3 home;
    private Transform group;
    private bool noticed;
    private float tauntCooldown;
    private float stuckTimer;
    private float escapeClock;
    private Vector3 escapeFrom;
    private Vector3 escapeTo;
    private Quaternion escapeRotation;
    private Quaternion escapeUpright;
    private NavMeshPath path;

    public int SoulCount => soulCount;
    public float CaptureTime => captureTime;
    public bool Catchable => mode != Mode.Held && mode != Mode.Escape && mode != Mode.Cornered && mode != Mode.Gone && mode != Mode.Fled && gameObject.activeInHierarchy;
    public bool Captured => mode == Mode.Gone;
    public bool Fled => mode == Mode.Fled;
    public Vector3 Center => transform.position + transform.up * 0.38f;

    public static int Remaining
    {
        get
        {
            int n = 0;
            foreach (ImpController imp in All) if (!imp.Captured) n++;
            return n;
        }
    }

    public static int Escaped
    {
        get
        {
            int n = 0;
            foreach (ImpController imp in All) if (imp.Fled) n++;
            return n;
        }
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDestroy()
    {
        All.Remove(this);
        if (GameFlow.Instance != null) GameFlow.Instance.Began -= Wake;
    }

    private static float Level(System.Func<GameFlow.Level, float> pick) => GameFlow.Instance != null ? pick(GameFlow.Instance.Current) : 1f;

    private static bool Waiting => GameFlow.Instance != null && GameFlow.Instance.State == GameFlow.Phase.Title;
    private static bool Over => GameFlow.Instance != null && GameFlow.Instance.State == GameFlow.Phase.Over;

    private void Awake()
    {
        path = new NavMeshPath();
        group = transform.parent;
        agent.updateRotation = false;
        agent.updateUpAxis = true;
        agent.autoBraking = true;
    }

    private void Start()
    {
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, agent.areaMask)) agent.Warp(hit.position);
        home = transform.position;
        tauntCooldown = Random.Range(3f, 6f);
        if (Waiting)
        {
            GameFlow.Instance.Began += Wake;
            gameObject.SetActive(false);
        }
        else Wake();
    }

    public void Dismiss()
    {
        All.Remove(this);
        if (GameFlow.Instance != null) GameFlow.Instance.Began -= Wake;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void Wake()
    {
        gameObject.SetActive(true);
        if (ambientSound != null) ambientSound.PlayFeedbacks();
        if (Random.value < 0.5f) Pause();
        else PickWanderGoal();
    }

    public static ImpController FindTarget(Ray ray, Vector3 eye, float range, float maxAngle)
    {
        ImpController best = null;
        float bestAngle = maxAngle;
        foreach (ImpController imp in All)
        {
            if (!imp.Catchable) continue;
            Vector3 c = imp.Center;
            Vector3 flat = c - eye;
            flat.y = 0f;
            if (flat.magnitude > range) continue;
            float angle = Vector3.Angle(ray.direction, c - ray.origin);
            float size = Mathf.Atan2(0.45f, Vector3.Distance(ray.origin, c)) * Mathf.Rad2Deg;
            if (angle - size > bestAngle) continue;
            if (Physics.Linecast(eye, c, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) && hit.collider != imp.bodyCollider && !hit.collider.transform.IsChildOf(imp.transform)) continue;
            bestAngle = angle - size;
            best = imp;
        }
        return best;
    }

    public static ImpController Touching(Vector3 point, float distance)
    {
        ImpController best = null;
        float bestD = distance;
        foreach (ImpController imp in All)
        {
            if (!imp.Catchable) continue;
            float d = Vector3.Distance(point, imp.Center);
            if (d < bestD)
            {
                bestD = d;
                best = imp;
            }
        }
        return best;
    }

    private Vector3 HunterPosition => hunter != null ? hunter.transform.position : transform.position + transform.forward * 100f;

    private float HunterDistance
    {
        get
        {
            Vector3 d = HunterPosition - transform.position;
            d.y = 0f;
            return d.magnitude;
        }
    }

    private bool Agentic => agent.enabled && agent.isOnNavMesh;

    private bool SeesHunter()
    {
        if (hunter == null) return false;
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = HunterPosition + Vector3.up * 1.4f;
        if (!Physics.Linecast(eye, target, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore)) return true;
        Transform t = hit.collider.transform;
        return t.IsChildOf(hunter.transform) || t.IsChildOf(transform);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || Waiting) return;
        if (Over && mode != Mode.Escape)
        {
            Hold(dt);
            return;
        }
        timer -= dt;
        tauntCooldown -= dt;
        switch (mode)
        {
            case Mode.Wander: UpdateWander(dt); break;
            case Mode.Pause: UpdatePause(dt); break;
            case Mode.Alert:
            case Mode.Taunt: TurnTowards(HunterPosition - transform.position, dt); break;
            case Mode.Flee: UpdateFlee(dt); break;
            case Mode.Cornered: TurnTowards(HunterPosition - transform.position, dt); break;
            case Mode.Escape: UpdateEscape(dt); break;
        }
        if (mode == Mode.Held || mode == Mode.Gone || mode == Mode.Escape) return;
        Vector3 v = Agentic ? agent.velocity : Vector3.zero;
        v.y = 0f;
        speed = Mathf.MoveTowards(speed, v.magnitude, dt * 8f);
        animator.SetFloat(SpeedParam, speed);
        if (v.sqrMagnitude > 0.01f) TurnTowards(v, dt);
    }

    private void Go(Vector3 destination, float moveSpeed, float acceleration)
    {
        if (!Agentic) return;
        agent.speed = moveSpeed;
        agent.acceleration = acceleration;
        agent.isStopped = false;
        agent.SetDestination(destination);
        stuckTimer = 0f;
    }

    private void Hold(float dt)
    {
        if (mode == Mode.Held || mode == Mode.Gone || mode == Mode.Fled) return;
        Halt();
        speed = Mathf.MoveTowards(speed, 0f, dt * 8f);
        animator.SetFloat(SpeedParam, speed);
    }

    private void Halt()
    {
        if (!Agentic) return;
        agent.isStopped = true;
        agent.ResetPath();
    }

    private bool Arrived(float within)
    {
        if (!Agentic || agent.pathPending) return false;
        return !agent.hasPath || agent.remainingDistance <= within;
    }

    private bool Stuck(float dt)
    {
        if (!Agentic || agent.pathPending || !agent.hasPath) return false;
        Vector3 v = agent.velocity;
        v.y = 0f;
        stuckTimer = v.sqrMagnitude < 0.0025f ? stuckTimer + dt : 0f;
        return stuckTimer > 1.2f || agent.pathStatus == NavMeshPathStatus.PathInvalid;
    }

    private bool React()
    {
        float d = HunterDistance;
        float sight = noticeRange * Level(l => l.impSight);
        if (d > sight * 1.6f) noticed = false;
        if (d >= sight || !SeesHunter()) return false;
        Halt();
        if (!noticed)
        {
            noticed = true;
            mode = Mode.Alert;
            animator.SetTrigger(AlertParam);
        }
        else if (d > fleeRange + 1f && tauntCooldown <= 0f)
        {
            mode = Mode.Taunt;
            tauntCooldown = Random.Range(6f, 10f);
            animator.SetTrigger(TauntParam);
        }
        else StartFlee();
        return true;
    }

    private void UpdateWander(float dt)
    {
        if (React()) return;
        if (timer <= 0f || Arrived(0.3f) || Stuck(dt)) Pause();
    }

    private void Pause()
    {
        mode = Mode.Pause;
        timer = Random.Range(5f, 8f);
        Halt();
    }

    private void UpdatePause(float dt)
    {
        if (React()) return;
        if (noticed) TurnTowards(HunterPosition - transform.position, dt * 0.6f);
        if (timer > 0f) return;
        PickWanderGoal();
    }

    public void EndReaction()
    {
        if (mode == Mode.Alert || mode == Mode.Taunt) StartFlee();
    }

    private float PathLength()
    {
        float len = 0f;
        Vector3[] corners = path.corners;
        for (int i = 1; i < corners.Length; i++) len += Vector3.Distance(corners[i - 1], corners[i]);
        return len;
    }

    private bool PathPassesHunter(Vector3[] corners)
    {
        Vector3 h = HunterPosition;
        float clearance = Mathf.Min(1.6f, HunterDistance * 0.8f);
        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 a = corners[i - 1];
            Vector3 b = corners[i];
            Vector3 ab = b - a;
            ab.y = 0f;
            Vector3 ah = h - a;
            ah.y = 0f;
            float k = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(ah, ab) / ab.sqrMagnitude) : 0f;
            Vector3 closest = ah - ab * k;
            if (closest.magnitude < clearance) return true;
        }
        return false;
    }

    private bool FindCorner(out Vector3 best)
    {
        best = transform.position;
        if (!Agentic) return false;
        float bestScore = float.MinValue;
        bool found = false;
        foreach (Transform corner in corners)
        {
            if (!NavMesh.SamplePosition(corner.position, out NavMeshHit hit, sampleRange, agent.areaMask)) continue;
            if (!NavMesh.CalculatePath(transform.position, hit.position, agent.areaMask, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            if (PathLength() < 1.5f || PathPassesHunter(path.corners)) continue;
            Vector3 end = hit.position - HunterPosition;
            end.y = 0f;
            if (end.magnitude > bestScore)
            {
                bestScore = end.magnitude;
                best = hit.position;
                found = true;
            }
        }
        return found;
    }

    private bool AtCorner()
    {
        foreach (Transform corner in corners)
        {
            Vector3 d = corner.position - transform.position;
            d.y = 0f;
            if (d.magnitude < wanderRadius) return true;
        }
        return false;
    }

    private void StartFlee()
    {
        if ((HunterDistance < fleeRange && AtCorner()) || !FindCorner(out Vector3 goal))
        {
            mode = Mode.Cornered;
            Halt();
            bodyCollider.enabled = false;
            animator.SetTrigger(EscapeParam);
            return;
        }
        mode = Mode.Flee;
        Go(goal, runSpeed * Level(l => l.impSpeed), runAcceleration);
    }

    private void UpdateFlee(float dt)
    {
        if (Arrived(0.4f))
        {
            home = transform.position;
            Pause();
            return;
        }
        if (Stuck(dt) || (HunterDistance < fleeRange && Agentic && PathPassesHunter(agent.path.corners))) StartFlee();
    }

    private void PickWanderGoal()
    {
        mode = Mode.Wander;
        timer = 8f;
        if (!Agentic) return;
        for (int i = 0; i < 10; i++)
        {
            Vector2 r = Random.insideUnitCircle * wanderRadius;
            Vector3 p = home + new Vector3(r.x, 0f, r.y);
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, sampleRange, agent.areaMask)) continue;
            if (!NavMesh.CalculatePath(transform.position, hit.position, agent.areaMask, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            if (PathLength() > wanderRadius * 2.5f) continue;
            Go(hit.position, walkSpeed, walkAcceleration);
            return;
        }
        Go(home, walkSpeed, walkAcceleration);
    }

    private void TurnTowards(Vector3 dir, float dt)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-6f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-turnSpeed * dt));
    }

    public void Grab(Transform holder)
    {
        mode = Mode.Held;
        speed = 0f;
        if (agent.enabled)
        {
            if (agent.isOnNavMesh) agent.ResetPath();
            agent.enabled = false;
        }
        animator.SetFloat(SpeedParam, 0f);
        animator.SetTrigger(CaughtParam);
        bodyCollider.enabled = false;
        transform.SetParent(holder, true);
        grabFeedback.PlayFeedbacks();
    }

    public void Swallowed()
    {
        mode = Mode.Gone;
        transform.SetParent(group);
        gameObject.SetActive(false);
    }

    public void Spat(Vector3 direction)
    {
        grabFeedback.StopFeedbacks();
        transform.SetParent(group, true);
        mode = Mode.Escape;
        escapeClock = 0f;
        escapeFrom = transform.position;
        escapeRotation = transform.rotation;
        Vector3 land = Ground.Snap(escapeFrom + direction * 1.2f);
        if (NavMesh.SamplePosition(land, out NavMeshHit hit, 2f, agent.areaMask)) land = hit.position;
        escapeTo = land;
        Vector3 face = escapeFrom - escapeTo;
        face.y = 0f;
        escapeUpright = face.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(face) : Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        animator.ResetTrigger(CaughtParam);
        animator.SetTrigger(EscapeParam);
    }

    private void UpdateEscape(float dt)
    {
        escapeClock += dt;
        float u = Mathf.Clamp01(escapeClock / 0.47f);
        Vector3 p = Vector3.Lerp(escapeFrom, escapeTo, u) + Vector3.up * 2f * u * (1f - u);
        p.y = Mathf.Max(p.y, Mathf.Lerp(Ground.Height(p), escapeTo.y, u));
        transform.position = p;
        transform.rotation = Quaternion.Slerp(escapeRotation, escapeUpright, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(escapeClock / 0.3f)));
    }

    public void Poof()
    {
        escapeFeedback.PlayFeedbacks();
    }

    public void Recover()
    {
        if (mode == Mode.Cornered)
        {
            mode = Mode.Fled;
            gameObject.SetActive(false);
            return;
        }
        if (mode != Mode.Escape) return;
        bodyCollider.enabled = true;
        agent.enabled = true;
        agent.Warp(escapeTo);
        transform.rotation = escapeUpright;
        noticed = true;
        StartFlee();
    }
}
