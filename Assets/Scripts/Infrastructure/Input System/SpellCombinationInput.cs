using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class SpellCombinationInput : MonoBehaviour
{
    private PlayerController player;
    private CombinationManager manager;
    private PlayerControls.PlayerActions? boundActions;

    public void Initialize(PlayerController owner, CombinationManager combinations)
    {
        if (isActiveAndEnabled)
            UnbindActions();

        player = owner;
        manager = combinations;
        if (isActiveAndEnabled)
            BindActions();
    }

    private void OnEnable() => BindActions();

    private void OnDisable() => UnbindActions();

    private void BindActions()
    {
        if (!player) return;

        var actions = player.InputActions;
        boundActions = actions;
        actions.SpellLeft.performed += Left;
        actions.SpellDown.performed += Down;
        actions.SpellRight.performed += Right;
        actions.SpellUp.performed += Up;
    }

    private void UnbindActions()
    {
        if (!boundActions.HasValue) return;

        var actions = boundActions.Value;
        boundActions = null;

        actions.SpellLeft.performed -= Left;
        actions.SpellDown.performed -= Down;
        actions.SpellRight.performed -= Right;
        actions.SpellUp.performed -= Up;
    }

    private void Left(InputAction.CallbackContext context) => manager.Submit(SpellDirection.Left);

    private void Down(InputAction.CallbackContext context) => manager.Submit(SpellDirection.Down);

    private void Right(InputAction.CallbackContext context) => manager.Submit(SpellDirection.Right);

    private void Up(InputAction.CallbackContext context) => manager.Submit(SpellDirection.Up);
}
