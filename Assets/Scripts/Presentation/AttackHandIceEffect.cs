using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(IceEffect))]
public sealed class AttackHandIceEffect : MonoBehaviour
{
    [SerializeField] private AnimationEventReceiver animationEvents;
    [SerializeField] private IceEffect iceEffect;
    [Tooltip("Clear the hand ice immediately when Shoot triggers instead of thawing smoothly.")]
    [SerializeField] private bool clearImmediatelyOnShoot;

    private Transform activeHand;
    private int startFrame = -1;
    private bool pendingFinish;

    private void Awake()
    {
        if (!iceEffect) iceEffect = GetComponent<IceEffect>();
        if (!animationEvents) animationEvents = GetComponent<AnimationEventReceiver>();

        if (!iceEffect || !animationEvents)
        {
            Debug.LogError("AttackHandIceEffect requires IceEffect and AnimationEventReceiver.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (!pendingFinish || !iceEffect) return;
        if (Time.frameCount <= startFrame) return;

        if (clearImmediatelyOnShoot || iceEffect.Amount >= 1f || !iceEffect.IsTransitioning)
            FinishEffect();
    }

    private void OnEnable()
    {
        if (!animationEvents) return;

        animationEvents.ShootStarted += HandleShootStarted;
        animationEvents.ShootRequested += HandleShootRequested;
        animationEvents.AttackEnded += HandleAttackEnded;
    }

    private void OnDisable()
    {
        if (animationEvents)
        {
            animationEvents.ShootStarted -= HandleShootStarted;
            animationEvents.ShootRequested -= HandleShootRequested;
            animationEvents.AttackEnded -= HandleAttackEnded;
        }

        ResetState();
        if (iceEffect) iceEffect.ClearIce();
    }

    private void HandleShootStarted(Transform hand)
    {
        if (!iceEffect || !hand) return;

        activeHand = hand;
        startFrame = Time.frameCount;
        pendingFinish = false;
        iceEffect.FreezeAt(hand);
    }

    private void HandleShootRequested(Transform hand)
    {
        if (!iceEffect || !activeHand) return;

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

        // Let the freeze-in finish ramping before thawing so longer transitions remain visible on short clips.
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
