using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unity.Services.CloudCode;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models.Data.Player;

public readonly struct EquippedSaveResult
{
    public bool Validated { get; }
    public string Code { get; }
    public EquippedData Equipped { get; }

    public EquippedSaveResult(bool validated, string code, EquippedData equipped)
    {
        Validated = validated;
        Code = code ?? string.Empty;
        Equipped = equipped;
    }
}

public sealed class CloudSaveEquippedStorage : PlayerDataStorage<EquippedData>
{
    private const string DataKey = "equipped";
    private const string SetEndpoint = "SetEquipped";

    public override async Task<EquippedData> LoadAsync()
    {
        string playerId = GetAuthenticatedPlayerId();
        var items = await CloudSaveService.Instance.Data.Player.LoadAsync(
            new HashSet<string> { DataKey },
            new LoadOptions(new ProtectedReadAccessClassOptions())
        );
        if (playerId != GetAuthenticatedPlayerId())
            throw new InvalidOperationException("The signed-in player changed while loading equipped items.");
        if (!items.TryGetValue(DataKey, out var item))
            return null;

        return ReadEquipped(item.Value.GetAs<JObject>());
    }

    public async Task<EquippedSaveResult> SaveAsync(EquippedData equipped)
    {
        if (equipped == null)
            throw new ArgumentNullException(nameof(equipped));

        string playerId = GetAuthenticatedPlayerId();
        var payload = new Dictionary<string, object>
        {
            {
                "equipped",
                new Dictionary<string, object>
                {
                    { "weapon", equipped.Weapon },
                    { "stance", equipped.Stance },
                    { "skills", new List<string>(equipped.Skills) }
                }
            }
        };

        JToken rawResponse = await CloudCodeService.Instance.CallEndpointAsync<JToken>(SetEndpoint, payload);
        if (playerId != GetAuthenticatedPlayerId())
            throw new InvalidOperationException("The signed-in player changed while saving equipped items.");
        JObject response = rawResponse as JObject;
        if (response == null || response["Validated"] is not JToken validatedToken ||
            validatedToken.Type != JTokenType.Boolean)
            throw new InvalidOperationException("SetEquipped returned an invalid response.");

        bool validated = (bool)validatedToken;
        string code = response["Code"]?.Type == JTokenType.String ? (string)response["Code"] : string.Empty;
        JObject equippedObject = response["Equipped"] as JObject;
        if (validated && equippedObject == null)
            throw new InvalidOperationException("SetEquipped must return the confirmed Equipped object.");

        EquippedData confirmed = equippedObject != null ? ReadEquipped(equippedObject) : null;
        return new EquippedSaveResult(validated, code, confirmed);
    }

    private static EquippedData ReadEquipped(JObject equipped)
    {
        if (equipped == null)
            throw new InvalidOperationException("Expected a JSON object at equipped.");

        return new EquippedData(
            ReadOptionalId(equipped, "weapon"),
            ReadOptionalId(equipped, "stance"),
            ReadSkills(equipped)
        );
    }

    private static string ReadOptionalId(JObject equipped, string field)
    {
        if (!equipped.TryGetValue(field, out JToken token))
            throw new InvalidOperationException($"Expected a string or null at equipped.{field}.");

        if (token.Type == JTokenType.Null)
            return null;

        if (token.Type == JTokenType.String)
            return (string)token;

        throw new InvalidOperationException($"Expected a string or null at equipped.{field}.");
    }

    private static IEnumerable<string> ReadSkills(JObject equipped)
    {
        if (equipped?["skills"] is not JArray items)
            throw new InvalidOperationException("Expected an array at equipped.skills.");

        foreach (JToken item in items)
        {
            if (item.Type != JTokenType.String)
                throw new InvalidOperationException("Expected a string ID at equipped.skills.");

            yield return (string)item;
        }
    }
}
