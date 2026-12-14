using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[DefaultExecutionOrder(80)]
public sealed class ArmAfterImageEffect : MonoBehaviour
{
    private const string DefaultMaterialResource = "ArmAfterImage";
    private const string AttackLayerName = "Boxing Attacks";
    private const int MaxSegmentSlots = 6;
    private const float MinDirectionSquared = 0.000001f;
    private const float BoundsPaddingMetres = 0.05f;
    private const float MinRatePerSecond = 0.1f;

    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
    private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    private static readonly int NormalExpansionId = Shader.PropertyToID("_NormalExpansion");
    private static readonly int ArmRadiusId = Shader.PropertyToID("_ArmRadius");
    private static readonly int MaskFeatherId = Shader.PropertyToID("_MaskFeather");
    private static readonly int TorsoExclusionId = Shader.PropertyToID("_TorsoExclusion");
    private static readonly int SegCountId = Shader.PropertyToID("_SegCount");
    private static readonly int TorsoAId = Shader.PropertyToID("_TorsoA");
    private static readonly int TorsoBId = Shader.PropertyToID("_TorsoB");
    private static readonly int[] SegmentAIds =
    {
        Shader.PropertyToID("_Seg0A"),
        Shader.PropertyToID("_Seg1A"),
        Shader.PropertyToID("_Seg2A"),
        Shader.PropertyToID("_Seg3A"),
        Shader.PropertyToID("_Seg4A"),
        Shader.PropertyToID("_Seg5A")
    };
    private static readonly int[] SegmentBIds =
    {
        Shader.PropertyToID("_Seg0B"),
        Shader.PropertyToID("_Seg1B"),
        Shader.PropertyToID("_Seg2B"),
        Shader.PropertyToID("_Seg3B"),
        Shader.PropertyToID("_Seg4B"),
        Shader.PropertyToID("_Seg5B")
    };

    [SerializeField] private AnimationEventReceiver animationEvents;
    [SerializeField] private PlayerAnimationController playerAnimationController;
    [SerializeField] private CombatHandler combatHandler;
    [Tooltip("Leave empty to load the included Resources/ArmAfterImage material.")]
    [SerializeField] private Material afterImageMaterial;
    [Tooltip("Leave empty to discover character SkinnedMeshRenderers below this object.")]
    [SerializeField] private SkinnedMeshRenderer[] targetRenderers;
    [SerializeField] private ArmAfterImageData effectData = new ArmAfterImageData();

    private Animator animator;
    private int attackLayerIndex = -1;
    private SkinnedMeshRenderer[] activeSkins = Array.Empty<SkinnedMeshRenderer>();
    private Material activeMaterial;
    private GhostSlot[] pool = Array.Empty<GhostSlot>();
    private int poolCapacity;
    private int nextWriteIndex;

    private bool isAttackSwingActive;
    private bool isLeftSwing;
    private bool isMultishotSwing;
    private int swingStartFrame = -1;
    private int activeStateHash;
    private int lastMultishotFrame = -1;

    private float spawnAccumulator;
    private bool hasLastLeftPosition;
    private bool hasLastRightPosition;
    private Vector3 lastLeftPosition;
    private Vector3 lastRightPosition;

    private sealed class GhostSlot
    {
        public bool Active;
        public float ElapsedSeconds;
        public float DurationSeconds;
        public Mesh[] Meshes;
        public Matrix4x4[] Matrices;
        public Bounds[] WorldBounds;
        public int[] SubmeshCounts;
        public MaterialPropertyBlock Properties;
        public int SegmentCount;
        public Vector4[] SegA;
        public Vector4[] SegB;
        public Vector4 TorsoA;
        public Vector4 TorsoB;
    }

    public float Intensity
    {
        get => effectData.intensity;
        set => effectData.intensity = Mathf.Clamp(value, 0f, 2f);
    }

    public float AfterImagesPerSecond
    {
        get => effectData.afterImagesPerSecond;
        set => effectData.afterImagesPerSecond = Mathf.Clamp(value, MinRatePerSecond, 120f);
    }

