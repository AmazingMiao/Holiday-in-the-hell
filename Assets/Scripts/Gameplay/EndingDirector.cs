using System.Collections;
using MoreMountains.Feedbacks;
using Unity.Cinemachine;
using UnityEngine;

public class EndingDirector : MonoBehaviour
{
    [SerializeField] private GameFlow flow;
    [SerializeField] private CaptureEncounter encounter;
    [SerializeField] private HunterEnding hunter;
    [SerializeField] private TeethyController teethy;
    [SerializeField] private Transform rig;
    [SerializeField] private CinemachineCamera endCamera;
    [SerializeField] private Transform viewCamera;
    [SerializeField] private ScoreForge forge;
    [SerializeField] private MMF_Player cutIn;
    [SerializeField] private MMF_Player cutOut;
    [SerializeField] private MMF_Player chains;
    [SerializeField] private Vector3 cameraOffset = new Vector3(0.972f, 0.55f, 2.085f);
    [SerializeField] private Vector3 lookOffset = new Vector3(-0.317f, 1.35f, 0.148f);
    [SerializeField] private Vector3 teethySpot = new Vector3(0.7f, 0f, -0.55f);
    [SerializeField] private float teethyRing = 1f;
    [SerializeField] private float teethyTop = 0.85f;
    [SerializeField] private float lensFov = 34f;
    [SerializeField] private float[] yawTries = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 135f, -135f, 180f };
    [SerializeField] private float clearance = 0.3f;
    [SerializeField] private float cutHold = 0.14f;
    [SerializeField] private float lockTimeout = 2.6f;
    [SerializeField] private float hitStopScale = 0.05f;
    [SerializeField] private float hitStopTime = 0.12f;
    [SerializeField] private float scoreDelay = 0.6f;
    [SerializeField] private int endPriority = 50;

    private bool staged;
    private bool locked;

    public bool Locked => locked;

    private void OnEnable()
    {
        flow.Ended += Begin;
        hunter.Locked += Lock;
    }

    private void OnDisable()
    {
        flow.Ended -= Begin;
        hunter.Locked -= Lock;
    }

    private void Begin()
    {
        if (staged) return;
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        cutIn.PlayFeedbacks();
        yield return new WaitForSecondsRealtime(cutHold);
        Stage();
        cutOut.PlayFeedbacks();
        yield return new WaitForSecondsRealtime(lockTimeout);
        Lock();
    }

    private void Stage()
    {
        staged = true;
        encounter.Abort();
        Quaternion facing = PickFacing();
        hunter.Pose(facing);
        Vector3 h = hunter.transform.position;
        Vector3 cam = h + facing * cameraOffset;
        Vector3 look = h + facing * lookOffset;
        rig.SetPositionAndRotation(cam, Quaternion.LookRotation(look - cam, Vector3.up));
        teethy.Park(HiddenSpot(h, facing));
        rig.gameObject.SetActive(true);
        endCamera.Priority = endPriority;
    }

    private Quaternion PickFacing()
    {
        Vector3 h = hunter.transform.position;
        Vector3 toView = viewCamera.position - h;
        toView.y = 0f;
        float baseYaw = toView.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toView).eulerAngles.y : hunter.transform.eulerAngles.y;
        foreach (float d in yawTries)
        {
            Quaternion q = Quaternion.Euler(0f, baseYaw + d, 0f);
            if (Clear(h, q)) return q;
        }
        return Quaternion.Euler(0f, baseYaw, 0f);
    }

    private bool Clear(Vector3 h, Quaternion q)
    {
        Vector3 cam = h + q * cameraOffset;
        if (Ground.Height(cam) > cam.y - 0.2f) return false;
        Vector3 chest = h + Vector3.up * 1.3f;
        Vector3 d = chest - cam;
        float reach = d.magnitude - 0.45f;
        foreach (RaycastHit hit in Physics.SphereCastAll(cam, clearance, d.normalized, reach, ~0, QueryTriggerInteraction.Ignore))
        {
            Transform t = hit.collider.transform;
            if (t.IsChildOf(hunter.transform) || t.IsChildOf(teethy.transform)) continue;
            return false;
        }
        return true;
    }

    private Vector3 HiddenSpot(Vector3 h, Quaternion facing)
    {
        if (!Seen(h + facing * teethySpot)) return teethySpot;
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f * Mathf.Deg2Rad;
            Vector3 local = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * teethyRing;
            if (!Seen(h + facing * local)) return local;
        }
        return new Vector3(0f, 0f, -teethyRing);
    }

    private bool Seen(Vector3 ground)
    {
        float tv = Mathf.Tan(lensFov * 0.5f * Mathf.Deg2Rad);
        float th = tv * 16f / 9f;
        for (int k = 0; k < 3; k++)
        {
            Vector3 p = Quaternion.Inverse(rig.rotation) * (ground + Vector3.up * teethyTop * k * 0.5f - rig.position);
            if (p.z <= 0.05f) continue;
            if (Mathf.Abs(p.x / (p.z * th)) < 1.08f && Mathf.Abs(p.y / (p.z * tv)) < 1.08f) return true;
        }
        return false;
    }

    private void Lock()
    {
        if (locked || !staged) return;
        locked = true;
        StartCoroutine(HitStop());
        chains.PlayFeedbacks();
        StartCoroutine(Score());
    }

    private IEnumerator HitStop()
    {
        Time.timeScale = hitStopScale;
        yield return new WaitForSecondsRealtime(hitStopTime);
        Time.timeScale = 1f;
    }

    private IEnumerator Score()
    {
        yield return new WaitForSecondsRealtime(scoreDelay);
        forge.Play(encounter.Captured, encounter.ImpsTotal, flow.Result);
    }
}
