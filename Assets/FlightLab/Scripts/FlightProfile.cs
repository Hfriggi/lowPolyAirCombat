using UnityEngine;

namespace LowPolyAirCombat
{
    [CreateAssetMenu(menuName = "FlightLab/Perfil de voo")]
    public sealed class FlightProfile : ScriptableObject
    {
        [SerializeField] private string modelId;
        [SerializeField, Range(0.1f, 1f)] private float throttleRate = 0.48f;
        [SerializeField, Range(0.1f, 1f)] private float dryPowerEndsAt = 1f;
        [SerializeField] private bool airbrake;

        internal string ModelId => modelId;
        internal float ThrottleRate => throttleRate;
        internal bool HasAirbrake => airbrake;

        internal float EngineCommand(float power)
        {
            power = Mathf.Clamp01(power);
            return power <= dryPowerEndsAt
                ? power / dryPowerEndsAt
                : 1f + Mathf.InverseLerp(dryPowerEndsAt, 1f, power);
        }

        public void Configure(string model, float dryPowerEnd, bool hasAirbrake)
        {
            modelId = model;
            dryPowerEndsAt = dryPowerEnd;
            airbrake = hasAirbrake;
        }
    }
}
