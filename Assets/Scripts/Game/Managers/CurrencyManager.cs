using UnityEngine;

public sealed class CurrencyManager : MonoBehaviour
{
    [SerializeField] private EssenceCurrency essence = new EssenceCurrency();
    [SerializeField] private AetherCurrency aether = new AetherCurrency();

    public EssenceCurrency Essence => essence;
    public AetherCurrency Aether => aether;
}
