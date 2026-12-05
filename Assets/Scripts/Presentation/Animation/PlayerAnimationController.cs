using UnityEngine;

public class PlayerAnimationController : MonoBehaviour
{
    public PlayerController playerController;
    [SerializeField] private PlayerAnimationData animationData = new();

    private Animator animator;
    private Vector3 lastVelocity;
    private Quaternion currentTilt = Quaternion.identity;
    private static int HorizontalSpeed, VerticalSpeed, Grounded, Moving, Preparing, Executing, ActionIndex, MovingBackward, OnAttack, AttackIndex;

    private int attackLayerIndex = -1;

    void Awake()
    {
        animator = GetComponent<Animator>();
        attackLayerIndex = animator.GetLayerIndex("Boxing Attacks");

        HorizontalSpeed = Animator.StringToHash("HorizontalSpeed");
        VerticalSpeed = Animator.StringToHash("VerticalSpeed");
        Grounded = Animator.StringToHash("Grounded");
        Moving = Animator.StringToHash("Moving");
        Preparing = Animator.StringToHash("Preparing");
        Executing = Animator.StringToHash("Executing");
        ActionIndex = Animator.StringToHash("ActionIndex");
        MovingBackward = Animator.StringToHash("MovingBackward");
        OnAttack = Animator.StringToHash("OnAttack");
        AttackIndex = Animator.StringToHash("AttackIndex");

    }

    public void SetMovingBackward(bool movingBackward)
    {
        if (animator) animator.SetBool(MovingBackward, movingBackward);
    }

    void Start()
    {
        SetOnEnterState();
        SetOnFixedUpdateState();
    }

    private void SetOnEnterState()
    {
        playerController.movingState.OnEnterState += () =>
        {
            transform.position = playerController.transform.position;
            lastVelocity = playerController.rb.linearVelocity;
        };
    }

    private void SetOnFixedUpdateState()
    {
        playerController.movingState.OnFixedUpdate += () =>
        {
            UpdateBodyPosition(Vector3.down * animationData.heightOffset);
            UpdateBodyTilt();
            UpdateBodyRotation();
        };

        playerController.ActionInstances[0].preparing.OnFixedUpdate += () =>
        {
            UpdateBodyPosition(Vector3.zero);
            UpdateBodyRotation();
        };

        playerController.ActionInstances[0].executing.OnFixedUpdate += () =>
        {
            UpdateBodyPosition(Vector3.zero);
            UpdateBodyRotation();
        };
    }

    private void Update()
    {
        UpdateAnimationFloatValues();
    }

    private void UpdateBodyPosition(Vector3 offset)
    {
        Transform model = transform;
        Transform controllerTransform = playerController.transform;
        Vector3 targetPosition = controllerTransform.position + offset;

        model.position = Vector3.Lerp(
            model.position,
            targetPosition,
            animationData.positionFollowSpeed * Time.fixedDeltaTime
        );
    }

    private void UpdateBodyRotation()
    {
        Transform model = transform;
        Transform controller = playerController.transform;

        Quaternion targetRotation = Quaternion.LookRotation(controller.forward, Vector3.up) * currentTilt;

        model.rotation = Quaternion.Slerp(
            model.rotation,
            targetRotation,
            animationData.rotationFollowSpeed * Time.fixedDeltaTime
        );

        lastVelocity = playerController.rb.linearVelocity;
    }

    private void UpdateBodyTilt()
    {
        Vector3 worldAcceleration = (playerController.rb.linearVelocity - lastVelocity) / Time.fixedDeltaTime;
        Vector3 localAcceleration = playerController.transform.InverseTransformDirection(worldAcceleration);

        float pitchAngle = Mathf.Clamp(
            animationData.accelerationTiltStrength,
            -animationData.maxTiltAngle,
            animationData.maxTiltAngle
        ); float rollAngle = Mathf.Clamp(-localAcceleration.x * animationData.accelerationTiltStrength, -animationData.maxTiltAngle, animationData.maxTiltAngle);

        Quaternion targetTilt = Quaternion.Euler(pitchAngle, 0f, rollAngle);

        currentTilt = Quaternion.Slerp(
            currentTilt,
            targetTilt,
            animationData.tiltResponseSpeed * Time.fixedDeltaTime
        );
    }

    private void UpdateState(State state)
    {
        if (state != playerController.movingState)
            animator.ResetTrigger(OnAttack);
        animator.SetBool(Moving, state == playerController.movingState);

        animator.SetBool(Preparing, playerController.State.Type == StateType.PREPARING);
        animator.SetBool(Executing, playerController.State.Type == StateType.EXECUTING);
    }

    private void UpdateAnimationFloatValues()
    {
        animator.SetFloat(HorizontalSpeed, new Vector3(playerController.rb.linearVelocity.x, 0, playerController.rb.linearVelocity.z).magnitude);
        animator.SetFloat(VerticalSpeed, playerController.rb.linearVelocity.y);
    }

    private void GroundedValueChanged(bool isGrounded)
    {
        if (!isGrounded) animator.ResetTrigger(OnAttack);
        animator.SetBool(Grounded, isGrounded);
    }

    private void ActionValueChanged(ActionInstance action)
    {
        animator.SetInteger(ActionIndex, playerController.ActionInstances.IndexOf(action));
    }

    private void PlayAttackAnimation(Weapon weapon, Vector3 aimPoint)
    {
        animator.SetBool(OnAttack, true);
        animator.SetInteger(AttackIndex, 0);
    }

    private void OnEnable()
    {
        if (animator)
        {
            GroundedValueChanged(playerController.IsGrounded);
            if (playerController.State != null)
                UpdateState(playerController.State);
        }
        playerController.OnGroundedChanged += GroundedValueChanged;
        playerController.OnActionInstancePerformed += ActionValueChanged;
        playerController.OnStateChanged += UpdateState;
        playerController.OnAttack += PlayAttackAnimation;
    }

    private void OnDisable()
    {
        playerController.OnGroundedChanged -= GroundedValueChanged;
        playerController.OnActionInstancePerformed -= ActionValueChanged;
        playerController.OnStateChanged -= UpdateState;
        playerController.OnAttack -= PlayAttackAnimation;
    }

}
