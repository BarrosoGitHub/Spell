using UnityEngine.Animations.Rigging;
using UnityEngine;

public class PlayerRiggingController : MonoBehaviour
{
    [Header("Targets")]
    public Transform AimTarget;
    public Transform LArmTarget;
    public Transform RArmTarget;
    public Transform LLegTarget;
    public Transform RLegTarget;

    [Header("Rigs")]
    [Tooltip("Enable arm IK for shooting. Leave disabled to play authored punch animations.")]
    [SerializeField] private bool enableArmIK;
    [SerializeField] private Rig armsRig;
    [SerializeField] private Rig aimRig;

    [Header("Shooting Aim")]
    [SerializeField, Min(0f)] private float shootingPoseHoldTime = 0.25f;
    [SerializeField, Min(0f)] private float shootingBlendTime = 0.18f;
    [Tooltip("Additional rotation after aligning each hand from its rest pose.")]
    [SerializeField] private Vector3 shootingHandRotationOffset;
    [SerializeField, Range(0.5f, 0.98f)] private float shootingArmExtension = 0.88f;
    [SerializeField, Min(0f)] private float shootingBlendInTime = 0.12f;
    [Tooltip("How quickly the shooting pose follows changes in aim, per second.")]
    [SerializeField, Min(0f)] private float shootingAimFollowSpeed = 14f;

    private Sequence shootingReleaseSequence;
    private Interpolate shootingArmTween, shootingRigTween, shootingLookTween;
    private Interpolate otherArmTween;
    private TwoBoneIKConstraint shootingArm;
    private Quaternion leftHandAlignment, rightHandAlignment;
    private float leftArmLength, rightArmLength;
    private Vector3 shootingAimPoint, smoothedShootingAimPoint;
    private bool ArmIKEnabled => enableArmIK && isActiveAndEnabled;

