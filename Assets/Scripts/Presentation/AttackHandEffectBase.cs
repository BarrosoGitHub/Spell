using UnityEngine;

public abstract class AttackHandEffectBase : MonoBehaviour
{
    [SerializeField] protected AnimationEventReceiver animationEvents;
    [SerializeField] protected CombatHandler combatHandler;
    [SerializeField] protected IceEffect iceEffect;
    [Tooltip("Clear the hand effect immediately when Shoot triggers instead of fading out smoothly.")]
    [SerializeField] private bool clearImmediatelyOnShoot;

    private Transform activeHand;
    private int startFrame = -1;
    private bool pendingFinish;
    private bool isWeaponActive;

    protected Transform ActiveHand => activeHand;
    protected bool IsWeaponActive => isWeaponActive;

    protected virtual void Awake()
    {
        if (!iceEffect) iceEffect = GetComponent<IceEffect>();
        if (!animationEvents) animationEvents = GetComponent<AnimationEventReceiver>();
        if (!combatHandler) combatHandler = GetComponentInParent<CombatHandler>();

        if (!ValidateSetup())
            enabled = false;
    }

    protected virtual void Update()
    {
        if (!pendingFinish || !iceEffect) return;
        if (Time.frameCount <= startFrame) return;

        if (clearImmediatelyOnShoot || iceEffect.Amount >= 1f || !iceEffect.IsTransitioning)
            FinishEffect();
    }

    protected virtual void OnEnable()
    {
        if (!animationEvents) return;

        animationEvents.ShootStarted += HandleShootStarted;
        animationEvents.ShootRequested += HandleShootRequested;
        animationEvents.AttackEnded += HandleAttackEnded;

        if (combatHandler)
            combatHandler.OnWeaponEquipped += HandleWeaponEquipped;

        UpdateWeaponState(combatHandler ? combatHandler.EquippedWeapon : null);
    }

    protected virtual void OnDisable()
    {
        if (animationEvents)
        {
            animationEvents.ShootStarted -= HandleShootStarted;
            animationEvents.ShootRequested -= HandleShootRequested;
            animationEvents.AttackEnded -= HandleAttackEnded;
        }

        if (combatHandler)
            combatHandler.OnWeaponEquipped -= HandleWeaponEquipped;

        ResetState();
        ClearEffect();
    }

    protected virtual bool ValidateSetup()
    {
        if (!iceEffect || !animationEvents)
        {
            Debug.LogError($"{GetType().Name} requires IceEffect and AnimationEventReceiver.", this);
            return false;
        }

        return true;
    }

    protected abstract bool ShouldRespondToWeapon(Weapon equippedWeapon);

    protected virtual void OnWeaponStateChanged(bool active)
    {
    }

    protected virtual void OnStartHandEffect(Transform hand)
    {
    }

    protected virtual void OnFinishHandEffect(bool immediate)
    {
    }

    protected virtual void ClearEffect()
    {
        if (iceEffect) iceEffect.ClearIce();
    }

    private void HandleWeaponEquipped(Weapon equippedWeapon)
    {
        UpdateWeaponState(equippedWeapon);
    }

    private void UpdateWeaponState(Weapon equippedWeapon)
    {
        bool shouldBeActive = ShouldRespondToWeapon(equippedWeapon);
        if (!shouldBeActive && isWeaponActive)
        {
            ResetState();
            ClearEffect();
        }

        isWeaponActive = shouldBeActive;
        OnWeaponStateChanged(isWeaponActive);
    }

    private void HandleShootStarted(Transform hand)
    {
        if (!isWeaponActive || !iceEffect || !hand) return;

        activeHand = hand;
        startFrame = Time.frameCount;
        pendingFinish = false;
        OnStartHandEffect(hand);
        iceEffect.FreezeAt(hand);
    }

    private void HandleShootRequested(Transform hand)
    {
        if (!isWeaponActive || !iceEffect || !activeHand) return;

        if (clearImmediatelyOnShoot)
        {
            // Short attack clips can trigger StartShoot and Shoot in the same frame before LateUpdate renders.
            if (Time.frameCount == startFrame)
            {
                iceEffect.SnapFreezeAt(activeHand);
                pendingFinish = true;
                return;
            }

            FinishEffect();
            return;
        }

        // Let the buildup ramp complete before fading out so transitions remain visible on short clips.
        if (Time.frameCount == startFrame || iceEffect.Amount < 1f)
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
        ResetState();
        OnFinishHandEffect(clearImmediatelyOnShoot);
        if (!iceEffect) return;

        if (clearImmediatelyOnShoot)
            iceEffect.ClearIce();
        else
            iceEffect.Thaw();
    }

    private void ResetState()
    {
        activeHand = null;
        startFrame = -1;
        pendingFinish = false;
    }
}
