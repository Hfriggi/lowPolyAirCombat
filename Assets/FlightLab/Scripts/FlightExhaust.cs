using UnityEngine;

namespace LowPolyAirCombat
{
    public sealed class FlightExhaust : MonoBehaviour
    {
        private static readonly int Heat = Shader.PropertyToID("_Heat");
        [SerializeField] private FlightAircraft aircraft;
        [SerializeField] private MeshRenderer[] plumes;
        private MaterialPropertyBlock properties;
        private float burn;

        public void Configure(FlightAircraft plane, MeshRenderer[] exhausts)
        {
            aircraft = plane;
            plumes = exhausts;
        }

        private void Awake() => properties = new MaterialPropertyBlock();

        private void LateUpdate()
        {
            float target = aircraft.Crashed ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 0.99f, aircraft.Throttle));
            burn = Mathf.MoveTowards(burn, target, Time.deltaTime * 2.8f);
            for (int i = 0; i < plumes.Length; i++)
            {
                var plume = plumes[i];
                plume.enabled = burn > 0.025f;
                if (!plume.enabled)
                    continue;

                float flicker = 1f + Mathf.Sin(Time.time * 29f + i * 2.7f) * 0.09f;
                plume.transform.localScale = new Vector3(0.72f + burn * 0.27f, 0.72f + burn * 0.27f,
                    Mathf.Lerp(0.28f, 1.22f, burn) * flicker);
                properties.SetFloat(Heat, burn);
                plume.SetPropertyBlock(properties);
            }
        }
    }
}
