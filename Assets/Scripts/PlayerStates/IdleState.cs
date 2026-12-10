public class IdleState : PlayerState
{
    public IdleState(PlayerController player) : base(player) { }

    public override void Enter()
    {
        player.CanMove = true;
        player.TargetSpeed = 0;
        player.Animator.SetBool("IsMoving", false);
    }

    public override PlayerState CheckExit()
    {
        return player.Interrupt() ?? player.Locomotion;
    }
}
