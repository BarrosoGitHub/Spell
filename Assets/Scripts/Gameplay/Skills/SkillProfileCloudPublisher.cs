#if UNITY_EDITOR
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

internal static class SkillProfileCloudPublisher
{
    private const string AuthorizationVariable = "SPELL_UGS_AUTHORIZATION";

    // The caller owns the client. Credentials are read only at upload time and never saved in assets.
    internal static async Task UploadAsync(string profileId, string profileJson, string projectId,
        string environmentId, HttpClient client)
    {
        if (string.IsNullOrEmpty(profileId) || !Regex.IsMatch(profileId, @"\A[A-Za-z0-9_-]{1,255}\z"))
            throw new ArgumentException("Set a skill ID containing 1–255 letters, digits, underscores or hyphens.");
        if (!Guid.TryParse(projectId, out Guid project))
            throw new InvalidOperationException("Link this Unity project to UGS before uploading a skill profile.");
        if (!Guid.TryParse(environmentId, out Guid environment))
            throw new ArgumentException("Set Cloud Environment Id to the environment GUID from the Unity Dashboard.");

        string authorization = Environment.GetEnvironmentVariable(AuthorizationVariable);
        if (!AuthenticationHeaderValue.TryParse(authorization, out AuthenticationHeaderValue header) ||
            !string.Equals(header.Scheme, "Basic", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(header.Parameter))
            throw new InvalidOperationException($"Set {AuthorizationVariable} to the service account's full Basic authorization header before starting Unity. The account needs the Cloud Save Editor role.");

        JObject profile = JObject.Parse(profileJson);
        if ((string)profile["id"] != profileId)
            throw new ArgumentException("The uploaded profile ID must match its Cloud Save key.");
        string body = new JObject { ["key"] = profileId, ["value"] = profile }.ToString(Formatting.None);
        string url = $"https://services.api.unity.com/cloud-save/v1/data/projects/{project:D}/environments/{environment:D}/custom/skillProfiles/private/items";

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Authorization = header;
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await client.SendAsync(request);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Skill profile upload failed (HTTP {(int)response.StatusCode}). Check the environment ID, authorization header and Cloud Save Editor role.");
    }
}
#endif
