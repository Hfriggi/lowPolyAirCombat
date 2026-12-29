using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LowPolyAirCombat
{
    [AutoStaticsCleanup]
    public sealed partial class FlightLabNavigation : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Button experimental;
        [SerializeField] private UnityEngine.UI.Text experimentalStatus;
        public const string Menu = "FlightLabMenu";
        public const string Coast = "FlightLab";
        public const string Valley = "AmberRange";

        internal static bool UseJsbsim { get; private set; }

        public void ConfigureExperiment(UnityEngine.UI.Button button, UnityEngine.UI.Text status)
        {
            experimental = button;
            experimentalStatus = status;
        }

        private void Start()
        {
            if (experimental && !JsbsimFlightModel.IsAvailable())
            {
                experimental.interactable = false;
                experimentalStatus.text = "Plugin JSBSim não instalado";
            }
        }

        public void FlyCoast() => Load(Coast);
        public void FlyValley() => Load(Valley);
        public void FlyExperimental() => Load(Coast, true);
        public void Quit() => Application.Quit();

        internal static void Load(string scene, bool jsbsim = false)
        {
            UseJsbsim = jsbsim;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(scene);
        }
    }
}
