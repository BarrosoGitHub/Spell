using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AnimatorFrequency))]
public sealed class EnemyAnimationController : MonoBehaviour
{
    private static readonly int HorizontalSpeed = Animator.StringToHash("HorizontalSpeed");
    private static readonly int Pursuing = Animator.StringToHash("Pursuing");
    private static readonly int Preparing = Animator.StringToHash("Preparing");
    private static readonly int Executing = Animator.StringToHash("Executing");
    private static readonly int ActionIndex = Animator.StringToHash("ActionIndex");
    private static readonly int ActionVariationIndex = Animator.StringToHash("ActionVariationIndex");

    public EnemyController enemyController;
    [SerializeField] private Animator animator;
    [SerializeField] private PlayerAnimationData animationData = new();
    [Header("Locomotion")]
    [SerializeField, Min(0.1f)] private float locomotionAnimationSpeed = 1f;
    [SerializeField] private bool faceTarget;

    private Vector3 HeightOffset => Vector3.up * animationData.heightOffset;
    private Quaternion currentTilt = Quaternion.identity;

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    private void Start()
    {
        SetOnFixedUpdateState();
    }

    private void Update()
    {
        UpdateAnimationFloatValues();
    }

    private void OnEnable()
    {
        currentTilt = transform.rotation;
        enemyController.OnActionInstancePerformed += ActionValueChanged;
        enemyController.OnStateChanged += UpdateState;
        if (didStart) SetOnFixedUpdateState();
    }

    private void OnDisable()
    {
        enemyController.OnActionInstancePerformed -= ActionValueChanged;
        enemyController.OnStateChanged -= UpdateState;
        if (!didStart) return;

        ActionInstance primaryAction = enemyController.ActionInstances[0];
        enemyController.idlingState.OnFixedUpdate -= UpdateBody;
        enemyController.pursuingState.OnFixedUpdate -= UpdateBody;
        primaryAction.preparing.OnFixedUpdate -= UpdateBody;
        primaryAction.executing.OnFixedUpdate -= UpdateBody;
    }

    public void SetActionVariation(int index)
    {
        if (animator) animator.SetInteger(ActionVariationIndex, index);
    }

    private void SetOnFixedUpdateState()
    {
        ActionInstance primaryAction = enemyController.ActionInstances[0];
        enemyController.idlingState.OnFixedUpdate += UpdateBody;
        enemyController.pursuingState.OnFixedUpdate += UpdateBody;
        primaryAction.preparing.OnFixedUpdate += UpdateBody;
        primaryAction.executing.OnFixedUpdate += UpdateBody;
    }

    private void UpdateBody()
    {
        UpdateBodyPosition(HeightOffset);
        UpdateBodyRotation();
    }

    private void UpdateAnimationFloatValues()
    {
        bool locomotion = enemyController.State == enemyController.pursuingState ||
                          enemyController.State == enemyController.idlingState;
        animator.speed = locomotion ? locomotionAnimationSpeed : 1f;
        animator.SetFloat(HorizontalSpeed, new Vector3(enemyController.navMeshAgent.velocity.x, 0f, enemyController.navMeshAgent.velocity.z).magnitude);
    }

    private void UpdateState(State state)
    {
        animator.SetBool(Pursuing, state == enemyController.pursuingState);

        animator.SetBool(Preparing, enemyController.State.Type == StateType.PREPARING);
        animator.SetBool(Executing, enemyController.State.Type == StateType.EXECUTING);
    }

    private void UpdateBodyPosition(Vector3 offset)
    {
        Transform model = transform;
        Transform controllerTransform = enemyController.transform;
        Vector3 targetPosition = controllerTransform.position + offset;

        model.position = Vector3.Lerp(
            model.position,
            targetPosition,
            animationData.positionFollowSpeed * Time.fixedDeltaTime
        );
    }

    private void UpdateBodyRotation()
    {
        if (enemyController.CurrentActionInstance is AttackJump)
        {
            transform.rotation = enemyController.transform.rotation;
            return;
        }

        Vector3 velocity = enemyController.navMeshAgent.velocity;
        if (faceTarget && enemyController.Target != null)
            velocity = enemyController.Target.transform.position - enemyController.transform.position;
        velocity.y = 0f;
        if (velocity.sqrMagnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
            currentTilt = Quaternion.Slerp(transform.rotation, targetRotation, Time.fixedDeltaTime * 5f);
            transform.rotation = currentTilt;
        }
    }

    private void ActionValueChanged(ActionInstance action)
    {
        animator.SetInteger(ActionIndex, enemyController.ActionInstances.IndexOf(action));
    }
}