    public float LifetimeSeconds
    {
        get => effectData.lifetimeSeconds;
        set => effectData.lifetimeSeconds = Mathf.Clamp(value, 0.02f, 1.5f);
    }

    public int MaxAfterImages
    {
        get => effectData.maxAfterImages;
        set
        {
            effectData.maxAfterImages = Mathf.Clamp(value, 1, 64);
            if (isActiveAndEnabled && gameObject.scene.IsValid())
                EnsurePool();
        }
    }

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        ResolveReferences();
        if (!ValidateSetup() || !EnsureResources())
            return;

        if (animationEvents)
        {
            animationEvents.ShootStarted += HandleShootStarted;
            animationEvents.AttackEnded += HandleAttackEnded;
        }

        if (combatHandler)
            combatHandler.OnMultishotStarted += HandleMultishotStarted;
    }

    private void OnDisable()
    {
        if (animationEvents)
        {
            animationEvents.ShootStarted -= HandleShootStarted;
            animationEvents.AttackEnded -= HandleAttackEnded;
        }

        if (combatHandler)
            combatHandler.OnMultishotStarted -= HandleMultishotStarted;

        lastMultishotFrame = -1;
        Clear();
    }

    private void OnDestroy()
    {
        ReleasePool();
    }

    private void LateUpdate()
    {
        if (!activeMaterial || activeSkins.Length == 0 || !EnsurePool())
            return;

        UpdateSwingEmissionState();
        TryEmitFrame();
        UpdateAndRenderPool();
    }

    private void Reset()
    {
        ResolveReferences();
    }

    private void OnValidate()
    {
        effectData ??= new ArmAfterImageData();
        effectData.ClampSettings();
        ResolveReferences();
    }

    public void SetIntensity(float value)
    {
        Intensity = value;
    }

    public void CaptureNow()
    {
        if (!isActiveAndEnabled || effectData.intensity <= 0f || !EnsureResources())
            return;

        ResolveCaptureArms(out bool includeLeft, out bool includeRight);
        CaptureSnapshot(includeLeft, includeRight);
    }

    public void Clear()
    {
        ResetSwingState();
        ResetMovementTracking();

        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i] != null)
                pool[i].Active = false;
        }
    }

    private void UpdateSwingEmissionState()
    {
        if (!IsAttackTriggeredMode())
        {
            if (isAttackSwingActive && !IsSwingProgressValid())
                ResetSwingState();
            return;
        }

        if (!isAttackSwingActive) return;
        if (!IsSwingProgressValid())
            ResetSwingState();
    }

    private bool IsSwingProgressValid()
    {
        if (!animator || !animator.isActiveAndEnabled || !animationEvents || !animationEvents.isActiveAndEnabled ||
            attackLayerIndex < 0 || animator.GetLayerWeight(attackLayerIndex) <= 0f)
        {
            return false;
        }

        AnimatorStateInfo state = GetLayerState(animator, attackLayerIndex);
        if (activeStateHash != 0 && state.fullPathHash != activeStateHash)
            return false;

        return Time.frameCount <= swingStartFrame || state.normalizedTime < 1f;
    }

    private void TryEmitFrame()
    {
        if (effectData.intensity <= 0f) return;
        if (!ShouldEmitCurrentFrame())
            return;

        float rate = Mathf.Max(MinRatePerSecond, effectData.afterImagesPerSecond);
        if (effectData.scaleSpawnRateWithAttackSpeed && playerAnimationController)
            rate *= Mathf.Max(0.01f, playerAnimationController.AnimationSpeed);

        float interval = 1f / rate;
        spawnAccumulator += Time.deltaTime;
        if (spawnAccumulator < interval)
            return;

        ResolveCaptureArms(out bool includeLeft, out bool includeRight);
        if (!includeLeft && !includeRight)
            return;

        if (!HasMovedEnoughForCapture(includeLeft, includeRight))
            return;

        spawnAccumulator %= interval;
        CaptureSnapshot(includeLeft, includeRight);
        RecordCapturedHandPositions(includeLeft, includeRight);
    }

    private void ResolveCaptureArms(out bool includeLeft, out bool includeRight)
    {
        bool hasLeft = effectData.HasLeftArm();
        bool hasRight = effectData.HasRightArm();

        if (IsAttackTriggeredMode() &&
            effectData.armScope == ArmAfterImageScope.ActivePunchArm &&
            isAttackSwingActive)
        {
            includeLeft = isLeftSwing && hasLeft;
            includeRight = !isLeftSwing && hasRight;
            return;
        }

        includeLeft = hasLeft;
        includeRight = hasRight;
    }

    private bool HasMovedEnoughForCapture(bool includeLeft, bool includeRight)
    {
        float minDistance = effectData.minArmMoveDistance;
        if (minDistance <= 0f)
            return true;

        float minDistanceSq = minDistance * minDistance;
        if (includeLeft && effectData.leftHand)
        {
            if (!hasLastLeftPosition) return true;
            if ((effectData.leftHand.position - lastLeftPosition).sqrMagnitude >= minDistanceSq)
                return true;
        }

        if (includeRight && effectData.rightHand)
        {
            if (!hasLastRightPosition) return true;
            if ((effectData.rightHand.position - lastRightPosition).sqrMagnitude >= minDistanceSq)
                return true;
        }

        return false;
    }

    private void RecordCapturedHandPositions(bool includeLeft, bool includeRight)
    {
        if (includeLeft && effectData.leftHand)
        {
            lastLeftPosition = effectData.leftHand.position;
            hasLastLeftPosition = true;
        }

        if (includeRight && effectData.rightHand)
        {
            lastRightPosition = effectData.rightHand.position;
            hasLastRightPosition = true;
        }
    }

    private void CaptureSnapshot(bool includeLeft, bool includeRight)
    {
        if (!EnsurePool() || pool.Length == 0) return;

        GhostSlot slot = pool[nextWriteIndex];
        nextWriteIndex = (nextWriteIndex + 1) % pool.Length;

        slot.Active = true;
        slot.ElapsedSeconds = 0f;
        slot.DurationSeconds = Mathf.Max(0.02f, effectData.lifetimeSeconds);

        for (int i = 0; i < activeSkins.Length; i++)
        {
            SkinnedMeshRenderer skin = activeSkins[i];
            if (!skin || !skin.enabled || !skin.gameObject.activeInHierarchy || !skin.sharedMesh)
            {
                slot.SubmeshCounts[i] = 0;
                continue;
            }

            Mesh mesh = slot.Meshes[i];
            skin.BakeMesh(mesh, true);

            Transform skinTransform = skin.transform;
            Matrix4x4 matrix = Matrix4x4.TRS(skinTransform.position, skinTransform.rotation, Vector3.one);
            Bounds worldBounds = TransformBounds(matrix, mesh.bounds);
            worldBounds.Expand(Mathf.Max(BoundsPaddingMetres, effectData.normalExpansion * 2f));

            slot.Matrices[i] = matrix;
            slot.WorldBounds[i] = worldBounds;
            slot.SubmeshCounts[i] = mesh.subMeshCount;
        }

        int segmentCount = 0;
        if (includeLeft)
            segmentCount = AppendArmSegments(slot, segmentCount, effectData.leftUpperArm, effectData.leftLowerArm, effectData.leftHand, effectData.leftFingerTip);
        if (includeRight)
            segmentCount = AppendArmSegments(slot, segmentCount, effectData.rightUpperArm, effectData.rightLowerArm, effectData.rightHand, effectData.rightFingerTip);

        slot.SegmentCount = segmentCount;
        CaptureTorsoSegment(slot);
    }

    private int AppendArmSegments(
        GhostSlot slot,
        int startIndex,
        Transform upperArm,
        Transform lowerArm,
        Transform hand,
        Transform fingerTip
    )
    {
        if (!upperArm || !lowerArm || !hand || startIndex + 3 > MaxSegmentSlots)
            return startIndex;

        Vector3 upperPos = upperArm.position;
        Vector3 lowerPos = lowerArm.position;
        Vector3 handPos = hand.position;

        Vector3 upperDir = lowerPos - upperPos;
        float upperLength = upperDir.magnitude;
        float startInset = Mathf.Min(effectData.shoulderStartOffset, upperLength * 0.45f);
        Vector3 shoulderStart = upperLength > 0.0001f
            ? upperPos + (upperDir / upperLength) * startInset
            : upperPos;

        Vector3 handDir = ResolveHandDirection(lowerPos, handPos, fingerTip);
        float tipExtension = effectData.handExtension;
        if (fingerTip)
            tipExtension = Mathf.Max(tipExtension, Vector3.Distance(handPos, fingerTip.position) + 0.03f);
        Vector3 handTipPos = handPos + handDir * tipExtension;

        slot.SegA[startIndex] = shoulderStart;
        slot.SegB[startIndex] = lowerPos;
        slot.SegA[startIndex + 1] = lowerPos;
        slot.SegB[startIndex + 1] = handPos;
        slot.SegA[startIndex + 2] = handPos;
        slot.SegB[startIndex + 2] = handTipPos;

        return startIndex + 3;
    }

    private void CaptureTorsoSegment(GhostSlot slot)
    {
        if (!effectData.torsoBase || !effectData.torsoTop)
        {
            slot.TorsoA = Vector4.zero;
            slot.TorsoB = Vector4.zero;
            return;
        }

        Vector3 basePos = effectData.torsoBase.position;
        Vector3 topPos = effectData.torsoTop.position;
        Vector3 spine = topPos - basePos;
        float length = spine.magnitude;
        if (length <= 0.001f)
        {
            slot.TorsoA = Vector4.zero;
            slot.TorsoB = Vector4.zero;
            return;
        }

        Vector3 spineDir = spine / length;
        slot.TorsoA = basePos - spineDir * 0.15f;
        slot.TorsoB = topPos + spineDir * 0.1f;
    }

    private void UpdateAndRenderPool()
    {
        if (effectData.intensity <= 0f)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                GhostSlot slot = pool[i];
                if (slot != null && slot.Active)
                {
                    slot.ElapsedSeconds += Time.deltaTime;
                    if (slot.ElapsedSeconds >= slot.DurationSeconds)
                        slot.Active = false;
                }
            }

            return;
        }

        float deltaTime = Time.deltaTime;
        float alphaScale = Mathf.Clamp01(effectData.intensity);
        float hdrBoost = Mathf.Max(1f, effectData.intensity);
        Color coreColor = effectData.coreColor * hdrBoost;
        coreColor.a = effectData.coreColor.a;
        Color rimColor = effectData.rimColor * hdrBoost;
        rimColor.a = effectData.rimColor.a;

        for (int i = 0; i < pool.Length; i++)
        {
            GhostSlot slot = pool[i];
            if (slot == null || !slot.Active) continue;

            slot.ElapsedSeconds += deltaTime;
            if (slot.ElapsedSeconds >= slot.DurationSeconds)
            {
                slot.Active = false;
                continue;
            }

            float normalizedAge = Mathf.Clamp01(slot.ElapsedSeconds / slot.DurationSeconds);
            float fade = Mathf.Pow(1f - normalizedAge, effectData.fadePower) * alphaScale;
            if (fade <= 0.0001f) continue;

            ApplySlotProperties(slot, fade, coreColor, rimColor);
            RenderSlot(slot);
        }
    }

    private void ApplySlotProperties(GhostSlot slot, float fade, Color coreColor, Color rimColor)
    {
        MaterialPropertyBlock block = slot.Properties;
        block.Clear();
        block.SetColor(CoreColorId, coreColor);
        block.SetColor(RimColorId, rimColor);
        block.SetFloat(RimPowerId, effectData.rimPower);
        block.SetFloat(RimStrengthId, effectData.rimStrength);
        block.SetFloat(OpacityId, effectData.opacity);
        block.SetFloat(AlphaId, fade);
        block.SetFloat(NormalExpansionId, effectData.normalExpansion);
        block.SetFloat(ArmRadiusId, effectData.armRadius);
        block.SetFloat(MaskFeatherId, effectData.maskFeather);
        block.SetFloat(TorsoExclusionId, effectData.torsoExclusion);
        block.SetFloat(SegCountId, slot.SegmentCount);
        block.SetVector(TorsoAId, slot.TorsoA);
        block.SetVector(TorsoBId, slot.TorsoB);

        for (int i = 0; i < slot.SegmentCount; i++)
        {
            block.SetVector(SegmentAIds[i], slot.SegA[i]);
            block.SetVector(SegmentBIds[i], slot.SegB[i]);
        }
    }

    private void RenderSlot(GhostSlot slot)
    {
        for (int r = 0; r < activeSkins.Length; r++)
        {
            int submeshCount = slot.SubmeshCounts[r];
            if (submeshCount <= 0) continue;

            SkinnedMeshRenderer skin = activeSkins[r];
            RenderingLayerMask layerMask = skin && skin.renderingLayerMask != 0
                ? skin.renderingLayerMask
                : RenderingLayerMask.defaultRenderingLayerMask;

            RenderParams renderParams = new RenderParams(activeMaterial)
            {
                matProps = slot.Properties,
                layer = skin ? skin.gameObject.layer : gameObject.layer,
                renderingLayerMask = layerMask,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off,
                motionVectorMode = MotionVectorGenerationMode.ForceNoMotion,
                worldBounds = slot.WorldBounds[r]
            };

            Mesh mesh = slot.Meshes[r];
            Matrix4x4 matrix = slot.Matrices[r];
            for (int submesh = 0; submesh < submeshCount; submesh++)
                Graphics.RenderMesh(in renderParams, mesh, submesh, matrix);
        }
    }

    private void HandleShootStarted(Transform hand)
    {
        bool multishotActive = combatHandler &&
            (combatHandler.IsMultishotPrepared || lastMultishotFrame == Time.frameCount);
        BeginAttackSwing(hand, multishotActive);
    }

    private void HandleMultishotStarted(Transform emissionOrigin, int extraShots)
    {
        if (extraShots <= 0) return;

        lastMultishotFrame = Time.frameCount;
        if (isAttackSwingActive)
        {
            isMultishotSwing = true;
            return;
        }

        if (!animator || attackLayerIndex < 0 || animator.GetLayerWeight(attackLayerIndex) <= 0f)
            return;

        BeginAttackSwing(emissionOrigin, true);
    }

    private void BeginAttackSwing(Transform hand, bool isMultishot)
    {
        if (!animator || attackLayerIndex < 0 || !hand) return;
        if (!TryResolveHandSide(hand, out bool isLeft)) return;

        AnimatorStateInfo state = GetLayerState(animator, attackLayerIndex);
        isAttackSwingActive = true;
        isLeftSwing = isLeft;
        isMultishotSwing = isMultishot;
        swingStartFrame = Time.frameCount;
        activeStateHash = state.fullPathHash;

        float rate = Mathf.Max(MinRatePerSecond, effectData.afterImagesPerSecond);
        if (effectData.scaleSpawnRateWithAttackSpeed && playerAnimationController)
            rate *= Mathf.Max(0.01f, playerAnimationController.AnimationSpeed);
        spawnAccumulator = 1f / rate;

        if (effectData.leftHand)
        {
            lastLeftPosition = effectData.leftHand.position;
            hasLastLeftPosition = true;
        }

        if (effectData.rightHand)
        {
            lastRightPosition = effectData.rightHand.position;
            hasLastRightPosition = true;
        }
    }

    private bool TryResolveHandSide(Transform hand, out bool isLeft)
    {
        if (hand == effectData.leftHand || (animationEvents && hand == animationEvents.LeftHand))
        {
            isLeft = true;
            return true;
        }

        if (hand == effectData.rightHand || (animationEvents && hand == animationEvents.RightHand))
        {
            isLeft = false;
            return true;
        }

        isLeft = false;
        return false;
    }

    private bool IsAttackTriggeredMode()
    {
        return effectData.emissionMode == ArmAfterImageEmissionMode.AttackOnly ||
            effectData.emissionMode == ArmAfterImageEmissionMode.MultishotOnly;
    }

    private bool ShouldEmitCurrentFrame()
    {
        if (effectData.emissionMode == ArmAfterImageEmissionMode.Always)
            return true;

        if (!isAttackSwingActive)
            return false;

        return effectData.emissionMode != ArmAfterImageEmissionMode.MultishotOnly || isMultishotSwing;
    }

    private void HandleAttackEnded()
    {
        ResetSwingState();
    }

    private void ResetSwingState()
    {
        isAttackSwingActive = false;
        isLeftSwing = false;
        isMultishotSwing = false;
        swingStartFrame = -1;
        activeStateHash = 0;
    }

    private void ResetMovementTracking()
    {
        spawnAccumulator = 0f;
        hasLastLeftPosition = false;
        hasLastRightPosition = false;
        lastLeftPosition = Vector3.zero;
        lastRightPosition = Vector3.zero;
    }

    private void ResolveReferences()
    {
        if (!animationEvents)
            animationEvents = GetComponentInParent<AnimationEventReceiver>();
        if (!playerAnimationController)
            playerAnimationController = GetComponentInParent<PlayerAnimationController>();
        if (!combatHandler)
            combatHandler = GetComponentInParent<CombatHandler>();

        animator = animationEvents
            ? animationEvents.GetComponent<Animator>()
            : GetComponentInParent<Animator>();
        attackLayerIndex = animator ? animator.GetLayerIndex(AttackLayerName) : -1;
        effectData.ResolveHumanoidBones(animator);
    }

    private bool ValidateSetup()
    {
        if (!animator || !effectData.HasValidBones())
        {
            Debug.LogError("ArmAfterImageEffect requires a Humanoid Animator with mapped arm bones.", this);
            return false;
        }

        if (IsAttackTriggeredMode() && (!animationEvents || attackLayerIndex < 0))
        {
            Debug.LogError("ArmAfterImageEffect AttackOnly and MultishotOnly modes require AnimationEventReceiver and a 'Boxing Attacks' Animator layer.", this);
            return false;
        }

        if (effectData.emissionMode == ArmAfterImageEmissionMode.MultishotOnly && !combatHandler)
        {
            Debug.LogError("ArmAfterImageEffect MultishotOnly mode requires a CombatHandler.", this);
            return false;
        }

        return true;
    }

    private bool EnsureResources()
    {
        if (!gameObject.scene.IsValid()) return false;

        if (!activeMaterial)
        {
            Material candidate = afterImageMaterial
                ? afterImageMaterial
                : Resources.Load<Material>(DefaultMaterialResource);
            if (!candidate || !candidate.HasProperty(AlphaId))
            {
                Debug.LogError("ArmAfterImageEffect requires Resources/ArmAfterImage or a material using Spell/Arm After Image.", this);
                return false;
            }

            activeMaterial = candidate;
        }

        if (activeSkins.Length == 0)
            activeSkins = ResolveSourceSkins();

        if (activeSkins.Length == 0)
        {
            Debug.LogError("ArmAfterImageEffect requires at least one SkinnedMeshRenderer.", this);
            return false;
        }

        return EnsurePool();
    }

    private SkinnedMeshRenderer[] ResolveSourceSkins()
    {
        SkinnedMeshRenderer[] candidates = targetRenderers != null && targetRenderers.Length > 0
            ? targetRenderers
            : GetComponentsInChildren<SkinnedMeshRenderer>(true);

        List<SkinnedMeshRenderer> filtered = new List<SkinnedMeshRenderer>(candidates.Length);
        HashSet<SkinnedMeshRenderer> unique = new HashSet<SkinnedMeshRenderer>();
        for (int i = 0; i < candidates.Length; i++)
        {
            SkinnedMeshRenderer candidate = candidates[i];
            if (!candidate || candidate.GetComponent<IceEffectOverlay>() || !unique.Add(candidate))
                continue;

            filtered.Add(candidate);
        }

        return filtered.ToArray();
    }

    private bool EnsurePool()
    {
        int desiredCapacity = Mathf.Clamp(effectData.maxAfterImages, 1, 64);
        int rendererCount = activeSkins.Length;
        if (rendererCount == 0) return false;
        if (pool.Length == desiredCapacity && poolCapacity == rendererCount)
            return true;

        ReleasePool();
        poolCapacity = rendererCount;
        pool = new GhostSlot[desiredCapacity];
        nextWriteIndex = 0;

        for (int i = 0; i < desiredCapacity; i++)
        {
            Mesh[] meshes = new Mesh[rendererCount];
            for (int r = 0; r < rendererCount; r++)
            {
                Mesh mesh = new Mesh
                {
                    name = activeSkins[r].name + " ArmAfterImage",
                    hideFlags = HideFlags.DontSave
                };
                mesh.MarkDynamic();
                meshes[r] = mesh;
            }

            pool[i] = new GhostSlot
            {
                Meshes = meshes,
                Matrices = new Matrix4x4[rendererCount],
                WorldBounds = new Bounds[rendererCount],
                SubmeshCounts = new int[rendererCount],
                Properties = new MaterialPropertyBlock(),
                SegA = new Vector4[MaxSegmentSlots],
                SegB = new Vector4[MaxSegmentSlots]
            };
        }

        return true;
    }

    private void ReleasePool()
    {
        for (int i = 0; i < pool.Length; i++)
        {
            GhostSlot slot = pool[i];
            if (slot == null || slot.Meshes == null) continue;

            for (int r = 0; r < slot.Meshes.Length; r++)
            {
                Mesh mesh = slot.Meshes[r];
                if (!mesh) continue;

                if (Application.IsPlaying(gameObject))
                    Destroy(mesh);
                else
                    DestroyImmediate(mesh);
            }
        }

        pool = Array.Empty<GhostSlot>();
        poolCapacity = 0;
        nextWriteIndex = 0;
    }

    private static AnimatorStateInfo GetLayerState(Animator targetAnimator, int layerIndex)
    {
        return targetAnimator.IsInTransition(layerIndex)
            ? targetAnimator.GetNextAnimatorStateInfo(layerIndex)
            : targetAnimator.GetCurrentAnimatorStateInfo(layerIndex);
    }

    private static Vector3 ResolveHandDirection(Vector3 lowerPos, Vector3 handPos, Transform fingerTip)
    {
        if (fingerTip)
        {
            Vector3 fingerVector = fingerTip.position - handPos;
            if (fingerVector.sqrMagnitude > MinDirectionSquared)
                return fingerVector.normalized;
        }

        Vector3 forearmVector = handPos - lowerPos;
        return forearmVector.sqrMagnitude > MinDirectionSquared
            ? forearmVector.normalized
            : Vector3.forward;
    }

    private static Bounds TransformBounds(Matrix4x4 localToWorld, Bounds localBounds)
    {
        Vector3 center = localToWorld.MultiplyPoint3x4(localBounds.center);
        Vector3 extents = localBounds.extents;
        Vector3 axisX = Abs(localToWorld.MultiplyVector(new Vector3(extents.x, 0f, 0f)));
        Vector3 axisY = Abs(localToWorld.MultiplyVector(new Vector3(0f, extents.y, 0f)));
        Vector3 axisZ = Abs(localToWorld.MultiplyVector(new Vector3(0f, 0f, extents.z)));
        return new Bounds(center, (axisX + axisY + axisZ) * 2f);
    }

    private static Vector3 Abs(Vector3 value)
    {
        return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
    }
}
