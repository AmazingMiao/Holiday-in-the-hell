using MoreMountains.Feedbacks;
using UnityEngine;

[DefaultExecutionOrder(100)]
public class TeethyController : MonoBehaviour
{
    private enum Mode { Follow, SwingStart, Swing, WindUp, Drop, Flight, Bite, Swallow, Spit, Miss, Return, Dash, Fling, Reel }

    private const float Tau = Mathf.PI * 2f;
    private const float SwingRate = Tau / 0.8f;
    private const float WindDuration = 0.18f;
    private const float HopStride = 16f / 11.5f;

    private static readonly int SwingStartHash = Animator.StringToHash("SwingStart");
    private static readonly int SwingLoopHash = Animator.StringToHash("SwingLoop");
    private static readonly int CatchHash = Animator.StringToHash("Catch");
    private static readonly int HopHash = Animator.StringToHash("Hop");
    private static readonly int SpeedParam = Animator.StringToHash("Speed");
    private static readonly int SwingParam = Animator.StringToHash("Swing");
    private static readonly int FlyParam = Animator.StringToHash("Fly");
    private static readonly int ReturnParam = Animator.StringToHash("Return");
    private static readonly int BiteParam = Animator.StringToHash("Bite");
    private static readonly int SwallowParam = Animator.StringToHash("Swallow");
    private static readonly int SpitParam = Animator.StringToHash("Spit");
    private static readonly int LandParam = Animator.StringToHash("Land");

    [SerializeField] private PlayerController hunter;
    [SerializeField] private Animator animator;
    [SerializeField] private TeethyChain chain;
    [SerializeField] private Transform handSocket;
    [SerializeField] private Transform body;
    [SerializeField] private Transform mouth;
    [SerializeField] private Transform socket;
    [SerializeField] private Transform gullet;
    [SerializeField] private Transform holdSocket;
    [SerializeField] private MMF_Player swallowFeedback;
    [SerializeField] private MMF_Player trailFeedback;
    [SerializeField] private MMF_Player snortFeedback;
    [SerializeField] private MMF_Player swingSound;
    [SerializeField] private MMF_Player swingLoopSound;
    [SerializeField] private MMF_Player throwSound;
    [SerializeField] private MMF_Player catchSound;
    [SerializeField] private float radius = 0.35f;
    [SerializeField] private float hopSpeed = 5.5f;
    [SerializeField] private float flightSpeed = 15f;
    [SerializeField] private float returnHopSpeed = 7.5f;
    [SerializeField] private float returnHopLift = 0.22f;
    [SerializeField] private float returnLimit = 3f;
    [SerializeField] private float launchRange = 1.1f;
    [SerializeField] private float stepHeight = 0.45f;
    [SerializeField] private float dashSpeed = 20f;
    [SerializeField] private float dashHandoff = 2f;
    [SerializeField] private Vector3 dashWaypoint = new Vector3(1.5f, 1.4f, 0.2f);
    [SerializeField] private float orbitRadius = 1.55f;
    [SerializeField] private Vector3 swingCenter = new Vector3(0.30f, 2.16f, 0.02f);
    [SerializeField] private Vector3 idleSpot = new Vector3(0.85f, 0f, 0.55f);
    [SerializeField] private Vector3 trailSpot = new Vector3(0.8f, 0f, -0.35f);
    [SerializeField] private Vector3 catchPoint = new Vector3(0.48f, 1.38f, 1.05f);
    [SerializeField] private Vector3 reelPoint = new Vector3(1.05f, 0.95f, -0.25f);
    [SerializeField] private Vector3 landSpot = new Vector3(0.85f, 0f, -0.55f);
    [SerializeField] private float flingTime = 0.32f;
    [SerializeField] private float catchLead = 0.14f;
    [SerializeField] private float holdForward = 0.12f;
    [SerializeField] private float holdDrop = 0.06f;
    [SerializeField] private float holdSide = 0.05f;
    [SerializeField] private float holdWaist = 0.3f;
    [SerializeField] private float holdTilt = 12f;
    [SerializeField] private float holdTurn = 15f;
    [SerializeField] private float jumpLag = 0.08f;

