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
        [SerializeField, Min(0.5f)] private float runwayStartHeight = 2.42f;
        [SerializeField, Min(0f)] private float sustainedTurnMinKnots;
        [SerializeField, Range(6f, 18f)] private float sustainedTurnAlphaLimit = 11f;

        internal string ModelId => modelId;
        internal float ThrottleRate => throttleRate;
        internal bool HasAirbrake => airbrake;
        internal float RunwayStartHeight => runwayStartHeight > 0f ? runwayStartHeight : 2.42f;

        internal float EngineCommand(float power)
        {
            power = Mathf.Clamp01(power);
            return power <= dryPowerEndsAt
                ? power / dryPowerEndsAt
                : 1f + Mathf.InverseLerp(dryPowerEndsAt, 1f, power);
        }

        internal float LimitTurnPull(float pull, float power, JsbsimFlightModel.State state)
        {
            if (pull <= 0f || sustainedTurnMinKnots <= 0f || !state.Afterburning || power < 0.95f
                || state.Grounded || state.CalibratedKnots <= sustainedTurnMinKnots)
                return pull;

            float bank = Mathf.Abs(state.RollDegrees);
            float bankBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 43f, bank))
                * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(88f, 69f, bank));
            float speedBlend = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(sustainedTurnMinKnots, sustainedTurnMinKnots + 22f, state.CalibratedKnots));
            // Limit excess angle of attack and nose-up climb; do not add thrust or force a turn rate.
            float climbingCorrection = Mathf.Max(0f, state.Velocity.y - 1.5f) * 0.26f;
            float permitted = Mathf.Clamp((sustainedTurnAlphaLimit - state.AngleOfAttackDegrees) * 0.20f
                - climbingCorrection, -0.25f, 1f);
            return Mathf.Lerp(pull, Mathf.Min(pull, permitted), bankBlend * speedBlend);
        }

        public void Configure(string model, float dryPowerEnd, bool hasAirbrake, float turnAssistMinKnots = 0f,
            float runwayHeight = 2.42f, float turnAssistAlpha = 11f)
        {
            modelId = model;
            dryPowerEndsAt = dryPowerEnd;
            airbrake = hasAirbrake;
            runwayStartHeight = runwayHeight;
            sustainedTurnMinKnots = turnAssistMinKnots;
            sustainedTurnAlphaLimit = turnAssistAlpha;
        }
    }
}
