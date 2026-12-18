using System;
using UnityEngine;
using UnityEngine.Serialization;
using System.Collections.Generic;

public abstract class Controller : MonoBehaviour
{
    [FormerlySerializedAs("skills")]
    [SerializeField] private List<ControllerSpell> spells = new();
    public IReadOnlyList<ControllerSpell> Spells => spells;
    public event Action<ActiveSpell> OnSpellAdded;
    public event Action<ActiveSpell> OnSpellRemoved;
    public event Action<Weapon, Vector3> OnTryExecuteAttack;
    public event Action<Weapon, Vector3> OnExecuteAttack;
    
    public event Action<Controller, InteractionContext> OnHit;
    public event Action<Buff> OnBuffStarted;
    public event Action<Buff> OnBuffFinished;
    public event Action<Buff> OnBuffStackChanged;
    public Dictionary<Buff, Sequence>.KeyCollection ActiveBuffs => buffs.Keys;
    private readonly Dictionary<Buff, Sequence> buffs = new();
    private readonly HashSet<ControllerSpell> enabledSpells = new();
    private readonly List<ControllerSpell> spellBuffer = new();

    public Action<ActionInstance> OnActionInstancePerformed;
    public Action<float, ActionInstance> OnPreparingActionInstance;
    public Action<float, ActionInstance> OnExecutingActionInstance;
    public Action<ActionInstance> OnCompleteActionInstance;
    public Action<ActionInstance> OnCancelActionInstance;
    public Action<State> OnStateChanged;
    public Action<Controller> OnTargetChanged;
    public Action<Controller> OnControllerDied;
    public Action<bool> OnGroundedChanged;

    [FormerlySerializedAs("levelProgression")]
    [SerializeField] private StatProfile statProfile;

    private State state;
    private Controller target;

    [Header("Debug")]
    [SerializeField] private string currentStateName;

    public State State
    {
        get
        {
            return state;
        }
        set
        {
            if (state == value)
            {
                return;
            }

            if (state != null && state.OnExitState != null)
            {
                state.OnExitState();
            }

            state = value;
            currentStateName = !string.IsNullOrEmpty(state.Name) ? state.Name : state.Type.ToString();

            state.OnEnterState?.Invoke();

            OnStateChanged?.Invoke(state);
        }
    }
    public Controller Target
    {
        get
        {
            return target;
        }
        set
        {
            target = value;

            OnTargetChanged?.Invoke(target);
        }
    }

    public Collider col;
    public Rigidbody rb;
    [SerializeField] protected CombatHandler weaponHandler;

    public Entity entity;
    protected virtual float BaseMovementSpeed => 2.5f;
    public List<ActionInstance> ActionInstances { get; set; }
    public ActionInstance CurrentActionInstance { get; private set; }
    public Sequence ActionSequence;
    
    protected virtual void Awake()
    {
        weaponHandler = GetComponent<CombatHandler>();
        ActionInstances = new List<ActionInstance>();

        if (entity == null)
        {
            if (statProfile == null)
                throw new InvalidOperationException(
                    $"{name} requires a StatProfile asset. Assign Stat Profile on its controller component.");

            entity = new Entity(controllerStats: statProfile);
        }
        SetActions();

    }

    public virtual void Start()
    {
        col = GetComponent<Collider>();
        rb = GetComponent<Rigidbody>();

        SetOnEnterState();
        SetOnExitState();
        SetOnUpdateState();
        SetOnFixedUpdateState();
    }

    public abstract void SetOnEnterState();

    public abstract void SetOnExitState();

    public abstract void SetOnUpdateState();

    public abstract void SetOnFixedUpdateState();

    public abstract void SetActions();

    public void Shoot(Vector3 aimPoint)
    {
        if (weaponHandler != null && weaponHandler.TryExecuteAttack(this, aimPoint))
        {
            OnTryExecuteAttack?.Invoke(weaponHandler.EquippedWeapon, aimPoint);
        }
    }

    public void AttackController(Controller target)
    {
        Interact(target, new InteractionContext
        {
            Type = InteractionType.Attack,
            FinalValuePercentage = 1f
        });
    }

    public void AttackController(Controller target, InteractionContext context)
    {
        if (context == null) return;
        context.Type = InteractionType.Attack;
        Interact(target, context);
    }

    private void Interact(Controller other, InteractionContext ctx)
    {
        if (!EntityManager.Instance.TryProcessInteraction(this, other, ctx, out InteractionContext result))
        {
            return;
        }

        if (result.Type == InteractionType.Attack && result.ApplyOnHitEffects)
        {
            if (ctx.WeaponSpell != null)
                ctx.WeaponSpell.TryApply(this, other);
            OnHit?.Invoke(other, result);
        }
    }

    public int AddBuff(BuffDefinition definition)
    {
        return AddBuff(definition, false)?.StackCount ?? 0;
    }

    // Independent stacks own their own timers and share one badge.
    internal Buff AddBuff(BuffDefinition definition, bool independentExpiry)
    {
        if (definition == null || !isActiveAndEnabled || entity == null ||
            entity.CurrentHealth <= 0f) return null;
        foreach (Buff activeBuff in buffs.Keys)
        {
            if (activeBuff.Definition != definition) continue;
            if (!definition.IsStackable) return activeBuff;
            activeBuff.AddStack();
            if (!independentExpiry) StartCoroutine(ResetBuffExpiry(activeBuff).ExecuteActions());
            OnBuffStackChanged?.Invoke(activeBuff);
            return activeBuff;
        }

        Buff buff = new Buff(definition);
        Sequence expiry = independentExpiry ? null : ResetBuffExpiry(buff);
        if (independentExpiry) buffs.Add(buff, null);
        entity.AddStatModifier(buff);
        OnBuffStarted?.Invoke(buff);

        // A start listener can remove or replace this activation.
        if (expiry != null && buffs.TryGetValue(buff, out Sequence current) && current == expiry)
            StartCoroutine(expiry.ExecuteActions());

        return buff;
    }

