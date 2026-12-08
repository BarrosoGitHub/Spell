using System.Collections;
using UnityEngine;

public class PlayerAnimationController : MonoBehaviour
{
    private const float AttackTriggerResetDelaySeconds = 1f;
    private const int AttackAnimationCount = 2;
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

    public PlayerController playerController;
    [SerializeField] private PlayerAnimationData animationData = new();

    private Animator animator;

    private Vector3 lastVelocity;
    private Quaternion currentTilt = Quaternion.identity;

    private int attackLayerIndex = -1;
    private int nextAttackIndex;
    private Coroutine attackTriggerReset;

    private void Awake()
    {
        animator = GetComponent<Animator>();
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
        if (!playerController) return;

        GroundedValueChanged(playerController.IsGrounded);
        UpdateState(playerController.State);

        playerController.OnGroundedChanged += GroundedValueChanged;
        playerController.OnActionInstancePerformed += ActionValueChanged;
        playerController.OnStateChanged += UpdateState;
        playerController.OnTryExecuteAttack += PlayAttackAnimation;
    }

    private void OnDisable()
    {
        nextAttackIndex = 0;
        currentTilt = Quaternion.identity;
        lastVelocity = Vector3.zero;
        ResetAttackTrigger();

        if (!playerController) return;

        playerController.OnGroundedChanged -= GroundedValueChanged;
        playerController.OnActionInstancePerformed -= ActionValueChanged;
        playerController.OnStateChanged -= UpdateState;
        playerController.OnTryExecuteAttack -= PlayAttackAnimation;
    }

    private void OnDestroy()
    {
        UnsubscribeStateCallbacks();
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

        animator.SetInteger(AttackIndex, nextAttackIndex);
        if (attackLayerIndex >= 0) animator.SetLayerWeight(attackLayerIndex, 1f);
        animator.SetTrigger(OnAttack);
        nextAttackIndex = (nextAttackIndex + 1) % AttackAnimationCount;

        StopAttackTriggerReset();
        attackTriggerReset = StartCoroutine(ResetAttackTriggerAfterDelay());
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
