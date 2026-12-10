public class SprintState : PlayerState
{
    public SprintState(PlayerController player) : base(player) { }

    public override void Enter()
    {
        player.TargetSpeed = player.SprintSpeed;
        player.Animator.SetBool("IsMoving", true);
    }

    public override PlayerState CheckExit()
    {
        return player.Interrupt() ?? player.Locomotion;
    }
}