    private void Awake()
    {
        CacheShootingArm(LArmBoneIK, out leftArmLength, out leftHandAlignment);
        CacheShootingArm(RArmBoneIK, out rightArmLength, out rightHandAlignment);
        if (!enableArmIK) ResetArmIK();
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

    private void Update()
    {
        if (shootingReleaseSequence == null) return;

        float blend = 1f - Mathf.Exp(-shootingAimFollowSpeed * Time.deltaTime);
        smoothedShootingAimPoint = Vector3.Lerp(smoothedShootingAimPoint, shootingAimPoint, blend);
        if (ArmIKEnabled && shootingArm)
            UpdateShootingTarget(shootingArm, smoothedShootingAimPoint);
        else if (AimTarget)
            AimTarget.position = smoothedShootingAimPoint;
    }

    private void UpdateShootingTarget(TwoBoneIKConstraint arm, Vector3 aimPoint)
    {
        bool left = arm == LArmBoneIK;
        Transform target = left ? LArmTarget : RArmTarget;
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
        if (AimTarget) AimTarget.position = aimPoint;
    }

    [Header("Constraints")]
    [SerializeField] private MultiAimConstraint HeadConstraint;
    [SerializeField] private MultiAimConstraint ChestConstraint;
    [SerializeField] private TwoBoneIKConstraint LArmBoneIK;
    [SerializeField] private TwoBoneIKConstraint RArmBoneIK;
    [SerializeField] private TwoBoneIKConstraint LLegBoneIK;
    [SerializeField] private TwoBoneIKConstraint RLegBoneIK;

    private PlayerAnimationController playerAnimationController;
  
    public PlayerController playerController;
    
    void Start()
    {
        SetOnEnterState();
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

    private void AimShootingArm(Weapon weapon, Vector3 aimPoint)
    {
        bool aimingBackward = Vector3.Dot(transform.forward, aimPoint - transform.position) < 0f;
        if (!ArmIKEnabled)
        {
            // Head/chest aiming remains independent from the disabled arm constraints.
            shootingAimPoint = aimPoint;
            if (shootingReleaseSequence == null) smoothedShootingAimPoint = aimPoint;
            if (AimTarget) AimTarget.position = smoothedShootingAimPoint;
            playerAnimationController?.SetMovingBackward(aimingBackward);
            if (shootingLookTween) shootingLookTween.Cancel();
            shootingLookTween = SetRigWeight(aimRig, 1f, shootingBlendInTime);
            ScheduleShootingRelease(null);
            return;
        }
        var (arm, target) = ChooseShootingArm(aimPoint, aimingBackward);
        if (!arm || !target || !arm.data.root) return;
        Vector3 direction = aimPoint - arm.data.root.position;
        if (direction.sqrMagnitude <= Mathf.Epsilon) return;

        shootingAimPoint = aimPoint;
        if (shootingReleaseSequence == null) smoothedShootingAimPoint = aimPoint;
        UpdateShootingTarget(arm, smoothedShootingAimPoint);
        playerAnimationController?.SetMovingBackward(aimingBackward);

        if (shootingArmTween) shootingArmTween.Cancel();
        if (shootingRigTween) shootingRigTween.Cancel();
        if (shootingLookTween) shootingLookTween.Cancel();
        
        if (shootingArm != arm)
        {
            if (otherArmTween) otherArmTween.Cancel();
            otherArmTween = SetRigWeight(shootingArm, 0f, shootingBlendTime);
        }
        shootingArm = arm;
        shootingArmTween = SetRigWeight(arm, 1f, shootingBlendInTime);
        shootingRigTween = SetRigWeight(armsRig, 1f, shootingBlendInTime);
        shootingLookTween = SetRigWeight(aimRig, 1f, shootingBlendInTime);
        ScheduleShootingRelease(arm);
    }

    private void ScheduleShootingRelease(TwoBoneIKConstraint arm)
    {
        shootingReleaseSequence?.Cancel();
        shootingReleaseSequence = new Sequence()
            .AppendInterval(shootingPoseHoldTime)
            .AppendCallback(() =>
            {
                if (shootingArmTween) shootingArmTween.Cancel();
                if (shootingRigTween) shootingRigTween.Cancel();
                if (shootingLookTween) shootingLookTween.Cancel();
                shootingArmTween = SetRigWeight(arm, 0f, shootingBlendTime);
                shootingRigTween = SetRigWeight(armsRig, 0f, shootingBlendTime);
                shootingLookTween = SetRigWeight(aimRig, 0f, 0.4f);
            })
            .AppendInterval(0.4f)
            .AppendCallback(() =>
            {
                playerAnimationController?.SetMovingBackward(false);
                shootingReleaseSequence = null;
            });
        StartCoroutine(shootingReleaseSequence.ExecuteActions());
    }

    private void SetOnEnterState()
    {
        playerController.movingState.OnEnterState += () =>
        {

            SetRigWeight(LArmBoneIK, 0, 0.1f);
            SetRigWeight(RArmBoneIK, 0, 0.1f);
            SetRigWeight(LLegBoneIK, 0, 0.1f);
            SetRigWeight(RLegBoneIK, 0, 0.1f);

            if (ArmIKEnabled)
            {
                LArmTarget.SetParent(null);
                RArmTarget.SetParent(null);
            }

        };
    }


    private Interpolate SetRigWeight(Rig rig, float weight, float time)
    {
        if (!rig) return null;
        bool isArmRig = rig == armsRig;
        if (isArmRig && !ArmIKEnabled)
        {
            rig.weight = 0f;
            return null;
        }
        return playerController.gameObject.ToFloat(() => rig.weight,
            x => rig.weight = isArmRig && !ArmIKEnabled ? 0f : x, weight, time).SetEase(Ease.Linear);
    }

    private Interpolate SetRigWeight(TwoBoneIKConstraint constraint, float weight, float time)
    {
        if (!constraint) return null;
        bool isArm = constraint == LArmBoneIK || constraint == RArmBoneIK;
        if (isArm && !ArmIKEnabled)
        {
            constraint.weight = 0f;
            return null;
        }
        return playerController.gameObject.ToFloat(() => constraint.weight,
            x => constraint.weight = isArm && !ArmIKEnabled ? 0f : x, weight, time).SetEase(Ease.Linear);
    }

    private void ResetArmIK()
    {
        if (LArmBoneIK) LArmBoneIK.weight = 0f;
        if (RArmBoneIK) RArmBoneIK.weight = 0f;
        if (armsRig) armsRig.weight = 0f;
    }

    private void OnEnable()
    {
        if (!playerController)
            playerController = GetComponent<PlayerController>();
        if (!enableArmIK) ResetArmIK();
        playerAnimationController = GetComponent<PlayerAnimationController>();
        if (playerController)
        {
            playerController.OnTryExecuteAttack += AimShootingArm;
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (playerController)
        {
            playerController.OnTryExecuteAttack -= AimShootingArm;
        }
        bool wasShooting = shootingReleaseSequence != null || shootingArmTween || shootingRigTween
            || shootingLookTween || otherArmTween;
        if (shootingArmTween) shootingArmTween.Cancel();
        if (shootingRigTween) shootingRigTween.Cancel();
        if (shootingLookTween) shootingLookTween.Cancel();
        if (otherArmTween) otherArmTween.Cancel();
        shootingArmTween = shootingRigTween = shootingLookTween = otherArmTween = null;
        shootingArm = null;
        ResetArmIK();
        if (wasShooting)
        {
            shootingReleaseSequence?.Cancel();
            shootingReleaseSequence = null;
            SetRigWeight(LArmBoneIK, 0f, 0f);
            SetRigWeight(RArmBoneIK, 0f, 0f);
            SetRigWeight(armsRig, 0f, 0f);
            SetRigWeight(aimRig, 0f, 0f);
            playerAnimationController?.SetMovingBackward(false);
        }
    }
}
