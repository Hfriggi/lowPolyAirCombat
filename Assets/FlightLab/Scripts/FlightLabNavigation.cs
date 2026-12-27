using UnityEngine;
using UnityEngine.SceneManagement;

namespace LowPolyAirCombat
{
    public sealed class FlightLabNavigation : MonoBehaviour
    {
        public const string Menu = "FlightLabMenu";
        public const string Coast = "FlightLab";
        public const string Valley = "AmberRange";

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
