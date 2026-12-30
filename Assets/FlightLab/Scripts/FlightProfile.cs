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
        [SerializeField] private bool neutralLevelTrim;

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
            // The assist can soften a pull, but never cancel it or push in the opposite direction.
            float climbingCorrection = Mathf.Max(0f, state.Velocity.y - 1.5f) * 0.26f;
            float permitted = Mathf.Clamp((sustainedTurnAlphaLimit - state.AngleOfAttackDegrees) * 0.20f
                - climbingCorrection, pull * 0.50f, pull);
            return Mathf.Lerp(pull, permitted, bankBlend * speedBlend);
        }

        internal float LevelPitch(JsbsimFlightModel.State state, float step, ref float trimBias)
        {
            if (!neutralLevelTrim || state.Grounded || state.StallWarning)
                return 0f;

            float speed = state.CalibratedKnots;
            float bankBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(45f, 20f, Mathf.Abs(state.RollDegrees)));
            float weight = bankBlend * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(165f, 225f, speed));
            if (weight <= 0f)
                return 0f;

            var velocity = state.Velocity;
            float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            float flightPath = Mathf.Atan2(velocity.y, horizontalSpeed) * Mathf.Rad2Deg;
            float speedRatio = 170f / speed;
            // Estimate level-flight trim for the simcade airframe, then correct residual climb or sink.
            float alpha = Mathf.Clamp((0.70f * speedRatio * speedRatio - 0.15f) / 4.5f, -0.035f, 0.18f);
            float trim = (0.52f * alpha - 0.04f) / 0.22f;
            // Learn only the near-level bias; don't accumulate trim during a deliberate climb or dive.
            trimBias = Mathf.Abs(flightPath) < 2f
                ? Mathf.Clamp(trimBias - flightPath * 0.012f * step * weight, -0.12f, 0.12f)
                : Mathf.MoveTowards(trimBias, 0f, 0.06f * step);
            return weight * Mathf.Clamp(trim + trimBias - 0.037f * flightPath, -0.65f, 0.45f);
        }

        public void Configure(string model, float dryPowerEnd, bool hasAirbrake, float turnAssistMinKnots = 0f,
            float runwayHeight = 2.42f, float turnAssistAlpha = 11f, bool levelTrim = false)
        {
            modelId = model;
            dryPowerEndsAt = dryPowerEnd;
            airbrake = hasAirbrake;
            runwayStartHeight = runwayHeight;
            sustainedTurnMinKnots = turnAssistMinKnots;
            sustainedTurnAlphaLimit = turnAssistAlpha;
            neutralLevelTrim = levelTrim;
        }
    }
}
