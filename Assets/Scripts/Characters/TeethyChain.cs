using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(900)]
public class TeethyChain : MonoBehaviour
{
    private enum GripMode { Held, Free, Driven }

    private struct HingeSettings
    {
        public Vector3 anchor;
        public Vector3 connectedAnchor;
        public Vector3 axis;
        public bool useLimits;
        public JointLimits limits;
        public bool useSpring;
        public JointSpring spring;
        public bool enablePreprocessing;
        public float massScale;
        public float connectedMassScale;
    }

    [SerializeField] private Transform grip;
    [SerializeField] private Transform gripSocket;
    [SerializeField] private Transform teethySocket;
    [SerializeField] private Transform teethyBody;
    [SerializeField] private Transform hunter;
    [SerializeField] private Rigidbody[] links;
    [SerializeField] private Rigidbody gripBody;
    [SerializeField] private ConfigurableJoint gripJoint;
    [SerializeField] private Rigidbody teethyAnchor;
    [SerializeField] private Rigidbody hunterCollider;
    [SerializeField] private Rigidbody teethyCollider;
    [SerializeField] private float linkPitch = 0.118f;
    [SerializeField] private float feedOutSpeed = 4f;
    [SerializeField] private float feedInSpeed = 4.5f;
    [SerializeField] private float catchUpSpeed = 30f;
    [SerializeField] private float freeFeedSpeed = 12f;
    [SerializeField] private float rushFeedSpeed = 9f;
    [SerializeField] private float rushExcess = 0.3f;
    [SerializeField] private float teethyClearance = 0.45f;
    [SerializeField] private float stretchTolerance = 0.1f;
    [SerializeField] private int handLinks = 3;
    [SerializeField] private float projectTolerance = 0.02f;
    [SerializeField] private float slack = 0.03f;
    [SerializeField] private float hideDepth = 0.6f;
    [SerializeField] private float feedHysteresis = 0.5f;
    [SerializeField] private float anchorFollow = 12f;
    [SerializeField] private float maxStep = 1f / 240f;
    [SerializeField] private int maxSteps = 10;
    [SerializeField] private int solverIterations = 24;
    [SerializeField] private int solverVelocityIterations = 6;
    [SerializeField] private float friction = 0.6f;
    [SerializeField] private float settleTime = 1.2f;

    private Scene chainScene;
    private PhysicsScene physics;
    private HingeJoint[] hinges;
    private HingeSettings[] templates;
    private Renderer[] linkRenderers;
    private Collider[] linkColliders;
    private Collider groundCollider;
    private float teethyReach;
    private ConfigurableJoint teethyJoint;
    private Collider hunterShape;
    private Collider teethyShape;
    private Vector3 feedDir = Vector3.down;
    private bool nearHand;
    private bool teethyBlocked;
    private int count;
    private int active;
    private float length;
    private float targetLength;
    private float feedDepth;
    private Vector3 feedAnchor;
    private Vector3 socketLocal;
    private GripMode gripMode;
    private Vector3 drivenSocket;
    private Vector3 drivenUp = Vector3.up;
    private float attachTime;
    private float attachDuration;
    private Vector3 attachFromPosition;
    private Quaternion attachFromRotation;
    private Vector3 lastGripPosition;
    private Quaternion lastGripRotation;
    private Vector3 lastTeethy;
    private Vector3 lastHunter;
    private Quaternion lastHunterRotation;
    private Vector3 lastBody;
    private Vector3 gripVelocity;

    public float MaxLength => count * linkPitch;
    public Vector3 GripSocketPosition => gripSocket.position;
    public Vector3 GripSocketLocal => gripSocket.localPosition;

    public float Length
    {
        get => targetLength;
        set => targetLength = Mathf.Clamp(value, linkPitch * 2f, MaxLength);
    }

