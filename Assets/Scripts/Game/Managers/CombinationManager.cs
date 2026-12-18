using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CombinationManager : MonoBehaviour
{
    private const float MaxStepGapSeconds = 1f;

    private readonly List<ActiveSpell> spells = new();
    private readonly List<SpellDirection> steps = new();
    private PlayerController player;
    private double lastStepTime;

    public void Initialize(PlayerController owner)
    {
        UnbindPlayer();
        player = owner;
        if (isActiveAndEnabled)
            BindPlayer();
    }

    private void OnEnable() => BindPlayer();

    private void OnDisable() => UnbindPlayer();

    private void BindPlayer()
    {
        if (!player) return;

        player.OnSpellAdded += Register;
        player.OnSpellRemoved += Unregister;

        // The player may have registered its loadout before this component enabled.
        foreach (ControllerSpell spell in player.Spells)
        {
            if (spell is ActiveSpell active && active)
                Register(active);
        }
    }

    private void Update()
    {
        if (steps.Count > 0 && (!player || !player.isActiveAndEnabled || Time.timeScale <= 0f))
            ResetInput();
    }

    private void UnbindPlayer()
    {
        if (player != null)
        {
            player.OnSpellAdded -= Register;
            player.OnSpellRemoved -= Unregister;
        }
        spells.Clear();
        ResetInput();
    }

    private void ResetInput()
    {
        steps.Clear();
        lastStepTime = 0;
    }

    public bool Submit(SpellDirection direction)
    {
        if (!isActiveAndEnabled || !player || !player.isActiveAndEnabled || Time.timeScale <= 0f || player.entity.CurrentHealth <= 0f)
        {
            ResetInput();
            return false;
        }

        double now = Time.unscaledTimeAsDouble;
        if (now - lastStepTime > MaxStepGapSeconds)
            steps.Clear();

        lastStepTime = now;
        steps.Add(direction);

        // A wrong step can still start another combination.
        while (steps.Count > 0)
        {
            foreach (ActiveSpell spell in spells)
            {
                if (!IsPrefix(steps, spell.Combination)) continue;
                if (steps.Count < spell.Combination.Count) return false;

                ResetInput();
                return spell.TryCast(player);
            }

            steps.RemoveAt(0);
        }

        return false;
    }

    private void Register(ActiveSpell spell)
    {
        if (spell.Combination == null || spell.Combination.Count == 0)
        {
            Debug.LogWarning($"{spell.name} needs a combination to cast from input.", spell);
            return;
        }

        foreach (ActiveSpell existing in spells)
        {
            if (existing == spell) return;
            if (IsPrefix(existing.Combination, spell.Combination) ||
                IsPrefix(spell.Combination, existing.Combination))
            {
                Debug.LogWarning($"{spell.name} conflicts with {existing.name}. Give each spell a distinct sequence that does not start with another full combination.", spell);
                return;
            }
        }

        spells.Add(spell);
    }

    private void Unregister(ActiveSpell spell)
    {
        if (spells.Remove(spell))
            ResetInput();
    }

    private static bool IsPrefix(IReadOnlyList<SpellDirection> prefix, IReadOnlyList<SpellDirection> sequence)
    {
        if (prefix.Count > sequence.Count) return false;

        for (int i = 0; i < prefix.Count; i++)
        {
            if (prefix[i] != sequence[i]) return false;
        }

        return true;
    }
}
