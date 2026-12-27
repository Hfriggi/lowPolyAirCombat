using UnityEngine;

namespace LowPolyAirCombat
{
    public sealed class ChaseCamera : MonoBehaviour
    {
        [SerializeField] private Transform aircraft;
        [SerializeField] private LayerMask groundMask;

        public void Configure(Transform target, LayerMask groundLayer)
        {
            aircraft = target;
            groundMask = groundLayer;
        }

        private void Start() => Snap();

        public void Snap() => Follow(1f);

        private void LateUpdate() => Follow(1f - Mathf.Exp(-7f * Time.deltaTime));

        private void Follow(float factor)
        {
            Vector3 position = aircraft.position;
            Vector3 forward = aircraft.forward;
            Vector3 desired = position - forward * 29f + Vector3.up * 9f;
            if (Physics.Raycast(desired + Vector3.up * 80f, Vector3.down, out var ground, 180f, groundMask))
                desired.y = Mathf.Max(desired.y, ground.point.y + 3.5f);

            transform.position = Vector3.Lerp(transform.position, desired, factor);
            Vector3 lookAt = position + forward * 11f + Vector3.up * 1.8f;
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(lookAt - transform.position, Vector3.up), factor);
        }
    }
}
