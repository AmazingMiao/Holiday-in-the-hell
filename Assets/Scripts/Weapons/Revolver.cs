using MoreMountains.Feedbacks;
using UnityEngine;

public class Revolver : MonoBehaviour
{
    private static readonly int CockParam = Animator.StringToHash("Cock");
    private static readonly int FireParam = Animator.StringToHash("Fire");
    private static readonly int DecockParam = Animator.StringToHash("Decock");

    [SerializeField] private Animator animator;
    [SerializeField] private Transform muzzle;
    [SerializeField] private Transform cylinder;
    [SerializeField] private Transform shotTarget;
    [SerializeField] private MMF_Player fireFeedback;
    [SerializeField] private MMF_Player fireSound;
    [SerializeField] private MMF_Player impactSound;

    public Vector3 MuzzlePosition => muzzle.position;
    public Vector3 BarrelDirection => (muzzle.position - cylinder.position).normalized;

    public void Cock()
    {
        animator.SetTrigger(CockParam);
    }

    public void Lower()
    {
        animator.ResetTrigger(CockParam);
        animator.ResetTrigger(FireParam);
        animator.SetTrigger(DecockParam);
    }

    public void Fire(Vector3 point, bool impact)
    {
        animator.ResetTrigger(DecockParam);
        animator.SetTrigger(FireParam);
        shotTarget.SetPositionAndRotation(point, Quaternion.LookRotation(point - muzzle.position));
        fireFeedback.PlayFeedbacks();
        fireSound.PlayFeedbacks();
        if (impact) impactSound.PlayFeedbacks();
    }
}
