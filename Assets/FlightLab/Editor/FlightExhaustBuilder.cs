using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LowPolyAirCombat.Editor
{
    internal static class FlightExhaustBuilder
    {
        internal static void Create(FlightAircraft aircraft, Transform visual)
        {
            var parts = visual.GetComponentsInChildren<Transform>(true);
            var positions = new[] { "NozzleIntL", "NozzleIntR" }.Select(name => parts.Single(part => part.name == name))
                .Select(nozzle => aircraft.transform.InverseTransformPoint(nozzle.position) + Vector3.back * 0.72f).ToArray();
            Create(aircraft, positions);
        }

        internal static void Create(FlightAircraft aircraft, Vector3[] positions)
        {
            string materialPath = FlightLabSetup.Local + "/Exhaust.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                var shader = Shader.Find("FlightLab/Exhaust");
                if (!shader)
                    throw new InvalidOperationException("Shader dos motores não encontrado.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            Mesh mesh = MeshAsset();
            var plumes = new MeshRenderer[positions.Length];
            for (int i = 0; i < plumes.Length; i++)
            {
                var root = new GameObject($"Pluma {i + 1}", typeof(MeshFilter), typeof(MeshRenderer));
                root.transform.SetParent(aircraft.transform, false);
                root.transform.localPosition = positions[i];
                root.GetComponent<MeshFilter>().sharedMesh = mesh;
                plumes[i] = root.GetComponent<MeshRenderer>();
                plumes[i].enabled = false;
                plumes[i].sharedMaterial = material;
                plumes[i].shadowCastingMode = ShadowCastingMode.Off;
                plumes[i].receiveShadows = false;
            }
            aircraft.gameObject.AddComponent<FlightExhaust>().Configure(aircraft, plumes);
        }

        private static Mesh MeshAsset()
        {
            string path = FlightLabSetup.Local + "/ExhaustMesh.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh)
                return mesh;

            var vertices = new Vector3[12];
            var uv = new Vector2[12];
            var indices = new int[18];
            for (int i = 0; i < 3; i++)
            {
                Vector3 edge = Quaternion.AngleAxis(i * 60f, Vector3.forward) * Vector3.right;
                int v = i * 4;
                vertices[v] = -edge * 0.49f;
                vertices[v + 1] = edge * 0.49f;
                vertices[v + 2] = -edge * 0.77f + Vector3.back * 6.8f;
                vertices[v + 3] = edge * 0.77f + Vector3.back * 6.8f;
                uv[v] = Vector2.zero;
                uv[v + 1] = Vector2.right;
                uv[v + 2] = Vector2.up;
                uv[v + 3] = Vector2.one;
                int f = i * 6;
                indices[f] = v;
                indices[f + 1] = v + 2;
                indices[f + 2] = v + 1;
                indices[f + 3] = v + 1;
                indices[f + 4] = v + 2;
                indices[f + 5] = v + 3;
            }
            mesh = new Mesh { name = "Plumas aditivas", vertices = vertices, uv = uv, triangles = indices };
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
