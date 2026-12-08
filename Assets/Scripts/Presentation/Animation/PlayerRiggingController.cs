using UnityEngine;
using UnityEngine.Animations.Rigging;

public class PlayerRiggingController : MonoBehaviour
{
    private const float LegResetBlendTime = 0.1f;

    [Header("Targets")]
    public Transform AimTarget;
    public Transform LArmTarget;
    public Transform RArmTarget;
    public Transform LLegTarget;
    public Transform RLegTarget;

    [Header("Rigs")]
    [Tooltip("Enable arm IK for shooting. Leave disabled to play authored punch animations.")]
    [SerializeField] private bool enableArmIK = true;
    [SerializeField] private Rig armsRig;
    [SerializeField] private Rig aimRig;

    [Header("Shooting Aim")]
    [SerializeField, Range(0f, 1f)] private float torsoAimWeight = 0.4f;
    [SerializeField, Range(0f, 1f)] private float armAimWeight = 0.7f;
    [SerializeField, Min(0f)] private float shootingPoseHoldTime = 0.25f;
    [SerializeField, Min(0f)] private float shootingBlendTime = 0.18f;
    [Tooltip("Additional rotation after aligning each hand from its rest pose.")]
    [SerializeField] private Vector3 shootingHandRotationOffset;
    [SerializeField, Range(0.5f, 0.98f)] private float shootingArmExtension = 0.88f;
    [SerializeField, Min(0f)] private float shootingBlendInTime = 0.12f;
    [Tooltip("How quickly the shooting pose follows changes in aim, per second.")]
    [SerializeField, Min(0f)] private float shootingAimFollowSpeed = 14f;

    [Header("Constraints")]
    [SerializeField] private MultiAimConstraint HeadConstraint;
    [SerializeField] private MultiAimConstraint ChestConstraint;
    [SerializeField] private TwoBoneIKConstraint LArmBoneIK;
    [SerializeField] private TwoBoneIKConstraint RArmBoneIK;
    [SerializeField] private TwoBoneIKConstraint LLegBoneIK;
    [SerializeField] private TwoBoneIKConstraint RLegBoneIK;

    public PlayerController playerController;
    [SerializeField] private AnimationEventReceiver animationEvents;

    private PlayerAnimationController playerAnimationController;
    private TwoBoneIKConstraint shootingArm;
    private Quaternion leftHandAlignment;
    private Quaternion rightHandAlignment;
    private float leftArmLength;
    private float rightArmLength;
    private Vector3 currentAimPoint;
    private float releaseAtTime = float.PositiveInfinity;

    private bool ArmIKEnabled => enableArmIK && isActiveAndEnabled;

    private void Awake()
    {
        CacheShootingArm(LArmBoneIK, out leftArmLength, out leftHandAlignment);
        CacheShootingArm(RArmBoneIK, out rightArmLength, out rightHandAlignment);
        ApplyTorsoAimWeight();
        if (!enableArmIK) ResetArmIK();
    }

    private void Start()
    {
        SetOnEnterState();
    }

    private void Update()
    {
        if (Time.time >= releaseAtTime)
        {
            ReleaseShootingPose();
            return;
        }

        if (ArmIKEnabled && shootingArm)
            UpdateShootingTarget(shootingArm, currentAimPoint);
    }

    private void OnEnable()
    {
        if (!playerController)
            playerController = GetComponent<PlayerController>();
        if (!animationEvents)
            animationEvents = GetComponent<AnimationEventReceiver>();
        playerAnimationController = GetComponent<PlayerAnimationController>();

        ApplyTorsoAimWeight();
        if (!enableArmIK) ResetArmIK();
        if (playerController)
            playerController.OnTryExecuteAttack += AimShootingArm;
        if (animationEvents)
        {
            animationEvents.ShootStarted += HandleShootHand;
            animationEvents.ShootRequested += HandleShootHand;
        }
    }

    private void OnDisable()
    {
        if (playerController)
            playerController.OnTryExecuteAttack -= AimShootingArm;
        if (animationEvents)
        {
            animationEvents.ShootStarted -= HandleShootHand;
            animationEvents.ShootRequested -= HandleShootHand;
        }

        ReleaseShootingPose();
    }

    private void OnDestroy()
    {
        if (playerController && playerController.movingState != null)
            playerController.movingState.OnEnterState -= ResetConstraintsOnMove;
    }

    private void OnValidate()
    {
        ApplyTorsoAimWeight();
        if (!enableArmIK) ResetArmIK();
    }

    private void SetOnEnterState()
    {
        if (!playerController || playerController.movingState == null) return;

        playerController.movingState.OnEnterState += ResetConstraintsOnMove;
    }

    private void ResetConstraintsOnMove()
    {
        ResetConstraintWeight(LArmBoneIK);
        ResetConstraintWeight(RArmBoneIK);
        ResetConstraintWeight(LLegBoneIK);
        ResetConstraintWeight(RLegBoneIK);
    }

