using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace LowPolyAirCombat
{
    public sealed class FlightAtmosphere : MonoBehaviour
    {
        [SerializeField] private UniversalAdditionalCameraData cameraData;
        [SerializeField] private Volume sky;
        [SerializeField] private Volume clouds;
        [SerializeField] private Text status;
        [SerializeField] private int atmosphereRenderer;

        private Material originalSky;
        private AmbientMode originalAmbient;
        private SphericalHarmonicsL2 originalProbe;
        private DefaultReflectionMode originalReflectionMode;
        private Texture originalReflection;
        private bool originalFog;
        private float originalSunIntensity;
        private int mode;

        public void Configure(UniversalAdditionalCameraData camera, Volume physicalSky, Volume cloudLayer,
            Text modeStatus, int renderer)
        {
            cameraData = camera;
            sky = physicalSky;
            clouds = cloudLayer;
            status = modeStatus;
            atmosphereRenderer = renderer;
        }

        private void Awake()
        {
            originalSky = RenderSettings.skybox;
            originalAmbient = RenderSettings.ambientMode;
            originalProbe = RenderSettings.ambientProbe;
            originalReflectionMode = RenderSettings.defaultReflectionMode;
            originalReflection = RenderSettings.customReflectionTexture;
            originalFog = RenderSettings.fog;
            originalSunIntensity = RenderSettings.sun ? RenderSettings.sun.intensity : 0f;
            SetMode(clouds ? 2 : 1);
        }

        private void Update()
        {
            if (Time.timeScale > 0f && Keyboard.current?.f7Key.wasPressedThisFrame == true)
                SetMode((mode + 1) % (clouds ? 3 : 2));
        }

        public void SetMode(int next)
        {
            mode = Mathf.Clamp(next, 0, clouds ? 2 : 1);
            bool physical = mode > 0;
            cameraData.SetRenderer(physical ? atmosphereRenderer : 0);
            cameraData.requiresDepthTexture = physical;
            sky.enabled = physical;
            if (clouds)
                clouds.enabled = mode == 2;
            if (RenderSettings.sun)
                RenderSettings.sun.intensity = physical ? 1.72f : originalSunIntensity;
            if (physical)
            {
                RenderSettings.fog = false;
                RenderSettings.ambientMode = AmbientMode.Skybox;
            }
            else
            {
                RenderSettings.skybox = originalSky;
                RenderSettings.ambientMode = originalAmbient;
                RenderSettings.ambientProbe = originalProbe;
                RenderSettings.defaultReflectionMode = originalReflectionMode;
                RenderSettings.customReflectionTexture = originalReflection;
                RenderSettings.fog = originalFog;
                Shader.DisableKeyword("VISUAL_ENVIRONMENT_DYNAMIC_SKY");
            }
            if (mode != 2)
                Shader.DisableKeyword("VOLUMETRIC_CLOUDS");
            status.text = mode switch
            {
                2 => "F7  Céu físico + nuvens",
                1 => "F7  Céu físico",
                _ => "F7  Céu original"
            };
        }

        private void OnDestroy()
        {
            Shader.DisableKeyword("VISUAL_ENVIRONMENT_DYNAMIC_SKY");
            Shader.DisableKeyword("VOLUMETRIC_CLOUDS");
        }
    }
}
