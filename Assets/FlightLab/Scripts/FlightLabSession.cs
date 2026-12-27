using UnityEngine;
using UnityEngine.InputSystem;

namespace LowPolyAirCombat
{
    public sealed class FlightLabSession : MonoBehaviour
    {
        [SerializeField] private FlightAircraft aircraft;
        [SerializeField] private ChaseCamera chaseCamera;
        [SerializeField] private FlightHud hud;

        private bool paused;

        public void Configure(FlightAircraft plane, ChaseCamera chase, FlightHud instruments)
        {
            aircraft = plane;
            chaseCamera = chase;
            hud = instruments;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (keyboard?.escapeKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true)
                SetPaused(!paused);
            if (keyboard?.rKey.wasPressedThisFrame == true || pad?.selectButton.wasPressedThisFrame == true)
                Restart();

            if (paused)
                return;

            if (keyboard?.gKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true)
                aircraft.ToggleGear();

            var stick = pad == null ? Vector2.zero : pad.leftStick.ReadValue();
            float pitch = stick.y;
            float roll = stick.x;
            float yaw = pad == null ? 0f : pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            float throttle = pad == null ? 0f : (pad.dpad.up.isPressed ? 1f : 0f) - (pad.dpad.down.isPressed ? 1f : 0f);
            bool brake = pad?.buttonSouth.isPressed == true;
            if (keyboard != null)
            {
                pitch += Axis(keyboard.sKey.isPressed, keyboard.wKey.isPressed);
                roll += Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed);
                yaw += Axis(keyboard.eKey.isPressed, keyboard.qKey.isPressed);
                throttle += Axis(keyboard.shiftKey.isPressed, keyboard.ctrlKey.isPressed);
                brake |= keyboard.bKey.isPressed;
            }

            aircraft.Controls = new FlightControls(Mathf.Clamp(pitch, -1f, 1f), Mathf.Clamp(roll, -1f, 1f),
                Mathf.Clamp(yaw, -1f, 1f), Mathf.Clamp(throttle, -1f, 1f), brake);
        }

        private static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        public void SetPaused(bool value)
        {
            paused = value;
            Time.timeScale = paused ? 0f : 1f;
            hud.ShowPause(paused);
        }

        public void Restart()
        {
            SetPaused(false);
            aircraft.ResetToRunway();
            chaseCamera.Snap();
        }

        private void OnDisable() => Time.timeScale = 1f;
    }
}
