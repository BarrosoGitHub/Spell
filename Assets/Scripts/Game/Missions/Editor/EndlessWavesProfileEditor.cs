using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EndlessWavesProfile))]
public sealed class EndlessWavesProfileEditor : Editor
{
    private int previewWave = 1;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var profile = (EndlessWavesProfile)target;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Wave preview", EditorStyles.boldLabel);
        previewWave = Mathf.Max(1, EditorGUILayout.IntField("Wave number", previewWave));

        if (!profile.TryValidate(out string error))
        {
            EditorGUILayout.HelpBox(error, MessageType.Error);
            return;
        }

        var generator = new WaveGenerator(profile);
        if (!generator.TryGenerate(previewWave))
        {
            EditorGUILayout.HelpBox($"This wave must spawn between 1 and {profile.MaxLivingEnemies} enemies. Check the schedules and spawn curves.", MessageType.Error);
            return;
        }

        EditorGUILayout.LabelField("Enemies to spawn", generator.Count.ToString());
        EditorGUILayout.LabelField("Room for survivors", (profile.MaxLivingEnemies - generator.Count).ToString());
        foreach (WaveGroup group in generator.Groups)
        {
            if (group.SpawnCount == 0) continue;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField($"{group.Type}  × {group.SpawnCount}", $"Level {group.Level}");
                EditorGUILayout.LabelField("Followers", group.EngagementLimit.ToString());
                EditorGUILayout.LabelField("Attack cycle", $"{group.SimultaneousAttackers} every {group.AttackInterval:0.##} s");
            }
        }
    }
}
