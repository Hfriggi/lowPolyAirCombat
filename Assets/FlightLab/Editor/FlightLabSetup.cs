using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LowPolyAirCombat.Editor
{
    public static class FlightLabSetup
    {
        internal const string Local = "Assets/FlightLab/Local";
        private const string ScenePath = Local + "/FlightLab.unity";
        private const string BuildPath = "Builds/FlightLab/FlightLab.exe";

        [MenuItem("FlightLab/Abrir cena")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (File.Exists(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                return;
            }

            string path = ResolveBundle();
            if (!File.Exists(path))
            {
                path = EditorUtility.OpenFilePanel("Selecione o pacote assetsGlobal Skies Collection",
                    Path.GetDirectoryName(path), "");
                if (string.IsNullOrEmpty(path))
                    return;
            }
            Prepare(path);
        }

        public static void PrepareBatch() => Prepare(ResolveBundle());

        public static void BuildWindows()
        {
            if (!File.Exists(ScenePath))
                PrepareBatch();
            Directory.CreateDirectory(Path.GetDirectoryName(BuildPath));
            var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, BuildPath, BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Build Windows falhou: {report.summary.result}.");
            Debug.Log($"FLIGHTLAB BUILD: {Path.GetFullPath(BuildPath)}");
        }

        private static string ResolveBundle() =>
            Environment.GetEnvironmentVariable("FLIGHTLAB_F15_BUNDLE") ?? AircraftImporter.SteamBundle;

        private static void Prepare(string bundlePath)
        {
            if (!AssetDatabase.IsValidFolder(Local))
                AssetDatabase.CreateFolder("Assets/FlightLab", "Local");
            ConfigurePipeline();
            PlayerSettings.productName = "FlightLab";
            PlayerSettings.companyName = "LowPolyAirCombat";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.lowpolyaircombat.flightlab");
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var visual = AircraftImporter.GetOrImport(bundlePath);
            var environment = new GameObject("Cenário");
            FlightLabTerrain.Create(environment.transform);
            CreateLighting();

            var aircraft = CreateAircraft(visual);
            var cameraObject = new GameObject("Câmera externa", typeof(Camera));
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.GetComponent<Camera>();
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 16000f;
            camera.fieldOfView = 61f;
            var chase = cameraObject.AddComponent<ChaseCamera>();
            chase.Configure(aircraft.transform, FlightLabTerrain.GroundMask);
            chase.Snap();

            var session = new GameObject("Sessão de voo").AddComponent<FlightLabSession>();
            var hud = FlightHudBuilder.Create(aircraft, session, GetHudMaterial());
            session.Configure(aircraft, chase, hud);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Não foi possível salvar a cena FlightLab.");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"FLIGHTLAB: cena pronta em {ScenePath}");
        }

        private static void ConfigurePipeline()
        {
            const string settings = "Assets/FlightLab/Settings";
            if (!AssetDatabase.IsValidFolder(settings))
                AssetDatabase.CreateFolder("Assets/FlightLab", "Settings");
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(settings + "/FlightLabURP.asset");
            if (!pipeline)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, settings + "/FlightLabRenderer.asset");
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                pipeline.shadowDistance = 550f;
                pipeline.msaaSampleCount = 4;
                AssetDatabase.CreateAsset(pipeline, settings + "/FlightLabURP.asset");
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = null;
        }

        private static Material GetHudMaterial()
        {
            const string path = "Assets/FlightLab/Settings/FlightLabUI.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material)
                return material;

            var shader = Shader.Find("UI/Default");
            if (!shader)
                throw new InvalidOperationException("O shader UI/Default não está disponível para o HUD.");

            // A serialized reference keeps the UI shader in the Windows player.
            material = new Material(shader) { name = "FlightLab UI" };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void CreateLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(142, 166, 193, 255);
            RenderSettings.ambientEquatorColor = new Color32(130, 143, 132, 255);
            RenderSettings.ambientGroundColor = new Color32(77, 81, 64, 255);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color32(155, 179, 188, 255);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00019f;
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color32(255, 230, 190, 255);
            sun.intensity = 1.55f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(39f, -40f, 0f);
            RenderSettings.sun = sun;
        }

        private static FlightAircraft CreateAircraft(GameObject prefab)
        {
            var root = new GameObject("F-15E · Aeronave", typeof(Rigidbody));
            Vector3 spawn = new(0f, FlightLabTerrain.Surface + 2.145f, FlightLabTerrain.RunwayStart + 132f);
            root.transform.position = spawn;
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            // The FBX's root rotation converts its authored axes to Unity's +Z forward.
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = prefab.transform.localRotation;

            var body = root.GetComponent<Rigidbody>();
            body.mass = 9400f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.angularDamping = 0.03f;
            var fuselage = root.AddComponent<CapsuleCollider>();
            fuselage.direction = 2;
            fuselage.center = new Vector3(0f, 0.31f, 0.2f);
            fuselage.height = 17.4f;
            fuselage.radius = 0.82f;
            body.centerOfMass = Vector3.zero;

            var gearParts = visual.GetComponentsInChildren<Transform>(true).Where(IsGearPart).ToArray();
            foreach (var part in visual.GetComponentsInChildren<Transform>(true))
                if (part.name.StartsWith("C_", StringComparison.Ordinal) || part.name == "Shadow")
                    part.gameObject.SetActive(false);

            var aircraft = root.AddComponent<FlightAircraft>();
            aircraft.Configure(FlightLabTerrain.GroundMask, gearParts,
                new Vector3(0f, -1.14f, 3.57f), new Vector3(-1.42f, -1.14f, -1.80f), new Vector3(1.42f, -1.14f, -1.80f));
            return aircraft;
        }

        private static bool IsGearPart(Transform part) => part.name is "GearMainL" or "GearMainR" or "GearNose";
    }
}