    private Mode mode;
    private float modeTime;
    private Vector3 velocity;
    private float hopSpeedNow;
    private float trail;
    private Vector3 socketLocal = new Vector3(0f, 0f, -0.45f);
    private Vector3 startLocal;
    private float startYaw;
    private float phi = Mathf.PI * 0.5f;
    private float windStart;
    private float windDelta;
    private Vector3 flightFrom;
    private Vector3 flightDir;
    private Vector3 flightPoint;
    private float flightDuration;
    private ImpController target;
    private ImpController held;
    private Vector3 biteSpot;
    private bool landed;
    private Vector3 dropFrom;
    private Vector3 dropVelocity;
    private Vector3 flingFrom;
    private Vector3 flingOut;
    private float flingDuration;
    private Vector3 flingGripFrom;
    private Vector3 flingControl;
    private float flingYaw;
    private bool catchAcknowledged;
    private float reelClock;
    private float stepUp;
    private Vector3 hunterLast;
    private Vector3 hunterVelocity;
    private readonly RaycastHit[] castHits = new RaycastHit[12];
    private Vector3 bodyUpLocal = Vector3.up;
    private float takeoffY;
    private float lift;
    private float liftVelocity;
    private bool leapt;

    public bool InHand => mode == Mode.Follow || mode == Mode.SwingStart || mode == Mode.Swing || mode == Mode.WindUp || mode == Mode.Drop || mode == Mode.Reel;
    public bool CanSwing => mode == Mode.Follow;
    public bool ReadyForCatch => mode == Mode.Fling && modeTime >= Mathf.Min(catchLead, flingDuration * 0.45f) && !catchAcknowledged;

    private void Awake()
    {
        CacheRest();
    }

    public void SetIdleSpot(Vector3 spot)
    {
        idleSpot = spot;
    }

    public Vector3 IdleSpot => idleSpot;

    public void Park(Vector3 spot)
    {
        if (held != null)
        {
            held.gameObject.SetActive(false);
            held = null;
        }
        target = null;
        trailFeedback.StopFeedbacks();
        swingLoopSound.StopFeedbacks();
        animator.SetBool(SwingParam, false);
        animator.SetBool(FlyParam, false);
        animator.SetBool(ReturnParam, false);
        animator.SetFloat(SpeedParam, 0f);
        animator.speed = 1f;
        animator.Play("Idle", 0, 0f);
        idleSpot = spot;
        hopSpeedNow = 0f;
        trail = 0f;
        SetMode(Mode.Follow);
        transform.SetPositionAndRotation(Ground.Snap(HunterPoint(spot), radius), HunterYaw(25f));
        hunterLast = hunter.transform.position;
        takeoffY = hunterLast.y;
        chain.Attach(handSocket, 0f);
        UpdateChainLength();
        chain.Settle();
    }

    public void CacheRest()
    {
        bodyUpLocal = body.InverseTransformDirection(transform.up);
    }

    private void Start()
    {
        transform.position = Ground.Snap(HunterPoint(idleSpot), radius);
        transform.rotation = HunterYaw(25f);
        hunterLast = hunter.transform.position;
        takeoffY = hunterLast.y;
        UpdateChainLength();
        chain.Settle();
    }

    private void SetMode(Mode next)
    {
        mode = next;
        modeTime = 0f;
        if (next == Mode.Follow)
        {
            lift = 0f;
            liftVelocity = 0f;
            leapt = false;
        }
    }

    private Vector3 HunterPoint(Vector3 local)
    {
        return hunter.transform.TransformPoint(local);
    }

    private Quaternion HunterYaw(float yaw)
    {
        return Quaternion.Euler(0f, hunter.transform.eulerAngles.y + yaw, 0f);
    }

    private float LocalYaw()
    {
        return Mathf.DeltaAngle(hunter.transform.eulerAngles.y, transform.eulerAngles.y);
    }

    private Vector3 OrbitLocal(float angle)
    {
        return new Vector3(swingCenter.x - orbitRadius * Mathf.Cos(angle), swingCenter.y + 0.10f + 0.12f * Mathf.Sin(angle - 0.5236f), swingCenter.z - orbitRadius * Mathf.Sin(angle));
    }

    private static float OrbitYaw(float angle)
    {
        return -(angle * Mathf.Rad2Deg + 90f);
    }

    private Vector3 OrbitTangent(float angle)
    {
        return hunter.transform.TransformDirection(new Vector3(Mathf.Sin(angle), 0f, -Mathf.Cos(angle)));
    }

    private float HunterStateTime(int hash, out bool found)
    {
        Animator an = hunter.Animator;
        AnimatorStateInfo cur = an.GetCurrentAnimatorStateInfo(0);
        if (cur.shortNameHash == hash)
        {
            found = true;
            return cur.normalizedTime;
        }
        if (an.IsInTransition(0))
        {
            AnimatorStateInfo next = an.GetNextAnimatorStateInfo(0);
            if (next.shortNameHash == hash)
            {
                found = true;
                return next.normalizedTime;
            }
        }
        found = false;
        return 0f;
    }

