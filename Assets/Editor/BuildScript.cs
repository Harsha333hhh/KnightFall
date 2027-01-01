using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KnightFall.EditorTools
{
    /// <summary>Generates settings assets and the start scene, then builds the APK. Used by CI and the menu.</summary>
    public static class BuildScript
    {
        const string ScenePath = "Assets/Generated/Main.unity";

        [MenuItem("KnightFall/Set Up Project")]
        public static void SetUp()
        {
            Directory.CreateDirectory("Assets/Generated/Resources");
            AssetDatabase.Refresh();
            SetUpPipeline();
            SetUpResources();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Fog must be on in a built scene or its shader variants are stripped.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.companyName = "KnightFall";
            PlayerSettings.productName = "KnightFall";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.knightfall.game");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            AssetDatabase.SaveAssets();
        }

        static void SetUpPipeline()
        {
            const string path = "Assets/Generated/URP.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (!urp)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                    "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                AssetDatabase.CreateAsset(renderer, "Assets/Generated/Renderer.asset");
                ResourceReloader.ReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
                urp = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(urp, path);
            }
            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;
        }

        static void SetUpResources()
        {
            const string dir = "Assets/Generated/Resources/";
            if (!AssetDatabase.LoadAssetAtPath<Material>(dir + "KFLit.mat"))
            {
                var lit = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(lit, dir + "KFLit.mat");
                // A second material keeps the emissive variant in the build.
                var glow = new Material(lit);
                glow.EnableKeyword("_EMISSION");
                glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                AssetDatabase.CreateAsset(glow, dir + "KFLitGlow.mat");
            }
            if (!AssetDatabase.LoadAssetAtPath<Material>(dir + "KFParticle.mat"))
            {
                var dot = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                for (int x = 0; x < 32; x++)
                    for (int y = 0; y < 32; y++)
                    {
                        float r = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f;
                        dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((1 - r) * 2)));
                    }
                AssetDatabase.CreateAsset(dot, dir + "KFDot.asset");

                var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                m.SetTexture("_BaseMap", dot);
                m.SetFloat("_Surface", 1);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
                AssetDatabase.CreateAsset(m, dir + "KFParticle.mat");
            }
            if (!AssetDatabase.LoadAssetAtPath<VolumeProfile>(dir + "KFPostFX.asset"))
            {
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, dir + "KFPostFX.asset");
                var bloom = profile.Add<Bloom>();
                bloom.intensity.Override(0.7f);
                bloom.threshold.Override(1.1f);
                var tone = profile.Add<Tonemapping>();
                tone.mode.Override(TonemappingMode.ACES);
                AssetDatabase.AddObjectToAsset(bloom, profile);
                AssetDatabase.AddObjectToAsset(tone, profile);
                EditorUtility.SetDirty(profile);
            }
        }

        [MenuItem("KnightFall/Build Android APK")]
        public static void Build()
        {
            SetUp();
            Directory.CreateDirectory("build/Android");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "build/Android/KnightFall.apk",
                target = BuildTarget.Android
            });
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log("KnightFall build: " + report.summary.result);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
