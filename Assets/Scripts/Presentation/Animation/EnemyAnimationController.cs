using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AnimatorFrequency))]
public sealed class EnemyAnimationController : MonoBehaviour
{
    public EnemyController enemyController;
    [SerializeField] private Animator animator;
    [SerializeField] private PlayerAnimationData animationData = new();
    [Header("Locomotion")]
    [SerializeField, Min(0.1f)] private float locomotionAnimationSpeed = 1f;
    [SerializeField] private bool faceTarget;
    private Vector3 HeightOffset => Vector3.up * animationData.heightOffset;
    private Quaternion currentTilt = Quaternion.identity;
    private static int HorizontalSpeed, Pursuing, Preparing, Executing, ActionIndex;
    private static readonly int ActionVariationIndex = Animator.StringToHash("ActionVariationIndex");

    public void SetActionVariation(int index)
    {
        animator.SetInteger(ActionVariationIndex, index);
    }

    void Awake()
    {
        animator = GetComponent<Animator>();

        HorizontalSpeed = Animator.StringToHash("HorizontalSpeed");
        Pursuing = Animator.StringToHash("Pursuing");
        Preparing = Animator.StringToHash("Preparing");
        Executing = Animator.StringToHash("Executing");
        ActionIndex = Animator.StringToHash("ActionIndex");

    }

    void Start()
    {
        SetOnFixedUpdateState();
    }

    private void SetOnFixedUpdateState()
    {
        enemyController.idlingState.OnFixedUpdate += () =>
        {
            UpdateBodyPosition(HeightOffset);
            UpdateBodyRotation();
        };

        enemyController.pursuingState.OnFixedUpdate += () =>
        {       
            UpdateBodyPosition(HeightOffset);
            UpdateBodyRotation();
        };

        enemyController.ActionInstances[0].preparing.OnFixedUpdate += () =>
        {
            UpdateBodyPosition(HeightOffset);
            UpdateBodyRotation();
        };
        enemyController.ActionInstances[0].executing.OnFixedUpdate += () =>
        {
            UpdateBodyPosition(HeightOffset);
            UpdateBodyRotation();
        };

    }

    void Update()
    {
        UpdateAnimationFloatValues();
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
            currentTilt = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 5f);
            transform.rotation = currentTilt;
        }
    }

    private void ActionValueChanged(ActionInstance action)
    {
        animator.SetInteger(ActionIndex, enemyController.ActionInstances.IndexOf(action));
    }

    private void OnEnable()
    {
        currentTilt = transform.rotation;
        enemyController.OnActionInstancePerformed += ActionValueChanged;
        enemyController.OnStateChanged += UpdateState;
    }

    private void OnDisable()
    {
        enemyController.OnActionInstancePerformed -= ActionValueChanged;
        enemyController.OnStateChanged -= UpdateState;
    }
}

