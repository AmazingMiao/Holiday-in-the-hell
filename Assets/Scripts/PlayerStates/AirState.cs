public class AirState : PlayerState
{
    public AirState(PlayerController player) : base(player) { }

    public override void Enter()
    {
        player.Animator.SetBool("IsGrounded", false);
    }

    public override void Exit()
    {
        player.Animator.SetBool("IsGrounded", true);
        player.Animator.ResetTrigger("Jump");
    }

    public override PlayerState CheckExit()
    {
        if (!player.Grounded) return null;
        return player.IsThrowing ? player.Throw : player.Locomotion;
    }
}
