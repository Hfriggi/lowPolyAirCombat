using System;
using System.IO;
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
            bool hasJsbsim = File.Exists(Path.Combine(Application.streamingAssetsPath, "JSBSim", "aircraft", "flightlab-f15", "flightlab-f15.xml"));
            foreach (string path in new[] { FlightLabSetup.CoastPath, FlightLabSetup.ValleyPath })
            {
                EditorSceneManager.OpenScene(path);
                ValidateVisuals();
                ValidateTerrainLevels();
                ValidateAtmosphere();
                ValidateFlight();
                if (hasJsbsim)
                    ValidateJsbsim(UnityEngine.Object.FindAnyObjectByType<FlightAircraft>());
                ValidateRoster();
            }
            EditorSceneManager.OpenScene(FlightLabSetup.MenuPath);
            FlightLabSetup.BuildWindows();
        }

        private static void ValidateTerrainLevels()
        {
            var groups = UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None);
            if (groups.Length != 25 || groups.Any(group => group.lodCount != 3))
                throw new InvalidOperationException("O terreno visual não tem 25 blocos com três níveis de detalhe.");

            var collider = UnityEngine.Object.FindAnyObjectByType<MeshCollider>();
            if (!collider || collider.GetComponent<MeshRenderer>() || collider.sharedMesh.vertexCount != 29400)
                throw new InvalidOperationException("A colisão original do terreno precisa ficar separada dos LODs.");

            var triangles = new long[3];
            foreach (var group in groups)
            {
                var levels = group.GetLODs();
                for (int i = 0; i < levels.Length; i++)
                {
                    var mesh = levels[i].renderers[0].GetComponent<MeshFilter>().sharedMesh;
                    for (int material = 0; material < mesh.subMeshCount; material++)
                        triangles[i] += mesh.GetIndexCount(material) / 3;
                }
            }
            if (triangles[0] != 9800 || triangles[1] >= triangles[0] || triangles[2] >= triangles[1])
                throw new InvalidOperationException("Os LODs não preservam a resolução original no primeiro nível ou não reduzem a geometria.");
            Debug.Log($"FLIGHTLAB CHECK: terreno com 25 blocos; triângulos por LOD: {string.Join(", ", triangles)}.");
        }

        private static void ValidateAtmosphere()
        {
            if (!Camera.main.TryGetComponent<FlightAtmosphere>(out _) || !RenderSettings.skybox)
                throw new InvalidOperationException("O mapa precisa de uma câmera atmosférica com o céu original disponível.");
            var profiles = UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None)
                .Where(volume => volume.isGlobal && volume.isActiveAndEnabled && volume.sharedProfile)
                .Select(volume => volume.sharedProfile).ToArray();
            if (!profiles.Any(profile => profile.TryGet(out VisualEnvironment environment)
                && environment.skyType.value == (int)VisualEnvironment.SkyType.PhysicallyBased))
                throw new InvalidOperationException("O mapa não tem céu físico configurado no Volume global.");
            if (!profiles.Any(profile => profile.TryGet(out VolumetricClouds clouds)
                && clouds.localClouds.value && clouds.state.value && !clouds.shadows.value))
                throw new InvalidOperationException("O mapa não tem nuvens locais ligadas e sem sombras.");
            Debug.Log($"FLIGHTLAB CHECK: {EditorSceneManager.GetActiveScene().name} com céu físico, nuvens e fallback.");
        }

        private static void ValidateRoster()
        {
            var session = UnityEngine.Object.FindAnyObjectByType<FlightLabSession>();
            var roster = new SerializedObject(session).FindProperty("roster");
            var defaultPlane = UnityEngine.Object.FindAnyObjectByType<FlightAircraft>();
            for (int i = 1; i < roster.arraySize; i++)
            {
                var entry = roster.GetArrayElementAtIndex(i);
                var label = entry.FindPropertyRelative("label").stringValue;
                var prefab = (FlightAircraft)entry.FindPropertyRelative("prefab").objectReferenceValue;
                if (!prefab)
                    throw new InvalidOperationException($"O seletor não possui prefab de voo para {label}.");
                var plane = UnityEngine.Object.Instantiate(prefab, defaultPlane.transform.position, defaultPlane.transform.rotation);
                plane.name = label;
                defaultPlane.gameObject.SetActive(false);
                try
                {
                    ValidateJsbsim(plane);
                    Debug.Log($"FLIGHTLAB CHECK: {label} em {EditorSceneManager.GetActiveScene().name}.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(plane.gameObject);
                    defaultPlane.gameObject.SetActive(true);
                }
            }
        }

        private static void ValidateJsbsim(FlightAircraft plane)
        {
            var mode = Physics.simulationMode;
            var body = plane.GetComponent<Rigidbody>();
            var interpolation = body.interpolation;
            var position = plane.transform.position;
            var rotation = plane.transform.rotation;
            try
            {
                body.interpolation = RigidbodyInterpolation.None;
                Physics.simulationMode = SimulationMode.Script;
                plane.Initialize(true);
                Require(plane.UsingJsbsim && body.isKinematic, "autoridade exclusiva do JSBSim", plane);
                for (int i = 0; i < 100; i++)
                    Tick(plane, new FlightControls(0f, 0f, 0f, 0f, true));
                Require(plane.Grounded && plane.Speed < 1f && plane.HeightAboveGround < 3f, "trem na pista JSBSim", plane);
                for (int i = 0; i < 1100 && !plane.HasFlown; i++)
                {
                    float pitch = plane.DisplaySpeedKnots > 133f ? Mathf.Clamp((9f - plane.Pitch) * 0.17f, -0.9f, 0.9f) : 0f;
                    Tick(plane, new FlightControls(pitch, 0f, 0f, 1f));
                }
                Require(plane.HasFlown && !plane.Crashed && plane.DisplaySpeedKnots > 100f, "decolagem JSBSim", plane);
                Require(plane.Afterburner > 0.8f, "pós-combustão JSBSim em potência máxima", plane);
                Debug.Log($"FLIGHTLAB CHECK: decolagem JSBSim ({plane.DisplaySpeedKnots:0} KCAS) com pós-combustão.");
                plane.ToggleGear();
                Require(!plane.GearDown, "comando de trem JSBSim", plane);
                for (int i = 0; i < 175; i++)
                {
                    float roll = Mathf.Clamp((22f + plane.Roll) * 0.025f, -0.22f, 0.22f);
                    float pitch = Mathf.Clamp((8f - plane.Pitch) * 0.17f, -0.8f, 0.8f);
                    Tick(plane, new FlightControls(pitch, roll, 0f, 0f));
                }
                Require(!plane.Crashed && plane.Roll < -10f, "inclinação JSBSim", plane);
                ValidatePitchAuthority(plane);
                plane.ResetToRunway();
                Require(plane.UsingJsbsim && body.isKinematic && plane.Speed < 0.01f && !plane.HasFlown
                    && plane.GearDown && Mathf.Abs(body.position.z - position.z) < 0.02f, "reinício JSBSim", plane);
                Debug.Log("FLIGHTLAB CHECK: trem, inclinação e reinício JSBSim confirmados no Unity.");
            }
            finally
            {
                plane.transform.SetPositionAndRotation(position, rotation);
                plane.Initialize();
                body.interpolation = interpolation;
                Physics.SyncTransforms();
                Physics.simulationMode = mode;
            }
        }

        private static void ValidatePitchAuthority(FlightAircraft plane)
        {
            // Get clear of the ground so the test exercises the sustained-turn assist in flight.
            for (int i = 0; i < 450 && !plane.Crashed &&
                (plane.HeightAboveGround < 115f || plane.DisplaySpeedKnots < 285f); i++)
            {
                float roll = Mathf.Clamp(plane.Roll * 0.035f, -0.4f, 0.4f);
                Tick(plane, new FlightControls(TrimPitch(plane, 17f), roll, 0f, 0f));
            }
            Require(!plane.Crashed && plane.HeightAboveGround > 80f && plane.DisplaySpeedKnots > 275f,
                "condição para testar arfagem", plane);

            var profile = new SerializedObject(plane).FindProperty("profile").objectReferenceValue;
            if (new SerializedObject(profile).FindProperty("neutralLevelTrim").boolValue)
            {
                ValidateMig29ClimbAndYaw(plane);
                LevelFlight(plane);
            }

            for (int i = 0; i < 130; i++)
            {
                float roll = Mathf.Clamp((52f + plane.Roll) * 0.04f, -0.40f, 0.40f);
                Tick(plane, new FlightControls(TrimPitch(plane, 8f), roll, 0f, 0f));
            }
            Require(!plane.Crashed && plane.Roll < -38f, "inclinação para testar arfagem sem A/D", plane);
            float pitchStart = plane.Pitch;
            for (int i = 0; i < 42; i++)
                Tick(plane, new FlightControls(1f, 0f, 0f, 0f));
            float pitchUp = plane.Pitch;
            Require(!plane.Crashed && pitchUp > pitchStart + 1f, "S sem rolagem", plane);
            for (int i = 0; i < 42; i++)
                Tick(plane, new FlightControls(-1f, 0f, 0f, 0f));
            Require(!plane.Crashed && plane.Pitch < pitchUp - 1f, "W sem rolagem", plane);
            Debug.Log($"FLIGHTLAB CHECK: {plane.name} respondeu a S e W sem rolagem.");
        }

        private static void LevelFlight(FlightAircraft plane)
        {
            for (int i = 0; i < 225; i++)
            {
                float pitch = Mathf.Clamp(-0.16f - 0.038f * plane.VerticalSpeed, -0.65f, 0.65f);
                float roll = Mathf.Clamp(plane.Roll * 0.055f, -0.5f, 0.5f);
                Tick(plane, new FlightControls(pitch, roll, 0f, 0f));
            }
        }

        private static void ValidateMig29ClimbAndYaw(FlightAircraft plane)
        {
            LevelFlight(plane);
            for (int i = 0; i < 100; i++)
                Tick(plane, default);
            float altitude = plane.transform.position.y;
            float heading = plane.Heading;
            float speed = plane.DisplaySpeedKnots;
            for (int i = 0; i < 120; i++)
                Tick(plane, default);
            float heightChange = plane.transform.position.y - altitude;
            Debug.Log($"FLIGHTLAB CHECK: MiG-29 em PC nivelado: {heightChange:0.0} m em 2,4 s.");
            Require(!plane.Crashed && Mathf.Abs(heightChange) < 9f && plane.Afterburner > 0.8f &&
                plane.DisplaySpeedKnots > speed, "MiG-29: PC em voo nivelado não inicia subida", plane);

            float biggestHeadingChange = 0f;
            float lastPitch = plane.Pitch;
            for (int i = 0; i < 75; i++)
            {
                Tick(plane, new FlightControls(1f, 0f, 0f, 0f));
                Require(!plane.Crashed && !plane.Stalled && plane.Pitch >= lastPitch - 0.55f,
                    "MiG-29: puxada sustentada sem derrubar o nariz", plane);
                biggestHeadingChange = Mathf.Max(biggestHeadingChange, Mathf.Abs(Mathf.DeltaAngle(heading, plane.Heading)));
                lastPitch = plane.Pitch;
            }
            float climbRate = plane.VerticalSpeed;
            Require(climbRate > 20f && biggestHeadingChange < 6f, "MiG-29: sobe sem guinada involuntária", plane);
            float maximumNoseDropRate = 0f;
            for (int i = 0; i < 125; i++)
            {
                Tick(plane, default);
                maximumNoseDropRate = Mathf.Max(maximumNoseDropRate, (lastPitch - plane.Pitch) / Step);
                lastPitch = plane.Pitch;
            }
            Debug.Log($"FLIGHTLAB CHECK: MiG-29 em PC: subida {climbRate:0.0} → {plane.VerticalSpeed:0.0} m/s " +
                $"após soltar S; maior ajuste do nariz {maximumNoseDropRate:0.0}°/s. Desvio de rumo na puxada: {biggestHeadingChange:0.0}°.");
            Require(!plane.Crashed && plane.VerticalSpeed > climbRate * 0.65f &&
                maximumNoseDropRate < 22f && Mathf.Abs(Mathf.DeltaAngle(heading, plane.Heading)) < 8f,
                "MiG-29: soltar S mantém a subida sem desvio de rumo", plane);

            float beforeYaw = plane.Heading;
            for (int i = 0; i < 32; i++)
                Tick(plane, new FlightControls(0f, 0f, 0.20f, 0f));
            Require(Mathf.DeltaAngle(beforeYaw, plane.Heading) > 1f, "MiG-29: leme comandado continua respondendo", plane);
            for (int i = 0; i < 90; i++)
                Tick(plane, default);
            float afterYaw = plane.Heading;
            for (int i = 0; i < 40; i++)
                Tick(plane, default);
            Require(!plane.Crashed && Mathf.Abs(Mathf.DeltaAngle(afterYaw, plane.Heading)) < 5f,
                "MiG-29: guinada residual amortece após soltar o leme", plane);
        }

        private static void ValidateMenu()
        {
            var menu = UnityEngine.Object.FindFirstObjectByType<FlightLabNavigation>();
            if (!menu)
                throw new InvalidOperationException("Não há navegação de menu na cena inicial.");
            var fields = new SerializedObject(menu);
            var roster = fields.FindProperty("roster");
            var buttons = new[] { "Atualizar mapas", "Voar", "Sair" };
            if (roster.arraySize < 1 || !fields.FindProperty("listScroll").objectReferenceValue ||
                !fields.FindProperty("mapRow").objectReferenceValue ||
                !fields.FindProperty("coastChart").objectReferenceValue || !fields.FindProperty("valleyChart").objectReferenceValue ||
                !buttons.All(label => menu.GetComponentsInChildren<Button>().Any(button =>
                    button.name == label && button.onClick.GetPersistentEventCount() == 1)))
                throw new InvalidOperationException("O menu não tem seleção de aeronaves e descoberta de mapas.");
            Debug.Log($"FLIGHTLAB CHECK: menu com {roster.arraySize} aeronaves e seletor de mapas.");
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
