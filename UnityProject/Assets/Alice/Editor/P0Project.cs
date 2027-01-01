using System;
using System.IO;
using System.Linq;
using Alice.Presentation;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Alice.EditorTools
{
    /// <summary>URP 에셋, 씬, Player 설정을 코드로 만들고 빌드한다. 여러 번 실행해도 결과가 같다.</summary>
    public static class P0Project
    {
        private const string Generated = "Assets/Alice/Generated";
        private const string PipelinePath = Generated + "/AliceURP.asset";
        private const string RendererPath = Generated + "/AliceURP_Renderer.asset";
        private const string ScenePath = Generated + "/Alice.unity";
        private const string ShaderVariantFolder = Generated + "/Resources/ShaderVariants";

        [MenuItem("Alice/프로젝트 설정 적용")]
        public static void Setup()
        {
            Setup(EditorUserBuildSettings.activeBuildTarget);
        }

        private static void Setup(BuildTarget target)
        {
            Directory.CreateDirectory(ShaderVariantFolder);
            AssetDatabase.Refresh();

            SetupPipeline(target);
            SetupPlayer();
            SetupShaders();
            SetupScene();
            AssetDatabase.SaveAssets();
            Debug.Log("Alice 프로젝트 설정을 적용했습니다.");
        }

        [MenuItem("Alice/Windows 빌드")]
        public static void BuildWindows()
        {
            Build(BuildTarget.StandaloneWindows64, "Builds/Windows/Alice.exe");
        }

        [MenuItem("Alice/macOS 빌드")]
        public static void BuildMac()
        {
            Build(BuildTarget.StandaloneOSX, "Builds/macOS/Alice.app");
        }

        private static void Build(BuildTarget target, string output)
        {
            Setup(target);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                locationPathName = output,
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"빌드 실패: {report.summary.result}");
            Debug.Log("빌드 완료: " + Path.GetFullPath(output));
        }

        private static void SetupPipeline(BuildTarget target)
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
                ResourceReloader.ReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
            }

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }

            // 투명 창에는 알파가 필요하다. HDR 32비트 버퍼에는 알파가 없으므로 HDR을 끈다.
            pipeline.supportsHDR = false;
            // macOS는 UniWindowController의 투명 창을 쓰며, 여기에는 MSAA를 끄는 것이 권장된다.
            pipeline.msaaSampleCount = target == BuildTarget.StandaloneOSX ? 1 : 4;
            var serialized = new SerializedObject(pipeline);
            var alpha = serialized.FindProperty("m_AllowPostProcessAlphaOutput");
            if (alpha == null) throw new InvalidOperationException("URP의 Alpha Processing 설정을 찾지 못했습니다.");
            alpha.boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
        }

        private static void SetupPlayer()
        {
            PlayerSettings.companyName = "Alice";
            PlayerSettings.productName = "Alice";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.allowFullscreenSwitch = false;
            PlayerSettings.defaultScreenWidth = 960;
            PlayerSettings.defaultScreenHeight = 720;

            PlayerSettings.useFlipModelSwapchain = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
        }

        /// <summary>VRM 셰이더는 실행 중에 이름으로 찾으므로 빌드에 직접 넣어야 한다.</summary>
        private static void SetupShaders()
        {
            IncludeAlways("VRM10/Universal Render Pipeline/MToon10");
            IncludeAlways("UniGLTF/UniUnlit");

            // URP/Lit을 통째로 넣으면 빌드가 매우 느려져서 쓰는 조합만 머티리얼로 넣는다.
            var lit = FindShader("Universal Render Pipeline/Lit");
            string[][] surfaces =
            {
                new string[0],
                new[] { "_ALPHATEST_ON" },
                new[] { "_SURFACE_TYPE_TRANSPARENT" },
            };
            string[][] maps =
            {
                new string[0],
                new[] { "_NORMALMAP" },
                new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP", "_OCCLUSIONMAP" },
                new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP", "_OCCLUSIONMAP", "_EMISSION" },
                new[] { "_EMISSION" },
            };
            for (var s = 0; s < surfaces.Length; s++)
            {
                for (var m = 0; m < maps.Length; m++)
                {
                    var path = $"{ShaderVariantFolder}/Lit_{s}_{m}.mat";
                    var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (material == null)
                    {
                        material = new Material(lit);
                        AssetDatabase.CreateAsset(material, path);
                    }

                    material.shaderKeywords = surfaces[s].Concat(maps[m]).ToArray();
                    EditorUtility.SetDirty(material);
                }
            }
        }

        private static void IncludeAlways(string shaderName)
        {
            var shader = FindShader(shaderName);
            var settings = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            var list = settings.FindProperty("m_AlwaysIncludedShaders");
            for (var i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;

            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Shader FindShader(string name)
        {
            var shader = Shader.Find(name);
            if (shader == null) throw new InvalidOperationException("셰이더를 찾지 못했습니다: " + name);
            return shader;
        }

        private static void SetupScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.17f, 0.2f, 1f);
            camera.fieldOfView = 25f;
            camera.nearClipPlane = 0.05f;

            var light = new GameObject("Key Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(35f, 205f, 0f);

            new GameObject("Alice").AddComponent<AliceApp>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
