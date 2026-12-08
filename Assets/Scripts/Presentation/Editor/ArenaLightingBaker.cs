using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class ArenaLightingBaker
{
    private const string SkyboxMaterialPath = "Assets/Materials/ArenaSkybox.mat";
    private const string OuterGroundMaterialPath = "Assets/Materials/ArenaOuterGround.mat";

    [MenuItem("Tools/Arena/Apply Enhanced Lighting & Atmosphere")]
    public static void ApplyEnhancedLighting()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        ApplySceneAtmosphere(LightmapBakeType.Realtime);
        EnsureOuterForestFloor();
        EnsureReflectionProbe();
        EnsureCameraPostProcessing();
        QualitySettings.realtimeReflectionProbes = true;
        QualitySettings.softParticles = true;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"Enhanced lighting and atmosphere applied to {scene.name}.");
    }

    [MenuItem("Tools/Arena/Bake Lighting")]
    public static void Bake()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning) return;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.name != "Nature Square Arena") return;

        ApplySceneAtmosphere(LightmapBakeType.Mixed);
        EnsureOuterForestFloor();
        EnsureReflectionProbe();
        EnsureCameraPostProcessing();

        const string path = "Assets/Maps/NatureSquareArena/Arena Lighting.lighting";
        var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
        if (settings == null)
        {
            settings = new LightingSettings();
            AssetDatabase.CreateAsset(settings, path);
        }
        settings.name = "Arena Lighting";
        settings.bakedGI = true;
        settings.realtimeGI = false;
        settings.mixedBakeMode = MixedLightingMode.Shadowmask;
        settings.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
        settings.lightmapResolution = 12f;
        settings.lightmapMaxSize = 2048;
        settings.lightmapPadding = 4;
        settings.directSampleCount = 64;
        settings.indirectSampleCount = 256;
        settings.environmentSampleCount = 128;
        settings.maxBounces = 3;
        settings.ao = true;
        settings.aoMaxDistance = 1f;
        settings.aoExponentIndirect = 0.6f;
        Lightmapping.lightingSettings = settings;

        var models = new HashSet<string>();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (!root.name.StartsWith("Nature Square Arena -")) continue;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,
                    GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) | StaticEditorFlags.ContributeGI);
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                    models.Add(AssetDatabase.GetAssetPath(filter.sharedMesh));
                renderer.receiveGI = ReceiveGI.Lightmaps;
                renderer.scaleInLightmap = 1f;
            }
            foreach (var terrain in root.GetComponentsInChildren<Terrain>())
                GameObjectUtility.SetStaticEditorFlags(terrain.gameObject,
                    GameObjectUtility.GetStaticEditorFlags(terrain.gameObject) | StaticEditorFlags.ContributeGI);
        }
        foreach (string modelPath in models)
        {
            if (AssetImporter.GetAtPath(modelPath) is ModelImporter importer && !importer.generateSecondaryUV)
            {
                importer.generateSecondaryUV = true;
                importer.SaveAndReimport();
            }
        }
        var probeObject = GameObject.Find("Arena Light Probes");
        if (probeObject == null) probeObject = new GameObject("Arena Light Probes");
        var probes = probeObject.GetComponent<LightProbeGroup>();
        if (probes == null) probes = probeObject.AddComponent<LightProbeGroup>();
        var positions = new List<Vector3>();
        for (int x = -28; x <= 28; x += 7)
            for (int z = -28; z <= 28; z += 7)
                foreach (float height in new[] { 0.5f, 2f, 4f })
                    positions.Add(new Vector3(x, height, z));
        probes.probePositions = positions.ToArray();
        EditorUtility.SetDirty(settings);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Lightmapping.bakeCompleted -= OnBakeCompleted;
        Lightmapping.bakeCompleted += OnBakeCompleted;
        Lightmapping.BakeAsync();
    }

    private static void ApplySceneAtmosphere(LightmapBakeType bakeType)
    {
        var sunObject = GameObject.Find("Directional Light");
        if (sunObject != null && sunObject.TryGetComponent(out Light sun))
        {
            sun.transform.rotation = Quaternion.Euler(44f, -42f, 0f);
            sun.color = new Color(1f, 0.93f, 0.8f);
            sun.intensity = 2.35f;
            sun.lightmapBakeType = bakeType;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.18f;
            RenderSettings.sun = sun;
            if (sun.TryGetComponent(out UniversalAdditionalLightData lightData))
                lightData.softShadowQuality = SoftShadowQuality.UsePipelineSettings;
        }

        Material skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMaterialPath);
        if (skybox != null) RenderSettings.skybox = skybox;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.56f, 0.72f, 0.78f);
        RenderSettings.fogDensity = 0.0085f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.25f, 0.37f, 0.56f);
        RenderSettings.ambientEquatorColor = new Color(0.2f, 0.26f, 0.27f);
        RenderSettings.ambientGroundColor = new Color(0.09f, 0.11f, 0.08f);
        RenderSettings.ambientIntensity = 0.95f;
        RenderSettings.reflectionIntensity = 0.9f;
    }

    private static void EnsureOuterForestFloor()
    {
        if (GameObject.Find("Nature Square Arena - 64m x 64m") == null) return;
        Material outerMaterial = AssetDatabase.LoadAssetAtPath<Material>(OuterGroundMaterialPath);
        if (outerMaterial == null) return;

        GameObject floor = GameObject.Find("OuterForestFloor");
        if (floor == null)
        {
            floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "OuterForestFloor";
            Collider collider = floor.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
        }
        floor.transform.position = new Vector3(0f, -0.08f, 0f);
        floor.transform.localScale = new Vector3(45f, 1f, 45f);
        if (floor.TryGetComponent(out MeshRenderer renderer))
        {
            renderer.sharedMaterial = outerMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }
    }

    private static void EnsureReflectionProbe()
    {
        GameObject probeObject = GameObject.Find("Arena Reflection Probe");
        if (probeObject == null) probeObject = new GameObject("Arena Reflection Probe");
        probeObject.transform.position = new Vector3(0f, 6f, 0f);

        ReflectionProbe probe = probeObject.GetComponent<ReflectionProbe>();
        if (probe == null) probe = probeObject.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.resolution = 256;
        probe.size = new Vector3(120f, 40f, 120f);
        probe.hdr = true;
        probe.blendDistance = 2f;
        probe.shadowDistance = 70f;
    }

    private static void EnsureCameraPostProcessing()
    {
        foreach (Camera camera in Object.FindObjectsByType<Camera>())
        {
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.dithering = true;
        }
    }

    private static void OnBakeCompleted()
    {
        Lightmapping.bakeCompleted -= OnBakeCompleted;
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("Arena lighting bake completed. Lightmaps: " + LightmapSettings.lightmaps.Length);
    }
}
