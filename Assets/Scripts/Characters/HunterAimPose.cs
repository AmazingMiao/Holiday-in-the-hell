using UnityEngine;

[DefaultExecutionOrder(500)]
public class HunterAimPose : MonoBehaviour
{
    private static readonly int AimStartHash = Animator.StringToHash("AimStart");
    private static readonly int AimLoopHash = Animator.StringToHash("AimLoop");
    private static readonly int FireHash = Animator.StringToHash("Fire");
    private static readonly int AimEndHash = Animator.StringToHash("AimEnd");

    [SerializeField] private PlayerController player;
    [SerializeField] private Animator animator;
    [SerializeField] private Revolver revolver;
    [SerializeField] private Transform upperChest;
    [SerializeField] private Transform head;
    [SerializeField] private Transform upperArm;
    [SerializeField] private float chestShare = 0.35f;
    [SerializeField] private float headShare = 0.55f;
    [SerializeField] private float maxPitch = 55f;
    [SerializeField] private float minDistance = 4f;
    [SerializeField] private float blendSpeed = 8f;

    private float weight;
    private Quaternion armCorrection = Quaternion.identity;
    private Vector3 restBore = Vector3.forward;

    private float TargetWeight()
    {
        AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(0);
        float w = StateWeight(st);
        if (animator.IsInTransition(0))
        {
            float t = animator.GetAnimatorTransitionInfo(0).normalizedTime;
            w = Mathf.Lerp(w, StateWeight(animator.GetNextAnimatorStateInfo(0)), t);
        }
        return w;
    }

    private static float StateWeight(AnimatorStateInfo st)
    {
        if (st.shortNameHash == AimLoopHash || st.shortNameHash == FireHash) return 1f;
        if (st.shortNameHash == AimStartHash) return Mathf.Clamp01((st.normalizedTime - 0.5f) / 0.4f);
        if (st.shortNameHash == AimEndHash) return Mathf.Clamp01(1f - st.normalizedTime / 0.4f);
        return 0f;
    }

    private void LateUpdate()
    {
        weight = Mathf.MoveTowards(weight, TargetWeight(), blendSpeed * Time.deltaTime);
        if (animator.GetCurrentAnimatorStateInfo(0).shortNameHash == AimLoopHash && !animator.IsInTransition(0))
            restBore = Vector3.Slerp(restBore, transform.InverseTransformDirection(revolver.BarrelDirection), 0.25f);
        if (weight <= 0.001f)
        {
            armCorrection = Quaternion.identity;
            return;
        }
        Camera cam = player.Cam;
        Vector3 aim = player.AimPoint;
        Vector3 fromCam = aim - cam.transform.position;
        if (Vector3.Dot(fromCam, cam.transform.forward) < minDistance) aim = cam.transform.position + cam.transform.forward * Mathf.Max(minDistance, fromCam.magnitude);

        Vector3 right = transform.right;
        Vector3 want = aim - revolver.MuzzlePosition;
        float pitch = Mathf.Clamp(Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.TransformDirection(restBore), right), Vector3.ProjectOnPlane(want, right), right), -maxPitch, maxPitch);
        upperChest.rotation = Quaternion.AngleAxis(pitch * chestShare * weight, right) * upperChest.rotation;
        head.rotation = Quaternion.AngleAxis(pitch * (headShare - chestShare) * weight, right) * head.rotation;

        Vector3 rest = Quaternion.AngleAxis(pitch * chestShare * weight, right) * transform.TransformDirection(restBore);
        want = aim - revolver.MuzzlePosition;
        Quaternion fix = Quaternion.FromToRotation(rest, want.normalized);
        armCorrection = Quaternion.Slerp(armCorrection, fix, 1f - Mathf.Exp(-30f * Time.deltaTime));
        upperArm.rotation = Quaternion.Slerp(Quaternion.identity, armCorrection, weight) * upperArm.rotation;
    }
}