    private void Awake()
    {
        count = links.Length;
        hinges = new HingeJoint[count];
        templates = new HingeSettings[count];
        linkRenderers = new Renderer[count];
        linkColliders = new Collider[count];
        for (int i = 0; i < count; i++)
        {
            hinges[i] = links[i].GetComponent<HingeJoint>();
            if (hinges[i] != null) templates[i] = Capture(hinges[i]);
            linkRenderers[i] = links[i].GetComponentInChildren<Renderer>();
            linkColliders[i] = links[i].GetComponent<Collider>();
        }
        socketLocal = grip.InverseTransformPoint(gripSocket.position);
        teethyReach = ((SphereCollider)teethyCollider.GetComponent<Collider>()).radius + teethyClearance;
        teethyJoint = teethyAnchor.GetComponent<ConfigurableJoint>();
        hunterShape = hunterCollider.GetComponent<Collider>();
        teethyShape = teethyCollider.GetComponent<Collider>();
        gripMode = grip.parent != null && grip.parent != transform ? GripMode.Held : GripMode.Free;
        CreatePhysicsScene();
        ConfigureBodies();
        IgnorePairs();
        active = count;
        length = MaxLength;
        targetLength = MaxLength;
        Settle();
    }

    private void OnDestroy()
    {
        if (chainScene.IsValid() && chainScene.isLoaded && SceneManager.sceneCount > 1) SceneManager.UnloadSceneAsync(chainScene);
    }

    private static HingeSettings Capture(HingeJoint h)
    {
        return new HingeSettings
        {
            anchor = h.anchor,
            connectedAnchor = h.connectedAnchor,
            axis = h.axis,
            useLimits = h.useLimits,
            limits = h.limits,
            useSpring = h.useSpring,
            spring = h.spring,
            enablePreprocessing = h.enablePreprocessing,
            massScale = h.massScale,
            connectedMassScale = h.connectedMassScale
        };
    }

    private void CreatePhysicsScene()
    {
        chainScene = SceneManager.CreateScene(name + "_Physics", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        physics = chainScene.GetPhysicsScene();
        transform.SetParent(null, true);
        SceneManager.MoveGameObjectToScene(gameObject, chainScene);
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null) return;
        GameObject ground = new GameObject("Ground_Collider");
        SceneManager.MoveGameObjectToScene(ground, chainScene);
        ground.transform.position = terrain.transform.position;
        TerrainCollider terrainCollider = ground.AddComponent<TerrainCollider>();
        terrainCollider.terrainData = terrain.terrainData;
        groundCollider = terrainCollider;
    }

