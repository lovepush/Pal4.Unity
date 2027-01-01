// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pal4.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Batch builds: -executeMethod Pal4Build.Windows|WindowsIl2Cpp|Android -out <path>
public static class Pal4Build
{
    const string ScenePath = "Assets/Main.unity";
    static string Out(string fallback) { string[] a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-out"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback; }
    [MenuItem("PAL4/Prepare project")]
    public static void Prepare()
    {
        PlayerSettings.companyName = "Pal4Unity"; PlayerSettings.productName = "Pal4Unity"; PlayerSettings.bundleVersion = "2.0.0 Alpha"; PlayerSettings.colorSpace = ColorSpace.Gamma; PlayerSettings.runInBackground = true; PlayerSettings.SplashScreen.show = false; /* the game opens with its own two pages */ PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720; PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true; PlayerSettings.gcIncremental = true;
        /* Avoid Unity 6 D3D12 + SplitJobs + FlipModel windowed flicker (black/white frame drops affecting 3D + Overlay UI); keep D3D12 as fallback (-force-d3d12). */
        PlayerSettings.graphicsJobs = false; PlayerSettings.useFlipModelSwapchain = false; PlayerSettings.allowHDRDisplaySupport = false; PlayerSettings.useHDRDisplay = false;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 });
        var ps = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings")); SerializedProperty input = ps.FindProperty("activeInputHandler"); if (input != null && input.intValue != 1) { input.intValue = 1; ps.ApplyModifiedPropertiesWithoutUndo(); }
        Directory.CreateDirectory("Assets/Settings"); const string rp = "Assets/Settings/Pal4 URP.asset", rr = "Assets/Settings/Pal4 Renderer.asset"; var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(rp);
        if (asset == null) { var data = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(data, rr); asset = UniversalRenderPipelineAsset.Create(data); asset.supportsHDR = false; asset.msaaSampleCount = 4; asset.shadowDistance = 0; AssetDatabase.CreateAsset(asset, rp); }
        Picture(asset, AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rr)); Icon();
        GraphicsSettings.defaultRenderPipeline = asset; for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = asset; QualitySettings.vSyncCount = 1; }
        if (!File.Exists(ScenePath)) EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }; AssetDatabase.SaveAssets();
    }
    /// The picture of the program: one for every platform, Unity makes the smaller sizes.
    static void Icon()
    {
        const string path = "Assets/Settings/AppIcons/game-icon-PAL4.png"; if (!(AssetImporter.GetAtPath(path) is TextureImporter t)) { Debug.LogError($"[Pal4Build] no {path}"); return; }
        if (t.textureCompression != TextureImporterCompression.Uncompressed || !t.alphaIsTransparency || t.mipmapEnabled) { t.textureCompression = TextureImporterCompression.Uncompressed; t.alphaIsTransparency = true; t.mipmapEnabled = false; t.wrapMode = TextureWrapMode.Clamp; t.SaveAndReimport(); }
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>(path) }, IconKind.Application);
    }
#if UNITY_ANDROID
    /// Telephones cut the icon to a shape of their own: the back is the same picture carried on beyond its edges, the front is empty.
    static void PhoneIcon()
    {
        const string dir = "Assets/Settings/AppIcons/"; Texture2D Get(string n) { string p = dir + n + ".png"; if (AssetImporter.GetAtPath(p) is TextureImporter t && (t.textureCompression != TextureImporterCompression.Uncompressed || t.mipmapEnabled)) { t.textureCompression = TextureImporterCompression.Uncompressed; t.mipmapEnabled = false; t.SaveAndReimport(); } var o = AssetDatabase.LoadAssetAtPath<Texture2D>(p); if (o == null) Debug.LogError("[Pal4Build] no " + p); return o; }
        Texture2D back = Get("android-back"), front = Get("android-front"), mono = Get("android-mono"); /* the third is for telephones that give all icons one colour */ PlatformIconKind kind = UnityEditor.Android.AndroidPlatformIconKind.Adaptive; PlatformIcon[] all = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind); foreach (PlatformIcon i in all) i.SetTextures(back, front, mono); PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, all);
    }
