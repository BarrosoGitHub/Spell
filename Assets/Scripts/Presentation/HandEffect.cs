using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class HandEffect : MonoBehaviour
{
    private const string DefaultMaterialResource = "IceEffect";
    private static readonly int IceAmountId = Shader.PropertyToID("_IceAmount");
    private static readonly int UseSphereMaskId = Shader.PropertyToID("_UseSphereMask");
    private static readonly int MaskCenterId = Shader.PropertyToID("_MaskCenter");

    [SerializeField] private AnimationEventReceiver animationEvents;
    [SerializeField] private CombatHandler combatHandler;
    [Tooltip("Fallback profile when no weapon is equipped or the weapon has no Hand Effect Profile.")]
    [SerializeField] private HandEffectProfile defaultProfile;
    [Tooltip("Leave empty to use the included IceEffect material resource.")]
    [SerializeField] private Material fallbackMaterial;
    [Tooltip("Leave empty to discover mesh and skinned-mesh renderers below this object once.")]
    [SerializeField] private Renderer[] targetRenderers;
    [Tooltip("Clear the hand effect immediately when Shoot triggers instead of fading out smoothly.")]
    [SerializeField] private bool clearImmediatelyOnShoot;

    private IceEffectOverlay[] overlays;
    private Material activeMaterial;
    private MaterialPropertyBlock properties;
    private HandEffectProfile activeProfile;
    private HandEffectProfile subscribedProfile;
    private Transform activeHand;
    private int startFrame = -1;
    private bool pendingFinish;
    private bool propertiesDirty = true;
    private float amount;
    private float targetAmount;
    private float transitionStartAmount;
    private float transitionElapsed;
    private float transitionDuration;

    public HandEffectProfile ActiveProfile => activeProfile != null ? activeProfile : defaultProfile;

    private void Awake()
    {
        if (!animationEvents)
        {
            animationEvents = GetComponent<AnimationEventReceiver>();
        }

        if (!combatHandler)
        {
            combatHandler = GetComponentInParent<CombatHandler>();
        }

        if (!animationEvents)
        {
            Debug.LogError("HandEffect requires AnimationEventReceiver.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        UpdateTransition();

        if (!pendingFinish || Time.frameCount <= startFrame) return;

        if (clearImmediatelyOnShoot || amount >= 1f || amount == targetAmount)
        {
            FinishEffect();
        }
    }

    private void LateUpdate()
    {
        if (overlays == null || amount <= 0f) return;

        if (!activeHand)
        {
            ClearEffect();
            return;
        }

        if (propertiesDirty)
        {
            UpdateProperties();
        }
        else
        {
            UpdateAreaMask();
        }

        float activeThickness = GetActiveThickness();
        for (int i = 0; i < overlays.Length; i++)
        {
            IceEffectOverlay overlay = overlays[i];
            if (!overlay) continue;

            overlay.Synchronize(activeThickness);
            overlay.SetProperties(properties);
            overlay.SetVisible(true);
        }
    }

    private void OnEnable()
    {
        if (animationEvents)
        {
            animationEvents.ShootStarted += HandleShootStarted;
            animationEvents.ShootRequested += HandleShootRequested;
            animationEvents.AttackEnded += HandleAttackEnded;
        }

        if (combatHandler)
        {
            combatHandler.OnWeaponEquipped += HandleWeaponEquipped;
        }

        ApplyWeaponProfile(combatHandler != null ? combatHandler.EquippedWeapon : null);
    }

    private void OnDisable()
    {
        if (animationEvents)
        {
            animationEvents.ShootStarted -= HandleShootStarted;
            animationEvents.ShootRequested -= HandleShootRequested;
            animationEvents.AttackEnded -= HandleAttackEnded;
        }

        if (combatHandler)
        {
            combatHandler.OnWeaponEquipped -= HandleWeaponEquipped;
        }

        UnsubscribeProfile();
        ResetAttackState();
        ClearEffect();
        ReleaseOverlays();
    }

    private void OnDestroy()
    {
        UnsubscribeProfile();
        ReleaseOverlays();
    }

    public void SetProfile(HandEffectProfile profile)
    {
        HandEffectProfile resolved = profile != null ? profile : defaultProfile;
        if (ReferenceEquals(activeProfile, resolved) && ReferenceEquals(subscribedProfile, resolved))
        {
            return;
        }

        UnsubscribeProfile();
        activeProfile = resolved;
        if (isActiveAndEnabled && activeProfile != null)
        {
            activeProfile.OnChanged += HandleProfileChanged;
            subscribedProfile = activeProfile;
        }

        Material desiredMaterial = ResolveOverlayMaterial();
        if (overlays != null && desiredMaterial != activeMaterial)
        {
            ReleaseOverlays();
            if (amount > 0f)
            {
                EnsureOverlays();
            }
        }

        propertiesDirty = true;
        if (overlays != null && amount > 0f)
        {
            UpdateProperties();
            UpdateVisibility();
        }
    }

    public void Clear()
    {
        ResetAttackState();
        ClearEffect();
    }

    private void HandleWeaponEquipped(Weapon equippedWeapon)
    {
        ApplyWeaponProfile(equippedWeapon);
    }

    private void ApplyWeaponProfile(Weapon equippedWeapon)
    {
        HandEffectProfile weaponProfile = equippedWeapon != null ? equippedWeapon.HandEffectProfile : null;
        SetProfile(weaponProfile != null ? weaponProfile : defaultProfile);
    }

    private void HandleProfileChanged()
    {
        Material desiredMaterial = ResolveOverlayMaterial();
        if (overlays != null && desiredMaterial != activeMaterial)
        {
            ReleaseOverlays();
            if (amount > 0f)
            {
                EnsureOverlays();
            }
        }

        propertiesDirty = true;
        if (overlays != null && amount > 0f)
        {
            UpdateProperties();
            UpdateVisibility();
        }
    }

    private void HandleShootStarted(Transform hand)
    {
        if (!hand || !isActiveAndEnabled || !EnsureOverlays()) return;

        if (activeHand != hand)
        {
            amount = 0f;
        }

        activeHand = hand;
        startFrame = Time.frameCount;
        pendingFinish = false;

        HandEffectProfile profile = ActiveProfile;
        float duration = profile != null ? profile.FadeInSeconds : 0.2f;
        BeginTransition(1f, duration);
    }

    private void HandleShootRequested(Transform hand)
    {
        if (!activeHand) return;

        if (clearImmediatelyOnShoot)
        {
            // Short attack clips can trigger StartShoot and Shoot in the same frame before LateUpdate renders.
            if (Time.frameCount == startFrame)
            {
                BeginTransition(1f, 0f);
                pendingFinish = true;
                return;
            }

            FinishEffect();
            return;
        }

        // Let the buildup ramp complete before fading out so transitions remain visible on short clips.
        if (Time.frameCount == startFrame || amount < 1f)
        {
            pendingFinish = true;
            return;
        }

        FinishEffect();
    }

    private void HandleAttackEnded()
    {
        if (!activeHand || pendingFinish) return;

        FinishEffect();
    }

    private void FinishEffect()
    {
        pendingFinish = false;
        if (clearImmediatelyOnShoot)
        {
            ResetAttackState();
            ClearEffect();
            return;
        }

        HandEffectProfile profile = ActiveProfile;
        float duration = profile != null ? profile.FadeOutSeconds : 0.4f;
        BeginTransition(0f, duration);
    }

    private void BeginTransition(float target, float duration)
    {
        if (!isActiveAndEnabled || !EnsureOverlays()) return;

        transitionStartAmount = amount;
        transitionElapsed = 0f;
        transitionDuration = Mathf.Max(0f, duration);
        targetAmount = Mathf.Clamp01(target);
        if (transitionDuration <= 0f)
        {
            amount = targetAmount;
        }

        if (propertiesDirty)
        {
            UpdateProperties();
        }
        else
        {
            ApplyAmount();
        }

        UpdateVisibility();
    }

    private void UpdateTransition()
    {
        if (amount == targetAmount) return;

        transitionElapsed += Time.deltaTime;
        float progress = transitionDuration > 0f ? Mathf.Clamp01(transitionElapsed / transitionDuration) : 1f;
        amount = Mathf.Lerp(transitionStartAmount, targetAmount, Mathf.SmoothStep(0f, 1f, progress));
        ApplyAmount();
        UpdateVisibility();

        if (amount <= 0f && targetAmount <= 0f)
        {
            ResetAttackState();
        }
    }

    private void UpdateProperties()
    {
        propertiesDirty = false;
        if (properties == null) return;

        properties.Clear();
        HandEffectProfile profile = ActiveProfile;
        if (profile != null)
        {
            profile.ApplySurfaceProperties(properties, amount);
        }
        else
        {
            properties.SetFloat(IceAmountId, amount);
        }

        UpdateAreaMask();
        for (int i = 0; i < overlays.Length; i++)
        {
            if (overlays[i])
            {
                overlays[i].SetProperties(properties);
            }
        }
    }

    private void ApplyAmount()
    {
        if (properties == null) return;

        HandEffectProfile profile = ActiveProfile;
        if (profile != null)
        {
            profile.ApplyAmount(properties, amount);
        }
        else
        {
            properties.SetFloat(IceAmountId, amount);
        }
    }

    private void UpdateAreaMask()
    {
        if (properties == null || !activeHand) return;

        HandEffectProfile profile = ActiveProfile;
        if (profile != null)
        {
            profile.ApplyAreaMask(properties, activeHand.position);
            return;
        }

        properties.SetFloat(UseSphereMaskId, 1f);
        properties.SetVector(MaskCenterId, activeHand.position);
    }

    private void UpdateVisibility()
    {
        if (overlays == null) return;

        bool visible = amount > 0f;
        for (int i = 0; i < overlays.Length; i++)
        {
            if (overlays[i])
            {
                overlays[i].SetVisible(visible);
            }
        }
    }

    private float GetActiveThickness()
    {
        HandEffectProfile profile = ActiveProfile;
        if (profile != null)
        {
            return profile.GetActiveThickness(activeMaterial);
        }

        return 0f;
    }

    private Material ResolveOverlayMaterial()
    {
        HandEffectProfile profile = ActiveProfile;
        if (profile != null && profile.OverlayMaterial != null)
        {
            return profile.OverlayMaterial;
        }

        if (fallbackMaterial != null)
        {
            return fallbackMaterial;
        }

        return Resources.Load<Material>(DefaultMaterialResource);
    }

    private bool EnsureOverlays()
    {
        if (overlays != null) return overlays.Length > 0;
        if (!gameObject.scene.IsValid()) return false;

        Material material = ResolveOverlayMaterial();
        HandEffectProfile profile = ActiveProfile;
        bool validMaterial = profile != null
            ? profile.SupportsOverlayMaterial(material)
            : material != null && material.HasProperty(IceAmountId);
        if (!validMaterial)
        {
            Debug.LogError("HandEffect requires a material using Spell/Ice Effect.", this);
            return false;
        }

        activeMaterial = material;
        Renderer[] sources = targetRenderers != null && targetRenderers.Length > 0
            ? targetRenderers
            : GetComponentsInChildren<Renderer>(true);
        List<IceEffectOverlay> created = new List<IceEffectOverlay>(sources.Length);
        HashSet<Renderer> unique = new HashSet<Renderer>();
        for (int i = 0; i < sources.Length; i++)
        {
            Renderer source = sources[i];
            if (!source || source.GetComponent<IceEffectOverlay>() || !unique.Add(source)) continue;

            IceEffectOverlay overlay = IceEffectOverlay.Create(source, material);
            if (overlay)
            {
                created.Add(overlay);
            }
        }

        overlays = created.ToArray();
        properties ??= new MaterialPropertyBlock();
        propertiesDirty = true;
        if (overlays.Length == 0)
        {
            Debug.LogError("HandEffect needs at least one MeshRenderer with a MeshFilter, or a SkinnedMeshRenderer.", this);
        }

        return overlays.Length > 0;
    }

    private void ClearEffect()
    {
        amount = 0f;
        targetAmount = 0f;
        transitionStartAmount = 0f;
        transitionElapsed = 0f;
        transitionDuration = 0f;

        if (overlays == null) return;

        for (int i = 0; i < overlays.Length; i++)
        {
            if (overlays[i])
            {
                overlays[i].SetVisible(false);
            }
        }
    }

    private void ResetAttackState()
    {
        activeHand = null;
        startFrame = -1;
        pendingFinish = false;
    }

    private void UnsubscribeProfile()
    {
        if (subscribedProfile == null) return;

        subscribedProfile.OnChanged -= HandleProfileChanged;
        subscribedProfile = null;
    }

    private void ReleaseOverlays()
    {
        if (overlays == null) return;

        for (int i = 0; i < overlays.Length; i++)
        {
            if (!overlays[i]) continue;

            overlays[i].Release();
            GameObject overlayObject = overlays[i].gameObject;
            if (Application.IsPlaying(gameObject))
            {
                Destroy(overlayObject);
            }
            else
            {
                DestroyImmediate(overlayObject);
            }
        }

        overlays = null;
        activeMaterial = null;
        propertiesDirty = true;
    }
}
