public class AimState : PlayerState
{
    public AimState(PlayerController player) : base(player) { }

    public override void Enter()
    {
        player.CanMove = true;
        player.TargetSpeed = player.AimWalkSpeed;
        player.Animator.SetBool("IsMoving", false);
        player.Animator.SetBool("Aim", true);
    }

    public override void Exit()
    {
        player.Animator.SetBool("Aim", false);
        player.LowerRevolver();
        player.CanMove = true;
    }

    public override void Tick()
    {
        player.TargetSpeed = player.IsMoving ? player.AimWalkSpeed : 0f;
        player.TryFire();
    }

    public override PlayerState CheckExit()
    {
        if (!player.Grounded) return player.Air;
        if (player.WantsCatch) return player.Catch;
        if (player.IsAimPressed && !player.HasTeethy) return null;
        return player.Locomotion;
    }
}
