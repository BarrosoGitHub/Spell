using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class PlayerController : Controller
{
    public event Action<bool> OnStrafingChanged;

    private PlayerControls inputControls;
    internal PlayerControls.PlayerActions InputActions => (inputControls ??= new PlayerControls()).Player;

    [Header("Slow Motion")]
    [Tooltip("Game speed while holding the right mouse button. 0.05 is 20 times slower.")]
    [SerializeField, Range(0.01f, 1f)] private float slowMotionTimeScale = 0.05f;
    private readonly PlayerSlowMotion slowMotion = new PlayerSlowMotion();
    private float baselineFixedDeltaTime;

    [SerializeField] private Transform cam;
    [Tooltip("World surfaces and targets that the mouse can aim at. Excludes triggers and the player.")]
    [SerializeField] private LayerMask aimMask = Physics.DefaultRaycastLayers;
    public PlayerActionsSO playerActionsSO;

    private Vector3 horizontalDirection;
    public Vector3 moveDirection;

    public bool isGrounded;
    public bool IsGrounded
    {
        get
        {
            return isGrounded;
        }
        set
        {
            if (isGrounded == value) return;

            isGrounded = value;
            OnGroundedChanged?.Invoke(isGrounded);
        }
    }

    public State movingState;

    public LayerMask groundMask;
    [SerializeField] private MovementData movementData = MovementData.Default;
    [FormerlySerializedAs("jumpData")]
    [SerializeField] private GravityData gravityData = GravityData.Default;
    [SerializeField] private HoverData hoverData = HoverData.Default;
    [Header("Strafe")]
    [SerializeField, Min(0f)] private float strafeLockDuration = 2f;
    public RaycastHit groundHit;

    private bool isStrafing;
    private float strafeEndTime;
    private Controller strafeTarget;
    private Vector3 strafeAimPoint;

    public bool IsStrafing => isStrafing;


    protected override void Awake()
    {
        baselineFixedDeltaTime = Time.fixedDeltaTime;
        base.Awake();
        cam = Camera.main.transform;

        inputControls ??= new PlayerControls();

        SetStates();
    }

    private void SetStates()
    {
        movingState = new State();

        State = movingState;
    }

    public override void SetOnEnterState()
    {
        movingState.OnEnterState += () =>
        {
            col.enabled = true;
        };
    }

    public override void SetOnExitState()
    {

    }

    public override void SetOnUpdateState()
    {
        movingState.OnUpdate += () =>
        {
            MovementDirection();
            ManageWeapon();
            ManageDodge();
        };
    }

    public override void SetOnFixedUpdateState()
    {
        ActionInstances[0].preparing.OnFixedUpdate += ManageHover;
        ActionInstances[0].executing.OnFixedUpdate += ManageHover;

        movingState.OnFixedUpdate += () =>
        {
            PhysicsUpdate(movementData.drag, Mathf.Max(0f, entity.stats.MovementSpeed));
        };
    }

    public override void SetActions()
    {
        ActionInstances = new List<ActionInstance>
        {
            new Dodge(this, playerActionsSO.Dodge)
            // Add more actions here as needed
        };
    }

    public bool TryDodge()
    {
        if (!isActiveAndEnabled || rb == null || State != movingState ||
            CurrentActionInstance != null || entity.CurrentHealth <= 0f || Time.timeScale <= 0f)
            return false;

        PerformAction(ActionInstances[0]);
        return true;
    }

    private void Update()
    {
        slowMotion.Update(slowMotionTimeScale);
        UpdateStrafing();
        State.OnUpdate?.Invoke();

        ManageInput();

    }

    protected virtual void FixedUpdate()
    {
        State?.OnFixedUpdate?.Invoke();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) slowMotion.Restore();
    }

    private void PhysicsUpdate(Vector3 drag, float speed)
    {
        ManageHover();

        rb.AddForce(10f * speed * moveDirection, ForceMode.Acceleration);
        Vector3 velocity = rb.linearVelocity;
        float dragTimeScale = Time.fixedDeltaTime / baselineFixedDeltaTime;
        velocity.x *= Mathf.Pow(Mathf.Max(0f, drag.x), dragTimeScale);
        velocity.y *= Mathf.Pow(Mathf.Max(0f, drag.y), dragTimeScale);
        velocity.z *= Mathf.Pow(Mathf.Max(0f, drag.z), dragTimeScale);
        rb.linearVelocity = velocity;
    }

    private void ManageHover()
    {
        if (rb.isKinematic) return;
        bool hasGround = Physics.SphereCast(
            transform.position,
            hoverData.groundCheckRadius,
            Vector3.down,
            out groundHit,
            hoverData.groundCheckDistance,
            groundMask,
            QueryTriggerInteraction.Ignore
        );

        IsGrounded = hasGround && groundHit.distance <= hoverData.rideHeight + 0.3f;

        bool shouldHover = hasGround && rb.linearVelocity.y <= 0.5f;

        if (shouldHover)
        {
            float heightError = groundHit.distance - hoverData.rideHeight;

            float verticalVelocity =
                Vector3.Dot(rb.linearVelocity, Vector3.up);

            float springForce =
                (heightError * hoverData.springStrength) +
                (verticalVelocity * hoverData.springDamper);

            rb.AddForce(Vector3.down * springForce, ForceMode.Acceleration);
        }
        else
        {
            rb.AddForce(
                gravityData.gravityDirection * gravityData.gravityScale,
                ForceMode.Acceleration
            );
        }
    }

    private void ManageInput()
    {
        Vector2 inputDirection = inputControls.Player.Move.ReadValue<Vector2>();
        inputDirection = Vector2.ClampMagnitude(inputDirection, 1f);

        horizontalDirection = new Vector3(inputDirection.x, 0f, inputDirection.y).normalized;
    }

    private void MovementDirection()
    {
        float angle = Mathf.Atan2(horizontalDirection.x, horizontalDirection.z) * Mathf.Rad2Deg + cam.eulerAngles.y;

        if (isStrafing && TryGetStrafeLookDirection(out Vector3 lookDirection))
        {
            transform.rotation = Quaternion.LookRotation(lookDirection, Vector3.up);
        }
        else if (horizontalDirection.magnitude >= 0.1f)
        {
            transform.rotation = Quaternion.Euler(0f, angle, 0f);
        }

        moveDirection = horizontalDirection.magnitude >= 0.1f
            ? Quaternion.Euler(0, angle, 0) * Vector3.forward
            : Vector3.zero;
    }

    private void ManageDodge()
    {
        if (!inputControls.Player.JumpPressed.triggered) return;

        TryDodge();
    }

    private void ManageWeapon()
    {
        if (weaponHandler == null || weaponHandler.EquippedWeapon == null)
            return;

        if (inputControls.Player.AttackPressed.IsPressed())
        {
            Weapon weapon = weaponHandler.EquippedWeapon;
            if (CalculationHelper.TryGetMouseAimPoint(this, weapon, cam, aimMask, out Vector3 aimPoint))
            {
                Shoot(aimPoint);
            }
        }
    }

    public Vector3 GetRelativeDirection()
    {
        return Quaternion.Euler(0, cam.eulerAngles.y, 0) * horizontalDirection;
    }

    public override void OnDied()
    {
        StopStrafing();
        base.OnDied();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        OnTryExecuteAttack += HandleShotExecuted;
        inputControls?.Enable();
    }

    protected override void OnDisable()
    {
        slowMotion.Restore();
        OnTryExecuteAttack -= HandleShotExecuted;
        StopStrafing();
        base.OnDisable();
        inputControls?.Disable();
    }

    private void HandleShotExecuted(Weapon weapon, Vector3 aimPoint)
    {
        if (strafeLockDuration <= 0f) return;

        strafeAimPoint = aimPoint;
        strafeTarget = IsShootingTrackedTarget(aimPoint) ? Target : null;
        strafeEndTime = Time.time + strafeLockDuration;

        if (isStrafing) return;

        isStrafing = true;
        OnStrafingChanged?.Invoke(true);
    }

    private bool IsShootingTrackedTarget(Vector3 aimPoint)
    {
        if (!IsAliveTarget(Target)) return false;
        if (Target.col != null)
            return (Target.col.ClosestPoint(aimPoint) - aimPoint).sqrMagnitude <= 0.25f;

        return (Target.transform.position - aimPoint).sqrMagnitude <= 4f;
    }

    private void UpdateStrafing()
    {
        if (!isStrafing) return;

        if (IsAliveTarget(strafeTarget))
            strafeAimPoint = strafeTarget.transform.position;
        else
            strafeTarget = null;

        if (Time.time >= strafeEndTime)
            StopStrafing();
    }

    private void StopStrafing()
    {
        strafeTarget = null;
        if (!isStrafing) return;

        isStrafing = false;
        OnStrafingChanged?.Invoke(false);
    }

    private bool TryGetStrafeLookDirection(out Vector3 lookDirection)
    {
        Vector3 toTarget = strafeAimPoint - transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude <= Mathf.Epsilon)
        {
            lookDirection = transform.forward;
            return false;
        }

        lookDirection = toTarget.normalized;
        return true;
    }

    private static bool IsAliveTarget(Controller candidate)
    {
        return candidate != null && candidate.isActiveAndEnabled &&
            candidate.entity != null && candidate.entity.CurrentHealth > 0f;
    }

    private void OnDestroy()
    {
        inputControls?.Dispose();
    }
}
