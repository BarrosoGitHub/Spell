using UnityEngine;

internal struct HookAngleSampler
{
    private const int CandidateSampleCount = 8;

    private float lastLeftAngle;
    private float lastRightAngle;
    private float lastOverallAngle;
    private bool hasLastLeft;
    private bool hasLastRight;
    private bool hasLastOverall;

    public float SampleNext(bool isLeft, float minAngle, float maxAngle, float minAngleDelta)
    {
        float min = Mathf.Min(minAngle, maxAngle);
        float max = Mathf.Max(minAngle, maxAngle);
        float range = max - min;
        if (range <= Mathf.Epsilon)
            return min;

        float minStep = Mathf.Min(minAngleDelta, range * 0.45f);
        bool hasLastHand = isLeft ? hasLastLeft : hasLastRight;
        float lastHandAngle = isLeft ? lastLeftAngle : lastRightAngle;

        float bestCandidate = UnityEngine.Random.Range(min, max);
        float bestScore = ScoreCandidate(bestCandidate, hasLastHand, lastHandAngle, minStep);

        for (int i = 1; i < CandidateSampleCount; i++)
        {
            float candidate = UnityEngine.Random.Range(min, max);
            float score = ScoreCandidate(candidate, hasLastHand, lastHandAngle, minStep);
            if (score > bestScore)
            {
                bestScore = score;
                bestCandidate = candidate;
            }
        }

        if (isLeft)
        {
            lastLeftAngle = bestCandidate;
            hasLastLeft = true;
        }
        else
        {
            lastRightAngle = bestCandidate;
            hasLastRight = true;
        }

        lastOverallAngle = bestCandidate;
        hasLastOverall = true;
        return bestCandidate;
    }

    public void Reset()
    {
        lastLeftAngle = 0f;
        lastRightAngle = 0f;
        lastOverallAngle = 0f;
        hasLastLeft = false;
        hasLastRight = false;
        hasLastOverall = false;
    }

    private float ScoreCandidate(float candidate, bool hasLastHand, float lastHandAngle, float minStep)
    {
        if (!hasLastOverall)
        {
            float neutralSeparation = Mathf.Abs(candidate);
            float firstStep = minStep * 0.5f;
            return neutralSeparation >= firstStep
                ? firstStep + neutralSeparation * 0.1f
                : neutralSeparation;
        }

        float handSeparation = hasLastHand ? Mathf.Abs(candidate - lastHandAngle) : float.MaxValue;
        float overallSeparation = Mathf.Abs(candidate - lastOverallAngle);
        float minSeparation = Mathf.Min(handSeparation, overallSeparation);

        // Prefer samples that clear the minimum step from both the previous punch and the same hand.
        return minSeparation >= minStep
            ? minStep + minSeparation * 0.1f
            : minSeparation;
    }
}

internal static class HookAttackHelper
{
    private const float MinBlendFraction = 0.05f;

    public static AnimatorStateInfo GetLayerState(Animator animator, int attackLayerIndex)
    {
        return animator.IsInTransition(attackLayerIndex)
            ? animator.GetNextAnimatorStateInfo(attackLayerIndex)
            : animator.GetCurrentAnimatorStateInfo(attackLayerIndex);
    }

    public static bool TryGetActiveProgress(
        Animator animator,
        AnimationEventReceiver animationEvents,
        int attackLayerIndex,
        int activeStateHash,
        int startFrame,
        out float normalizedTime
    )
    {
        if (!animator || !animator.isActiveAndEnabled || !animationEvents || !animationEvents.isActiveAndEnabled ||
            attackLayerIndex < 0 || animator.GetLayerWeight(attackLayerIndex) <= 0f)
        {
            normalizedTime = 0f;
            return false;
        }

        AnimatorStateInfo state = GetLayerState(animator, attackLayerIndex);
        if (activeStateHash != 0 && state.fullPathHash != activeStateHash)
        {
            normalizedTime = 0f;
            return false;
        }

        normalizedTime = Mathf.Clamp01(state.normalizedTime);
        if (Time.frameCount > startFrame && normalizedTime >= 1f)
            return false;

        return true;
    }

    public static float EvaluateEnvelopeBlend(float normalizedTime, float blendFraction, float fallbackBlendFraction)
    {
        float effectiveBlend = blendFraction > 0f
            ? Mathf.Max(MinBlendFraction, blendFraction)
            : Mathf.Max(MinBlendFraction, fallbackBlendFraction);
        float blend = Mathf.Clamp01(Mathf.Min(normalizedTime, 1f - normalizedTime) / effectiveBlend);
        return Mathf.SmoothStep(0f, 1f, blend);
    }
}
