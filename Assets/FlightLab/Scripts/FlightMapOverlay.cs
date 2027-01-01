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
        [SerializeField] private Text title, legend;
        [SerializeField] private RawImage chart;
        private float extent = HalfExtent;
        private Texture2D generatedChart;

        public void Configure(FlightAircraft plane, RectTransform aircraftMarker, Text status, RawImage chartImage,
            Text regionTitle, Text chartLegend)
        {
            aircraft = plane;
            marker = aircraftMarker;
            positionStatus = status;
            chart = chartImage;
            title = regionTitle;
            legend = chartLegend;
        }

        internal void UseMapPack(MapPack pack, MapPack.Airport departure)
        {
            extent = pack.Data.region.gameSideM / 2f;
            title.text = pack.Data.displayName;
            legend.text = departure == null ? "▲ Você     M / Esc  Fechar" : $"▲ Você     ━ {departure.Label}     M / Esc  Fechar";
            const int size = 384;
            generatedChart = new Texture2D(size, size, TextureFormat.RGBA32, false);
            generatedChart.name = "Carta esquemática MapPack";
            generatedChart.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            var ground = new Color32(24, 47, 54, 255);
            var grid = new Color32(43, 72, 77, 255);
            int side = pack.Data.region.tilesPerSide;
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
                pixels[z * size + x] = side <= 48 &&
                    (x * side % size < side || z * side % size < side) ? grid : ground;
            foreach (var airport in pack.Data.airports)
            {
                int x = Mathf.RoundToInt(Mathf.InverseLerp(-extent, extent, airport.x) * (size - 1));
                int z = Mathf.RoundToInt(Mathf.InverseLerp(-extent, extent, airport.z) * (size - 1));
                float angle = airport.heading * Mathf.Deg2Rad;
                int radius = Mathf.Clamp(Mathf.CeilToInt(airport.lengthM / (extent * 2f) * size / 2f), 3, size / 2);
                var color = airport == departure ? new Color32(247, 195, 112, 255) : new Color32(167, 202, 202, 255);
                for (int n = -radius; n <= radius; n++)
                {
                    int col = x + Mathf.RoundToInt(n * Mathf.Sin(angle));
                    int row = z + Mathf.RoundToInt(n * Mathf.Cos(angle));
                    if (col >= 0 && col < size && row >= 0 && row < size)
                        pixels[row * size + col] = color;
                }
            }
            generatedChart.SetPixels32(pixels);
            generatedChart.Apply(false, true);
            chart.texture = generatedChart;
        }

        private void OnDestroy()
        {
            if (generatedChart)
                Destroy(generatedChart);
        }

        internal void Track(FlightAircraft plane) => aircraft = plane;

        private void LateUpdate()
        {
            Vector3 p = aircraft.transform.position;
            float u = Mathf.InverseLerp(-extent, extent, p.x);
            float v = Mathf.InverseLerp(-extent, extent, p.z);
            var point = new Vector2(Mathf.Clamp(u, 0.025f, 0.975f), Mathf.Clamp(v, 0.025f, 0.975f));
            marker.anchorMin = marker.anchorMax = point;
            marker.anchoredPosition = Vector2.zero;
            marker.localRotation = Quaternion.Euler(0f, 0f, -aircraft.Heading);
            positionStatus.text = Mathf.Abs(p.x) > extent || Mathf.Abs(p.z) > extent
                ? "Fora da área do mapa"
                : $"Rumo  {Mathf.RoundToInt(aircraft.Heading) % 360:000}°";
        }
    }
}
