public class SwingState : PlayerState
{
    public SwingState(PlayerController player) : base(player) { }

    public override void Enter()
    {
        player.CanMove = true;
        player.TargetSpeed = player.AimWalkSpeed;
        player.Animator.SetBool("IsMoving", false);
        player.Animator.SetBool("Aim", true);
        player.Teethy.BeginSwing();
    }

    public override void Exit()
    {
        player.Animator.SetBool("Aim", false);
        if (!player.IsThrowing) player.Teethy.EndSwing();
        player.CanMove = true;
    }

    public override void Tick()
    {
        player.TargetSpeed = player.IsMoving ? player.AimWalkSpeed : 0f;
    }

    public override PlayerState CheckExit()
    {
        if (!player.Grounded)
        {
            player.IsThrowing = false;
            return player.Air;
        }
        if (player.IsThrowing) return player.Teethy.CanThrowNow(player.ThrowDirection) ? player.Throw : null;
        if (player.IsAimPressed) return null;
        return player.Locomotion;
    }
}