    private void ConfigureBodies()
    {
        PhysicsMaterial material = new PhysicsMaterial("Chain")
        {
            dynamicFriction = friction,
            staticFriction = friction * 1.2f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Average,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };
        foreach (Collider col in GetComponentsInChildren<Collider>(true)) col.sharedMaterial = material;
        if (groundCollider != null) groundCollider.sharedMaterial = material;
        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>(true))
        {
            rb.solverIterations = solverIterations;
            rb.solverVelocityIterations = solverVelocityIterations;
            rb.maxAngularVelocity = 80f;
            rb.maxDepenetrationVelocity = 2f;
        }
        teethyAnchor.isKinematic = true;
        hunterCollider.isKinematic = true;
        teethyCollider.isKinematic = true;
        gripBody.isKinematic = gripMode != GripMode.Free;
    }

    private void IgnorePairs()
    {
        Collider gripCollider = gripBody.GetComponent<Collider>();
        Collider hunterCol = hunterCollider.GetComponent<Collider>();
        Collider teethyCol = teethyCollider.GetComponent<Collider>();
        Physics.IgnoreCollision(gripCollider, hunterCol);
        for (int i = 0; i < count; i++)
        {
            Physics.IgnoreCollision(linkColliders[i], gripCollider);
            if (i >= count - 2) Physics.IgnoreCollision(linkColliders[i], teethyCol);
            for (int j = i + 1; j < count; j++) Physics.IgnoreCollision(linkColliders[i], linkColliders[j]);
        }
    }

    private static void Teleport(Rigidbody rb, Vector3 position, Quaternion rotation)
    {
        rb.transform.SetPositionAndRotation(position, rotation);
        rb.position = position;
        rb.rotation = rotation;
        if (rb.isKinematic) return;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }

    private Vector3 BackPoint(int i)
    {
        return links[i].transform.TransformPoint(gripJoint.connectedAnchor);
    }

    private Vector3 GripSocketWorld()
    {
        return gripBody.transform.TransformPoint(socketLocal);
    }

    public void Settle()
    {
        Vector3 a = gripSocket.position;
        Vector3 b = teethySocket.position;
        Vector3 flat = b - a;
        flat.y = 0f;
        Vector3 dir = flat.sqrMagnitude > 1e-6f ? flat.normalized : hunter.forward;
        Quaternion baseRotation = Quaternion.LookRotation(dir, Vector3.up);
        length = Mathf.Clamp(Mathf.Max(targetLength, Vector3.Distance(a, b) + slack), linkPitch * 2f, MaxLength);
        active = Mathf.Clamp(Mathf.CeilToInt(length / linkPitch - 1e-4f), 2, count);
        int first = count - active;

        Teleport(gripBody, grip.position, grip.rotation);
        Teleport(hunterCollider, hunter.position, Quaternion.Euler(0f, hunter.eulerAngles.y, 0f));
        Teleport(teethyCollider, teethyBody.position, Quaternion.identity);
        for (int i = 0; i < count; i++)
        {
            bool on = i >= first;
            links[i].isKinematic = !on;
            Vector3 center = on ? a + dir * linkPitch * (i - first + 0.5f) : a;
            Teleport(links[i], center, baseRotation * Quaternion.Euler(0f, 0f, 90f * i));
        }
        Vector3 end = a + dir * linkPitch * active;
        Teleport(teethyAnchor, end, teethySocket.rotation);

        for (int i = 0; i < count; i++)
        {
            if (i <= first)
            {
                if (hinges[i] != null) DestroyImmediate(hinges[i]);
                hinges[i] = null;
            }
            else if (hinges[i] == null) hinges[i] = CreateHinge(i);
            else
            {
                hinges[i].connectedBody = null;
                hinges[i].connectedBody = links[i - 1];
            }
        }
        feedDepth = Mathf.Clamp(active * linkPitch - length, 0f, linkPitch);
        feedDir = Vector3.down;
        feedAnchor = socketLocal + feedDir * feedDepth;
        UpdateHandLinks();
        gripJoint.connectedBody = links[first];
        gripJoint.anchor = feedAnchor;

        float h = 1f / 120f;
        int steps = Mathf.CeilToInt(settleTime / h);
        for (int s = 1; s <= steps; s++)
        {
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s * h / (settleTime * 0.5f)));
            if (gripMode != GripMode.Free)
            {
                gripBody.MovePosition(grip.position);
                gripBody.MoveRotation(grip.rotation);
            }
            teethyAnchor.MovePosition(Vector3.Lerp(end, b, u));
            physics.Simulate(h);
        }

        gripVelocity = Vector3.zero;
        lastGripPosition = grip.position;
        lastGripRotation = grip.rotation;
        lastTeethy = b;
        lastHunter = hunter.position;
        lastHunterRotation = hunterCollider.rotation;
        lastBody = teethyBody.position;
        if (gripMode == GripMode.Free) grip.SetPositionAndRotation(gripBody.position, gripBody.rotation);
        Render();
    }

    private HingeJoint CreateHinge(int i)
    {
        HingeSettings t = templates[i];
        HingeJoint h = links[i].gameObject.AddComponent<HingeJoint>();
        h.autoConfigureConnectedAnchor = false;
        h.anchor = t.anchor;
        h.connectedAnchor = t.connectedAnchor;
        h.axis = t.axis;
        h.useLimits = t.useLimits;
        h.limits = t.limits;
        h.useSpring = t.useSpring;
        h.spring = t.spring;
        h.enablePreprocessing = t.enablePreprocessing;
        h.massScale = t.massScale;
        h.connectedMassScale = t.connectedMassScale;
        h.connectedBody = links[i - 1];
        return h;
    }

    public void Release()
    {
        if (gripMode == GripMode.Free) return;
        grip.SetParent(null, true);
        gripMode = GripMode.Free;
        attachDuration = 0f;
        gripBody.isKinematic = false;
        gripBody.linearVelocity = gripVelocity;
        gripBody.angularVelocity = Vector3.zero;
    }

    public void Drive(Vector3 socket, Vector3 up)
    {
        if (gripMode == GripMode.Held) grip.SetParent(null, true);
        if (gripMode != GripMode.Driven) BeginKinematicGrip();
        gripMode = GripMode.Driven;
        drivenSocket = socket;
        drivenUp = up.sqrMagnitude > 1e-6f ? up.normalized : Vector3.up;
    }

    public void Place(Vector3 position, Quaternion rotation)
    {
        if (gripMode == GripMode.Held) grip.SetParent(null, true);
        grip.SetPositionAndRotation(position, rotation);
        Drive(gripSocket.position, grip.up);
    }

    public void Attach(Transform socket, float blend)
    {
        if (gripMode == GripMode.Free) BeginKinematicGrip();
        grip.SetParent(socket, true);
        gripMode = GripMode.Held;
        attachDuration = Mathf.Max(blend, 0f);
        attachTime = 0f;
        attachFromPosition = grip.localPosition;
        attachFromRotation = grip.localRotation;
        if (attachDuration <= 0f)
        {
            grip.localPosition = Vector3.zero;
            grip.localRotation = Quaternion.identity;
        }
    }

    private void BeginKinematicGrip()
    {
        gripBody.isKinematic = true;
        lastGripPosition = grip.position;
        lastGripRotation = grip.rotation;
    }

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        UpdateGrip(dt);

        Vector3 gripPosition = grip.position;
        Quaternion gripRotation = grip.rotation;
        Vector3 teethyNow = teethySocket.position;
        Vector3 hunterNow = hunter.position;
        Quaternion hunterRotation = Quaternion.Euler(0f, hunter.eulerAngles.y, 0f);
        Vector3 bodyNow = teethyBody.position;
        int steps = Mathf.Clamp(Mathf.CeilToInt(dt / maxStep), 1, maxSteps);
        float h = dt / steps;
        for (int s = 1; s <= steps; s++)
        {
            float alpha = s / (float)steps;
            if (gripMode != GripMode.Free)
            {
                Vector3 p = Vector3.Lerp(lastGripPosition, gripPosition, alpha);
                gripVelocity = (p - gripBody.position) / h;
                gripBody.MovePosition(p);
                gripBody.MoveRotation(Quaternion.Slerp(lastGripRotation, gripRotation, alpha));
            }
            teethyAnchor.MovePosition(Vector3.Lerp(lastTeethy, teethyNow, alpha));
            hunterCollider.MovePosition(Vector3.Lerp(lastHunter, hunterNow, alpha));
            hunterCollider.MoveRotation(Quaternion.Slerp(lastHunterRotation, hunterRotation, alpha));
            Vector3 body = Vector3.Lerp(lastBody, bodyNow, alpha);
            teethyCollider.MovePosition(body);
            nearHand = Vector3.Distance(body, GripSocketWorld()) <= teethyReach;
            Feed(h);
            physics.Simulate(h);
            Project();
        }
        lastGripPosition = gripPosition;
        lastGripRotation = gripRotation;
        lastTeethy = teethyNow;
        lastHunter = hunterNow;
        lastHunterRotation = hunterRotation;
        lastBody = bodyNow;

        if (gripMode == GripMode.Free) grip.SetPositionAndRotation(gripBody.position, gripBody.rotation);
        Render();
    }

    private void UpdateGrip(float dt)
    {
        if (gripMode == GripMode.Held && attachDuration > 0f && attachTime < attachDuration)
        {
            attachTime += dt;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(attachTime / attachDuration));
            grip.localPosition = Vector3.Lerp(attachFromPosition, Vector3.zero, u);
            grip.localRotation = Quaternion.Slerp(attachFromRotation, Quaternion.identity, u);
        }
        else if (gripMode == GripMode.Driven)
        {
            Quaternion want = Quaternion.FromToRotation(grip.up, drivenUp) * grip.rotation;
            grip.rotation = Quaternion.Slerp(grip.rotation, want, 1f - Mathf.Exp(-25f * dt));
            grip.position = drivenSocket - grip.rotation * gripSocket.localPosition;
        }
    }

    private void Feed(float h)
    {
        if (gripMode == GripMode.Held)
        {
            float need = Mathf.Min(Vector3.Distance(GripSocketWorld(), teethyAnchor.position) + slack, MaxLength);
            float want = Mathf.Max(targetLength, need);
            float stretch = Proxies();
            if (stretch > 0f) length = Mathf.Min(length + stretch * 0.5f, MaxLength);
            else if (length < need) length = Mathf.MoveTowards(length, need, catchUpSpeed * h);
            else if (want > length) length = Mathf.MoveTowards(length, want, feedOutSpeed * h);
            else length = Mathf.MoveTowards(length, want, (length - want > rushExcess ? rushFeedSpeed : feedInSpeed) * h);
        }
        else
        {
            Proxies();
            length = Mathf.MoveTowards(length, MaxLength, freeFeedSpeed * h);
        }
        length = Mathf.Clamp(length, linkPitch * 2f, MaxLength);

        while (active < count && length > active * linkPitch + 1e-4f) Insert();
        while (active > 2 && length < (active - 1 - feedHysteresis) * linkPitch) Remove();

        feedDepth = Mathf.Clamp(active * linkPitch - length, 0f, (1f + feedHysteresis) * linkPitch);
        Vector3 target = socketLocal + feedDir * feedDepth;
        feedAnchor = Vector3.Lerp(feedAnchor, target, 1f - Mathf.Exp(-anchorFollow * h));
        gripJoint.anchor = feedAnchor;
    }

    private float Proxies()
    {
        float stretch = Stretch() - stretchTolerance;
        bool calm = stretch < -stretchTolerance * 0.5f;
        if (stretch > 0f)
        {
            hunterCollider.detectCollisions = false;
            teethyBlocked = true;
        }
        else if (calm)
        {
            if (!hunterCollider.detectCollisions && HunterClear()) hunterCollider.detectCollisions = true;
            if (teethyBlocked && TeethyClear()) teethyBlocked = false;
        }
        teethyCollider.detectCollisions = !nearHand && !teethyBlocked;
        return stretch;
    }

    private bool TeethyClear()
    {
        float reach = ((SphereCollider)teethyShape).radius + 0.05f;
        Vector3 c = teethyCollider.position;
        int first = count - active;
        for (int i = first; i < count - 2; i++)
            if ((links[i].position - c).sqrMagnitude < reach * reach) return false;
        return true;
    }

    private bool HunterClear()
    {
        CapsuleCollider capsule = (CapsuleCollider)hunterShape;
        Transform t = hunterCollider.transform;
        float half = Mathf.Max(0f, capsule.height * 0.5f - capsule.radius);
        Vector3 bottom = t.TransformPoint(capsule.center - Vector3.up * half);
        Vector3 top = t.TransformPoint(capsule.center + Vector3.up * half);
        Vector3 axis = top - bottom;
        float reach = capsule.radius + 0.05f;
        int first = count - active;
        for (int i = first + handLinks; i < count; i++)
        {
            Vector3 p = links[i].position;
            float u = Mathf.Clamp01(Vector3.Dot(p - bottom, axis) / axis.sqrMagnitude);
            if ((p - (bottom + axis * u)).sqrMagnitude < reach * reach) return false;
        }
        return true;
    }

    private void Shift(Rigidbody rb, Vector3 delta)
    {
        if (delta.sqrMagnitude <= projectTolerance * projectTolerance) return;
        Vector3 p = rb.position + delta;
        rb.position = p;
        rb.transform.position = p;
    }

    private Vector3 FrontPoint(int i)
    {
        return links[i].transform.TransformPoint(i == count - 1 ? teethyJoint.connectedAnchor : templates[i + 1].connectedAnchor);
    }

    private Vector3 JointBack(int i, int first)
    {
        return i == first ? BackPoint(i) : links[i].transform.TransformPoint(templates[i].anchor);
    }

    private void Project()
    {
        int first = count - active;
        if (gripMode == GripMode.Free)
        {
            for (int i = count - 1; i >= first; i--)
            {
                Vector3 want = i == count - 1 ? teethyAnchor.position : JointBack(i + 1, first);
                Shift(links[i], want - FrontPoint(i));
            }
            Shift(gripBody, BackPoint(first) - gripBody.transform.TransformPoint(gripJoint.anchor));
            return;
        }
        for (int i = first; i < count; i++)
        {
            Vector3 want = i == first ? gripBody.transform.TransformPoint(gripJoint.anchor) : FrontPoint(i - 1);
            Shift(links[i], want - JointBack(i, first));
        }
        Vector3 gap = teethyAnchor.position - FrontPoint(count - 1);
        if (gap.sqrMagnitude <= projectTolerance * projectTolerance) return;
        for (int i = first; i < count; i++)
        {
            Vector3 p = links[i].position + gap * ((i - first + 1f) / active);
            links[i].position = p;
            links[i].transform.position = p;
        }
    }

    private float Stretch()
    {
        int first = count - active;
        float sum = Vector3.Distance(gripBody.transform.TransformPoint(gripJoint.anchor), BackPoint(first));
        for (int i = first + 1; i < count; i++)
        {
            HingeSettings t = templates[i];
            sum += Vector3.Distance(links[i].transform.TransformPoint(t.anchor), links[i - 1].transform.TransformPoint(t.connectedAnchor));
        }
        sum += Vector3.Distance(teethyAnchor.position, links[count - 1].transform.TransformPoint(teethyJoint.connectedAnchor));
        return sum;
    }

    private void Insert()
    {
        int f = count - active;
        int n = f - 1;
        Rigidbody fb = links[f];
        Rigidbody nb = links[n];
        HingeSettings t = templates[f];
        Vector3 pivot = fb.transform.TransformPoint(t.anchor);
        Quaternion rotation = fb.rotation * Quaternion.Euler(0f, 0f, -90f);
        Teleport(nb, pivot - rotation * t.connectedAnchor, rotation);
        hinges[f] = CreateHinge(f);

        Vector3 axis = fb.rotation * t.axis;
        Vector3 current = Vector3.ProjectOnPlane(rotation * Vector3.forward, axis);
        Vector3 desired = Vector3.ProjectOnPlane(gripBody.rotation * Vector3.up, axis);
        if (current.sqrMagnitude > 1e-6f && desired.sqrMagnitude > 1e-6f)
        {
            float range = t.useLimits ? Mathf.Min(Mathf.Abs(t.limits.min), Mathf.Abs(t.limits.max)) * 0.9f : 170f;
            float angle = Mathf.Clamp(Vector3.SignedAngle(current, desired, axis), -range, range);
            rotation = Quaternion.AngleAxis(angle, axis) * rotation;
            Teleport(nb, pivot - rotation * t.connectedAnchor, rotation);
        }

        nb.isKinematic = false;
        nb.linearVelocity = fb.GetPointVelocity(pivot);
        nb.angularVelocity = fb.angularVelocity;
        gripJoint.connectedBody = nb;
        feedAnchor = gripBody.transform.InverseTransformPoint(BackPoint(n));
        Vector3 offset = feedAnchor - socketLocal;
        feedDir = offset.sqrMagnitude > 1e-6f ? offset.normalized : Vector3.down;
        gripJoint.anchor = feedAnchor;
        active++;
        UpdateHandLinks();
    }

    private void Remove()
    {
        int f = count - active;
        int next = f + 1;
        DestroyImmediate(hinges[next]);
        hinges[next] = null;
        gripJoint.connectedBody = links[next];
        feedAnchor = gripBody.transform.InverseTransformPoint(BackPoint(next));
        feedDir = Vector3.down;
        gripJoint.anchor = feedAnchor;
        links[f].isKinematic = true;
        Teleport(links[f], GripSocketWorld(), gripBody.rotation);
        active--;
        UpdateHandLinks();
    }

    private void UpdateHandLinks()
    {
        int first = count - active;
        for (int i = 0; i < count; i++) Physics.IgnoreCollision(linkColliders[i], hunterShape, i < first + handLinks);
    }

    private void Render()
    {
        int first = count - active;
        for (int i = 0; i < count; i++)
        {
            bool on = i > first || (i == first && feedDepth < hideDepth * linkPitch);
            if (linkRenderers[i] != null && linkRenderers[i].enabled != on) linkRenderers[i].enabled = on;
        }
    }
}
