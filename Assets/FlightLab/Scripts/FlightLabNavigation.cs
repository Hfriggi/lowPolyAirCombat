using System;
using System.Linq;
using UnityEngine;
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

        [SerializeField] private FlightAircraftOption[] roster;
        [SerializeField] private Button[] aircraftButtons;
        [SerializeField] private Transform previewPoint;
        private GameObject preview;

        internal static string SelectedAircraft { get; private set; } = "f15";

        public void Configure(FlightAircraftOption[] aircraft, Button[] buttons, Transform previewAnchor)
        {
            roster = aircraft;
            aircraftButtons = buttons;
            previewPoint = previewAnchor;
        }

        private void Awake() => SelectAircraft(SelectedAircraft);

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

        public void FlyCoast() => Load(Coast);
        public void FlyValley() => Load(Valley);
        public void Quit() => Application.Quit();

        internal static void Load(string scene)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(scene);
        }
    }
}