    private Quaternion AwayFromHand(Vector3 position)
    {
        Vector3 d = position - chain.GripSocketPosition;
        d.y = 0f;
        return d.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(d) : transform.rotation;
    }

    private void FaceDirection(Vector3 dir, float rate, float dt, float maxPitch = 0f)
    {
        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        if (flat.sqrMagnitude < 1e-6f) return;
        Quaternion want = Quaternion.LookRotation(flat);
        if (maxPitch > 0f)
        {
            float pitch = -Mathf.Atan2(dir.y, flat.magnitude) * Mathf.Rad2Deg;
            want *= Quaternion.Euler(Mathf.Clamp(pitch, -maxPitch, maxPitch), 0f, 0f);
        }
        transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-rate * dt));
    }

    private static Vector3 Hermite(Vector3 p0, Vector3 p1, Vector3 m0, Vector3 m1, float u)
    {
        float u2 = u * u;
        float u3 = u2 * u;
        return (2f * u3 - 3f * u2 + 1f) * p0 + (u3 - 2f * u2 + u) * m0 + (-2f * u3 + 3f * u2) * p1 + (u3 - u2) * m1;
    }

    private static float Hermite(float p0, float p1, float m0, float m1, float u)
    {
        float u2 = u * u;
        float u3 = u2 * u;
        return (2f * u3 - 3f * u2 + 1f) * p0 + (u3 - 2f * u2 + u) * m0 + (-2f * u3 + 3f * u2) * p1 + (u3 - u2) * m1;
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
    {
        return Hermite(p1, p2, (p2 - p0) * 0.5f, (p3 - p1) * 0.5f, u);
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        modeTime += dt;
        hunterVelocity = (hunter.transform.position - hunterLast) / dt;
        hunterLast = hunter.transform.position;
        if (hunter.Grounded) takeoffY = hunterLast.y;
        switch (mode)
        {
            case Mode.Follow: UpdateFollow(dt); break;
            case Mode.SwingStart: UpdateSwingStart(dt); break;
            case Mode.Swing: UpdateSwing(dt); break;
            case Mode.WindUp: UpdateWindUp(); break;
            case Mode.Drop: UpdateDrop(dt); break;
            case Mode.Flight: UpdateFlight(dt); break;
            case Mode.Bite: UpdateBite(dt); break;
            case Mode.Swallow: FaceDirection(hunter.transform.position - transform.position, 2f, dt); break;
            case Mode.Miss: UpdateMiss(dt); break;
            case Mode.Return: UpdateReturn(dt); break;
            case Mode.Dash: UpdateDash(dt); break;
            case Mode.Fling: UpdateFling(); break;
            case Mode.Reel: UpdateReel(dt); break;
        }
        if (mode != Mode.Follow && mode != Mode.Return) animator.speed = 1f;
        UpdateChainLength();
        if (held != null && mode != Mode.Swallow) PlaceHoldSocket();
        socketLocal = transform.InverseTransformPoint(socket.position);
    }

    private bool HopAirborne(out float u)
    {
        u = 0f;
        AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(0);
        if (st.shortNameHash != HopHash || animator.IsInTransition(0)) return false;
        float f = Mathf.Repeat(st.normalizedTime, 1f) * 16f;
        if (f < 3f || f > 14.5f) return false;
        u = (f - 3f) / 11.5f;
        return true;
    }

    private Vector3 Leash(Vector3 pos)
    {
        Vector3 grip = chain.GripSocketPosition;
        Vector3 d = pos + transform.rotation * socketLocal - grip;
        float max = chain.MaxLength * 0.93f;
        float maxFlat = Mathf.Sqrt(Mathf.Max(0.04f, max * max - d.y * d.y));
        Vector3 flat = new Vector3(d.x, 0f, d.z);
        float m = flat.magnitude;
        if (m <= maxFlat) return pos;
        return pos - flat * ((m - maxFlat) / m);
    }

    private Vector3 ToFollowSpot(float dt)
    {
        bool moving = hunter.MoveSpeed > 0.2f;
        trail = Mathf.MoveTowards(trail, moving ? 1f : 0f, dt * (moving ? 2.5f : 0.7f));
        Vector3 to = Ground.Snap(HunterPoint(Vector3.Lerp(idleSpot, trailSpot, trail)), radius) - transform.position;
        to.y = 0f;
        return to;
    }

    private float Hop(float dist, float maxSpeed, float dt)
    {
        float want = dist > 0.22f ? Mathf.Min(maxSpeed, dist * 2.8f + hunter.MoveSpeed) : 0f;
        hopSpeedNow = Mathf.MoveTowards(hopSpeedNow, want, dt * 14f);
        animator.SetFloat(SpeedParam, hopSpeedNow);
        return Mathf.Clamp01(hopSpeedNow / maxSpeed);
    }

    private void UpdateFollow(float dt)
    {
        Vector3 to = ToFollowSpot(dt);
        float dist = to.magnitude;
        animator.speed = 1f + 0.55f * Hop(dist, hopSpeed, dt);
        float rise = hunter.Grounded ? 0f : Mathf.Max(0f, hunterLast.y - takeoffY);
        lift = Mathf.Max(0f, Mathf.SmoothDamp(lift, rise, ref liftVelocity, jumpLag, Mathf.Infinity, dt));
        bool airborne = lift > 0.05f;
        if (lift > 0.3f) leapt = true;
        float stride = airborne ? Mathf.Max(hopSpeedNow, hunter.MoveSpeed) : HopAirborne(out _) ? hopSpeedNow * HopStride : 0f;
        Vector3 pos = transform.position;
        if (dist > 1e-4f) pos += to / dist * Mathf.Min(dist, stride * dt);
        transform.position = Ground.Snap(Leash(pos), radius + lift);
        if (leapt && lift < 0.03f && rise <= 0f)
        {
            leapt = false;
            animator.SetTrigger(LandParam);
        }
        if (hopSpeedNow > 0.3f && dist > 0.05f) FaceDirection(hunter.transform.forward * hunter.MoveSpeed + to * 2f, 9f, dt);
        else FaceDirection(Quaternion.Euler(0f, 25f, 0f) * hunter.transform.forward, 2.5f, dt);
    }

    public void BeginSwing()
    {
        if (mode != Mode.Follow) return;
        startLocal = hunter.transform.InverseTransformPoint(transform.position);
        startYaw = LocalYaw();
        hopSpeedNow = 0f;
        animator.SetFloat(SpeedParam, 0f);
        animator.SetBool(SwingParam, true);
        trailFeedback.PlayFeedbacks();
        swingSound.PlayFeedbacks();
        SetMode(Mode.SwingStart);
    }

    private void UpdateSwingStart(float dt)
    {
        HunterStateTime(SwingLoopHash, out bool looping);
        if (looping)
        {
            SetMode(Mode.Swing);
            swingLoopSound.PlayFeedbacks();
            UpdateSwing(dt);
            return;
        }
        float u = HunterStateTime(SwingStartHash, out bool starting);
        float f = starting ? Mathf.Clamp01(u) * 13f : 0f;
        Vector3 k1 = new Vector3(1.45f, 0.85f, 0.80f);
        Vector3 k2 = new Vector3(1.55f, 1.85f, -0.45f);
        Vector3 k3 = OrbitLocal(Mathf.PI * 0.5f);
        Vector3 local;
        if (f <= 4f) local = CatmullRom(startLocal - (k1 - startLocal), startLocal, k1, k2, f / 4f);
        else if (f <= 8f) local = CatmullRom(startLocal, k1, k2, k3, (f - 4f) / 4f);
        else local = CatmullRom(k1, k2, k3, k3 + (k3 - k2), (f - 8f) / 5f);
        Vector3 p = HunterPoint(local);
        Quaternion away = AwayFromHand(p);
        Quaternion rot = Quaternion.Slerp(HunterYaw(startYaw), away, Mathf.SmoothStep(0f, 1f, f / 3f));
        if (f > 8f) rot = Quaternion.Slerp(away, HunterYaw(OrbitYaw(Mathf.PI * 0.5f)), Mathf.SmoothStep(0f, 1f, (f - 8f) / 5f));
        phi = Mathf.PI * 0.5f;
        transform.SetPositionAndRotation(p, rot);
    }

    private void UpdateSwing(float dt)
    {
        float t = HunterStateTime(SwingLoopHash, out bool looping);
        if (looping) phi = Mathf.PI * 0.5f + Tau * Mathf.Repeat(t, 1f);
        else phi += SwingRate * dt;
        transform.SetPositionAndRotation(HunterPoint(OrbitLocal(phi)), HunterYaw(OrbitYaw(phi)));
    }

    public void EndSwing()
    {
        if (mode != Mode.SwingStart && mode != Mode.Swing) return;
        animator.SetBool(SwingParam, false);
        trailFeedback.StopFeedbacks();
        swingSound.StopFeedbacks();
        swingLoopSound.StopFeedbacks();
        dropFrom = transform.position;
        dropVelocity = mode == Mode.Swing ? OrbitTangent(phi) * orbitRadius * SwingRate * 0.35f : Vector3.zero;
        SetMode(Mode.Drop);
    }

    private void UpdateDrop(float dt)
    {
        float duration = 0.5f;
        float u = Mathf.Clamp01(modeTime / duration);
        Vector3 goal = Ground.Snap(HunterPoint(idleSpot), radius);
        Vector3 p = Hermite(dropFrom, goal, dropVelocity * duration, Vector3.down * 2f * duration, u);
        p.y = Mathf.Max(p.y, Ground.Height(p) + radius);
        Vector3 step = p - transform.position;
        transform.position = p;
        FaceDirection(step, 10f, dt);
        if (u >= 1f)
        {
            animator.SetTrigger(LandParam);
            SetMode(Mode.Follow);
        }
    }

    private float DeltaToBest(Vector3 dir)
    {
        Vector3 d = hunter.transform.InverseTransformDirection(dir);
        float best = Mathf.Atan2(d.x, -d.z);
        return Mathf.Repeat(best - phi, Tau);
    }

    public bool CanThrowNow(Vector3 dir)
    {
        if (mode != Mode.Swing) return false;
        float d = DeltaToBest(dir);
        return d >= 0.8f && d <= 3.9f;
    }

    public void BeginWindUp(Vector3 dir)
    {
        if (mode != Mode.Swing) return;
        windStart = phi;
        windDelta = DeltaToBest(dir);
        SetMode(Mode.WindUp);
    }

    private void UpdateWindUp()
    {
        float m0 = SwingRate * WindDuration;
        float m1 = Mathf.Max(windDelta * 1.3f, 0.2f);
        if (modeTime <= WindDuration) phi = windStart + Hermite(0f, windDelta, m0, m1, modeTime / WindDuration);
        else phi = windStart + windDelta + m1 / WindDuration * (modeTime - WindDuration);
        float rise = 0.12f * Mathf.Clamp01(modeTime / WindDuration);
        transform.SetPositionAndRotation(HunterPoint(OrbitLocal(phi) + Vector3.up * rise), HunterYaw(OrbitYaw(phi)));
    }

    public void Release(ImpController imp, Vector3 point)
    {
        if (mode != Mode.WindUp && mode != Mode.Swing && mode != Mode.SwingStart) return;
        target = imp != null && imp.Catchable ? imp : null;
        flightFrom = transform.position;
        flightDir = mode == Mode.SwingStart ? (point - flightFrom).normalized : OrbitTangent(phi);
        flightPoint = target != null ? target.Center : Ground.Snap(point, radius);
        flightDuration = Mathf.Clamp(Vector3.Distance(flightFrom, flightPoint) / flightSpeed, 0.3f, 1.4f);
        chain.Release();
        swingSound.StopFeedbacks();
        swingLoopSound.StopFeedbacks();
        throwSound.PlayFeedbacks();
        animator.SetBool(SwingParam, false);
        animator.SetBool(FlyParam, true);
        SetMode(Mode.Flight);
    }

    private bool Ignored(Collider col)
    {
        Transform t = col.transform;
        return t.IsChildOf(hunter.transform) || t.IsChildOf(transform) || t.IsChildOf(chain.transform) || col.GetComponentInParent<ImpController>() != null;
    }

    private float Surface(Vector3 position)
    {
        float ground = Ground.Height(position);
        Vector3 top = new Vector3(position.x, ground + stepHeight + 0.05f, position.z);
        int n = Physics.RaycastNonAlloc(top, Vector3.down, castHits, stepHeight + 0.1f, ~0, QueryTriggerInteraction.Ignore);
        float best = ground;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = castHits[i];
            if (h.distance > 0f && h.point.y > best && !Ignored(h.collider)) best = h.point.y;
        }
        return best;
    }

    private bool Blocked(Vector3 from, Vector3 to, out Vector3 point)
    {
        point = to;
        Vector3 d = to - from;
        float len = d.magnitude;
        if (len < 1e-4f) return false;
        int n = Physics.SphereCastNonAlloc(from, 0.2f, d / len, castHits, len, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = castHits[i];
            if (h.distance <= 0f || h.distance >= best) continue;
            if (Ignored(h.collider)) continue;
            best = h.distance;
            point = from + d / len * h.distance;
            found = true;
        }
        return found;
    }

    private void UpdateFlight(float dt)
    {
        if (target != null && target.Catchable) flightPoint = target.Center;
        float u = Mathf.Clamp01(modeTime / flightDuration);
        Vector3 span = flightPoint - flightFrom;
        float dist = span.magnitude;
        Vector3 p = Hermite(flightFrom, flightPoint, flightDir * dist * 0.9f, span.normalized * dist, u);
        p += Vector3.up * Mathf.Clamp(dist * 0.08f, 0.15f, 0.9f) * 4f * u * (1f - u);
        Vector3 from = transform.position;
        Vector3 vel = (p - from) / dt;
        if (Blocked(from, p, out Vector3 hit))
        {
            BeginMiss(hit, vel);
            return;
        }
        transform.position = p;
        FaceDirection(vel, 16f, dt, 35f);
        ImpController touched = ImpController.Touching(p, 0.62f);
        if (touched != null)
        {
            BeginBite(touched);
            return;
        }
        if (u >= 1f)
        {
            if (target != null && target.Catchable) BeginBite(target);
            else BeginMiss(p, vel);
        }
    }

    private void BeginBite(ImpController imp)
    {
        held = imp;
        target = null;
        biteSpot = Ground.Snap(imp.transform.position, radius);
        gullet.localScale = Vector3.one;
        PlaceHoldSocket();
        imp.Grab(holdSocket);
        trailFeedback.StopFeedbacks();
        animator.SetBool(FlyParam, false);
        animator.SetTrigger(BiteParam);
        SetMode(Mode.Bite);
    }

    private void UpdateBite(float dt)
    {
        transform.position = Vector3.Lerp(transform.position, biteSpot, 1f - Mathf.Exp(-18f * dt));
        FaceDirection(hunter.transform.position - transform.position, modeTime < 0.4f ? 6f : 2f, dt);
    }

    public void BeginCapture()
    {
        if (mode == Mode.Bite && held != null) CaptureEncounter.Instance.Begin(held, this);
    }

    public void Snort()
    {
        snortFeedback.PlayFeedbacks();
    }

    public void CaptureSucceeded()
    {
        if (mode != Mode.Bite) return;
        animator.SetTrigger(SwallowParam);
        swallowFeedback.PlayFeedbacks();
        SetMode(Mode.Swallow);
    }

    public void CaptureFailed()
    {
        if (mode != Mode.Bite) return;
        animator.SetTrigger(SpitParam);
        SetMode(Mode.Spit);
    }

    public void SwallowHeld()
    {
        if (mode != Mode.Swallow || held == null) return;
        held.Swallowed();
        held = null;
    }

    public void SpitHeld()
    {
        if (mode != Mode.Spit || held == null) return;
        Vector3 fwd = transform.forward;
        fwd.y = 0f;
        held.Spat(fwd.normalized);
        held = null;
    }

    public void EndCapture()
    {
        if (mode == Mode.Swallow || mode == Mode.Spit) StartReturn();
    }

    private void BeginMiss(Vector3 point, Vector3 vel)
    {
        target = null;
        transform.position = point;
        velocity = new Vector3(vel.x, 0f, vel.z) * 0.15f;
        landed = false;
        trailFeedback.StopFeedbacks();
        animator.SetBool(FlyParam, false);
        SetMode(Mode.Miss);
    }

    private void UpdateMiss(float dt)
    {
        Vector3 p = transform.position;
        float floor = Ground.Height(p) + radius;
        if (!landed)
        {
            velocity += Physics.gravity * dt;
            p += velocity * dt;
            if (p.y <= floor)
            {
                p.y = floor;
                landed = true;
                velocity = new Vector3(velocity.x, 0f, velocity.z) * 0.4f;
                animator.SetTrigger(LandParam);
            }
        }
        else
        {
            velocity = Vector3.MoveTowards(velocity, Vector3.zero, dt * 10f);
            p += velocity * dt;
            p.y = floor;
            FaceDirection(hunter.transform.position - p, 3f, dt);
        }
        transform.position = p;
    }

    public void Landed()
    {
        if (mode == Mode.Miss && landed) StartReturn();
    }

    private void StartReturn()
    {
        animator.SetBool(ReturnParam, false);
        hopSpeedNow = 0f;
        velocity = Vector3.zero;
        stepUp = Mathf.Max(0f, transform.position.y - radius - Ground.Height(transform.position));
        SetMode(Mode.Return);
    }

    private void UpdateReturn(float dt)
    {
        Vector3 to = ToFollowSpot(dt);
        float dist = to.magnitude;
        if (dist < launchRange && hunter.CanReceiveTeethy)
        {
            LaunchToHand();
            return;
        }
        if (modeTime >= returnLimit)
        {
            BeginDash();
            return;
        }
        float pace = Hop(dist, returnHopSpeed, dt);
        animator.speed = 1f + 0.75f * pace;
        Vector3 pos = transform.position;
        bool airborne = HopAirborne(out float u);
        float stepLength = airborne ? Mathf.Min(dist, hopSpeedNow * HopStride * dt) : 0f;
        Vector3 heading = dist > 1e-4f ? to / dist + AwayFromBody(pos, 0.95f) * 3f : Vector3.zero;
        heading.y = 0f;
        Vector3 next = heading.sqrMagnitude > 1e-6f ? pos + heading.normalized * stepLength : pos;
        float floor = Ground.Height(next);
        stepUp = Mathf.MoveTowards(stepUp, Surface(next) - floor, dt * 3f);
        next.y = floor + stepUp + radius + (airborne ? returnHopLift * pace * 4f * u * (1f - u) : 0f);
        Vector3 rise = Vector3.up * (stepHeight + 0.2f - radius);
        if (Blocked(pos + rise, next + rise, out _))
        {
            BeginDash();
            return;
        }
        transform.position = next;
        if (hopSpeedNow > 0.3f && dist > 0.05f) FaceDirection(to, 9f, dt);
        else FaceDirection(hunter.transform.position - next, 3f, dt);
    }

    private Vector3 AwayFromBody(Vector3 pos, float reach)
    {
        Vector3 radial = pos - hunter.transform.position;
        radial.y = 0f;
        float r = radial.magnitude;
        if (r < 1e-3f || r >= reach) return Vector3.zero;
        return radial / r * (reach - r);
    }

    private void LaunchToHand()
    {
        Vector3 from = hunter.transform.InverseTransformPoint(transform.position);
        Vector3 span = catchPoint - from;
        span.y = 0f;
        Vector3 outward = new Vector3(from.x, 0f, from.z);
        outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.right;
        BeginFling(Vector3.up * 2.6f + span * 0.3f + outward * 1.4f, flingTime);
    }

    private void BeginDash()
    {
        animator.SetFloat(SpeedParam, 0f);
        animator.SetBool(ReturnParam, true);
        hopSpeedNow = 0f;
        Vector3 to = HunterPoint(catchPoint) - transform.position;
        to.y = 0f;
        velocity = Vector3.up * 7f + Vector3.ClampMagnitude(to, 1f) * 3f;
        SetMode(Mode.Dash);
    }

    private void UpdateDash(float dt)
    {
        Vector3 pos = transform.position;
        Vector3 local = hunter.transform.InverseTransformPoint(pos);
        bool clear = local.x > 0.6f || local.z > 0.6f;
        Vector3 goal = HunterPoint(clear ? catchPoint : dashWaypoint);
        Vector3 to = goal - pos;
        float dist = to.magnitude;
        if ((clear && dist < dashHandoff) || modeTime > 1.5f)
        {
            Vector3 relative = velocity - hunterVelocity;
            float duration = Mathf.Clamp(2f * dist / Mathf.Max(relative.magnitude, 1f), 0.16f, flingTime);
            BeginFling(Vector3.ClampMagnitude(hunter.transform.InverseTransformDirection(relative) * duration, 2.2f * dist), duration);
            return;
        }
        Vector3 want = to / Mathf.Max(dist, 1e-4f) * Mathf.Min(dashSpeed, 4f + dist * 6f);
        want += AwayFromBody(pos, 1.1f) * 30f;
        float floor = Ground.Height(pos) + (dist > 3f ? 1.2f : 0.6f);
        if (pos.y < floor) want.y = Mathf.Max(want.y, (floor - pos.y) * 6f);
        velocity = Vector3.MoveTowards(velocity, want, dt * 80f);
        Vector3 next = pos + velocity * dt;
        if (Blocked(pos, next, out _))
        {
            velocity.y = Mathf.Max(velocity.y, 8f);
            next = pos + Vector3.up * 8f * dt;
        }
        transform.position = next;
        FaceDirection(velocity, 14f, dt, 35f);
    }

    private void BeginFling(Vector3 outLocal, float duration)
    {
        animator.SetFloat(SpeedParam, 0f);
        animator.SetBool(ReturnParam, true);
        hopSpeedNow = 0f;
        flingFrom = hunter.transform.InverseTransformPoint(transform.position);
        flingOut = outLocal;
        flingDuration = duration;
        flingGripFrom = chain.GripSocketPosition;
        flingYaw = LocalYaw();
        flingControl = transform.position + hunter.transform.right * 0.7f + Vector3.up * 1.1f;
        catchAcknowledged = false;
        SetMode(Mode.Fling);
    }

    public void AcknowledgeCatch()
    {
        catchAcknowledged = true;
    }

    private void UpdateFling()
    {
        float u = Mathf.Clamp01(modeTime / flingDuration);
        float e = Mathf.SmoothStep(0f, 1f, u);
        transform.SetPositionAndRotation(HunterPoint(Hermite(flingFrom, catchPoint, flingOut, Vector3.zero, u)), HunterYaw(flingYaw + 360f * e));
        Vector3 hand = handSocket.TransformPoint(chain.GripSocketLocal);
        Vector3 a = Vector3.Lerp(flingGripFrom, flingControl, e);
        Vector3 b = Vector3.Lerp(flingControl, hand, e);
        Vector3 grip = Vector3.Lerp(a, b, e);
        Vector3 toTeethy = socket.position - grip;
        float reach = chain.MaxLength * 0.93f;
        if (toTeethy.sqrMagnitude > reach * reach)
        {
            grip = socket.position - toTeethy.normalized * reach;
            toTeethy = socket.position - grip;
        }
        Vector3 up = Vector3.Slerp(toTeethy.sqrMagnitude > 1e-6f ? toTeethy.normalized : Vector3.up, handSocket.up, e);
        chain.Drive(grip, up);
        if ((modeTime >= flingDuration && !catchAcknowledged) || modeTime > flingDuration + 0.4f) GripCaught();
    }

    public void GripCaught()
    {
        if (mode != Mode.Fling) return;
        chain.Attach(handSocket, 0.06f);
        catchSound.PlayFeedbacks();
        reelClock = 0f;
        SetMode(Mode.Reel);
    }

    private void UpdateReel(float dt)
    {
        reelClock += dt;
        float nt = HunterStateTime(CatchHash, out bool catching);
        float f = Mathf.Max(catching ? nt * 19f : 0f, 3f + reelClock * 24f);
        Vector3 land = landSpot;
        land.y = Ground.Height(HunterPoint(landSpot)) - hunter.transform.position.y + radius;
        if (f >= 14f)
        {
            transform.position = Ground.Snap(HunterPoint(landSpot), radius);
            animator.SetBool(ReturnParam, false);
            animator.SetTrigger(LandParam);
            trail = 1f;
            SetMode(Mode.Follow);
            return;
        }
        Vector3 local;
        if (f < 8f) local = CatmullRom(catchPoint + (catchPoint - reelPoint), catchPoint, reelPoint, land, (f - 3f) / 5f);
        else local = CatmullRom(catchPoint, reelPoint, land, land + (land - reelPoint), (f - 8f) / 6f);
        Vector3 p = HunterPoint(local);
        Quaternion rot = Quaternion.Slerp(HunterYaw(flingYaw), AwayFromHand(p), Mathf.SmoothStep(0f, 1f, (f - 3f) / 3f));
        transform.SetPositionAndRotation(p, rot);
    }

    private void UpdateChainLength()
    {
        float d = Vector3.Distance(chain.GripSocketPosition, socket.position);
        switch (mode)
        {
            case Mode.Follow: chain.Length = d * 1.15f + 0.1f; break;
            case Mode.SwingStart:
            case Mode.Swing:
            case Mode.WindUp:
            case Mode.Drop: chain.Length = d * 1.03f; break;
            case Mode.Reel: chain.Length = d * 1.1f + 0.05f; break;
        }
    }

    public void HoldPose(out Vector3 position, out Quaternion rotation)
    {
        Vector3 up = body.TransformDirection(bodyUpLocal).normalized;
        Vector3 fwd = Vector3.ProjectOnPlane(mouth.position - socket.position, up);
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.ProjectOnPlane(transform.forward, up);
        fwd.Normalize();
        Vector3 right = Vector3.Cross(up, fwd);
        rotation = Quaternion.LookRotation(fwd, up) * Quaternion.Euler(0f, 0f, holdTilt - 90f) * Quaternion.Euler(0f, -holdTurn, 0f);
        Vector3 bite = mouth.position + fwd * holdForward - up * holdDrop + right * holdSide;
        position = bite - rotation * Vector3.up * holdWaist;
    }

    private void PlaceHoldSocket()
    {
        HoldPose(out Vector3 position, out Quaternion rotation);
        holdSocket.SetPositionAndRotation(position, rotation);
    }
}