    internal bool HasBuff(Buff buff) => buffs.ContainsKey(buff);

    internal void ExpireStack(Buff buff)
    {
        if (!buffs.ContainsKey(buff)) return;
        if (buff.StackCount == 1)
            RemoveBuff(buff);
        else
        {
            buff.RemoveStack();
            OnBuffStackChanged?.Invoke(buff);
        }
    }

    private Sequence ResetBuffExpiry(Buff buff)
    {
        if (buffs.TryGetValue(buff, out Sequence previous)) previous?.Cancel();
        Sequence expiry = new Sequence()
            .AppendInterval(buff.Duration)
            .AppendCallback(() => RemoveBuff(buff));
        buffs[buff] = expiry;
        return expiry;
    }

    public void RemoveBuff(Buff buff)
    {
        if (ReferenceEquals(buff, null) || !buffs.Remove(buff, out Sequence expiry)) return;

        expiry?.Cancel();
        entity.RemoveStatModifier(buff);
        OnBuffFinished?.Invoke(buff);
    }

    public void ClearBuffs()
    {
        if (buffs.Count == 0) return;

        foreach (var activation in new List<KeyValuePair<Buff, Sequence>>(buffs))
        {
            if (buffs.TryGetValue(activation.Key, out Sequence current) && current == activation.Value)
                RemoveBuff(activation.Key);
        }
    }

    public virtual void OnDied()
    {
        ClearBuffs();
        OnControllerDied?.Invoke(this);

        CancelAction();
    }

    protected void PerformAction(ActionInstance action)
    {
        CancelAction();
        CurrentActionInstance = action;
        Sequence actionSequence = new();
        ActionSequence = actionSequence;
        OnActionInstancePerformed?.Invoke(action);
        State = action.preparing;
        action.Preparing();
        OnPreparingActionInstance?.Invoke(action.actionStats.preparingTime, action);

        actionSequence.AppendInterval(action.actionStats.preparingTime).AppendCallback(() =>
        {
            State = action.executing;
            action.Executing();
            OnExecutingActionInstance?.Invoke(action.actionStats.executingTime, action);
        });
        actionSequence.AppendInterval(action.actionStats.executingTime).AppendCallback(CompleteAction);
        StartCoroutine(actionSequence.ExecuteActions());
    } 

    public void CompleteAction()
    {
        if (CurrentActionInstance == null) return;
        ActionInstance action = CurrentActionInstance;
        CurrentActionInstance = null;
        ActionSequence?.Cancel();
        ActionSequence = null;
        action.Complete();
        OnCompleteActionInstance?.Invoke(action);
    }

    public void CancelAction()
    {
        if (CurrentActionInstance == null) return;

        ActionInstance action = CurrentActionInstance;
        CurrentActionInstance = null;
        ActionSequence?.Cancel();
        ActionSequence = null;
        gameObject.CancelInterpolations();
        action.Cancel();
        OnCancelActionInstance?.Invoke(action);
    }

    public void AddActiveSpell(ActiveSpell spell) => AddSpell(spell);

    public void AddSpell(ControllerSpell spell)
    {
        if (!spell || spells.Contains(spell)) return;

        spells.Add(spell);
        if (isActiveAndEnabled)
            EnableSpell(spell);
    }

    public void RemoveSpell(ControllerSpell spell)
    {
        if (!spell || !spells.Remove(spell)) return;

        DisableSpell(spell);
    }

    public void SetSpells(IEnumerable<ControllerSpell> nextSpells)
    {
        spellBuffer.Clear();
        if (nextSpells != null)
        {
            foreach (ControllerSpell spell in nextSpells)
            {
                if (spell && !spellBuffer.Contains(spell))
                    spellBuffer.Add(spell);
            }
        }

        for (int i = spells.Count - 1; i >= 0; i--)
        {
            ControllerSpell existing = spells[i];
            if (!spellBuffer.Contains(existing))
            {
                DisableSpell(existing);
                spells.RemoveAt(i);
            }
        }

        for (int i = 0; i < spellBuffer.Count; i++)
        {
            ControllerSpell next = spellBuffer[i];
            if (!spells.Contains(next))
            {
                spells.Add(next);
                if (isActiveAndEnabled)
                    EnableSpell(next);
            }
        }

        spellBuffer.Clear();
    }

    private void EnableSpell(ControllerSpell spell)
    {
        if (!spell || !enabledSpells.Add(spell)) return;

        spell.Enable(this);
        if (spell is ActiveSpell active)
            OnSpellAdded?.Invoke(active);
    }

    private void DisableSpell(ControllerSpell spell)
    {
        if (!spell || !enabledSpells.Remove(spell)) return;

        spell.Disable(this);
        if (spell is ActiveSpell active)
            OnSpellRemoved?.Invoke(active);
    }

    protected virtual void OnEnable()
    {
        for (int i = 0; i < spells.Count; i++)
            EnableSpell(spells[i]);

        if (weaponHandler != null) weaponHandler.OnAttackConfirmed += AttackController;
        if (entity != null)
        {
            entity.OnEntityDied += OnDied;
        }
    }

    protected virtual void OnDisable()
    {
        for (int i = spells.Count - 1; i >= 0; i--)
            DisableSpell(spells[i]);

        enabledSpells.Clear();

        ClearBuffs();
        if (weaponHandler != null) weaponHandler.OnAttackConfirmed -= AttackController;
        CancelAction();
        if (entity != null)
        {
            entity.OnEntityDied -= OnDied;
        }
    }
}
