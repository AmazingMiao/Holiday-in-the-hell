using System;
using UnityEngine;

[DefaultExecutionOrder(-50)]
public class HunterLounge : MonoBehaviour
{
    private static readonly int LoungeParam = Animator.StringToHash("Lounge");
    private static readonly int GunSpinParam = Animator.StringToHash("GunSpin");
    private static readonly int GunFlipParam = Animator.StringToHash("GunFlip");
    private static readonly int GunPXParam = Animator.StringToHash("GunPX");
    private static readonly int GunPYParam = Animator.StringToHash("GunPY");
    private static readonly int GunPZParam = Animator.StringToHash("GunPZ");
    private static readonly int GunQXParam = Animator.StringToHash("GunQX");
    private static readonly int GunQYParam = Animator.StringToHash("GunQY");
    private static readonly int GunQZParam = Animator.StringToHash("GunQZ");
    private static readonly int GunQWParam = Animator.StringToHash("GunQW");
    private static readonly int DrinkTiltParam = Animator.StringToHash("DrinkTilt");
    private static readonly int LoungeState = Animator.StringToHash("Lounge");
    private static readonly int LocomotionState = Animator.StringToHash("Locomotion");

    [SerializeField] private Animator animator;
    [SerializeField] private TeethyChain chain;
    [SerializeField] private TeethyController teethy;
    [SerializeField] private Vector3 teethySpot = new Vector3(1.05f, 0f, -0.8f);
    [SerializeField] private Transform handSocket;
    [SerializeField] private Transform drink;
    [SerializeField] private Transform drinkSocket;
    [SerializeField] private Transform revolver;
    [SerializeField] private Vector3 spinPivot;
    [SerializeField] private Vector3 spinAxis = Vector3.right;
    [SerializeField] private Quaternion drinkHeld = Quaternion.identity;
    [SerializeField] private Vector3 gripRestPosition;
    [SerializeField] private Quaternion gripRestRotation = Quaternion.identity;
    [SerializeField] private Vector3 drinkRestPosition;
    [SerializeField] private Quaternion drinkRestRotation = Quaternion.identity;
    [SerializeField] private float handBlend = 0.15f;

    private bool lounging = true;
    private bool rising;
    private bool gripTaken;
    private bool drinkDown;
    private bool spinning;
    private int handLayer = -1;
    private float handWeight;
    private Vector3 gunPosition;
    private Quaternion gunRotation;
    private Vector3 teethyHome;

    public bool Lounging => lounging;
    public event Action Risen;

    private void Awake()
    {
        handLayer = animator.GetLayerIndex("RightHand");
        gunPosition = revolver.localPosition;
        gunRotation = revolver.localRotation;
    }

    private void Start()
    {
        animator.SetBool(LoungeParam, true);
        animator.Play(LoungeState, 0, 0f);
        if (handLayer >= 0) animator.SetLayerWeight(handLayer, 0f);
        drink.SetParent(drinkSocket, false);
        drink.localPosition = Vector3.zero;
        drink.localRotation = drinkHeld;
        chain.Place(gripRestPosition, gripRestRotation);
        if (teethy != null)
        {
            teethyHome = teethy.IdleSpot;
            teethy.SetIdleSpot(teethySpot);
        }
    }

    public void Rise()
    {
        if (!lounging || rising) return;
        rising = true;
        animator.SetBool(LoungeParam, false);
    }

    public void Skip()
    {
        if (!lounging) return;
        animator.SetBool(LoungeParam, false);
        animator.Play(LocomotionState, 0, 0f);
        SetDrink();
        TakeGrip();
        lounging = false;
        rising = false;
    }

    public void SetDrink()
    {
        if (drinkDown) return;
        drinkDown = true;
        drink.SetParent(transform.parent, true);
        drink.SetPositionAndRotation(drinkRestPosition, drinkRestRotation);
    }

    public void TakeGrip()
    {
        if (gripTaken) return;
        gripTaken = true;
        chain.Attach(handSocket, 0.12f);
        if (teethy != null) teethy.SetIdleSpot(teethyHome);
    }

    public void EndGetUp()
    {
        if (!lounging) return;
        SetDrink();
        TakeGrip();
        lounging = false;
        rising = false;
        Risen?.Invoke();
    }

    private void LateUpdate()
    {
        if (handLayer >= 0)
        {
            float want = gripTaken ? 1f : 0f;
            if (handWeight != want || lounging)
            {
                handWeight = Mathf.MoveTowards(handWeight, want, Time.deltaTime / Mathf.Max(handBlend, 0.01f));
                animator.SetLayerWeight(handLayer, handWeight);
            }
        }
        if (!drinkDown) drink.localRotation = Quaternion.Slerp(drinkHeld, Quaternion.identity, Mathf.Clamp01(animator.GetFloat(DrinkTiltParam)));
        float flip = Mathf.Clamp01(animator.GetFloat(GunFlipParam));
        if (flip > 0.0005f)
        {
            Vector3 basePosition = new Vector3(animator.GetFloat(GunPXParam), animator.GetFloat(GunPYParam), animator.GetFloat(GunPZParam));
            Vector4 b = new Vector4(animator.GetFloat(GunQXParam), animator.GetFloat(GunQYParam), animator.GetFloat(GunQZParam), animator.GetFloat(GunQWParam));
            Quaternion baseRotation = b.sqrMagnitude > 1e-6f ? new Quaternion(b.x, b.y, b.z, b.w).normalized : Quaternion.identity;
            Quaternion q = Quaternion.AngleAxis(animator.GetFloat(GunSpinParam), spinAxis);
            Quaternion spinRotation = baseRotation * q;
            Vector3 spinPosition = basePosition + baseRotation * (spinPivot - q * spinPivot);
            revolver.localRotation = Quaternion.Slerp(gunRotation, spinRotation, flip);
            revolver.localPosition = Vector3.Lerp(gunPosition, spinPosition, flip);
            spinning = true;
        }
        else if (spinning)
        {
            revolver.localRotation = gunRotation;
            revolver.localPosition = gunPosition;
            spinning = false;
        }
    }
}
