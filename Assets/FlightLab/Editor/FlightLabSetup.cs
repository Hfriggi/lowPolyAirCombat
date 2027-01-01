using System;
using System.Collections.Generic;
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
        internal const string CustomPath = Local + "/" + FlightLabNavigation.Custom + ".unity";
        internal static readonly string[] Scenes = { MenuPath, CoastPath, ValleyPath, CustomPath };
        private const string SceneLayoutPath = Local + "/.scene-layout";
        private const string SceneLayout = "map-pack-menu-v1";
        private static string SceneVersion => $"{SceneLayout}:{IsStaged("F16", "flightlab-f16")}:{IsStaged("MiG29", "flightlab-mig29")}";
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
            && File.Exists(SceneLayoutPath) && File.ReadAllText(SceneLayoutPath) == SceneVersion;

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
            var roster = BuildRoster(visual);
            var material = GetHudMaterial();
            var coast = FlightLabTerrain.BuildMap(false);
            var valley = FlightLabTerrain.BuildMap(true);
            CreateFlightScene(roster, material, coast, false, CoastPath, atmosphereRenderer);
            CreateFlightScene(roster, material, valley, true, ValleyPath, atmosphereRenderer);
            CreateFlightScene(roster, material, null, false, CustomPath, atmosphereRenderer, custom: true);
            CreateMenu(roster, material, coast, valley);
            EditorBuildSettings.scenes = Scenes.Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
            AssetDatabase.SaveAssets();
            File.WriteAllText(SceneLayoutPath, SceneVersion);
            Debug.Log("FLIGHTLAB: menu e dois mapas com atmosfera padrão preparados.");
        }

        private static void CreateFlightScene(FlightAircraftOption[] roster, Material material, Texture2D chart, bool valley, string path,
            int atmosphereRenderer, bool custom = false)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var environment = new GameObject("Cenário");
            MapPackWorld world = null;
            if (custom)
            {
                world = environment.AddComponent<MapPackWorld>();
                world.Configure(MapPackTerrainMaterial());
            }
            else
                FlightLabTerrain.Create(environment.transform, valley);
            CreateLighting(valley);

            var aircraft = CreateAircraft(roster[0].Visual);
            if (custom)
                aircraft.gameObject.SetActive(false);
            var camera = CreateCamera();
            camera.gameObject.AddComponent<AudioListener>();
            var chase = camera.gameObject.AddComponent<ChaseCamera>();
            chase.Configure(aircraft.transform, FlightLabTerrain.GroundMask);
            chase.Snap();

            var session = new GameObject("Sessão de voo").AddComponent<FlightLabSession>();
            var hud = FlightHudBuilder.Create(aircraft, session, material);
            FlightLabAtmosphereBuilder.Create(camera, FlightHudBuilder.CreateAtmosphereStatus(hud, material), atmosphereRenderer);
            var map = FlightHudBuilder.CreateMap(aircraft, custom ? "MapPack" : valley ? "Serra Âmbar" : "Ilha da Bruma",
                chart, material);
            session.Configure(aircraft, chase, hud, map, roster, world);
            SaveScene(scene, path);
        }

        private static Material MapPackTerrainMaterial()
        {
            const string path = Local + "/MapPackTerrain.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material)
                return material;
            var shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (!shader)
                throw new InvalidOperationException("Shader URP Terrain/Lit não encontrado para MapPacks.");
            material = new Material(shader) { name = "MapPack Terrain/Lit" };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void CreateMenu(FlightAircraftOption[] roster, Material material, Texture2D coast, Texture2D valley)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            FlightLabTerrain.Create(new GameObject("Cenário de fundo").transform, false);
            CreateLighting(false);
            var preview = new GameObject("Posição da aeronave em exibição").transform;
            preview.SetPositionAndRotation(new Vector3(3f, FlightLabTerrain.Surface, -952f),
                Quaternion.Euler(0f, 151f, 0f));
            var camera = CreateCamera();
            Vector3 position = new(25f, 10.8f, -977f);
            camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(new Vector3(-10f, 7f, -951f) - position));
            FlightHudBuilder.CreateMenu(coast, valley, material, roster, preview);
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
            var root = AircraftRoot("F-15E", 9400f, 17.4f, 0.82f);
            root.transform.position = new Vector3(0f, FlightLabTerrain.Surface + 2.145f, FlightLabTerrain.RunwayStart + 132f);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            // The FBX's root rotation converts its authored axes to Unity's +Z forward.
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = prefab.transform.localRotation;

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

        private static GameObject AircraftRoot(string label, float mass, float length, float radius)
        {
            var root = new GameObject(label + " · Aeronave", typeof(Rigidbody));
            var body = root.GetComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.angularDamping = 0.03f;
            var fuselage = root.AddComponent<CapsuleCollider>();
            fuselage.direction = 2;
            fuselage.center = new Vector3(0f, 0.31f, 0.2f);
            fuselage.height = length;
            fuselage.radius = radius;
            body.centerOfMass = Vector3.zero;
            return root;
        }

        private static bool IsStaged(string key, string model) => FlightGearVisualImporter.IsStaged(key)
            && File.Exists(Path.Combine(Application.streamingAssetsPath, "JSBSim", "aircraft", model, model + ".xml"));

        private static FlightAircraftOption[] BuildRoster(GameObject f15)
        {
            var options = new List<FlightAircraftOption> { new("f15", "F-15E", f15) };
            if (IsStaged("F16", "flightlab-f16"))
                options.Add(BuildOption("F16", "f16", "F-16A", "flightlab-f16", 1.93f, 8400f, 13.6f, 0.72f,
                    new Vector3(0f, -0.85f, 3.02f), new Vector3(1.22f, -0.75f, -0.56f),
                    new[] { new Vector3(0f, 0f, -4.65f) }, 245f, 10.5f));
            if (IsStaged("MiG29", "flightlab-mig29"))
                options.Add(BuildOption("MiG29", "mig29", "MiG-29", "flightlab-mig29", 1.84f, 12800f, 16f, 0.96f,
                    new Vector3(0f, -0.7f, 2.69f), new Vector3(1.61f, -0.7f, -0.85f),
                    new[] { new Vector3(-0.96f, -0.18f, -5.7f), new Vector3(0.96f, -0.18f, -5.7f) }, 225f, 12f,
                    levelTrim: true));
            return options.ToArray();
        }

        private static FlightAircraftOption BuildOption(string key, string id, string label, string model,
            float runwayHeight, float mass, float length, float radius, Vector3 nose, Vector3 right,
            Vector3[] engines, float assistSpeed, float assistAlpha, bool levelTrim = false)
        {
            var visual = FlightGearVisualImporter.Import(key, label);
            var profile = GetProfile(key + "FlightProfile", model, assistSpeed, runwayHeight, assistAlpha, levelTrim);
            var root = AircraftRoot(label, mass, length, radius);
            try
            {
                var skin = (GameObject)PrefabUtility.InstantiatePrefab(visual, root.transform);
                var aircraft = root.AddComponent<FlightAircraft>();
                var left = new Vector3(-right.x, right.y, right.z);
                aircraft.Configure(profile, FlightLabTerrain.GroundMask,
                    new[] { skin.transform.Find(FlightGearVisualImporter.GearName) }, nose, left, right);
                root.AddComponent<FlightSound>().Configure(aircraft);
                FlightExhaustBuilder.Create(aircraft, engines);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Local}/FlightGear/{key}/Aircraft.prefab");
                if (!prefab)
                    throw new InvalidOperationException($"Não foi possível salvar a aeronave {label}.");
                return new FlightAircraftOption(id, label, visual, prefab.GetComponent<FlightAircraft>());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static FlightProfile F15Profile()
            => GetProfile("F15FlightProfile", "flightlab-f15", 200f);

        private static FlightProfile GetProfile(string filename, string model, float turnAssist, float height = 2.42f,
            float alpha = 11f, bool levelTrim = false)
        {
            string path = $"Assets/FlightLab/Settings/{filename}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<FlightProfile>(path);
            if (profile)
                return profile;
            profile = ScriptableObject.CreateInstance<FlightProfile>();
            profile.Configure(model, 0.82f, true, turnAssist, height, alpha, levelTrim);
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        private static bool IsGearPart(Transform part) => part.name is "GearMainL" or "GearMainR" or "GearNose";
    }
}
