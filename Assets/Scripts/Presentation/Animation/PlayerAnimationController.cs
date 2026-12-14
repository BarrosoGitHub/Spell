using System;
using System.Collections;
using UnityEngine;

public class PlayerAnimationController : MonoBehaviour
{
    public Action<bool> OnPreparingShooting;
    public Action<bool> OnExecutingShooting;
    public event Action OnStrafingStarted;
    public event Action OnStrafingEnded;

    private const float AttackTriggerResetDelaySeconds = 1f;
    private const float MinAttackAnimationSpeed = 0.01f;
    private const int DefaultAttackStateCount = 3;
    private const string AttackLayerName = "Boxing Attacks";

    private static readonly WaitForSeconds AttackTriggerResetDelay = new WaitForSeconds(AttackTriggerResetDelaySeconds);
    private static readonly int HorizontalSpeed = Animator.StringToHash("HorizontalSpeed");
    private static readonly int VerticalSpeed = Animator.StringToHash("VerticalSpeed");
    private static readonly int Grounded = Animator.StringToHash("Grounded");
    private static readonly int Moving = Animator.StringToHash("Moving");
    private static readonly int Preparing = Animator.StringToHash("Preparing");
    private static readonly int Executing = Animator.StringToHash("Executing");
    private static readonly int ActionIndex = Animator.StringToHash("ActionIndex");
    private static readonly int MovingBackward = Animator.StringToHash("MovingBackward");
    private static readonly int OnAttack = Animator.StringToHash("OnAttack");
    private static readonly int AttackIndex = Animator.StringToHash("AttackIndex");
    private static readonly int MirrorAttack = Animator.StringToHash("MirrorAttack");
    private static readonly int AttackSpeed = Animator.StringToHash("AttackSpeed");
    private static readonly int Strafing = Animator.StringToHash("Strafing");
    private static readonly int StrafeX = Animator.StringToHash("StrafeX");
    private static readonly int StrafeZ = Animator.StringToHash("StrafeZ");

    public PlayerController playerController;
    [SerializeField] private PlayerAnimationData animationData = new();
    [SerializeField] private AnimationEventReceiver animationEvents;

    private Animator animator;

    private Vector3 lastVelocity;
    private Quaternion currentTilt = Quaternion.identity;

