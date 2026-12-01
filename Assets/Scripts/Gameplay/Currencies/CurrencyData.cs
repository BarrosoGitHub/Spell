using System;

[Serializable]
public sealed class CurrencyData
{
    public EssenceCurrency Essence = new EssenceCurrency();
    public AetherCurrency Aether = new AetherCurrency();
}
