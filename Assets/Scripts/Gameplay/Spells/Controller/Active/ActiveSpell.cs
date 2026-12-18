using System;
using System.Collections.Generic;
using UnityEngine;

public enum SpellDirection
{
    Left,
    Down,
    Right,
    Up
}

public abstract class ActiveSpell : ControllerSpell
{
    [SerializeField, Min(0f)] private float cooldown = 5f;

    [SerializeField] private SpellDirection[] combination = Array.Empty<SpellDirection>();

    public IReadOnlyList<SpellDirection> Combination => combination;

    [NonSerialized] private readonly Dictionary<Controller, float> nextCastTimes = new();

    public float Cooldown => cooldown;
    public override SpellType Type => SpellType.Active;

    protected virtual void OnEnable()
    {
        nextCastTimes.Clear();
    }

    protected virtual void OnDisable()
    {
        nextCastTimes.Clear();
    }

    public override void Enable(Controller controller) { }

    public override void Disable(Controller controller)
    {
        if (controller != null)
            nextCastTimes.Remove(controller);
    }

    public virtual bool CanCast(Controller controller)
    {
        if (controller == null || !controller.isActiveAndEnabled ||
            controller.entity == null || controller.entity.CurrentHealth <= 0f)
            return false;

        return !nextCastTimes.TryGetValue(controller, out float nextCastTime) || Time.time >= nextCastTime;
    }

    public float GetRemainingCooldown(Controller controller)
    {
        if (controller == null || !nextCastTimes.TryGetValue(controller, out float nextCastTime))
            return 0f;

        return Mathf.Max(0f, nextCastTime - Time.time);
    }

    public bool TryCast(Controller controller)
    {
        if (!CanCast(controller))
            return false;

        if (cooldown > 0f)
            nextCastTimes[controller] = Time.time + cooldown;
        else
            nextCastTimes.Remove(controller);

        Cast(controller);
        return true;
    }

    public abstract void Cast(Controller controller);
}
