using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LowPolyAirCombat
{
    [Serializable]
    public sealed class FlightAircraftOption
    {
        [SerializeField] private string id;
        [SerializeField] private string label;
        [SerializeField] private GameObject visual;
        [SerializeField] private FlightAircraft prefab;

        public string Id => id;
        public string Label => label;
        public GameObject Visual => visual;
        public FlightAircraft Prefab => prefab;

        public FlightAircraftOption(string id, string label, GameObject visual, FlightAircraft prefab = null)
        {
            this.id = id;
            this.label = label;
            this.visual = visual;
            this.prefab = prefab;
        }
    }

    public sealed class FlightLabNavigation : MonoBehaviour
    {
        public const string Menu = "FlightLabMenu";
        public const string Coast = "FlightLab";
        public const string Valley = "AmberRange";
        public const string Custom = "MapPackFlight";

        [SerializeField] private FlightAircraftOption[] roster;
        [SerializeField] private Button[] aircraftButtons;
        [SerializeField] private Transform previewPoint;
        [SerializeField] private RectTransform mapList;
        [SerializeField] private Button mapRow, launch, previousAirport, nextAirport;
        [SerializeField] private ScrollRect listScroll;
        [SerializeField] private Text aircraftLabel, mapLabel, departureLabel, feedback;
        [SerializeField] private Texture2D coastChart, valleyChart, packIcon;
        private readonly List<Button> rows = new();
        private readonly List<MapPack> packs = new();
        private readonly List<Texture2D> mapThumbnails = new();
        private GameObject preview;
        private int mapIndex, airportIndex;
        private static string selectedMap = Coast;
        private static string selectedAirport;
        private static string loadFailure;
        private static (MapPack Pack, MapPack.Airport Airport) pendingFlight;

        internal static string SelectedAircraft { get; private set; } = "f15";

        public void Configure(FlightAircraftOption[] aircraft, Button[] buttons, Transform previewAnchor,
            ScrollRect scroll, RectTransform list, Button row, Button fly, Button previous, Button next,
            Text selectedPlane, Text region, Text departure, Text status, Texture2D coast, Texture2D valley, Texture2D icon)
        {
            roster = aircraft;
            aircraftButtons = buttons;
            previewPoint = previewAnchor;
            listScroll = scroll;
            mapList = list;
            mapRow = row;
            launch = fly;
            previousAirport = previous;
            nextAirport = next;
            aircraftLabel = selectedPlane;
            mapLabel = region;
            departureLabel = departure;
            feedback = status;
            coastChart = coast;
            valleyChart = valley;
            packIcon = icon;
        }

        private void Start()
        {
            SelectAircraft(SelectedAircraft);
            RefreshMaps();
        }

        public void SelectAircraft(string id)
        {
            int index = Array.FindIndex(roster, option => option.Id == id);
            if (index < 0)
                index = 0;
            var selected = roster[index];
            if (preview && SelectedAircraft == selected.Id)
                return;
            SelectedAircraft = selected.Id;
            if (preview)
            {
                preview.SetActive(false);
                Destroy(preview);
            }
            preview = Instantiate(selected.Visual, previewPoint, false);
            preview.name = selected.Label;
            aircraftLabel.text = selected.Label;
            float wheelHeight = preview.GetComponentsInChildren<MeshRenderer>()
                .Min(mesh => mesh.bounds.min.y);
            preview.transform.position += Vector3.up * (previewPoint.position.y - wheelHeight);
            for (int i = 0; i < aircraftButtons.Length; i++)
            {
                var colors = aircraftButtons[i].colors;
                colors.normalColor = i == index ? new Color(0.60f, 0.92f, 0.72f) : new Color(0.74f, 0.76f, 0.76f);
                colors.selectedColor = i == index ? new Color(0.72f, 1f, 0.82f) : new Color(1f, 0.97f, 0.88f);
                aircraftButtons[i].colors = colors;
            }
        }

        public void RefreshMaps()
        {
            var current = EventSystem.current;
            bool focusInList = current && current.currentSelectedGameObject &&
                current.currentSelectedGameObject.transform.IsChildOf(mapList);
            foreach (var row in rows)
            {
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }
            rows.Clear();
            ReleaseMapThumbnails();
            packs.Clear();
            var errors = new List<string>();
            packs.AddRange(MapPack.Discover(errors));
            AddMap("Ilha da Bruma", "Pista costeira", coastChart);
            AddMap("Serra Âmbar", "Pista no vale", valleyChart);
            var fallbackIcon = packIcon ? packIcon : Texture2D.grayTexture;
            foreach (var pack in packs)
            {
                var thumbnail = pack.LoadThumbnail();
                if (thumbnail)
                    mapThumbnails.Add(thumbnail);
                AddMap(pack.Data.displayName, $"MapPack  ·  {pack.Data.region.gameSideM / 1000f:0.##} km de lado",
                    thumbnail ? thumbnail : fallbackIcon);
            }
            int customIndex = packs.FindIndex(pack => pack.Data.mapId == selectedMap);
            int target = selectedMap == Valley ? 1 : customIndex >= 0 ? customIndex + 2 : 0;
            SelectMap(target);
            foreach (string error in errors)
                AddRow(error, "Pacote indisponível", null, null);
            feedback.text = loadFailure ?? (errors.Count == 0 ? "" : $"{errors.Count} pacote(s) indisponível(is). Consulte a lista.");
            loadFailure = null;
            Canvas.ForceUpdateCanvases();
            listScroll.verticalNormalizedPosition = rows.Count > 1 ? 1f - (float)target / (rows.Count - 1) : 1f;
            if (focusInList)
                current.SetSelectedGameObject(rows[target].gameObject);
        }

        private void OnDestroy() => ReleaseMapThumbnails();

        private void ReleaseMapThumbnails()
        {
            foreach (var texture in mapThumbnails)
                Destroy(texture);
            mapThumbnails.Clear();
        }

        private void AddMap(string label, string description, Texture2D icon)
        {
            int index = rows.Count;
            AddRow(label, description, icon, () => SelectMap(index));
        }

        private void AddRow(string label, string description, Texture2D icon, UnityEngine.Events.UnityAction select)
        {
            var row = Instantiate(mapRow, mapList);
            row.name = label;
            var labels = row.GetComponentsInChildren<Text>(true);
            labels[0].text = label;
            labels[1].text = description;
            var picture = row.GetComponentInChildren<RawImage>(true);
            picture.enabled = icon;
            picture.texture = icon;
            row.interactable = select != null;
            if (select != null)
                row.onClick.AddListener(select);
            rows.Add(row);
            row.gameObject.SetActive(true);
        }

        private void SelectMap(int index)
        {
            string key = index == 0 ? Coast : index == 1 ? Valley : packs[index - 2].Data.mapId;
            if (selectedMap != key)
                selectedAirport = null;
            selectedMap = key;
            mapIndex = index;
            airportIndex = index < 2 ? 0 :
                Mathf.Max(0, Array.FindIndex(packs[index - 2].Data.airports, airport => airport.id == selectedAirport));
            for (int i = 0; i < rows.Count; i++)
            {
                var colors = rows[i].colors;
                colors.normalColor = i == index ? new Color(.72f, 1f, .91f) : new Color(.75f, .8f, .82f);
                rows[i].colors = colors;
            }
            mapLabel.text = index == 0 ? "Ilha da Bruma" : index == 1 ? "Serra Âmbar" : packs[index - 2].Data.displayName;
            UpdateDeparture();
        }

        public void PreviousAirport() => ChangeAirport(-1);
        public void NextAirport() => ChangeAirport(1);

        private void ChangeAirport(int step)
        {
            if (mapIndex < 2 || packs[mapIndex - 2].Data.airports.Length < 2)
                return;
            int count = packs[mapIndex - 2].Data.airports.Length;
            airportIndex = (airportIndex + step + count) % count;
            UpdateDeparture();
        }

        private void UpdateDeparture()
        {
            var airports = mapIndex < 2 ? Array.Empty<MapPack.Airport>() : packs[mapIndex - 2].Data.airports;
            var airport = airports.Length == 0 ? null : airports[airportIndex];
            selectedAirport = airport?.id;
            previousAirport.gameObject.SetActive(airports.Length > 1);
            nextAirport.gameObject.SetActive(airports.Length > 1);
            departureLabel.text = airport != null ? $"{airport.Label}  ·  {airport.lengthM:0} m\n{airport.displayName}"
                : mapIndex < 2 ? "Partida na pista" : "Partida no terreno · sem pista cadastrada";
        }

        public void Launch()
        {
            launch.interactable = false;
            if (mapIndex < 2)
            {
                Load(mapIndex == 0 ? Coast : Valley);
                return;
            }
            var pack = packs[mapIndex - 2];
            pendingFlight = (pack, pack.Data.airports.Length == 0 ? null : pack.Data.airports[airportIndex]);
            Load(Custom);
        }

        internal static (MapPack Pack, MapPack.Airport Airport) TakeMapPackFlight()
        {
            var flight = pendingFlight;
            pendingFlight = default;
            return flight;
        }

        internal static void ReportMapFailure(string error) => loadFailure = error;

        public void Quit() => Application.Quit();

        internal static void Load(string scene)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(scene);
        }
    }
}
