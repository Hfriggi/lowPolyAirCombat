using UnityEngine;
using UnityEngine.UI;

namespace LowPolyAirCombat
{
    public sealed class FlightHud : MonoBehaviour
    {
        [SerializeField] private FlightAircraft aircraft;
        [SerializeField] private FlightLabSession session;
        [SerializeField] private Text speed, height, heading, throttle, gear, notice, simulation;
        [SerializeField] private RectTransform attitude;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button resume, restart;

        private const float MetresToFeet = 3.28084f;
        private readonly Color warning = new(1f, 0.70f, 0.33f);
        private readonly Color normal = new(0.78f, 0.93f, 0.66f);

        public void Configure(FlightAircraft plane, FlightLabSession lab, Text speedText, Text heightText,
            Text headingText, Text throttleText, Text gearText, Text noticeText, RectTransform attitudeLine,
            GameObject pause, Button resumeButton, Button restartButton, Text simulationText)
        {
            aircraft = plane;
            session = lab;
            speed = speedText;
            height = heightText;
            heading = headingText;
            throttle = throttleText;
            gear = gearText;
            notice = noticeText;
            attitude = attitudeLine;
            pausePanel = pause;
            resume = resumeButton;
            restart = restartButton;
            simulation = simulationText;
        }

        private void Awake()
        {
            resume.onClick.AddListener(() => session.SetPaused(false));
            restart.onClick.AddListener(session.Restart);
        }

        internal void Track(FlightAircraft plane) => aircraft = plane;

        public void ShowPause(bool visible)
        {
            pausePanel.SetActive(visible);
            if (visible && UnityEngine.EventSystems.EventSystem.current)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(resume.gameObject);
        }

        private void LateUpdate()
        {
            speed.text = aircraft.UsingJsbsim ? $"{aircraft.DisplaySpeedKnots:0} KCAS" : $"{aircraft.DisplaySpeedKnots:0} kt";
            if (simulation)
                simulation.transform.parent.gameObject.SetActive(aircraft.UsingJsbsim);
            height.text = $"{(aircraft.Grounded ? 0f : aircraft.HeightAboveGround * MetresToFeet):0} ft";
            int runwayHeading = Mathf.RoundToInt(aircraft.Heading) % 360;
            heading.text = $"{(runwayHeading + 345) % 360:000}      {runwayHeading:000}°      {(runwayHeading + 15) % 360:000}";
            throttle.text = aircraft.Afterburner > 0.01f ? $"PC  {aircraft.Throttle:P0}" : $"Potência  {aircraft.Throttle:P0}";
            gear.text = aircraft.GearDown ? "● Trem baixado" : "○ Trem recolhido";
            attitude.anchoredPosition = new Vector2(0f, -Mathf.Clamp(aircraft.Pitch * 2.4f, -70f, 70f));
            attitude.localRotation = Quaternion.Euler(0f, 0f, aircraft.Roll);
            attitude.gameObject.SetActive(!aircraft.Grounded && !aircraft.Crashed);

            if (!string.IsNullOrEmpty(aircraft.SimulationNotice))
            {
                notice.color = warning;
                notice.text = aircraft.SimulationNotice;
            }
            else if (aircraft.Crashed)
            {
                notice.color = warning;
                notice.text = "Aeronave danificada  ·  R para reiniciar";
            }
            else if (aircraft.Stalled)
            {
                notice.color = warning;
                notice.text = "ESTOL  ·  Abaixe o nariz e ganhe velocidade";
            }
            else if (aircraft.AirbrakeExtended)
            {
                notice.color = normal;
                notice.text = "Freio aerodinâmico";
            }
            else
            {
                notice.color = normal;
                notice.text = aircraft.Grounded && !aircraft.HasFlown && aircraft.Throttle < 0.05f
                    ? "Shift para acelerar  ·  S para erguer o nariz"
                    : "";
            }
        }
    }
}
