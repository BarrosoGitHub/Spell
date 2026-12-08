using System;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(IceEffect)), CanEditMultipleObjects]
public sealed class IceEffectEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("overrideMaterialProperties"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("effectData"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("areaCenter"));
        bool appearanceChanged = EditorGUI.EndChangeCheck();
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("iceMaterial"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("targetRenderers"), true);
        bool renderersChanged = EditorGUI.EndChangeCheck();
        serializedObject.ApplyModifiedProperties();

        if (renderersChanged) Apply(effect => effect.RebuildRenderers());
        if (appearanceChanged) Apply(effect => effect.RefreshAppearance());

        using (new EditorGUI.DisabledScope(!((IceEffect)target).isActiveAndEnabled))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Freeze")) Apply(effect => effect.Freeze());
                if (GUILayout.Button("Thaw")) Apply(effect => effect.Thaw());
                if (GUILayout.Button("Clear")) Apply(effect => effect.ClearIce());
            }
            if (GUILayout.Button("Play Ice Pulse")) Apply(effect => effect.Play());
        }
        EditorGUILayout.HelpBox(
            "Area Center limits ice to a sphere, for example around a hand bone. Leave it empty for the whole model. " +
            "Edit Mode previews are instant and temporary; fades and pulse timing run in Play Mode. This is a visual effect only.",
            MessageType.Info
        );
    }

    private void Apply(Action<IceEffect> action)
    {
        foreach (UnityEngine.Object item in targets)
            if (item) action((IceEffect)item);
        EditorApplication.QueuePlayerLoopUpdate();
        SceneView.RepaintAll();
    }
}
