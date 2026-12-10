using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public IdleState Idle { get; private set; }
    public WalkState Walk { get; private set; }
    public SprintState Sprint { get; private set; }
    public AirState Air { get; private set; }
    public ThrowState Throw { get; private set; }
    public SwingState Swing { get; private set; }
    public AimState Aim { get; private set; }
    public CatchState Catch { get; private set; }
    private PlayerState currentState;

    private PlayerInputActions playerInputActions;
    [SerializeField] private CharacterController controller;
    [SerializeField] private Camera cam;
    [SerializeField] private Animator animator;
    [SerializeField] private GameObject pokeballPrefab;
    [SerializeField] private Transform handTransform;

    private float verticalSpeed;
    private Vector2 inputMove;
    private Vector3 moveDirection;
    private Vector3 camForward;
    private float targetSpeed;
    private float moveSpeed;
    private bool grounded;
    private bool isMoving;
    private bool isThrowing;
    private bool canMove;
    [SerializeField] private float walkSpeed;
    [SerializeField] private float sprintSpeed;
    [SerializeField] private float acceleration;
    [SerializeField] private float gravity = -9.8f;
    [SerializeField] private float jumpHeight;
    [SerializeField] private float groundCastDist;
    [SerializeField] private float groundProbeLift = 0.3f;
    [SerializeField] private float turnSpeed;
    [SerializeField] private float throwUpward;
    private Pokeball heldPokeball;

    [SerializeField] private TeethyController teethy;
    [SerializeField] private Revolver revolver;
    [SerializeField] private float throwRange = 16f;
    [SerializeField] private float lockAngle = 9f;
    [SerializeField] private float shotRange = 45f;
    [SerializeField] private float fireBuffer = 0.25f;
    [SerializeField] private float catchTimeout = 1.2f;
    [SerializeField] private float aimWalkSpeed = 1.3f;
    [SerializeField] private float legsBlend = 0.15f;
    [SerializeField] private float strafeDamp = 0.1f;
    private readonly RaycastHit[] aimHits = new RaycastHit[24];
    private ImpController lockTarget;
    private DemonSoul aimSoul;
    private Vector3 aimPoint;
    private float firePressedAt = -10f;
    private bool revolverReady;
    private bool isCatching;
    private float catchTimer;
    private int legsLayer = -1;
    private float legsWeight;
    private bool inputOn = true;

    private static readonly int SpeedParam = Animator.StringToHash("Speed");
    private static readonly int HasTeethyParam = Animator.StringToHash("HasTeethy");
    private static readonly int IsGroundedParam = Animator.StringToHash("IsGrounded");
    private static readonly int FireParam = Animator.StringToHash("Fire");
    private static readonly int CatchParam = Animator.StringToHash("Catch");
    private static readonly int MoveXParam = Animator.StringToHash("MoveX");
    private static readonly int MoveZParam = Animator.StringToHash("MoveZ");
    private static readonly int StrafeRateParam = Animator.StringToHash("StrafeRate");
    private static readonly int JumpParam = Animator.StringToHash("Jump");
    private static readonly int[] StrafeStates =
    {
        Animator.StringToHash("SwingStart"), Animator.StringToHash("SwingLoop"), Animator.StringToHash("AimStart"),
        Animator.StringToHash("AimLoop"), Animator.StringToHash("Fire"), Animator.StringToHash("AimEnd")
    };

    public Animator Animator => animator;
    public bool Grounded => grounded;
    public bool IsMoving => isMoving;
    public bool IsSprintPressed => playerInputActions.Player.Sprint.IsPressed();
    public bool IsThrowing { get => isThrowing; set => isThrowing = value; }
    public bool CanMove { get => canMove; set => canMove = value; }
    public float TargetSpeed { get => targetSpeed; set => targetSpeed = value; }
    public float WalkSpeed => walkSpeed;
    public float SprintSpeed => sprintSpeed;
    public bool IsAimPressed => playerInputActions.Player.Aim.IsPressed();
    public bool UsesTeethy => teethy != null;
    public bool HasTeethy => teethy != null && teethy.InHand;
    public bool WantsSwing => IsAimPressed && HasTeethy && teethy.CanSwing;
    public bool WantsAim => IsAimPressed && teethy != null && !teethy.InHand && revolver != null;
    public bool WantsCatch => teethy != null && teethy.ReadyForCatch;
    public bool IsCatching => isCatching;
    public bool IsSwinging => currentState == Swing;
    public bool IsAiming => currentState == Aim;
    public bool IsStrafing => currentState == Swing || currentState == Aim;
    public float AimWalkSpeed => aimWalkSpeed;
    public bool IsThrowingTeethy => currentState == Throw && teethy != null;
    public bool CanReceiveTeethy => grounded && (currentState == Idle || currentState == Walk || currentState == Sprint || currentState == Aim);
    public float MoveSpeed => moveSpeed;
    public TeethyController Teethy => teethy;
    public ImpController LockTarget => lockTarget;
    public DemonSoul AimSoul => aimSoul;
    public Vector3 AimPoint => aimPoint;
    public Camera Cam => cam;

    public PlayerState Locomotion => !isMoving ? Idle : IsSprintPressed ? Sprint : Walk;

    public PlayerState Interrupt()
    {
        if (!grounded) return Air;
        if (isThrowing) return Throw;
        if (WantsCatch) return Catch;
        if (WantsSwing) return Swing;
        return WantsAim ? Aim : null;
    }

    public Vector3 ThrowDirection
    {
        get
        {
            Vector3 target = lockTarget != null ? lockTarget.Center : aimPoint;
            Vector3 dir = target - transform.position;
            dir.y = 0;
            return dir.sqrMagnitude > 0.01f ? dir.normalized : camForward;
        }
    }

    private void Awake()
    {
        playerInputActions = new PlayerInputActions();

        Idle = new IdleState(this);
        Walk = new WalkState(this);
        Sprint = new SprintState(this);
        Air = new AirState(this);
        Throw = new ThrowState(this);
        Swing = new SwingState(this);
        Aim = new AimState(this);
        Catch = new CatchState(this);
    }

    private void OnEnable()
    {
        LockCursor(inputOn);
        if (inputOn) playerInputActions.Player.Enable();

        playerInputActions.Player.Move.performed += OnMove;
        playerInputActions.Player.Move.canceled += OnMove;
        playerInputActions.Player.Jump.performed += OnJump;
        playerInputActions.Player.Throw.performed += OnThrow;
    }

    private void OnDisable()
    {
        playerInputActions.Player.Move.performed -= OnMove;
        playerInputActions.Player.Move.canceled -= OnMove;
        playerInputActions.Player.Jump.performed -= OnJump;
        playerInputActions.Player.Throw.performed -= OnThrow;

        playerInputActions.Player.Disable();
        LockCursor(false);
    }

    private void OnApplicationFocus(bool focus)
    {
        if (focus && enabled && inputOn) LockCursor(true);
    }

    public void SetInput(bool on)
    {
        inputOn = on;
        if (on) playerInputActions.Player.Enable();
        else playerInputActions.Player.Disable();
        inputMove = Vector2.zero;
        LockCursor(on);
    }

    private static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private void UpdateCursor()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) LockCursor(false);
    }

    private void OnJump(InputAction.CallbackContext obj)
    {
        if (!grounded) return;
        verticalSpeed = Mathf.Sqrt(jumpHeight * -2f * gravity);
        if (currentState == Idle || currentState == Walk || currentState == Sprint) animator.SetTrigger(JumpParam);
    }

    private void OnMove(InputAction.CallbackContext obj)
    {
        inputMove = obj.action.ReadValue<Vector2>();
    }

    private void OnThrow(InputAction.CallbackContext obj)
    {
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor(true);
            return;
        }
        if (teethy == null) isThrowing = true;
        else if (currentState == Swing) isThrowing = true;
        else if (currentState == Aim) firePressedAt = Time.time;
    }

    private void GroundCheck()
    {
        Vector3 origin = transform.position + Vector3.up * groundProbeLift;
        float reach = groundCastDist + groundProbeLift;
        grounded = Physics.Raycast(origin, Vector3.down, out RaycastHit hit, reach, ~0, QueryTriggerInteraction.Ignore) && hit.collider.gameObject.CompareTag("Ground");
    }

    private void Turn(Vector3 direction)
    {
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
    }

    private void UpdateState()
    {
        PlayerState next = currentState.CheckExit();
        if (next != null && next != currentState)
        {
            currentState.Exit();
            currentState = next;
            currentState.Enter();
        }
        currentState.Tick();
    }

    private void UpdateMoveDirection()
    {
        camForward = cam.transform.forward;
        camForward.y = 0;
        camForward.Normalize();
        Vector3 camRight = cam.transform.right;
        camRight.y = 0;
        camRight.Normalize();
        moveDirection = (inputMove.y * camForward + inputMove.x * camRight).normalized;
    }

    private void Rotate()
    {
        if (IsStrafing)
            Turn(camForward);
        else if (canMove && isMoving)
            Turn(moveDirection);
        else if (!canMove && !isCatching)
            Turn(camForward);
    }

    private void Move()
    {
        if (grounded && verticalSpeed < 0) verticalSpeed = -2f;
        verticalSpeed += gravity * Time.deltaTime;
        moveSpeed = canMove ? Mathf.MoveTowards(moveSpeed, targetSpeed, acceleration * Time.deltaTime) : 0;
        controller.Move((moveDirection * moveSpeed + Vector3.up * verticalSpeed) * Time.deltaTime);
    }

    private void UpdateAnimator()
    {
        animator.SetFloat(SpeedParam, isMoving ? moveSpeed : 0, 0.06f, Time.deltaTime);
        if (teethy != null) animator.SetBool(HasTeethyParam, teethy.InHand);
        UpdateLegs();
    }

    private bool InStrafeState()
    {
        int hash = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
        for (int i = 0; i < StrafeStates.Length; i++)
            if (StrafeStates[i] == hash) return true;
        return false;
    }

    private void UpdateLegs()
    {
        if (legsLayer < 0) return;
        float dt = Time.deltaTime;
        Vector3 local = transform.InverseTransformDirection(moveDirection * moveSpeed);
        Vector2 planar = new Vector2(local.x, local.z);
        Vector2 blend = Vector2.ClampMagnitude(planar, aimWalkSpeed);
        animator.SetFloat(MoveXParam, blend.x, strafeDamp, dt);
        animator.SetFloat(MoveZParam, blend.y, strafeDamp, dt);
        animator.SetFloat(StrafeRateParam, Mathf.Max(1f, planar.magnitude / aimWalkSpeed));
        bool walking = grounded && isMoving && moveSpeed > 0.05f && (IsStrafing || InStrafeState());
        legsWeight = Mathf.MoveTowards(legsWeight, walking ? 1f : 0f, dt / Mathf.Max(legsBlend, 0.01f));
        animator.SetLayerWeight(legsLayer, legsWeight);
    }

    private bool IsOwnCollider(Collider col)
    {
        if (col.transform.IsChildOf(transform)) return true;
        return teethy != null && col.transform.IsChildOf(teethy.transform);
    }

    private void UpdateAimTargets()
    {
        bool swinging = currentState == Swing;
        bool aiming = currentState == Aim;
        if (!swinging && currentState != Throw) lockTarget = null;
        aimSoul = null;
        if (!swinging && !aiming && currentState != Throw) return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        aimPoint = ray.origin + ray.direction * shotRange;
        int count = Physics.RaycastNonAlloc(ray, aimHits, shotRange, ~0, QueryTriggerInteraction.Collide);
        float best = shotRange;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = aimHits[i];
            if (hit.distance >= best || IsOwnCollider(hit.collider)) continue;
            DemonSoul soul = hit.collider.GetComponentInParent<DemonSoul>();
            if (hit.collider.isTrigger && (soul == null || !soul.Alive)) continue;
            best = hit.distance;
            aimPoint = hit.point;
            aimSoul = soul;
        }

        if (aiming && aimSoul == null) aimSoul = DemonSoul.FindNear(ray, best);
        if (swinging) lockTarget = ImpController.FindTarget(ray, transform.position + Vector3.up * 1.4f, throwRange, lockAngle);
    }

    public void ReleaseTeethy()
    {
        if (teethy == null)
        {
            ReleasePokeball();
            return;
        }
        Vector3 point = aimPoint;
        Vector3 flat = point - transform.position;
        flat.y = 0;
        if (flat.magnitude > throwRange) point = transform.position + flat.normalized * throwRange;
        teethy.Release(lockTarget, point);
        lockTarget = null;
    }

    public void CockRevolver()
    {
        if (currentState == Aim) revolver.Cock();
    }

    public void RevolverReady()
    {
        revolverReady = currentState == Aim;
    }

    public void LowerRevolver()
    {
        revolverReady = false;
        revolver.Lower();
    }

    public void TryFire()
    {
        if (!revolverReady || Time.time - firePressedAt > fireBuffer) return;
        revolverReady = false;
        firePressedAt = -10f;
        animator.SetTrigger(FireParam);
        revolver.Fire(aimPoint, aimSoul == null);
        if (aimSoul != null) aimSoul.Shatter();
    }

    public void BeginCatch()
    {
        isCatching = true;
        catchTimer = catchTimeout;
        animator.SetTrigger(CatchParam);
        teethy.AcknowledgeCatch();
    }

    public void CatchTeethy()
    {
        if (teethy != null) teethy.GripCaught();
    }

    public void EndCatch()
    {
        isCatching = false;
    }

    public void EndThrow()
    {
        isThrowing = false;
    }

    public void SpawnPokeball()
    {
        GameObject pokeball = Instantiate(pokeballPrefab, handTransform.position, Quaternion.identity, handTransform);
        heldPokeball = pokeball.GetComponent<Pokeball>();
        heldPokeball.player = this.gameObject;
    }

    public void ReleasePokeball()
    {
        if (heldPokeball == null) return;
        heldPokeball.Detach((camForward + Vector3.up * throwUpward).normalized);
        heldPokeball = null;
    }

    void Start()
    {
        animator.SetBool(IsGroundedParam, true);
        legsLayer = animator.GetLayerIndex("Legs");
        currentState = Idle;
        currentState.Enter();
    }

    void Update()
    {
        UpdateCursor();
        GroundCheck();
        isMoving = inputMove.sqrMagnitude > 0f;
        if (isCatching && (catchTimer -= Time.deltaTime) <= 0f) isCatching = false;
        UpdateState();

        UpdateMoveDirection();
        UpdateAimTargets();
        Rotate();
        Move();
        UpdateAnimator();
    }
}