    private void ResetConstraintWeight(TwoBoneIKConstraint constraint)
    {
        if (!constraint) return;

        bool isArm = constraint == LArmBoneIK || constraint == RArmBoneIK;
        if (isArm && !ArmIKEnabled)
        {
            constraint.weight = 0f;
            return;
        }

        if (playerController)
            playerController.gameObject.ToFloat(() => constraint.weight, x => constraint.weight = x, 0f, LegResetBlendTime).SetEase(Ease.Linear);
        else
            constraint.weight = 0f;
    }

    private void CacheShootingArm(TwoBoneIKConstraint arm, out float length, out Quaternion alignment)
    {
        length = 0f;
        alignment = Quaternion.identity;
        if (!arm || !arm.data.root || !arm.data.mid || !arm.data.tip) return;

        var data = arm.data;
        Vector3 forearm = data.tip.position - data.mid.position;
        length = Vector3.Distance(data.root.position, data.mid.position) + forearm.magnitude;
        if (forearm.sqrMagnitude <= Mathf.Epsilon) return;

        // Capture each mirrored hand's bone axes before the Animator changes the rest pose.
        alignment = Quaternion.Inverse(Quaternion.LookRotation(forearm, transform.up)) * data.tip.rotation;
    }

    private void AimShootingArm(Weapon weapon, Vector3 aimPoint)
    {
        currentAimPoint = aimPoint;
        bool aimingBackward = Vector3.Dot(transform.forward, aimPoint - transform.position) < 0f;
        playerAnimationController?.SetMovingBackward(aimingBackward);

        if (AimTarget) AimTarget.position = aimPoint;
        ApplyTorsoAimWeight();
        if (aimRig) aimRig.weight = 1f;

        if (!ArmIKEnabled)
        {
            ScheduleShootingRelease();
            return;
        }

        var (arm, target) = ChooseShootingArm(aimPoint, aimingBackward);
        if (arm && target)
            ApplyArmAim(arm, aimPoint);

        ScheduleShootingRelease();
    }

    private void HandleShootHand(Transform hand)
    {
        if (!ArmIKEnabled || !hand || !animationEvents || Time.time >= releaseAtTime) return;

        TwoBoneIKConstraint arm = null;
        if (hand == animationEvents.LeftHand) arm = LArmBoneIK;
        else if (hand == animationEvents.RightHand) arm = RArmBoneIK;

        if (arm) ApplyArmAim(arm, currentAimPoint);
    }

    private void ApplyArmAim(TwoBoneIKConstraint arm, Vector3 aimPoint)
    {
        if (!arm || !arm.data.root) return;
        Transform target = arm == LArmBoneIK ? LArmTarget : RArmTarget;
        if (!target) return;
        Vector3 direction = aimPoint - arm.data.root.position;
        if (direction.sqrMagnitude <= Mathf.Epsilon) return;

        if (shootingArm && shootingArm != arm)
            shootingArm.weight = 0f;

        shootingArm = arm;
        UpdateShootingTarget(arm, aimPoint);
        arm.weight = armAimWeight;
        if (armsRig) armsRig.weight = 1f;
    }

    private (TwoBoneIKConstraint arm, Transform target) ChooseShootingArm(Vector3 aimPoint, bool aimingBackward)
    {
        // This component shares the animated model's transform and facing.
        Vector3 direction = aimPoint - transform.position;
        bool useRightArm = Vector3.Dot(transform.right, direction) > 0f;
        if (aimingBackward) useRightArm = !useRightArm;
        return useRightArm
            ? (RArmBoneIK, RArmTarget)
            : (LArmBoneIK, LArmTarget);
    }

    private void UpdateShootingTarget(TwoBoneIKConstraint arm, Vector3 aimPoint)
    {
        bool left = arm == LArmBoneIK;
        Transform target = left ? LArmTarget : RArmTarget;
        if (!target) return;
        Vector3 direction = aimPoint - arm.data.root.position;
        if (direction.sqrMagnitude <= Mathf.Epsilon) return;

        // Leave a small elbow bend instead of solving against an unreachable enemy position.
        float reach = (left ? leftArmLength : rightArmLength) * shootingArmExtension;
        target.position = arm.data.root.position + direction.normalized * Mathf.Min(direction.magnitude, reach);
        Vector3 up = Mathf.Abs(Vector3.Dot(direction.normalized, Vector3.up)) > 0.99f
            ? transform.forward : Vector3.up;
        target.rotation = Quaternion.LookRotation(direction, up)
            * (left ? leftHandAlignment : rightHandAlignment)
            * Quaternion.Euler(shootingHandRotationOffset);
    }

    private void ApplyTorsoAimWeight()
    {
        if (ChestConstraint) ChestConstraint.weight = torsoAimWeight;
    }

    private void ScheduleShootingRelease()
    {
        releaseAtTime = Time.time + shootingPoseHoldTime;
    }

    private void ReleaseShootingPose()
    {
        releaseAtTime = float.PositiveInfinity;
        shootingArm = null;
        if (aimRig) aimRig.weight = 0f;
        ResetArmIK();
        playerAnimationController?.SetMovingBackward(false);
    }

    private void ResetArmIK()
    {
        if (LArmBoneIK) LArmBoneIK.weight = 0f;
        if (RArmBoneIK) RArmBoneIK.weight = 0f;
        if (armsRig) armsRig.weight = 0f;
    }
}
