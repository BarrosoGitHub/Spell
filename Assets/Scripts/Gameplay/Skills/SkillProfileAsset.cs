using UnityEngine;
#if UNITY_EDITOR
using System;
using System.Net.Http;
#endif

[System.Serializable]
public sealed class SkillProfileData
{
    public string id;
    [Tooltip("Fraction of attack damage: 0.1 means 10%.")]
    [Min(0f)] public float baseDamageMultiplier;
    [Tooltip("Added multiplier per level above level 1: 0.02 adds two percentage points.")]
    [Min(0f)] public float damageGainPerLevel;
    [Min(1)] public int maxLevel = 1;
}

[CreateAssetMenu(fileName = "SkillProfile", menuName = "Skills/Profile")]
public sealed class SkillProfileAsset : ScriptableObject
{
    [SerializeField] private SkillProfileData data = new SkillProfileData();
    public SkillProfileData Data => data;

#if UNITY_EDITOR
    [SerializeField, Tooltip("UGS environment ID to publish this profile to.")]
    private string cloudEnvironmentId;
    private bool isUploading;

    [ContextMenu("Add Skill Profile to Cloud")]
    private async void AddSkillProfileToCloud()
    {
        if (isUploading) return;
        isUploading = true;
        try
        {
            if (data == null || data.maxLevel < 1 ||
                !IsValidMultiplier(data.baseDamageMultiplier) || !IsValidMultiplier(data.damageGainPerLevel))
                throw new InvalidOperationException("Set valid non-negative profile values and a maximum level of at least one.");

            string profileId = data.id;
            string environmentId = cloudEnvironmentId;
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            await SkillProfileCloudPublisher.UploadAsync(profileId, JsonUtility.ToJson(data),
                UnityEditor.CloudProjectSettings.projectId, environmentId, client);
            Debug.Log($"Uploaded skill profile '{profileId}' to skillProfiles in environment '{environmentId}'.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            isUploading = false;
        }
    }

    private static bool IsValidMultiplier(float value) => value >= 0f && !float.IsInfinity(value);
#endif
}
