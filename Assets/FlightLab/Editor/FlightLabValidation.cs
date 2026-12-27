using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace LowPolyAirCombat.Editor
{
    public static class FlightLabValidation
    {
        private const float Step = 0.02f;

        public static void PrepareValidateBuild()
        {
            FlightLabSetup.PrepareBatch();
            ValidateMenu();
            foreach (string path in new[] { FlightLabSetup.CoastPath, FlightLabSetup.ValleyPath })
            {
                EditorSceneManager.OpenScene(path);
                ValidateVisuals();
                ValidateFlight();
            }
            EditorSceneManager.OpenScene(FlightLabSetup.MenuPath);
            FlightLabSetup.BuildWindows();
        }

        private static void ValidateMenu()
        {
            var menu = UnityEngine.Object.FindFirstObjectByType<FlightLabNavigation>();
            if (!menu)
                throw new InvalidOperationException("Não há navegação de menu na cena inicial.");
            var buttons = menu.GetComponentsInChildren<Button>();
            if (buttons.Length != 3 || buttons.Any(button => button.onClick.GetPersistentEventCount() != 1) ||
                menu.GetComponentsInChildren<RawImage>().Count(picture => picture.texture) != 2)
                throw new InvalidOperationException("O menu não tem dois mapas e ações configuradas.");
            Debug.Log("FLIGHTLAB CHECK: menu com os dois destinos e botão de saída.");
        }

        private static void ValidateVisuals()
        {
            var plane = UnityEngine.Object.FindFirstObjectByType<FlightAircraft>();
            var visual = plane.transform.Find("F-15E");
            var nose = visual.Find("Nose");
            var wheel = visual.GetComponentsInChildren<Transform>().Single(part => part.name == "GearNoseWheel");
            float runway = FlightLabTerrain.Surface;
            Vector3 noseOffset = plane.transform.InverseTransformPoint(nose.position);
            float wheelBottom = wheel.GetComponent<MeshRenderer>().bounds.min.y;
            if (noseOffset.z < 7f || Mathf.Abs(noseOffset.y) > 1f || Mathf.Abs(wheelBottom - runway) > 0.24f)
                throw new InvalidOperationException($"O F-15E não está alinhado com a pista: nariz {noseOffset}, roda a {wheelBottom - runway:0.00} m da superfície.");

            Physics.SyncTransforms();
            if (!Physics.Raycast(new Vector3(650f, 600f, 0f), Vector3.down, out var terrain, 650f,
                    FlightLabTerrain.GroundMask) || terrain.collider is not MeshCollider)
                throw new InvalidOperationException("O terreno fora da pista não tem colisão válida.");

            var texture = AircraftImporter.FindPalette(visual.gameObject);
            if (!texture || !texture.isReadable || texture.GetPixels32().Distinct().Take(4).Count() < 4)
                throw new InvalidOperationException("A paleta do F-15E não contém seus pixels.");

            var hud = UnityEngine.Object.FindFirstObjectByType<FlightHud>();
            if (!hud.GetComponentInChildren<FlightMapOverlay>(true) ||
                !plane.GetComponent<FlightSound>() || !plane.GetComponent<FlightExhaust>() ||
                !Camera.main.GetComponent<AudioListener>() || !Camera.main.GetComponent<ChaseCamera>())
                throw new InvalidOperationException("O mapa, áudio, efeitos ou câmera do voo não foram configurados.");
            foreach (var graphic in hud.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                if (!graphic.material || graphic.material.shader.name != "UI/Default" ||
                    !AssetDatabase.Contains(graphic.material))
                    throw new InvalidOperationException($"Elemento do HUD sem material incluído na build: {graphic.name}.");

            Debug.Log("FLIGHTLAB CHECK: modelo alinhado, paleta com pixels e material do HUD persistente.");
        }

        [MenuItem("FlightLab/Validar voo")]
        public static void ValidateFlight()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Saia do modo Play antes de validar a física.");
            var plane = UnityEngine.Object.FindFirstObjectByType<FlightAircraft>();
            if (!plane)
                throw new InvalidOperationException("Abra a cena FlightLab antes de validar.");

            var body = plane.GetComponent<Rigidbody>();
            var originalMode = Physics.simulationMode;
            var originalInterpolation = body.interpolation;
            try
            {
                body.interpolation = RigidbodyInterpolation.None;
                Physics.simulationMode = SimulationMode.Script;
                plane.Initialize();
                Physics.SyncTransforms();

                var spawn = body.position;
                for (int i = 0; i < 250; i++)
                    Tick(plane, new FlightControls(0f, 0f, 0f, 1f));
                Require(plane.Grounded && plane.Speed > 35f && body.position.z > spawn.z + 70f, "corrida na pista", plane);
                Debug.Log($"FLIGHTLAB CHECK: corrida na pista ({plane.Speed:0.0} m/s).");

                for (int i = 0; i < 600 && !plane.HasFlown; i++)
                    Tick(plane, new FlightControls(TrimPitch(plane, 11f), 0f, 0f, 1f));
                Require(plane.HasFlown && !plane.Crashed, "decolagem", plane);
                Debug.Log($"FLIGHTLAB CHECK: decolagem ({plane.Speed:0.0} m/s, {plane.HeightAboveGround:0.0} m AGL).");

                plane.ToggleGear();
                Require(!plane.GearDown, "recolhimento do trem", plane);
                for (int i = 0; i < 280; i++)
                {
                    float roll = Mathf.Clamp((34f + plane.Roll) * 0.065f, -1f, 1f);
                    Tick(plane, new FlightControls(TrimPitch(plane, 8f), roll, 0f, 1f));
                }
                Require(!plane.Crashed && plane.Roll < -20f && plane.Heading is > 8f and < 140f,
                    "curva à direita", plane);
                Debug.Log($"FLIGHTLAB CHECK: curva à direita (rumo {plane.Heading:0}°).");

                plane.ResetToRunway();
                var approach = new Vector3(0f, 14f, -680f);
                var attitude = Quaternion.Euler(-3f, 0f, 0f);
                plane.transform.SetPositionAndRotation(approach, attitude);
                body.position = approach;
                body.rotation = attitude;
                body.linearVelocity = new Vector3(0f, -2f, 57f);
                Physics.SyncTransforms();
                Require(plane.HeightAboveGround > 12f && plane.Speed > 55f, "condição inicial da aproximação", plane);
                for (int i = 0; i < 400 && plane.Landings == 0 && !plane.Crashed; i++)
                {
                    float targetPitch = plane.HeightAboveGround < 4.2f ? 7.5f : 3.2f;
                    Tick(plane, new FlightControls(TrimPitch(plane, targetPitch), 0f, 0f, 0f));
                }
                Require(plane.Landings > 0 && !plane.Crashed, "toque em aproximação controlada", plane);
                float touchdownSpeed = plane.Speed;
                for (int i = 0; i < 500; i++)
                    Tick(plane, new FlightControls(TrimPitch(plane, 0f), 0f, 0f, 0f, true));
                Require(plane.Grounded && plane.Speed < 4f && !plane.Crashed, "frenagem após o toque", plane);
                Debug.Log($"FLIGHTLAB CHECK: pouso ({touchdownSpeed:0.0} m/s no toque) e frenagem.");

                plane.ResetToRunway();
                Require((body.position - spawn).sqrMagnitude < 0.001f && plane.GearDown && plane.Speed < 0.01f
                    && plane.Throttle < 0.01f && !plane.HasFlown, "reinício", plane);
                Debug.Log("FLIGHTLAB CHECK: reinício confirmado.");
            }
            finally
            {
                plane.ResetToRunway();
                body.interpolation = originalInterpolation;
                Physics.SyncTransforms();
                Physics.simulationMode = originalMode;
            }
        }

        private static float TrimPitch(FlightAircraft plane, float target) =>
            Mathf.Clamp((target - plane.Pitch) * 0.095f, -1f, 1f);

        private static void Tick(FlightAircraft plane, FlightControls controls)
        {
            plane.Simulate(controls, Step);
            Physics.Simulate(Step);
        }

        private static void Require(bool condition, string phase, FlightAircraft plane)
        {
            if (!condition)
                throw new InvalidOperationException($"Falha no teste '{phase}': posição {plane.transform.position}, " +
                    $"velocidade {plane.Speed:0.0} m/s, altura {plane.HeightAboveGround:0.0} m, " +
                    $"pitch {plane.Pitch:0.0}°, roll {plane.Roll:0.0}°, rumo {plane.Heading:0.0}°, " +
                    $"solo={plane.Grounded}, colisão={plane.Crashed}.");
        }
    }
}
