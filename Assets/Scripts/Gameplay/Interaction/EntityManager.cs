using System;
using UnityEngine;

public class EntityManager : MonoBehaviour
{
    public event Action<Controller, Controller, InteractionContext> OnInteraction;
    public Action<Controller, Controller> OnControllerDied;
    public Action<Controller> OnControllerLeveledUp;

    private static EntityManager instance;

    public static EntityManager Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject managerObject = new GameObject(nameof(EntityManager));
                instance = managerObject.AddComponent<EntityManager>();
                DontDestroyOnLoad(managerObject);
            }

            return instance;
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);
    }

    public bool TryProcessInteraction(Controller source, Controller target, InteractionContext context, out InteractionContext result)
    {
        result = context;

        if (source == null || target == null)
        {
            return false;
        }

        if (source.entity == null || target.entity == null)
        {
            return false;
        }

        switch (context.Type)
        {
            case InteractionType.Attack:
                if (target.entity.CurrentHealth <= 0f) return false;

                DamageResult damageResult = Attack(source, target, context);
                result = new InteractionContext
                {
                    Source = source,
                    Type = InteractionType.Attack,
                    Value = damageResult.Damage,
                    IsCritical = damageResult.IsCritical,
                    ApplyOnHitEffects = context.ApplyOnHitEffects,
                    FinalValuePercentage = context.FinalValuePercentage
                };
                OnInteraction?.Invoke(source, target, result);
                return true;

            case InteractionType.Heal:
                target.entity.AddHealth(context.Value);
                result = context;
                OnInteraction?.Invoke(source, target, result);
                return true;

            default:
                return false;
        }
    }

    public void ApplyPersistentStats(Controller controller, PersistentStat persistentStat)
    {
        if (controller == null || controller.entity == null)
        {
            return;
        }

        controller.entity.AddStatModifier(persistentStat);
    }

    public void AddEquipment(Controller controller, Equipment equipment)
    {
        if (controller == null || controller.entity == null || equipment == null)
        {
            return;
        }

        controller.entity.AddStatModifier(equipment);
    }

    public void AddStance(Controller controller, Stance stance)
    {
        if (controller == null || controller.entity == null) return;

        // A null stance clears the current multipliers.
        controller.entity.SetStance(stance);
    }

    public int AddBuff(Controller controller, BuffDefinition buff)
    {
        return controller != null ? controller.AddBuff(buff) : 0;
    }

    public void AddSpell(Controller controller, ControllerSpell spell)
    {
        if (controller == null || spell == null)
        {
            return;
        }

        controller.AddSpell(spell);
    }

    private DamageResult Attack(Controller source, Controller target, InteractionContext context)
    {
        DamageResult result = CalculateDamage(source.entity, context);
        float mitigated = ApplyDamage(source, target, result.Damage);
        return new DamageResult { Damage = mitigated, IsCritical = result.IsCritical };
    }

    private DamageResult CalculateDamage(Entity source, InteractionContext context)
    {
        float chance = source.stats.CriticalChance;
        bool isCritical = chance >= 100f ||
            (chance > 0f && UnityEngine.Random.Range(0f, 100f) < chance);

        return new DamageResult
        {
            Damage = source.stats.GetDamage(isCritical) * context.FinalValuePercentage,
            IsCritical = isCritical
        };
    }

    internal void ApplyBurnDamage(Controller source, Controller target, float damage)
    {
        if (source == null || source.entity == null || target.entity.CurrentHealth <= 0f) return;
        ApplyHealthLoss(source, target, damage);
        OnInteraction?.Invoke(source, target, new InteractionContext
        {
            Source = source,
            Type = InteractionType.Attack,
            Value = damage,
            ApplyOnHitEffects = false
        });
    }

    private float ApplyDamage(Controller source, Controller target, float amount)
    {
        float mitigated = target.entity.stats.MitigateDamage(amount);
        ApplyHealthLoss(source, target, mitigated);
        return mitigated;
    }

    private void ApplyHealthLoss(Controller source, Controller target, float damage)
    {
        float healthResult = target.entity.AddHealth(-damage);

        if (healthResult <= 0f)
        {
            ControllerDied(source, target);
        }
    }

    private void ControllerDied(Controller source, Controller target)
    {
        OnControllerDied?.Invoke(source, target);
        if (source.entity.AddExperience(target.entity.Level))
        {
            OnControllerLeveledUp?.Invoke(source);
        }
    }
}
