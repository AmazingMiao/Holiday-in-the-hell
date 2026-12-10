public class WalkState : PlayerState
{
    public WalkState(PlayerController player) : base(player) { }

    public override void Enter()
    {
        player.TargetSpeed = player.WalkSpeed;
        player.Animator.SetBool("IsMoving", true);
    }

    public override PlayerState CheckExit()
    {
        return player.Interrupt() ?? player.Locomotion;
    }
}