#endif
#if UNITY_ANDROID
    /// The game may ask the system to install a new version of itself; the player still has to agree.
    sealed class Permit : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 0; public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src/main/AndroidManifest.xml"), s = File.ReadAllText(file); const string name = "android.permission.REQUEST_INSTALL_PACKAGES"; if (s.Contains(name)) return; int i = s.IndexOf("<application", StringComparison.Ordinal); if (i < 0) throw new BuildFailedException("no <application in " + file); File.WriteAllText(file, s.Insert(i, $"<uses-permission android:name=\"{name}\" />\n  "));
        }
    }
#endif
    /// Upscalers, dark corners and lights that throw shadows. The set-up of the upscalers follows the PAL3 version (https://github.com/0x7c13/Pal3.Unity), GPL-3.0.
    static void Picture(UniversalRenderPipelineAsset asset, UniversalRendererData renderer)
    {
        void Put(SerializedObject o, string name, object v) { SerializedProperty p = o.FindProperty(name); if (p == null) { Debug.LogWarning($"[Pal4Build] no {name} in {o.targetObject.name}"); return; } if (v is float f) p.floatValue = f; else if (v is bool b) p.boolValue = b; else if (v is int i) p.intValue = i; }
        var s = new SerializedObject(asset); Put(s, "m_ScalingMode", 1); Put(s, "m_AdditionalLightsRenderingMode", 1); Put(s, "m_AdditionalLightsPerObjectLimit", 4); Put(s, "m_AdditionalLightShadowsSupported", true); Put(s, "m_AdditionalLightsShadowmapResolution", 2048); Put(s, "m_SoftShadowsSupported", true); Put(s, "m_OpaqueDownsampling", 0); Put(s, "m_RequireOpaqueTexture", true); Put(s, "m_RequireDepthTexture", false); Put(s, "m_ShadowDepthBias", 1f); Put(s, "m_ShadowNormalBias", 1f); /* the sun: a sharp part around the player and a coarser one beyond */ Put(s, "m_MainLightShadowmapResolution", 4096); Put(s, "m_ShadowCascadeCount", 2); Put(s, "m_Cascade2Split", 0.4f); Put(s, "m_CascadeBorder", 0.12f);
        var ids = new List<string> { "unity.bilinear" }; foreach (Scaling m in (Scaling[])Enum.GetValues(typeof(Scaling))) if (m > Scaling.Basic) ids.Add(Visuals.Id(m)); SerializedProperty first = s.FindProperty("m_UpscalerPriority"); first.arraySize = ids.Count; for (int i = 0; i < ids.Count; i++) { SerializedProperty e = first.GetArrayElementAtIndex(i); e.FindPropertyRelative("upscalerId").stringValue = ids[i]; e.FindPropertyRelative("upscalerName").stringValue = ids[i]; }
        s.ApplyModifiedPropertiesWithoutUndo(); UpscalerOptions.ValidateSerializedUpscalerOptionReferencesWithinRPAsset(asset, s.FindProperty("m_UpscalerOptions"), ids); s.ApplyModifiedPropertiesWithoutUndo(); foreach (UpscalerOptions o in asset.upscalerOptions) if (o != null) { o.resolutionMode = UpscalerResolutionMode.CustomScaling; EditorUtility.SetDirty(o); } EditorUtility.SetDirty(asset);
        if (renderer.postProcessData == null) renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset"); if (renderer.postProcessData == null) Debug.LogError("[Pal4Build] no post process data");
        T Feature<T>(string name) where T : ScriptableRendererFeature { T f = renderer.rendererFeatures.OfType<T>().FirstOrDefault(); if (f != null) return f; f = ScriptableObject.CreateInstance<T>(); f.name = name; AssetDatabase.AddObjectToAsset(f, renderer); renderer.rendererFeatures.Add(f); return f; }
        var ao = new SerializedObject(Feature<OcclusionFeature>("Occlusion")); Put(ao, "m_Settings.AOMethod", 1); Put(ao, "m_Settings.Downsample", true); Put(ao, "m_Settings.AfterOpaque", false); Put(ao, "m_Settings.Source", 1); Put(ao, "m_Settings.NormalSamples", 1); Put(ao, "m_Settings.Intensity", 1.65f); Put(ao, "m_Settings.DirectLightingStrength", 0f); Put(ao, "m_Settings.Radius", 35f); Put(ao, "m_Settings.Samples", 1); Put(ao, "m_Settings.BlurQuality", 0); Put(ao, "m_Settings.Falloff", 3000f); ao.ApplyModifiedPropertiesWithoutUndo();
        Feature<MetricsFeature>("Metrics"); Feature<SoftFeature>("Soft"); Feature<CloudFeature>("Clouds"); Feature<LensFeature>("Lens"); Feature<ContactFeature>("Contact"); AssetDatabase.SaveAssets(); var r = new SerializedObject(renderer); SerializedProperty map = r.FindProperty("m_RendererFeatureMap"); map.arraySize = renderer.rendererFeatures.Count; for (int i = 0; i < map.arraySize; i++) { AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renderer.rendererFeatures[i], out string _, out long id); map.GetArrayElementAtIndex(i).longValue = id; } r.ApplyModifiedPropertiesWithoutUndo(); renderer.SetDirty(); EditorUtility.SetDirty(renderer);
    }
    public static void Windows() { Prepare(); PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x); Build(BuildTarget.StandaloneWindows64, Out("Build/Win/Pal4Unity.exe")); }
    /// The same program turned into C++: needs the module "Windows Build Support (IL2CPP)" and the C++ tools of Visual Studio.
    public static void WindowsIl2Cpp()
    {
        Prepare(); NamedBuildTarget t = NamedBuildTarget.Standalone; ScriptingImplementation was = PlayerSettings.GetScriptingBackend(t); ManagedStrippingLevel cut = PlayerSettings.GetManagedStrippingLevel(t); PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP); PlayerSettings.SetManagedStrippingLevel(t, ManagedStrippingLevel.Low);
        try { Build(BuildTarget.StandaloneWindows64, Out("Build/WinIl2Cpp/Pal4Unity.exe")); } finally { PlayerSettings.SetScriptingBackend(t, was); PlayerSettings.SetManagedStrippingLevel(t, cut); AssetDatabase.SaveAssets(); }
    }
    public static void Android()
    {
        Prepare();
#if UNITY_ANDROID
        PhoneIcon();
#endif
        NamedBuildTarget t = NamedBuildTarget.Android; PlayerSettings.SetApplicationIdentifier(t, "com.pal4unity.game"); PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP); PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26; PlayerSettings.Android.bundleVersionCode = 21; /* the picture turns with the telephone, but never upright */ PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation; PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false; PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true; PlayerSettings.Android.renderOutsideSafeArea = true; PlayerSettings.Android.optimizedFramePacing = false; /* it halves 60 frames to 30 on a screen of 120 Hz */ PlayerSettings.Android.predictiveBackSupport = false; /* the way back comes as the escape key */
        /* PAL4_STATS=1: a build that can measure (-load) */ PlayerSettings.enableFrameTimingStats = Environment.GetEnvironmentVariable("PAL4_STATS") == "1"; PlayerSettings.SetManagedStrippingLevel(t, ManagedStrippingLevel.Low); EditorUserBuildSettings.buildAppBundle = false;
        // Keep the desktop product name and save location unchanged after building the APK.
        string desktopName = PlayerSettings.productName;
        try
        {
            PlayerSettings.productName = "仙剑四·复刻版";
            Build(BuildTarget.Android, Out("Build/Pal4Unity.apk"));
        }
        finally { PlayerSettings.productName = desktopName; AssetDatabase.SaveAssets(); }
    }
    /// Unattended play test in the editor; needs no window. Same arguments as the player: -autotest <folder> ...
    public static void Play() { Prepare(); EditorSceneManager.OpenScene(ScenePath); EditorApplication.EnterPlaymode(); }
    static void Build(BuildTarget target, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))); BuildReport r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, target = target, locationPathName = path, options = BuildOptions.None });
        Debug.Log($"[Pal4Build] {r.summary.result} errors={r.summary.totalErrors} size={r.summary.totalSize} time={r.summary.totalTime}"); if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(3);
    }
}
