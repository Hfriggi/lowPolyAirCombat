using UnityEngine;
using UnityEngine.InputSystem;

namespace LowPolyAirCombat
{
    [DefaultExecutionOrder(-100)]
    public sealed class FlightLabSession : MonoBehaviour
    {
        [SerializeField] private FlightAircraft aircraft;
        [SerializeField] private ChaseCamera chaseCamera;
        [SerializeField] private FlightHud hud;
        [SerializeField] private FlightMapOverlay map;
        [SerializeField] private FlightAircraftOption[] roster;

        private enum Overlay { None, Pause, Map }
        private Overlay overlay;

        public void Configure(FlightAircraft plane, ChaseCamera chase, FlightHud instruments, FlightMapOverlay navigation,
            FlightAircraftOption[] options)
        {
            aircraft = plane;
            chaseCamera = chase;
            hud = instruments;
            map = navigation;
            roster = options;
        }

        private void Awake()
        {
            var selected = System.Array.Find(roster, option => option.Id == FlightLabNavigation.SelectedAircraft);
            if (selected is null || !selected.Prefab)
                return;

            var defaultAircraft = aircraft;
            defaultAircraft.gameObject.SetActive(false);
            aircraft = Instantiate(selected.Prefab, defaultAircraft.transform.position, defaultAircraft.transform.rotation);
            aircraft.name = selected.Label + " · Aeronave";
            chaseCamera.Track(aircraft.transform);
            hud.Track(aircraft);
            map.Track(aircraft);
            Destroy(defaultAircraft.gameObject);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (keyboard?.escapeKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true)
                Show(overlay == Overlay.None ? Overlay.Pause : Overlay.None);
            if (keyboard?.mKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true)
                Show(overlay == Overlay.Map ? Overlay.None : Overlay.Map);
            if (keyboard?.rKey.wasPressedThisFrame == true || pad?.selectButton.wasPressedThisFrame == true)
                Restart();

            if (overlay != Overlay.None)
                return;

            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Vector2 motion = mouse.delta.ReadValue();
                    chaseCamera.Orbit(new Vector2(motion.x, -motion.y) * 0.22f);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    chaseCamera.Zoom(Mathf.Sign(scroll));
            }
            if (pad != null)
            {
                Vector2 orbit = pad.rightStick.ReadValue();
                chaseCamera.Orbit(new Vector2(orbit.x, -orbit.y) * (125f * Time.deltaTime));
            }
            if (keyboard?.cKey.wasPressedThisFrame == true || pad?.rightStickButton.wasPressedThisFrame == true)
                chaseCamera.Recenter();

            if (keyboard?.gKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true)
                aircraft.ToggleGear();

            var stick = pad == null ? Vector2.zero : pad.leftStick.ReadValue();
            float pitch = stick.y;
            float roll = stick.x;
            float yaw = pad == null ? 0f : pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            float throttle = pad == null ? 0f : (pad.dpad.up.isPressed ? 1f : 0f) - (pad.dpad.down.isPressed ? 1f : 0f);
            bool brake = pad?.buttonSouth.isPressed == true;
            bool airbrake = pad?.leftShoulder.isPressed == true;
            if (keyboard != null)
            {
                if (keyboard.sKey.isPressed || keyboard.wKey.isPressed)
                    pitch = Axis(keyboard.sKey.isPressed, keyboard.wKey.isPressed);
                roll += Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed);
                yaw += Axis(keyboard.eKey.isPressed, keyboard.qKey.isPressed);
                throttle += Axis(keyboard.shiftKey.isPressed, keyboard.ctrlKey.isPressed);
                brake |= keyboard.bKey.isPressed;
                airbrake |= keyboard.vKey.isPressed;
            }

            aircraft.Controls = new FlightControls(Mathf.Clamp(pitch, -1f, 1f), Mathf.Clamp(roll, -1f, 1f),
                Mathf.Clamp(yaw, -1f, 1f), Mathf.Clamp(throttle, -1f, 1f), brake, airbrake);
        }

        private static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        public void SetPaused(bool value) => Show(value ? Overlay.Pause : Overlay.None);

        private void Show(Overlay next)
        {
            overlay = next;
            bool frozen = next != Overlay.None;
            aircraft.Controls = default;
            Time.timeScale = frozen ? 0f : 1f;
            AudioListener.pause = frozen;
            hud.ShowPause(next == Overlay.Pause);
            map.gameObject.SetActive(next == Overlay.Map);
        }

        public void ReturnToMenu() => FlightLabNavigation.Load(FlightLabNavigation.Menu);

        public void Restart()
        {
            SetPaused(false);
            aircraft.ResetToRunway();
            chaseCamera.Snap();
            aircraft.GetComponent<FlightSound>().SyncEvents();
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }
}
