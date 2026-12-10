public class CatchState : PlayerState
{
    public CatchState(PlayerController player) : base(player) { }

    public override void Enter()
    {
        player.CanMove = false;
        player.TargetSpeed = 0;
        player.Animator.SetBool("IsMoving", false);
        player.Animator.SetBool("Aim", false);
        player.BeginCatch();
    }

    public override void Exit()
    {
        player.CanMove = true;
    }

    public override PlayerState CheckExit()
    {
        if (player.IsCatching) return null;
        return player.Grounded ? player.Locomotion : player.Air;
    }
}
