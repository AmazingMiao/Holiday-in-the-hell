using System;
using UnityEngine;

public class HunterEnding : MonoBehaviour
{
    private static readonly int EndParam = Animator.StringToHash("End");
    private static readonly int AimParam = Animator.StringToHash("Aim");
    private static readonly int HasTeethyParam = Animator.StringToHash("HasTeethy");
    private static readonly int IsGroundedParam = Animator.StringToHash("IsGrounded");
    private static readonly int SpeedParam = Animator.StringToHash("Speed");

    [SerializeField] private PlayerController player;
    [SerializeField] private Animator animator;
    [SerializeField] private CharacterController body;

    public event Action Locked;

    public void Pose(Quaternion facing)
    {
        player.SetInput(false);
        player.enabled = false;
        body.enabled = false;
        transform.SetPositionAndRotation(Ground.Snap(transform.position), facing);
        body.enabled = true;
        int legs = animator.GetLayerIndex("Legs");
        if (legs >= 0) animator.SetLayerWeight(legs, 0f);
        animator.SetBool(AimParam, false);
        animator.SetBool(HasTeethyParam, true);
        animator.SetBool(IsGroundedParam, true);
        animator.SetFloat(SpeedParam, 0f);
        animator.SetTrigger(EndParam);
    }

    public void PoseLock()
    {
        Locked?.Invoke();
    }
}
