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

        // Per-flight state, not part of the shared profile asset.
        internal struct PitchTrim
        {
            internal float TargetPath, Bias, LastCommand;
            internal bool PilotMoved;
        }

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

        internal float PitchCommand(float input, float power, bool airborne, JsbsimFlightModel.State state,
            float step, ref PitchTrim trimState)
        {
            if (!neutralLevelTrim)
                return LimitTurnPull(input, power, state);
            if (!airborne || state.Grounded)
            {
                trimState = default;
                return input;
            }

            float speed = state.CalibratedKnots;
            var velocity = state.Velocity;
            float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            float flightPath = Mathf.Atan2(velocity.y, horizontalSpeed) * Mathf.Rad2Deg;
            if (Mathf.Abs(input) > 0.02f)
            {
                trimState.PilotMoved = true;
                // Don't drive into high alpha with full digital pull. Still allow immediate push to recover.
                float pullLimit = Mathf.Clamp(0.42f + (14f - state.AngleOfAttackDegrees) * 0.075f, 0.12f, 1f);
                trimState.LastCommand = Mathf.Min(pullLimit, input);
                return trimState.LastCommand;
            }

            if (trimState.PilotMoved)
            {
                trimState.TargetPath = Mathf.Abs(flightPath) < 2f ? 0f : Mathf.Clamp(flightPath, -60f, 60f);
                trimState.Bias = 0f;
                trimState.PilotMoved = false;
            }

            float bankBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(45f, 20f, Mathf.Abs(state.RollDegrees)));
            float weight = bankBlend * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(165f, 225f, speed));
            float command = 0f;
            if (weight > 0f && !state.StallWarning)
            {
                float pathError = flightPath - trimState.TargetPath;
                float speedRatio = 170f / speed;
                // Estimate trim for the simcade airframe, then correct drift around the commanded path.
                float alpha = Mathf.Clamp((0.70f * speedRatio * speedRatio - 0.15f) / 4.5f, -0.035f, 0.18f);
                float equilibrium = (0.52f * alpha - 0.04f) / 0.22f;
                trimState.Bias = Mathf.Abs(pathError) < 2f
                    ? Mathf.Clamp(trimState.Bias - pathError * 0.012f * step * weight, -0.12f, 0.12f)
                    : Mathf.MoveTowards(trimState.Bias, 0f, 0.06f * step);
                command = weight * Mathf.Clamp(equilibrium + trimState.Bias - 0.024f * pathError, -0.65f, 0.45f);
            }

            trimState.LastCommand = Mathf.Lerp(trimState.LastCommand, command, 1f - Mathf.Exp(-5.5f * step));
            return trimState.LastCommand;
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