    private int attackLayerIndex = -1;
    private bool nextAttackIsRightHand = true;
    private bool isAttackMirrored;
    private float animationSpeed = 1f;
    private Coroutine attackTriggerReset;
    private bool isStrafing;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (!animationEvents) animationEvents = GetComponent<AnimationEventReceiver>();
        if (animator) attackLayerIndex = animator.GetLayerIndex(AttackLayerName);
    }

    private void Start()
    {
        SetOnEnterState();
        SetOnFixedUpdateState();
    }

    private void Update()
    {
        UpdateAnimationFloatValues();
    }

    private void OnEnable()
    {
        ResetNextAttackHand();
        IsAttackMirrored = false;
        SyncAttackAnimationSpeed();

        if (animationEvents)
        {
            animationEvents.ShootStarted += HandleShootStarted;
            animationEvents.ShootRequested += HandleShootRequested;
        }

        if (!playerController) return;

        GroundedValueChanged(playerController.IsGrounded);
        UpdateState(playerController.State);
        StrafingValueChanged(playerController.IsStrafing);

        playerController.OnGroundedChanged += GroundedValueChanged;
        playerController.OnActionInstancePerformed += ActionValueChanged;
        playerController.OnStateChanged += UpdateState;
        playerController.OnTryExecuteAttack += PlayAttackAnimation;
        playerController.OnStrafingChanged += StrafingValueChanged;
    }

    private void OnDisable()
    {
        if (animationEvents)
        {
            animationEvents.ShootStarted -= HandleShootStarted;
            animationEvents.ShootRequested -= HandleShootRequested;
        }

        ResetNextAttackHand();
        currentTilt = Quaternion.identity;
        lastVelocity = Vector3.zero;
        IsAttackMirrored = false;
        AnimationSpeed = 1f;
        ResetAttackTrigger();
        ResetStrafeState();

        if (!playerController) return;

        playerController.OnGroundedChanged -= GroundedValueChanged;
        playerController.OnActionInstancePerformed -= ActionValueChanged;
        playerController.OnStateChanged -= UpdateState;
        playerController.OnTryExecuteAttack -= PlayAttackAnimation;
        playerController.OnStrafingChanged -= StrafingValueChanged;
    }

    private void OnDestroy()
    {
        UnsubscribeStateCallbacks();
    }

    public bool IsAttackMirrored
    {
        get => isAttackMirrored;
        private set
        {
            isAttackMirrored = value;
            if (animator && animator.isActiveAndEnabled) animator.SetBool(MirrorAttack, value);
        }
    }

    public float AnimationSpeed
    {
        get => animationSpeed;
        private set
        {
            animationSpeed = value;
            if (animator && animator.isActiveAndEnabled) animator.SetFloat(AttackSpeed, value);
        }
    }

    public void SetMovingBackward(bool movingBackward)
    {
        if (animator) animator.SetBool(MovingBackward, movingBackward);
    }

    private void SetOnEnterState()
    {
        if (!playerController || playerController.movingState == null) return;

        playerController.movingState.OnEnterState += EnterMovingState;
    }

    private void SetOnFixedUpdateState()
    {
        if (!playerController) return;

        if (playerController.movingState != null)
            playerController.movingState.OnFixedUpdate += FixedUpdateMovingState;

        if (playerController.ActionInstances == null || playerController.ActionInstances.Count == 0) return;

        ActionInstance primaryAction = playerController.ActionInstances[0];
        primaryAction.preparing.OnFixedUpdate += FixedUpdateActionState;
        primaryAction.executing.OnFixedUpdate += FixedUpdateActionState;
    }

    private void UpdateAnimationFloatValues()
    {
        if (!animator || !playerController || !playerController.rb) return;

        Vector3 velocity = playerController.rb.linearVelocity;
        float horizontalSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
        animator.SetFloat(HorizontalSpeed, horizontalSpeed);
        animator.SetFloat(VerticalSpeed, velocity.y);
        UpdateStrafeFloatValues(velocity);
        UpdateAttackAnimationSpeed();
    }

    private void UpdateStrafeFloatValues(Vector3 worldVelocity)
    {
        Vector3 flatWorldVelocity = new Vector3(worldVelocity.x, 0f, worldVelocity.z);
        Vector3 localVelocity = playerController.transform.InverseTransformDirection(flatWorldVelocity);
        float referenceSpeed = Mathf.Max(0.1f, animationData.strafeReferenceSpeed);
        Vector2 strafeInput = Vector2.ClampMagnitude(
            new Vector2(localVelocity.x, localVelocity.z) / referenceSpeed,
            1f
        );

        animator.SetFloat(StrafeX, strafeInput.x, animationData.strafeDampTime, Time.deltaTime);
        animator.SetFloat(StrafeZ, strafeInput.y, animationData.strafeDampTime, Time.deltaTime);
    }

    private void UpdateBodyPosition(Vector3 offset)
    {
        if (!playerController) return;

        Vector3 targetPosition = playerController.transform.position + offset;
        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            animationData.positionFollowSpeed * Time.fixedDeltaTime
        );
    }

    private void UpdateBodyTilt()
    {
        if (!playerController || !playerController.rb) return;

        Vector3 currentVelocity = playerController.rb.linearVelocity;
        Vector3 worldAcceleration = (currentVelocity - lastVelocity) / Time.fixedDeltaTime;
        Vector3 localAcceleration = playerController.transform.InverseTransformDirection(worldAcceleration);

        float pitchAngle = Mathf.Clamp(
            animationData.accelerationTiltStrength,
            -animationData.maxTiltAngle,
            animationData.maxTiltAngle
        );
        float rollAngle = Mathf.Clamp(
            -localAcceleration.x * animationData.accelerationTiltStrength,
            -animationData.maxTiltAngle,
            animationData.maxTiltAngle
        );

        Quaternion targetTilt = Quaternion.Euler(pitchAngle, 0f, rollAngle);
        currentTilt = Quaternion.Slerp(
            currentTilt,
            targetTilt,
            animationData.tiltResponseSpeed * Time.fixedDeltaTime
        );
        lastVelocity = currentVelocity;
    }

    private void UpdateBodyRotation()
    {
        if (!playerController) return;

        Quaternion targetRotation = Quaternion.LookRotation(playerController.transform.forward, Vector3.up) * currentTilt;
        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            animationData.rotationFollowSpeed * Time.fixedDeltaTime
        );
    }

    private void UpdateState(State state)
    {
        if (!animator || !playerController || state == null) return;

        if (state != playerController.movingState)
            ResetAttackTrigger();

        animator.SetBool(Moving, state == playerController.movingState);
        animator.SetBool(Preparing, state.Type == StateType.PREPARING);
        animator.SetBool(Executing, state.Type == StateType.EXECUTING);
    }

    private void EnterMovingState()
    {
        if (!playerController) return;

        transform.position = playerController.transform.position;
        if (playerController.rb)
            lastVelocity = playerController.rb.linearVelocity;
    }

    private void FixedUpdateMovingState()
    {
        UpdateBodyPosition(Vector3.down * animationData.heightOffset);
        UpdateBodyTilt();
        UpdateBodyRotation();
    }

    private void FixedUpdateActionState()
    {
        UpdateBodyPosition(Vector3.zero);
        UpdateBodyRotation();
    }

    private void GroundedValueChanged(bool isGrounded)
    {
        if (!isGrounded) ResetAttackTrigger();
        if (animator) animator.SetBool(Grounded, isGrounded);
    }

    private void ActionValueChanged(ActionInstance action)
    {
        if (!animator || !playerController || playerController.ActionInstances == null) return;

        animator.SetInteger(ActionIndex, playerController.ActionInstances.IndexOf(action));
    }

    private void PlayAttackAnimation(Weapon weapon, Vector3 aimPoint)
    {
        if (!animator) return;

        ResolveNextAttack(out int attackIndex, out bool mirrorAttack, out bool isRightHand);
        if (animationEvents) animationEvents.SetActiveAttackHand(isRightHand);

        animator.SetInteger(AttackIndex, attackIndex);
        IsAttackMirrored = mirrorAttack;
        SyncAttackAnimationSpeed();
        if (attackLayerIndex >= 0) animator.SetLayerWeight(attackLayerIndex, 1f);
        animator.SetTrigger(OnAttack);

        StopAttackTriggerReset();
        attackTriggerReset = StartCoroutine(ResetAttackTriggerAfterDelay());
    }

    private void ResolveNextAttack(out int attackIndex, out bool mirrorAttack, out bool isRightHand)
    {
        int stateCount = animationData != null && animationData.attackStateCount > 0
            ? animationData.attackStateCount
            : DefaultAttackStateCount;

        attackIndex = UnityEngine.Random.Range(0, stateCount);
        isRightHand = nextAttackIsRightHand;
        nextAttackIsRightHand = !nextAttackIsRightHand;

        bool mirrorRight = animationData == null || animationData.mirrorOnRightHand;
        mirrorAttack = isRightHand == mirrorRight;
    }

    private void ResetNextAttackHand()
    {
        nextAttackIsRightHand = animationData == null || animationData.startAttackWithRightHand;
    }

    private void UpdateAttackAnimationSpeed()
    {
        float targetSpeed = ComputeAttackAnimationSpeed();
        if (!Mathf.Approximately(animationSpeed, targetSpeed))
            AnimationSpeed = targetSpeed;
    }

    private void SyncAttackAnimationSpeed()
    {
        AnimationSpeed = ComputeAttackAnimationSpeed();
    }

    private float ComputeAttackAnimationSpeed()
    {
        float baseSpeed = animationData != null
            ? Mathf.Max(MinAttackAnimationSpeed, animationData.attackAnimationSpeed)
            : 1f;
        float attackSpeed = playerController && playerController.entity != null
            ? Mathf.Max(MinAttackAnimationSpeed, playerController.entity.stats.EffectiveAttackSpeed)
            : 1f;

        return baseSpeed * attackSpeed;
    }

    private void HandleShootStarted(Transform hand)
    {
        if (TryGetIsRightHand(hand, out bool isRight))
            OnPreparingShooting?.Invoke(isRight);
    }

    private void HandleShootRequested(Transform hand)
    {
        if (TryGetIsRightHand(hand, out bool isRight))
            OnExecutingShooting?.Invoke(isRight);
    }

    private void StrafingValueChanged(bool strafing)
    {
        if (animator) animator.SetBool(Strafing, strafing);
        if (isStrafing == strafing) return;

        isStrafing = strafing;
        if (isStrafing)
            OnStrafingStarted?.Invoke();
        else
            OnStrafingEnded?.Invoke();
    }

    private bool TryGetIsRightHand(Transform hand, out bool isRight)
    {
        if (animationEvents && hand == animationEvents.RightHand)
        {
            isRight = true;
            return true;
        }

        if (animationEvents && hand == animationEvents.LeftHand)
        {
            isRight = false;
            return true;
        }

        isRight = false;
        return false;
    }

    private IEnumerator ResetAttackTriggerAfterDelay()
    {
        yield return AttackTriggerResetDelay;
        attackTriggerReset = null;
        ResetAttackTrigger();
    }

    private void ResetAttackTrigger()
    {
        StopAttackTriggerReset();
        if (animator) animator.ResetTrigger(OnAttack);
    }

    private void StopAttackTriggerReset()
    {
        if (attackTriggerReset == null) return;

        StopCoroutine(attackTriggerReset);
        attackTriggerReset = null;
    }

    private void ResetStrafeState()
    {
        if (animator && animator.isActiveAndEnabled)
        {
            animator.SetBool(Strafing, false);
            animator.SetFloat(StrafeX, 0f);
            animator.SetFloat(StrafeZ, 0f);
        }

        if (!isStrafing) return;

        isStrafing = false;
        OnStrafingEnded?.Invoke();
    }

    private void UnsubscribeStateCallbacks()
    {
        if (!playerController) return;

        if (playerController.movingState != null)
        {
            playerController.movingState.OnEnterState -= EnterMovingState;
            playerController.movingState.OnFixedUpdate -= FixedUpdateMovingState;
        }

        if (playerController.ActionInstances == null || playerController.ActionInstances.Count == 0) return;

        ActionInstance primaryAction = playerController.ActionInstances[0];
        primaryAction.preparing.OnFixedUpdate -= FixedUpdateActionState;
        primaryAction.executing.OnFixedUpdate -= FixedUpdateActionState;
    }
}
