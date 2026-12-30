using UnityEngine;
using UnityEngine.UI;

namespace LowPolyAirCombat
{
    public sealed class FlightMapOverlay : MonoBehaviour
    {
        public const float HalfExtent = 3500f;
        [SerializeField] private FlightAircraft aircraft;
        [SerializeField] private RectTransform marker;
        [SerializeField] private Text positionStatus;

        public void Configure(FlightAircraft plane, RectTransform aircraftMarker, Text status)
        {
            aircraft = plane;
            marker = aircraftMarker;
            positionStatus = status;
        }

        internal void Track(FlightAircraft plane) => aircraft = plane;

        private void LateUpdate()
        {
            Vector3 p = aircraft.transform.position;
            float u = Mathf.InverseLerp(-HalfExtent, HalfExtent, p.x);
            float v = Mathf.InverseLerp(-HalfExtent, HalfExtent, p.z);
            var point = new Vector2(Mathf.Clamp(u, 0.025f, 0.975f), Mathf.Clamp(v, 0.025f, 0.975f));
            marker.anchorMin = marker.anchorMax = point;
            marker.anchoredPosition = Vector2.zero;
            marker.localRotation = Quaternion.Euler(0f, 0f, -aircraft.Heading);
            positionStatus.text = Mathf.Abs(p.x) > HalfExtent || Mathf.Abs(p.z) > HalfExtent
                ? "Fora da área do mapa"
                : $"Rumo  {Mathf.RoundToInt(aircraft.Heading) % 360:000}°";
        }
    }
}
