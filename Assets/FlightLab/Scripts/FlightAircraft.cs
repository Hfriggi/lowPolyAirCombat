using System;
using UnityEngine;

namespace LowPolyAirCombat
{
    public readonly struct FlightControls
    {
        public readonly float Pitch, Roll, Yaw, ThrottleChange;
        public readonly bool Brake;
        public readonly bool Airbrake;

        public FlightControls(float pitch, float roll, float yaw, float throttleChange, bool brake = false, bool airbrake = false)
        {
            Pitch = pitch;
            Roll = roll;
            Yaw = yaw;
            ThrottleChange = throttleChange;
            Brake = brake;
            Airbrake = airbrake;
        }
    }

    [RequireComponent(typeof(Rigidbody))]
    public sealed class FlightAircraft : MonoBehaviour
    {
        [SerializeField] private FlightProfile profile;
        [SerializeField] private LayerMask groundMask;
        [SerializeField] private Transform[] gearVisuals = Array.Empty<Transform>();
        [SerializeField] private Vector3 noseWheel;
        [SerializeField] private Vector3 leftWheel;
        [SerializeField] private Vector3 rightWheel;

        private const float SuspensionTravel = 1.12f;
        private const float Gravity = 9.81f;
        private Rigidbody body;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private bool hadWheelContact;
        private bool awaitingTouchdown;
        private JsbsimFlightModel jsbsim;
        private JsbsimFlightModel.State nativeState;
        private Vector3 nativeOrigin;
        private Vector3 nativePosition;
        private float neutralPitchBias;
        private const float KnotsPerMetrePerSecond = 1.94384f;

