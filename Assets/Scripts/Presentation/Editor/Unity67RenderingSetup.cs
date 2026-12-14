using System;
using System.Collections.Generic;
using System.IO;
using Unity.ProjectAuditor.Editor;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Unity67RenderingSetup
{
    private const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";
    private const string DefaultVolumeProfilePath = "Assets/Settings/DefaultVolumeProfile.asset";
    private const string SampleSceneProfilePath = "Assets/Settings/SampleSceneProfile.asset";
    private const string WoodlandProfilePath = "Assets/Maps/NatureSquareArena/Palette/Woodland Grade.asset";
    private const string GraphicsStateCollectionPath = "Assets/Settings/SpellGraphicsStates.graphicsstate";
    private const string ProjectAuditorReportPath = "Logs/ProjectAuditorReport.json";

    [MenuItem("Tools/Rendering/Apply Unity 6.7 Rendering Features")]
    public static void ApplyAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Exit Play Mode before applying Unity 6.7 rendering setup.");
        }

        ConfigureSurfaceCachePrerequisites();
        ConfigureShadowBiasSettings();
        ConfigurePcRendererFeatures();
        ConfigureVolumeProfile(DefaultVolumeProfilePath, false, 1.28f, 0.18f, false);
        ConfigureVolumeProfile(SampleSceneProfilePath, true, 1.32f, 0.175f, true);
        ConfigureVolumeProfile(WoodlandProfilePath, true, 1.32f, 0.175f, true);
        ConfigureGraphicsStateCollection();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Unity67Setup] Applied Surface Cache GI (High), SSR, Compute GTAO, calibrated AgX + Bloom, SlopeScale shadows, and Async GraphicsStateCollection warmup.");
    }

    [MenuItem("Tools/Rendering/Run Project Auditor")]
    public static void RunProjectAuditor()
    {
        string logDirectory = Path.GetDirectoryName(ProjectAuditorReportPath);
        if (!string.IsNullOrEmpty(logDirectory))
        {
            Directory.CreateDirectory(logDirectory);
        }

        ProjectAuditor auditor = new ProjectAuditor();
        AnalysisParams analysisParams = new AnalysisParams(false);
        Report report = auditor.Audit(analysisParams);
        report.Save(ProjectAuditorReportPath);

        IReadOnlyCollection<ReportItem> items = report.GetAllIssues();
        int totalIssues = 0;
        int coreClrIssues = 0;
        int cpuIssues = 0;
        int memoryIssues = 0;
        int gpuIssues = 0;
        Dictionary<string, int> descriptorCounts = new Dictionary<string, int>();
        List<string> coreClrDetails = new List<string>();

        foreach (ReportItem item in items)
        {
            if (item == null || !item.IsIssue())
            {
                continue;
            }

            totalIssues++;

            if (item.HasAnyAreas(Areas.MigrationToCoreCLR))
            {
                coreClrIssues++;
                if (coreClrDetails.Count < 25)
                {
                    coreClrDetails.Add($"{item.Id} | {item.RelativePath}:{item.Line} | {item.Description}");
                }
            }

            if (item.HasAnyAreas(Areas.CPU))
            {
                cpuIssues++;
            }

            if (item.HasAnyAreas(Areas.Memory))
            {
                memoryIssues++;
            }

            if (item.HasAnyAreas(Areas.GPU))
            {
                gpuIssues++;
            }

            string key = $"{item.Category}:{item.Id}";
            if (descriptorCounts.TryGetValue(key, out int count))
            {
                descriptorCounts[key] = count + 1;
            }
            else
            {
                descriptorCounts[key] = 1;
            }
        }

        Debug.Log(
            $"[ProjectAuditor] Report saved to {ProjectAuditorReportPath}. " +
            $"Total={totalIssues}, CoreCLR={coreClrIssues}, CPU={cpuIssues}, Memory={memoryIssues}, GPU={gpuIssues}"
        );

        foreach (KeyValuePair<string, int> entry in descriptorCounts)
        {
            Debug.Log($"[ProjectAuditor] Summary {entry.Key}: {entry.Value}");
        }

        foreach (string detail in coreClrDetails)
        {
            Debug.Log($"[ProjectAuditor] CoreCLR: {detail}");
        }
    }

    private static void ConfigureSurfaceCachePrerequisites()
    {
        BuildTarget activeTarget = EditorUserBuildSettings.activeBuildTarget;
        PlayerSettings.SetStaticBatchingForPlatform(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetStaticBatchingForPlatform(activeTarget, false);
        EditorGraphicsSettings.defaultMeshBufferTarget = DefaultMeshBufferTarget.Raw;

        Debug.Log(
            $"[Unity67Setup] StaticBatching disabled for StandaloneWindows64/{activeTarget}; " +
            $"DefaultMeshBufferTarget set to {EditorGraphicsSettings.defaultMeshBufferTarget}."
        );
    }

    private static void ConfigureShadowBiasSettings()
    {
        if (!GraphicsSettings.TryGetRenderPipelineSettings(out URPShadowBiasSettings shadowBiasSettings))
        {
            return;
        }

        shadowBiasSettings.depthBiasMode = ShadowDepthBiasMode.SlopeScale;
        if (GraphicsSettings.TryGetCurrentRenderPipelineGlobalSettings(out RenderPipelineGlobalSettings globalSettings))
        {
            EditorUtility.SetDirty(globalSettings);
        }

        Debug.Log("[Unity67Setup] Configured URPShadowBiasSettings.depthBiasMode = SlopeScale.");
    }

    private static void ConfigurePcRendererFeatures()
    {
        UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
        if (rendererData == null)
        {
            throw new InvalidOperationException($"Missing renderer data at {PcRendererPath}.");
        }

        EnsureRendererFeature<SurfaceCacheGIRendererFeature>(rendererData, null);
        EnsureRendererFeature<ScreenSpaceReflectionRendererFeature>(
            rendererData,
            ssr => ssr.afterOpaque = false
        );

        EditorUtility.SetDirty(rendererData);
        rendererData.SetDirty();
    }

    private static void EnsureRendererFeature<T>(UniversalRendererData rendererData, Action<T> configure)
        where T : ScriptableRendererFeature
    {
        foreach (ScriptableRendererFeature existing in rendererData.rendererFeatures)
        {
            if (existing is T existingFeature)
            {
                existingFeature.SetActive(true);
                configure?.Invoke(existingFeature);
                EditorUtility.SetDirty(existingFeature);
                Debug.Log($"[Unity67Setup] {typeof(T).Name} already present on PC_Renderer; ensured active.");
                return;
            }
        }

        T feature = ScriptableObject.CreateInstance<T>();
        feature.name = typeof(T).Name;
        feature.hideFlags |= HideFlags.HideInHierarchy;
        configure?.Invoke(feature);
        AssetDatabase.AddObjectToAsset(feature, rendererData);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);

        SerializedObject serializedRenderer = new SerializedObject(rendererData);
        serializedRenderer.Update();

        SerializedProperty featuresProp = serializedRenderer.FindProperty("m_RendererFeatures");
        SerializedProperty mapProp = serializedRenderer.FindProperty("m_RendererFeatureMap");

        int newIndex = featuresProp.arraySize;
        featuresProp.arraySize++;
        featuresProp.GetArrayElementAtIndex(newIndex).objectReferenceValue = feature;

        mapProp.arraySize++;
        mapProp.GetArrayElementAtIndex(newIndex).longValue = localId;

        serializedRenderer.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(feature);

        Debug.Log($"[Unity67Setup] Added {typeof(T).Name} (localId={localId}) to {PcRendererPath}.");
    }

    private static void ConfigureVolumeProfile(
        string profilePath,
        bool enableHighVisualFeatures,
        float agxContrast,
        float agxMidGrey,
        bool tuneBloom
    )
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (profile == null)
        {
            Debug.LogWarning($"[Unity67Setup] Skipped missing VolumeProfile at {profilePath}.");
            return;
        }

        ConfigureTonemapping(profile, agxContrast, agxMidGrey);
        ConfigureGtaoIfPresent(profile);

        if (tuneBloom)
        {
            ConfigureBloom(profile);
        }

        if (enableHighVisualFeatures)
        {
            ConfigureSurfaceCacheVolume(profile);
            ConfigureScreenSpaceReflectionVolume(profile);
        }

        EditorUtility.SetDirty(profile);
        Debug.Log($"[Unity67Setup] Updated VolumeProfile {profilePath}.");
    }

    private static void ConfigureTonemapping(VolumeProfile profile, float agxContrast, float agxMidGrey)
    {
        Tonemapping tonemapping = GetOrAddVolumeComponent<Tonemapping>(profile);
        tonemapping.active = true;
        tonemapping.mode.Override(TonemappingMode.AgX);
        tonemapping.agxContrast.Override(agxContrast);
        tonemapping.agxMidGrey.Override(agxMidGrey);
        EditorUtility.SetDirty(tonemapping);
    }

    private static void ConfigureBloom(VolumeProfile profile)
    {
        Bloom bloom = GetOrAddVolumeComponent<Bloom>(profile);
        bloom.active = true;
        bloom.threshold.Override(0.9f);
        bloom.intensity.Override(0.55f);
        bloom.scatter.Override(0.68f);
        bloom.highQualityFiltering.Override(true);
        bloom.filter.Override(BloomFilterMode.Gaussian);
        EditorUtility.SetDirty(bloom);
    }

    private static void ConfigureGtaoIfPresent(VolumeProfile profile)
    {
        if (!profile.TryGet(out ScreenSpaceAmbientOcclusionVolumeOverride ssao))
        {
            return;
        }

        ssao.active = true;
        SerializedObject serializedSsao = new SerializedObject(ssao);
        serializedSsao.Update();

        SetVolumeParamEnum(serializedSsao, "m_Mode", (int)ScreenSpaceAmbientOcclusionMode.GTAO);
        SetVolumeParamEnum(serializedSsao, "m_Quality", (int)ScreenSpaceAmbientOcclusionQuality.Custom);
        SetVolumeParamFloat(serializedSsao, "m_Intensity", 0.85f);
        SetVolumeParamFloat(serializedSsao, "m_Radius", 0.6f);
        SetVolumeParamFloat(serializedSsao, "m_DirectLightingStrength", 0.22f);
        SetVolumeParamBool(serializedSsao, "m_Downsample", false);
        SetVolumeParamBool(serializedSsao, "m_UseComputeShader", true);
        SetVolumeParamEnum(serializedSsao, "m_SpatialFilter", (int)ScreenSpaceAmbientOcclusionSpatialFilter.Bilateral);
        SetVolumeParamEnum(serializedSsao, "m_DepthSampling", (int)ScreenSpaceAmbientOcclusionDepthSampling.DepthPyramid);
        SetVolumeParamBool(serializedSsao, "m_TemporalFilter", true);
        SetVolumeParamFloat(serializedSsao, "m_GhostingMitigation", 0.6f);
        SetVolumeParamFloat(serializedSsao, "m_HistoryLength", 0.85f);
        SetVolumeParamInt(serializedSsao, "m_DirectionCount", 3);
        SetVolumeParamInt(serializedSsao, "m_StepCount", 5);

        serializedSsao.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ssao);
    }

    private static void ConfigureSurfaceCacheVolume(VolumeProfile profile)
    {
        SurfaceCacheGIVolumeOverride surfaceCache = GetOrAddVolumeComponent<SurfaceCacheGIVolumeOverride>(profile);
        surfaceCache.active = true;
        surfaceCache.ApplyPreset(SurfaceCacheGIVolumeOverride.PresetQuality.High);
        surfaceCache.enabled.Override(true);
        surfaceCache.intensity.Override(1.0f);
        surfaceCache.volumeSize.Override(80.0f);
        surfaceCache.patchFilteringPostTemporalEnabled.Override(true);
        surfaceCache.volumePatchWarpingEnabled.Override(true);
        EditorUtility.SetDirty(surfaceCache);
    }

    private static void ConfigureScreenSpaceReflectionVolume(VolumeProfile profile)
    {
        ScreenSpaceReflectionVolumeSettings ssr = GetOrAddVolumeComponent<ScreenSpaceReflectionVolumeSettings>(profile);
        ssr.active = true;
        ssr.mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly);
        ssr.reflectionStrength.Override(0.65f);
        ssr.resolution.Override(ScreenSpaceReflectionVolumeSettings.Resolution.Half);
        ssr.upscalingMethod.Override(ScreenSpaceReflectionVolumeSettings.UpscalingMethod.Bilateral);
        ssr.marchingMethod.Override(ScreenSpaceReflectionVolumeSettings.MarchingMethod.Hierarchical);
        ssr.hitRefinementSteps.Override(5);
        ssr.finalThicknessMultiplier.Override(0.16f);
        ssr.maxRayLength.Override(30f);
        ssr.maxRaySteps.Override(64);
        ssr.objectThickness.Override(0.02f);
        ssr.roughnessFilter.Override(ScreenSpaceReflectionVolumeSettings.RoughReflectionsQuality.GaussianBlur);
        ssr.minimumSmoothness.Override(0.2f);
        ssr.smoothnessFadeStart.Override(0.35f);
        ssr.screenEdgeFadeDistance.Override(0.25f);
        ssr.temporalFiltering.Override(true);
        ssr.baseBlendFactor.Override(0.88f);
        EditorUtility.SetDirty(ssr);
    }

    private static T GetOrAddVolumeComponent<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet(out T component))
        {
            return component;
        }

        component = profile.Add<T>();
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }

    private static void SetVolumeParamEnum(SerializedObject serializedObject, string propertyName, int enumValue)
    {
        SerializedProperty prop = serializedObject.FindProperty(propertyName);
        if (prop == null) return;

        prop.FindPropertyRelative("m_OverrideState").boolValue = true;
        prop.FindPropertyRelative("m_Value").enumValueIndex = enumValue;
    }

    private static void SetVolumeParamFloat(SerializedObject serializedObject, string propertyName, float value)
    {
        SerializedProperty prop = serializedObject.FindProperty(propertyName);
        if (prop == null) return;

        prop.FindPropertyRelative("m_OverrideState").boolValue = true;
        prop.FindPropertyRelative("m_Value").floatValue = value;
    }

    private static void SetVolumeParamInt(SerializedObject serializedObject, string propertyName, int value)
    {
        SerializedProperty prop = serializedObject.FindProperty(propertyName);
        if (prop == null) return;

        prop.FindPropertyRelative("m_OverrideState").boolValue = true;
        prop.FindPropertyRelative("m_Value").intValue = value;
    }

    private static void SetVolumeParamBool(SerializedObject serializedObject, string propertyName, bool value)
    {
        SerializedProperty prop = serializedObject.FindProperty(propertyName);
        if (prop == null) return;

        prop.FindPropertyRelative("m_OverrideState").boolValue = true;
        prop.FindPropertyRelative("m_Value").boolValue = value;
    }

    private static void ConfigureGraphicsStateCollection()
    {
        GraphicsStateCollection collection = AssetDatabase.LoadAssetAtPath<GraphicsStateCollection>(GraphicsStateCollectionPath);
        if (collection == null)
        {
            collection = new GraphicsStateCollection();
        }

        string[] searchFolders =
        {
            "Assets/Materials",
            "Assets/Maps",
            "Assets/Prefab",
            "Assets/Shaders",
            "Assets/Settings"
        };

        List<string> existingFolders = new List<string>();
        foreach (string folder in searchFolders)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                existingFolders.Add(folder);
            }
        }

        string[] materialGuids = AssetDatabase.FindAssets("t:Material", existingFolders.ToArray());
        int seededMaterials = 0;

        foreach (string guid in materialGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null || material.shader == null)
            {
                continue;
            }

            collection.AddVariants(material, 0);
            seededMaterials++;
        }

        collection.SaveToFile(GraphicsStateCollectionPath);
        AssetDatabase.ImportAsset(GraphicsStateCollectionPath, ImportAssetOptions.ForceSynchronousImport);

        GraphicsStateCollection importedCollection = AssetDatabase.LoadAssetAtPath<GraphicsStateCollection>(GraphicsStateCollectionPath);
        UnityEngine.Object graphicsSettings = GraphicsSettings.GetGraphicsSettings();
        SerializedObject serializedGraphics = new SerializedObject(graphicsSettings);
        serializedGraphics.Update();

        SerializedProperty collectionProp = serializedGraphics.FindProperty("m_GraphicsStateCollection");
        SerializedProperty startupActionProp = serializedGraphics.FindProperty("m_CollectionStartupAction");
        SerializedProperty warmupAsyncProp = serializedGraphics.FindProperty("m_WarmupAsync");
        SerializedProperty cacheMissProp = serializedGraphics.FindProperty("m_EnableCacheMissTracing");

        if (startupActionProp != null)
        {
            if (startupActionProp.propertyType == SerializedPropertyType.Enum)
            {
                Debug.Log($"[Unity67Setup] m_CollectionStartupAction enum options: {string.Join(", ", startupActionProp.enumDisplayNames)}");

                for (int i = 0; i < startupActionProp.enumNames.Length; i++)
                {
                    string enumName = startupActionProp.enumNames[i];
                    if (enumName.IndexOf("Warm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        enumName.IndexOf("Prewarm", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        startupActionProp.enumValueIndex = i;
                        break;
                    }
                }
            }
            else
            {
                Debug.Log($"[Unity67Setup] m_CollectionStartupAction propertyType={startupActionProp.propertyType}, intValue={startupActionProp.intValue}");
            }
        }

        if (collectionProp != null)
        {
            collectionProp.objectReferenceValue = importedCollection;
        }

        if (warmupAsyncProp != null)
        {
            warmupAsyncProp.boolValue = true;
        }

        if (cacheMissProp != null)
        {
            cacheMissProp.boolValue = true;
        }

        serializedGraphics.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(graphicsSettings);

        Debug.Log(
            $"[Unity67Setup] GraphicsStateCollection at {GraphicsStateCollectionPath}: " +
            $"imported={(importedCollection != null)}, seededMaterials={seededMaterials}, " +
            $"variants={(importedCollection != null ? importedCollection.variantCount : collection.variantCount)}, " +
            $"graphicsStates={(importedCollection != null ? importedCollection.totalGraphicsStateCount : collection.totalGraphicsStateCount)}."
        );
    }
}
