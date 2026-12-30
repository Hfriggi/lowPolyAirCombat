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
        internal const string MenuPath = Local + "/" + FlightLabNavigation.Menu + ".unity";
        internal const string CoastPath = Local + "/" + FlightLabNavigation.Coast + ".unity";
        internal const string ValleyPath = Local + "/" + FlightLabNavigation.Valley + ".unity";
        internal static readonly string[] Scenes = { MenuPath, CoastPath, ValleyPath };
        private const string SceneLayoutPath = Local + "/.scene-layout";
        private const string SceneLayout = "per-aircraft-flight-profiles";
        private const string BuildPath = "Builds/FlightLab/FlightLab.exe";

        [MenuItem("FlightLab/Abrir cena")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (ScenesAreCurrent())
            {
                EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);
                return;
            }

            PrepareFromEditor();
        }

        [MenuItem("FlightLab/Regerar cenas")]
        public static void RebuildScenes()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                PrepareFromEditor();
        }

        private static bool PrepareFromEditor()
        {
            string path = ResolveBundle();
            if (!File.Exists(path) && !AssetDatabase.LoadAssetAtPath<GameObject>(AircraftImporter.PrefabPath))
            {
                path = EditorUtility.OpenFilePanel("Selecione o pacote assetsGlobal Skies Collection",
                    Path.GetDirectoryName(path), "");
                if (string.IsNullOrEmpty(path))
                    return false;
            }
            Prepare(path);
            return true;
        }

        public static void PrepareBatch() => Prepare(ResolveBundle());

        [MenuItem("FlightLab/Gerar build Windows")]
        private static void BuildWindowsFromEditor()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() &&
                (ScenesAreCurrent() || PrepareFromEditor()))
                BuildWindows();
        }

        public static void BuildWindows()
        {
            if (!ScenesAreCurrent())
                PrepareBatch();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(BuildPath)));
            var report = BuildPipeline.BuildPlayer(Scenes, BuildPath, BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Build Windows falhou: {report.summary.result}.");
            Debug.Log($"FLIGHTLAB BUILD: {Path.GetFullPath(BuildPath)}");
        }

        private static string ResolveBundle() =>
            Environment.GetEnvironmentVariable("FLIGHTLAB_F15_BUNDLE") ?? AircraftImporter.SteamBundle;

        private static bool ScenesAreCurrent() => Scenes.All(File.Exists)
            && File.Exists(SceneLayoutPath) && File.ReadAllText(SceneLayoutPath) == SceneLayout;

        private static void Prepare(string bundlePath)
        {
            if (!AssetDatabase.IsValidFolder(Local))
                AssetDatabase.CreateFolder("Assets/FlightLab", "Local");
            int atmosphereRenderer = FlightLabAtmosphereBuilder.ConfigureRenderer(ConfigurePipeline());
            PlayerSettings.productName = "FlightLab";
            PlayerSettings.companyName = "LowPolyAirCombat";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.lowpolyaircombat.flightlab");
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;

            var visual = AircraftImporter.GetOrImport(bundlePath);
            var material = GetHudMaterial();
            var coast = FlightLabTerrain.BuildMap(false);
            var valley = FlightLabTerrain.BuildMap(true);
            CreateFlightScene(visual, material, coast, false, CoastPath, atmosphereRenderer);
            CreateFlightScene(visual, material, valley, true, ValleyPath, atmosphereRenderer);
            CreateMenu(visual, material, coast, valley);
            EditorBuildSettings.scenes = Scenes.Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
            AssetDatabase.SaveAssets();
            File.WriteAllText(SceneLayoutPath, SceneLayout);
            Debug.Log("FLIGHTLAB: menu e dois mapas com atmosfera padrão preparados.");
        }

        private static void CreateFlightScene(GameObject visual, Material material, Texture2D chart, bool valley, string path,
            int atmosphereRenderer)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var environment = new GameObject("Cenário");
            FlightLabTerrain.Create(environment.transform, valley);
            CreateLighting(valley);

            var aircraft = CreateAircraft(visual);
            var camera = CreateCamera();
            camera.gameObject.AddComponent<AudioListener>();
            var chase = camera.gameObject.AddComponent<ChaseCamera>();
            chase.Configure(aircraft.transform, FlightLabTerrain.GroundMask);
            chase.Snap();

            var session = new GameObject("Sessão de voo").AddComponent<FlightLabSession>();
            var hud = FlightHudBuilder.Create(aircraft, session, material);
            FlightLabAtmosphereBuilder.Create(camera, FlightHudBuilder.CreateAtmosphereStatus(hud, material), atmosphereRenderer);
            var map = FlightHudBuilder.CreateMap(aircraft, valley ? "Serra Âmbar" : "Ilha da Bruma", chart, material);
            session.Configure(aircraft, chase, hud, map);
            SaveScene(scene, path);
        }

        private static void CreateMenu(GameObject model, Material material, Texture2D coast, Texture2D valley)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            FlightLabTerrain.Create(new GameObject("Cenário de fundo").transform, false);
            CreateLighting(false);
            var plane = (GameObject)PrefabUtility.InstantiatePrefab(model);
            plane.transform.SetPositionAndRotation(new Vector3(3f, FlightLabTerrain.Surface + 2.145f, -952f),
                Quaternion.Euler(0f, 151f, 0f) * model.transform.localRotation);
            var camera = CreateCamera();
            Vector3 position = new(25f, 10.8f, -977f);
            camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(new Vector3(-10f, 7f, -951f) - position));
            FlightHudBuilder.CreateMenu(coast, valley, material);
            SaveScene(scene, MenuPath);
        }

        private static Camera CreateCamera()
        {
            var camera = new GameObject("Câmera externa").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 16000f;
            camera.fieldOfView = 57f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            return camera;
        }

        private static void SaveScene(UnityEngine.SceneManagement.Scene scene, string path)
        {
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException($"Não foi possível salvar {path}.");
        }

        private static UniversalRenderPipelineAsset ConfigurePipeline()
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
            return pipeline;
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

        private static void CreateLighting(bool valley)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(139, 160, 177, 255);
            RenderSettings.ambientEquatorColor = valley ? new Color32(145, 126, 108, 255) : new Color32(106, 126, 119, 255);
            RenderSettings.ambientGroundColor = new Color32(68, 73, 68, 255);
            RenderSettings.fog = true;
            RenderSettings.fogColor = valley ? new Color32(199, 174, 150, 255) : new Color32(152, 178, 183, 255);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = valley ? 0.00016f : 0.00023f;
            RenderSettings.skybox = Sky(valley);
            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = valley ? new Color32(255, 218, 173, 255) : new Color32(252, 241, 222, 255);
            sun.intensity = valley ? 1.35f : 1.16f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(valley ? 26f : 33f, valley ? 142f : -53f, 0f);
            RenderSettings.sun = sun;
            var volume = new GameObject("Cor e brilho").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = PostProcessing();
        }

        private static VolumeProfile PostProcessing()
        {
            const string path = Local + "/WorldPost.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile)
                return profile;

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.17f);
            AssetDatabase.AddObjectToAsset(bloom, profile);
            var color = profile.Add<ColorAdjustments>(true);
            color.contrast.Override(6f);
            color.saturation.Override(-8f);
            AssetDatabase.AddObjectToAsset(color, profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static Material Sky(bool valley)
        {
            string path = Local + (valley ? "/ValleySky.mat" : "/CoastSky.mat");
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!sky)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, path);
            }
            sky.SetColor("_SkyTint", valley ? new Color32(152, 126, 105, 255) : new Color32(112, 141, 158, 255));
            sky.SetColor("_GroundColor", RenderSettings.fogColor);
            sky.SetFloat("_AtmosphereThickness", valley ? 1.22f : 1.05f);
            sky.SetFloat("_Exposure", 0.91f);
            EditorUtility.SetDirty(sky);
            return sky;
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
            aircraft.Configure(F15Profile(), FlightLabTerrain.GroundMask, gearParts,
                new Vector3(0f, -1.14f, 3.57f), new Vector3(-1.42f, -1.14f, -1.80f), new Vector3(1.42f, -1.14f, -1.80f));
            root.AddComponent<FlightSound>().Configure(aircraft);
            FlightExhaustBuilder.Create(aircraft, visual.transform);
            return aircraft;
        }

        private static FlightProfile F15Profile()
        {
            const string path = "Assets/FlightLab/Settings/F15FlightProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<FlightProfile>(path);
            if (profile)
                return profile;
            profile = ScriptableObject.CreateInstance<FlightProfile>();
            profile.Configure("flightlab-f15", 0.82f, true);
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        private static bool IsGearPart(Transform part) => part.name is "GearMainL" or "GearMainR" or "GearNose";
    }
}
