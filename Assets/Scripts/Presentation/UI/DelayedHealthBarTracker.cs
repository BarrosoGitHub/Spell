using UnityEngine;

public sealed class DelayedHealthBarTracker
{
    private float followDelayRemaining;

    public float PrimaryFill { get; private set; } = 1f;
    public float TrailingFill { get; private set; } = 1f;

    public void Reset(float normalizedHealth)
    {
        float clamped = Mathf.Clamp01(normalizedHealth);
        PrimaryFill = clamped;
        TrailingFill = clamped;
        followDelayRemaining = 0f;
    }

    public bool SetTarget(float normalizedHealth, float followDelaySeconds)
    {
        float clamped = Mathf.Clamp01(normalizedHealth);
        float previousPrimary = PrimaryFill;
        float previousTrailing = TrailingFill;

        if (clamped < PrimaryFill)
        {
            PrimaryFill = clamped;
            if (TrailingFill < clamped)
            {
                TrailingFill = clamped;
            }

            followDelayRemaining = Mathf.Max(0f, followDelaySeconds);
        }
        else
        {
            PrimaryFill = clamped;
            if (TrailingFill <= clamped)
            {
                TrailingFill = clamped;
                followDelayRemaining = 0f;
            }
        }

        return !Mathf.Approximately(previousPrimary, PrimaryFill) ||
            !Mathf.Approximately(previousTrailing, TrailingFill);
    }

    public bool Tick(float deltaTime, float followSpeedPerSecond)
    {
        if (TrailingFill <= PrimaryFill)
        {
            if (Mathf.Approximately(TrailingFill, PrimaryFill))
            {
                followDelayRemaining = 0f;
                return false;
            }

            TrailingFill = PrimaryFill;
            followDelayRemaining = 0f;
            return true;
        }

        if (deltaTime <= 0f) return false;

        float moveDelta = deltaTime;
        if (followDelayRemaining > 0f)
        {
            followDelayRemaining -= deltaTime;
            if (followDelayRemaining > 0f) return false;

            moveDelta = -followDelayRemaining;
            followDelayRemaining = 0f;
        }

        float speed = Mathf.Max(0.01f, followSpeedPerSecond);
        float nextTrailing = Mathf.MoveTowards(TrailingFill, PrimaryFill, speed * moveDelta);
        if (Mathf.Approximately(nextTrailing, TrailingFill)) return false;

        TrailingFill = nextTrailing;
        return true;
    }
}