        public FlightControls Controls { private get; set; }
        public float Throttle { get; private set; }
        public bool GearDown { get; private set; } = true;
        public bool Grounded { get; private set; }
        public bool Crashed { get; private set; }
        public bool Stalled { get; private set; }
        public int Landings { get; private set; }
        public bool HasFlown { get; private set; }
        public bool UsingJsbsim => jsbsim != null;
        public float Afterburner => UsingJsbsim && nativeState.Afterburning
            ? Mathf.Clamp01(profile.EngineCommand(Throttle) - 1f) : 0f;
        public bool AirbrakeExtended => UsingJsbsim && nativeState.AirbrakePosition > 0.05f;
        public string SimulationNotice { get; private set; }
        public float Speed => UsingJsbsim ? nativeState.Velocity.magnitude : body.linearVelocity.magnitude;
        public float DisplaySpeedKnots => UsingJsbsim ? nativeState.CalibratedKnots : Speed * KnotsPerMetrePerSecond;
        public float VerticalSpeed => UsingJsbsim ? nativeState.Velocity.y : body.linearVelocity.y;
        public float Pitch => Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        public float Roll => Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.up, transform.forward), transform.up, transform.forward);
        public float Heading => Mathf.Repeat(Mathf.Atan2(transform.forward.x, transform.forward.z) * Mathf.Rad2Deg, 360f);
        private Vector3 SimulationPosition => UsingJsbsim ? nativePosition : body.position;
        public float HeightAboveGround => Physics.Raycast(SimulationPosition, Vector3.down, out var hit, 12000f, groundMask)
            ? Mathf.Max(0f, hit.distance)
            : Mathf.Max(0f, SimulationPosition.y);

        private void Awake() => Initialize(useJsbsim: true);
        private void OnDestroy() => jsbsim?.Dispose();

        public void Configure(FlightProfile flightProfile, LayerMask groundLayer, Transform[] gearParts, Vector3 nose, Vector3 left, Vector3 right)
        {
            profile = flightProfile;
            groundMask = groundLayer;
            gearVisuals = gearParts;
            noseWheel = nose;
            leftWheel = left;
            rightWheel = right;
        }

        public void Initialize(bool useJsbsim = false)
        {
            jsbsim?.Dispose();
            jsbsim = null;
            body = GetComponent<Rigidbody>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            if (useJsbsim)
                PrepareJsbsim();
            ResetToRunway();
        }

        private void PrepareJsbsim()
        {
            if (!profile || !JsbsimFlightModel.IsAvailable(profile.ModelId))
            {
                SimulationNotice = "JSBSim indisponível · física do FlightLab";
                return;
            }

            Physics.SyncTransforms();
            nativeOrigin = spawnPosition - Vector3.up * 2.145f;
            if (Physics.Raycast(spawnPosition + Vector3.up, Vector3.down, out var hit, 20f, groundMask))
                nativeOrigin.y = hit.point.y;

            try { jsbsim = new JsbsimFlightModel(profile.ModelId, nativeOrigin, groundMask); }
            catch (InvalidOperationException error) { UseFallback(error); }
        }

        public void ResetToRunway()
        {
            body.isKinematic = true;
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            body.position = spawnPosition;
            body.rotation = spawnRotation;
            Controls = default;
            Throttle = 0f;
            neutralPitchBias = 0f;
            Grounded = true;
            hadWheelContact = true;
            awaitingTouchdown = false;
            Crashed = false;
            Stalled = false;
            Landings = 0;
            HasFlown = false;
            SetGear(true);
            if (UsingJsbsim)
            {
                try
                {
                    nativeState = jsbsim.Reset(spawnRotation.eulerAngles.y, profile.RunwayStartHeight);
                    ApplyNativePose(true);
                    SimulationNotice = null;
                    return;
                }
                catch (InvalidOperationException error) { UseFallback(error); }
            }
            body.isKinematic = false;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.WakeUp();
        }

        private void UseFallback(InvalidOperationException error)
        {
            Debug.LogWarning(error.Message, this);
            jsbsim?.Dispose();
            jsbsim = null;
            SimulationNotice = "Falha ao iniciar JSBSim · física do FlightLab";
        }

        public void ToggleGear()
        {
            if (!Crashed && (!Grounded || !GearDown))
                SetGear(!GearDown);
        }

        private void SetGear(bool down)
        {
            GearDown = down;
            foreach (var part in gearVisuals)
                if (part)
                    part.gameObject.SetActive(down);
        }

        private void FixedUpdate() => Simulate(Controls, Time.fixedDeltaTime);

        public void Simulate(FlightControls input, float step)
        {
            if (Crashed)
                return;

            Throttle = Mathf.Clamp01(Throttle + input.ThrottleChange * (profile ? profile.ThrottleRate : 0.48f) * step);
            if (UsingJsbsim)
            {
                SimulateJsbsim(input, step);
                return;
            }
            var velocity = body.linearVelocity;
            float forwardSpeed = Mathf.Max(0f, Vector3.Dot(velocity, transform.forward));

            float steering = input.Yaw * Mathf.Lerp(28f, 4f, Mathf.InverseLerp(8f, 48f, forwardSpeed));
            bool nose = GearDown && ApplyWheel(noseWheel, 0.24f, input.Brake, steering);
            bool left = GearDown && ApplyWheel(leftWheel, 0.38f, input.Brake);
            bool right = GearDown && ApplyWheel(rightWheel, 0.38f, input.Brake);
            bool wheelContact = nose || left || right;
            if (wheelContact && velocity.y < -11f && !hadWheelContact)
            {
                Crash();
                return;
            }

            TrackContact(wheelContact, left || right);

            ApplyAerodynamics(velocity, forwardSpeed);
            ApplyPilotControl(input, forwardSpeed, nose);
        }

        private void SimulateJsbsim(FlightControls input, float step)
        {
            float previousSink = nativeState.Velocity.y;
            Vector3 previousPosition = nativePosition;
            try
            {
                float pitch = HasFlown && Mathf.Approximately(input.Pitch, 0f)
                    ? profile.LevelPitch(nativeState, step, ref neutralPitchBias)
                    : profile.LimitTurnPull(input.Pitch, Throttle, nativeState);
                var commands = new FlightControls(pitch, input.Roll, input.Yaw, input.ThrottleChange, input.Brake, input.Airbrake);
                nativeState = jsbsim.Advance(commands, profile.EngineCommand(Throttle), GearDown,
                    profile.HasAirbrake && input.Airbrake && HasFlown && !Grounded, step);
            }
            catch (InvalidOperationException error)
            {
                Debug.LogError(error.Message, this);
                SimulationNotice = "Falha no JSBSim · R para reiniciar";
                Crash();
                return;
            }
            ApplyNativePose(false);
            if ((nativeState.Grounded && !hadWheelContact && previousSink < -12f) ||
                (!GearDown && HeightAboveGround < 0.7f) ||
                Physics.Linecast(previousPosition, nativePosition, groundMask, QueryTriggerInteraction.Ignore))
            {
                Crash();
                return;
            }
            TrackContact(nativeState.Grounded, nativeState.Grounded);
            Stalled = HasFlown && !Grounded && nativeState.StallWarning;
        }

        private void ApplyNativePose(bool snap)
        {
            nativePosition = nativeOrigin + nativeState.Offset;
            if (snap)
            {
                transform.SetPositionAndRotation(nativePosition, nativeState.Attitude);
                body.position = nativePosition;
                body.rotation = nativeState.Attitude;
            }
            else
            {
                body.MovePosition(nativePosition);
                body.MoveRotation(nativeState.Attitude);
            }
        }

        private void TrackContact(bool anyWheel, bool landingWheels)
        {
            Grounded = anyWheel;
            if (!Grounded && HeightAboveGround > 5f)
            {
                HasFlown = true;
                awaitingTouchdown = true;
            }
            if (awaitingTouchdown && landingWheels)
            {
                Landings++;
                awaitingTouchdown = false;
            }
            hadWheelContact = anyWheel;
        }

        private bool ApplyWheel(Vector3 mount, float weight, bool brake, float steering = 0f)
        {
            Vector3 point = transform.TransformPoint(mount);
            if (!Physics.Raycast(point, -transform.up, out var hit, SuspensionTravel, groundMask) ||
                Vector3.Dot(hit.normal, transform.up) < 0.45f)
                return false;

            Vector3 wheelVelocity = body.GetPointVelocity(hit.point);
            float compression = SuspensionTravel - hit.distance;
            float load = Mathf.Clamp(weight * body.mass * (compression * 85f - Vector3.Dot(wheelVelocity, hit.normal) * 11f),
                0f, weight * body.mass * Gravity * 5f);
            body.AddForceAtPosition(hit.normal * load, hit.point);

            Vector3 longitudinal = Quaternion.AngleAxis(steering, hit.normal) *
                                   Vector3.ProjectOnPlane(transform.forward, hit.normal).normalized;
            Vector3 lateral = Vector3.Cross(hit.normal, longitudinal);
            Vector3 tireForce = -lateral * Vector3.Dot(wheelVelocity, lateral) * (weight * body.mass * 6f)
                                - longitudinal * Vector3.Dot(wheelVelocity, longitudinal) * (weight * body.mass * (brake ? 2.6f : 0.045f));
            body.AddForceAtPosition(Vector3.ClampMagnitude(tireForce, load * (brake ? 0.95f : 0.65f)), hit.point);
            return true;
        }

        private void ApplyAerodynamics(Vector3 velocity, float forwardSpeed)
        {
            body.AddForce(transform.forward * (Throttle * 12.2f), ForceMode.Acceleration);
            if (forwardSpeed < 1f)
            {
                Stalled = false;
                return;
            }

            Vector3 localVelocity = transform.InverseTransformDirection(velocity);
            float aoa = Mathf.Atan2(-localVelocity.y, forwardSpeed) * Mathf.Rad2Deg;
            float stallFactor = Mathf.InverseLerp(17f, 37f, Mathf.Abs(aoa));
            Stalled = HasFlown && !Grounded && (stallFactor > 0.12f || forwardSpeed < 38f);
            float coefficient = Mathf.Lerp(Mathf.Clamp(0.24f + aoa * 0.080f, -1.25f, 1.42f), Mathf.Sign(aoa) * 0.27f, stallFactor);
            float lift = Gravity * (forwardSpeed * forwardSpeed / 4900f) * coefficient;
            Vector3 liftAxis = Vector3.Cross(velocity.normalized, transform.right).normalized;
            body.AddForce(liftAxis * Mathf.Clamp(lift, -Gravity * 3f, Gravity * 6f), ForceMode.Acceleration);

            float drag = 0.00028f + (GearDown ? 0.00023f : 0f) + coefficient * coefficient * 0.000045f + stallFactor * 0.0011f;
            body.AddForce(-velocity * (velocity.magnitude * drag), ForceMode.Acceleration);
            body.AddForce(-transform.right * (localVelocity.x * 1.4f), ForceMode.Acceleration);
        }

        private void ApplyPilotControl(FlightControls input, float forwardSpeed, bool noseOnGround)
        {
            float authority = Mathf.SmoothStep(0.12f, 1f, Mathf.InverseLerp(14f, 85f, forwardSpeed));
            Vector3 angular = transform.InverseTransformDirection(body.angularVelocity);
            float steering = noseOnGround ? Mathf.Lerp(0.65f, 0.22f, Mathf.InverseLerp(12f, 50f, forwardSpeed)) : 0.40f * authority;
            float roll = Grounded ? 0f : input.Roll * 1.20f * authority;
            float slip = Vector3.Dot(body.linearVelocity, transform.right);
            float coordination = Grounded ? 0f : Mathf.Clamp(slip * 0.055f, -0.6f, 0.6f) * authority;
            Vector3 desired = new(-input.Pitch * 0.72f * authority, input.Yaw * steering + coordination, -roll);
            body.AddRelativeTorque((desired - angular) * 7f, ForceMode.Acceleration);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!UsingJsbsim && (groundMask.value & (1 << collision.gameObject.layer)) != 0)
                Crash();
        }

        private void Crash()
        {
            Crashed = true;
            Stalled = false;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = true;
        }
    }
}
