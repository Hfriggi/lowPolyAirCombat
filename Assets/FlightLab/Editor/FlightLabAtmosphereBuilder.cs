using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace LowPolyAirCombat.Editor
{
    internal static class FlightLabAtmosphereBuilder
    {
        private const string RendererPath = "Assets/FlightLab/Settings/FlightLabAtmosphereRenderer.asset";
        private const string SkyProfilePath = FlightLabSetup.Local + "/BrumaPhysicalSky.asset";
        private const string CloudProfilePath = FlightLabSetup.Local + "/BrumaClouds.asset";

        internal static int ConfigureRenderer(UniversalRenderPipelineAsset pipeline)
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (!data)
            {
                data = UnityEngine.Object.Instantiate((UniversalRendererData)pipeline.rendererDataList[0]);
                data.name = "FlightLab Atmosphere";
                AssetDatabase.CreateAsset(data, RendererPath);
            }

            var sky = GetFeature<PhysicallyBasedSkyURP>(data, "Céu físico");
            sky.PBSkyShader = Shader.Find("Hidden/Skybox/PhysicallyBasedSky");
            sky.PBSkyLutShader = Shader.Find("Hidden/Sky/PhysicallyBasedSkyPrecomputation");
            sky.FallbackSkyMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            sky.PrecomputationQuality = PhysicallyBasedSkyURP.PrecomputationQualityMode.Low;
            if (!sky.PBSkyShader || !sky.PBSkyLutShader)
                throw new InvalidOperationException("Os shaders do céu físico URP não foram importados.");
            EditorUtility.SetDirty(sky);

            var clouds = GetFeature<VolumetricCloudsURP>(data, "Nuvens volumétricas");
            var cloudMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/ThirdParty/VolumetricCloudsURP/VolumetricClouds.mat");
            if (!cloudMaterial || cloudMaterial.shader.name != "Hidden/Sky/VolumetricClouds")
                throw new InvalidOperationException("O material das nuvens URP não foi importado.");
            clouds.CloudsMaterial = cloudMaterial;
            clouds.ResolutionScale = 0.5f;
            clouds.PreferredRenderMode = VolumetricCloudsURP.CloudsRenderMode.BlitTexture;
            clouds.AmbientUpdateMode = VolumetricCloudsURP.CloudsAmbientMode.Static;
            clouds.OutputCloudsDepth = false;
            clouds.OutputToSceneDepth = false;
            EditorUtility.SetDirty(clouds);
            data.SetDirty();

            var serialized = new SerializedObject(pipeline);
            var list = serialized.FindProperty("m_RendererDataList");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == data)
                    return i;
            int index = list.arraySize;
            list.arraySize++;
            list.GetArrayElementAtIndex(index).objectReferenceValue = data;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return index;
        }

        internal static void Create(Camera camera, Text status, int renderer)
        {
            var profile = Profile(SkyProfilePath);
            var environment = GetOverride<VisualEnvironment>(profile);
            environment.skyType.Override((int)VisualEnvironment.SkyType.PhysicallyBased);
            environment.skyAmbientMode.Override(VisualEnvironment.SkyAmbientMode.Dynamic);
            var sky = GetOverride<PhysicallyBasedSky>(profile);
            sky.atmosphericScattering.Override(true);
            sky.exposure.Override(1.5f);
            var fog = GetOverride<Fog>(profile);
            fog.enabled.Override(true);
            fog.maximumHeight.Override(780f);
            fog.meanFreePath.Override(7800f);
            fog.maxFogDistance.Override(13000f);
            EditorUtility.SetDirty(environment);
            EditorUtility.SetDirty(sky);
            EditorUtility.SetDirty(fog);

            var skyVolume = SceneVolume("Atmosfera física", profile);

            var cloudProfile = Profile(CloudProfilePath);
            var clouds = GetOverride<VolumetricClouds>(cloudProfile);
            clouds.state.Override(true);
            clouds.localClouds.Override(true);
            clouds.bottomAltitude.Override(650f);
            clouds.altitudeRange.Override(900f);
            clouds.densityMultiplier.Override(0.43f);
            clouds.shapeFactor.Override(0.69f);
            clouds.ambientLightProbeDimmer.Override(1.25f);
            clouds.globalSpeed.Override(16f);
            clouds.shadows.Override(false);
            clouds.numPrimarySteps.Override(36);
            clouds.numLightSteps.Override(3);
            clouds.temporalAccumulationFactor.Override(0.6f);
            EditorUtility.SetDirty(clouds);
            var cloudVolume = SceneVolume("Camada de nuvens", cloudProfile);
            camera.farClipPlane = 42000f;
            camera.gameObject.AddComponent<FlightAtmosphere>().Configure(camera.GetUniversalAdditionalCameraData(),
                skyVolume, cloudVolume, status, renderer);
        }

        private static Volume SceneVolume(string name, VolumeProfile profile)
        {
            var volume = new GameObject(name).AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 3f;
            volume.sharedProfile = profile;
            return volume;
        }

        private static VolumeProfile Profile(string path)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile)
                return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        private static T GetFeature<T>(ScriptableRendererData renderer, string name) where T : ScriptableRendererFeature
        {
            foreach (var existing in renderer.rendererFeatures)
                if (existing is T typed)
                    return typed;

            var feature = ScriptableObject.CreateInstance<T>();
            feature.name = name;
            AssetDatabase.AddObjectToAsset(feature, renderer);
            var serialized = new SerializedObject(renderer);
            var list = serialized.FindProperty("m_RendererFeatures");
            var map = serialized.FindProperty("m_RendererFeatureMap");
            int index = list.arraySize;
            list.arraySize++;
            list.GetArrayElementAtIndex(index).objectReferenceValue = feature;
            map.arraySize = list.arraySize;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
            map.GetArrayElementAtIndex(index).longValue = id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return feature;
        }

        private static T GetOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component))
                return component;
            component = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            return component;
        }
    }
}
