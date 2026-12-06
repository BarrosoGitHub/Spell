using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PlayerSlowMotion
{
    private bool active;
    private float previousTimeScale;
    private float previousFixedDeltaTime;

    public void Update(float requestedTimeScale)
    {
        bool rightClickHeld = Application.isFocused && Mouse.current != null && Mouse.current.rightButton.isPressed;
        if (!rightClickHeld)
        {
            Restore();
            return;
        }
        if (active || Time.timeScale <= 0f) return;

        previousTimeScale = Time.timeScale;
        previousFixedDeltaTime = Time.fixedDeltaTime;
        float scale = Mathf.Clamp(requestedTimeScale, 0.01f, 1f);
        Time.timeScale = previousTimeScale * scale;
        Time.fixedDeltaTime = previousFixedDeltaTime * scale;
        active = true;
    }

    public void Restore()
    {
        if (!active) return;
        Time.timeScale = previousTimeScale;
        Time.fixedDeltaTime = previousFixedDeltaTime;
        active = false;
    }
}
