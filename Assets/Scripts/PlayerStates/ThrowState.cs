public class ThrowState : PlayerState
{
    public ThrowState(PlayerController player) : base(player) { }

    public override void Enter()
    {
        if (player.UsesTeethy) player.Teethy.BeginWindUp(player.ThrowDirection);
        else player.SpawnPokeball();
        player.CanMove = false;
        player.Animator.SetTrigger("Throw");
    }

    public override void Exit()
    {
        player.ReleaseTeethy();
        player.IsThrowing = false;
        player.CanMove = true;
    }

    public override PlayerState CheckExit()
    {
        if (!player.Grounded) return player.Air;
        if (player.IsThrowing) return null;
        return player.Locomotion;
    }
}
