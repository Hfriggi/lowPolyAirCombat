using UnityEngine;

namespace LowPolyAirCombat
{
    public sealed class ChaseCamera : MonoBehaviour
    {
        [SerializeField] private Transform aircraft;
        [SerializeField] private LayerMask groundMask;
        private const float DefaultDistance = 33f;
        private const float DefaultElevation = 19f;
        private float yaw, heading, elevation = DefaultElevation, distance = DefaultDistance;

        public void Configure(Transform target, LayerMask groundLayer)
        {
            aircraft = target;
            groundMask = groundLayer;
        }

        private void Start() => Snap();

        internal void Track(Transform target) => aircraft = target;

        public void Orbit(Vector2 degrees)
        {
            yaw = Mathf.Repeat(yaw + degrees.x + 180f, 360f) - 180f;
            elevation = Mathf.Clamp(elevation + degrees.y, -15f, 75f);
        }

        public void Zoom(float steps) => distance = Mathf.Clamp(distance * Mathf.Pow(0.86f, steps), 17f, 94f);

        public void Recenter()
        {
            yaw = 0f;
            elevation = DefaultElevation;
            distance = DefaultDistance;
        }

        public void Snap()
        {
            Recenter();
            Follow(1f, 1f);
        }

        private void LateUpdate() => Follow(1f - Mathf.Exp(-10f * Time.deltaTime), 1f - Mathf.Exp(-6f * Time.deltaTime));

        private void Follow(float positionBlend, float headingBlend)
        {
            if (positionBlend <= 0f)
                return;

            Vector3 forward = aircraft.forward;
            if (forward.x * forward.x + forward.z * forward.z > 0.04f)
                heading = Mathf.LerpAngle(heading, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, headingBlend);

            Vector3 focus = aircraft.position + Vector3.up * 1.7f;
            Vector3 direction = Quaternion.Euler(elevation, heading + yaw, 0f) * Vector3.back;
            Vector3 desired = focus + direction * ObstructionDistance(focus, direction, distance);
            Vector3 position = Vector3.Lerp(transform.position, desired, positionBlend);
            Vector3 offset = position - focus;
            if (offset.sqrMagnitude > 0.1f)
                position = focus + offset.normalized * ObstructionDistance(focus, offset.normalized, offset.magnitude);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus + Vector3.up * 2f - position));
        }

        private float ObstructionDistance(Vector3 focus, Vector3 direction, float maximum) =>
            Physics.SphereCast(focus, 0.55f, direction, out var hit, maximum, groundMask, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0.65f, hit.distance - 0.28f)
                : maximum;
    }
}
