using UnityEngine;

[DefaultExecutionOrder(1000)]
public class HunterCoatMotion : MonoBehaviour
{
    private const int Joints = 4;
    private const float Step = 1f / 120f;
    private const float SnapDistance = 0.2f;

    [SerializeField] private Transform[] chains;
    [SerializeField] private Transform[] legs;
    [SerializeField] private float legRadius = 0.08f;
    [SerializeField] private float[] stiffness = { 0.5f, 0.025f, 0.012f };
    [SerializeField] private float drag = 8f;
    [SerializeField] private float frontDrag = 0.2f;
    [SerializeField] private float damping = 0.01f;
    [SerializeField] private float gust = 0.6f;
    [SerializeField] private float gustFrequency = 2.5f;
    [SerializeField] private float maxAngle = 75f;
    [SerializeField] private float resetDistance = 2f;

    private Transform[,] joints;
    private float[] chainDrag;
    private Vector3[,] anim;
    private Vector3[,] lastAnim;
    private Vector3[,] pos;
    private Vector3[,] prev;
    private Quaternion[,] animated;
    private Quaternion[,] written;
    private bool primed;
    private float clock;
    private float lastStep = Step;

    private void Awake()
    {
        int n = chains.Length;
        joints = new Transform[n, Joints];
        chainDrag = new float[n];
        anim = new Vector3[n, Joints];
        lastAnim = new Vector3[n, Joints];
        pos = new Vector3[n, Joints];
        prev = new Vector3[n, Joints];
        animated = new Quaternion[n, Joints - 1];
        written = new Quaternion[n, Joints - 1];
        for (int c = 0; c < n; c++)
        {
            Transform bone = chains[c];
            for (int j = 0; j < Joints; j++)
            {
                joints[c, j] = bone;
                if (bone.childCount > 0) bone = bone.GetChild(0);
            }
            chainDrag[c] = Vector3.Dot(chains[c].position - transform.position, transform.forward) > 0f ? frontDrag : 1f;
        }
    }

    private void OnEnable()
    {
        primed = false;
    }

    private void LateUpdate()
    {
        int n = chains.Length;
        for (int c = 0; c < n; c++)
        {
            for (int j = 0; j < Joints - 1; j++)
            {
                Transform bone = joints[c, j];
                if (primed && bone.localRotation == written[c, j]) bone.localRotation = animated[c, j];
                animated[c, j] = bone.localRotation;
            }
            for (int j = 0; j < Joints; j++) anim[c, j] = joints[c, j].position;
        }

        float dt = Time.deltaTime;
        if (!primed || dt > 0.25f || (anim[0, 0] - lastAnim[0, 0]).sqrMagnitude > resetDistance * resetDistance || Snapped())
        {
            System.Array.Copy(anim, pos, anim.Length);
            System.Array.Copy(anim, prev, anim.Length);
            System.Array.Copy(anim, lastAnim, anim.Length);
            lastStep = Step;
            primed = true;
        }
        else if (dt > 0f)
        {
            Simulate(dt);
            System.Array.Copy(anim, lastAnim, anim.Length);
        }

        for (int c = 0; c < n; c++)
        {
            for (int j = 0; j < Joints - 1; j++)
            {
                Transform bone = joints[c, j];
                Vector3 from = joints[c, j + 1].position - bone.position;
                bone.rotation = Quaternion.FromToRotation(from, pos[c, j + 1] - bone.position) * bone.rotation;
                written[c, j] = bone.localRotation;
            }
        }
    }

    private void Simulate(float dt)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / Step - 0.01f));
        float h = dt / steps;
        float r = h / Step;
        float keep = Mathf.Pow(1f - damping, r);
        float maxRadians = maxAngle * Mathf.Deg2Rad;
        for (int s = 1; s <= steps; s++)
        {
            float f = (float)s / steps;
            clock += h;
            for (int c = 0; c < chains.Length; c++)
            {
                Vector3 anchorVelocity = (anim[c, 0] - lastAnim[c, 0]) / dt;
                anchorVelocity.y = 0f;
                float wind = gust * anchorVelocity.magnitude;
                float airDrag = drag * chainDrag[c] * h * h;
                pos[c, 0] = Vector3.Lerp(lastAnim[c, 0], anim[c, 0], f);
                for (int j = 1; j < Joints; j++)
                {
                    Vector3 rest = Vector3.Lerp(lastAnim[c, j] - lastAnim[c, j - 1], anim[c, j] - anim[c, j - 1], f);
                    Vector3 velocity = (pos[c, j] - prev[c, j]) / lastStep;
                    Vector3 air = Gust(c * 3 + j) * wind - velocity;
                    Vector3 next = pos[c, j] + velocity * (h * keep) + air * (air.magnitude * airDrag);
                    prev[c, j] = pos[c, j];
                    next += (pos[c, j - 1] + rest - next) * Mathf.Min(1f, stiffness[j - 1] * r * r);
                    next = PushOut(next, Vector3.Lerp(lastAnim[c, j], anim[c, j], f));
                    pos[c, j] = pos[c, j - 1] + Vector3.RotateTowards(rest, next - pos[c, j - 1], maxRadians, 0f);
                }
            }
            lastStep = h;
        }
    }

    private bool Snapped()
    {
        for (int c = 0; c < chains.Length; c++)
        {
            Vector3 change = anim[c, Joints - 1] - anim[c, 0] - (lastAnim[c, Joints - 1] - lastAnim[c, 0]);
            if (change.sqrMagnitude > SnapDistance * SnapDistance) return true;
        }
        return false;
    }

    private Vector3 Gust(int seed)
    {
        float t = clock * gustFrequency;
        return new Vector3(Wave(t, seed), 0.5f * Wave(t * 1.3f, seed + 9), Wave(t * 0.9f, seed + 4));
    }

    private static float Wave(float t, float seed)
    {
        return 0.6f * Mathf.Sin(2.1f * t + seed) + 0.4f * Mathf.Sin(3.7f * t + 1.9f * seed);
    }

    private Vector3 PushOut(Vector3 p, Vector3 posed)
    {
        foreach (Transform leg in legs)
        {
            Vector3 a = leg.position;
            Vector3 ab = leg.GetChild(0).position - a;
            float radius = Mathf.Min(legRadius, (posed - Closest(a, ab, posed)).magnitude);
            Vector3 q = Closest(a, ab, p);
            Vector3 d = p - q;
            if (d.sqrMagnitude < radius * radius) p = q + (d.sqrMagnitude > 1e-8f ? d.normalized : transform.forward) * radius;
        }
        return p;
    }

    private static Vector3 Closest(Vector3 a, Vector3 ab, Vector3 p)
    {
        return a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
    }
}
