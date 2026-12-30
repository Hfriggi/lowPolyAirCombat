using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LowPolyAirCombat.Editor
{
    internal static class FlightGearVisualImporter
    {
        private const string Source = FlightLabSetup.Local + "/FlightGear";
        internal const string GearName = "Trem de pouso · FlightGear";

        [Serializable]
        private sealed class Parts
        {
            public Part[] meshes;
        }

        [Serializable]
        private sealed class Part
        {
            public bool gear;
            public bool glass;
            public string texture;
            public float[] color;
            public float[] vertices;
        }

        internal static bool IsStaged(string key) => File.Exists($"{Source}/{key}/mesh.json");

        internal static GameObject Import(string key, string label)
        {
            string directory = $"{Source}/{key}";
            string prefabPath = directory + "/Visual.prefab";
            string meshPath = directory + "/Visual.asset";
            var source = JsonUtility.FromJson<Parts>(File.ReadAllText(directory + "/mesh.json"));
            if (source?.meshes == null || source.meshes.Length == 0)
                throw new InvalidDataException($"Sem malhas no modelo {label}.");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                throw new InvalidOperationException("Shader URP Lit não encontrado.");

            var visual = new GameObject(label);
            var gear = new GameObject(GearName);
            gear.transform.SetParent(visual.transform, false);
            try
            {
                // Reuse the asset GUID and keep all the current model's generated data together.
                var manifest = AssetDatabase.LoadAssetAtPath<Material>(meshPath);
                var old = manifest ? AssetDatabase.LoadAllAssetsAtPath(meshPath) : Array.Empty<UnityEngine.Object>();
                if (!manifest)
                    AssetDatabase.CreateAsset(new Material(shader) { name = label }, meshPath);
                int index = 0;
                foreach (var part in source.meshes)
                {
                    var mesh = MakeMesh(part, $"Malha {++index}");
                    var paint = new Material(shader) { name = $"Material {index}" };
                    paint.SetColor("_BaseColor", part.glass
                        ? new Color(0.15f, 0.21f, 0.24f)
                        : new Color(part.color[0], part.color[1], part.color[2]));
                    paint.SetFloat("_Smoothness", part.glass ? 0.68f : 0.14f);
                    if (!part.glass && !string.IsNullOrEmpty(part.texture))
                    {
                        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(directory + "/" + part.texture);
                        if (!texture)
                            throw new InvalidDataException($"Textura {part.texture} não encontrada para {label}.");
                        paint.SetTexture("_BaseMap", texture);
                    }
                    var obj = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                    obj.transform.SetParent(part.gear ? gear.transform : visual.transform, false);
                    obj.GetComponent<MeshFilter>().sharedMesh = mesh;
                    obj.GetComponent<MeshRenderer>().sharedMaterial = paint;
                    AssetDatabase.AddObjectToAsset(mesh, meshPath);
                    AssetDatabase.AddObjectToAsset(paint, meshPath);
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(visual, prefabPath);
                if (!prefab)
                    throw new InvalidOperationException($"Não foi possível salvar o visual de {label}.");
                foreach (var previous in old)
                    if (previous != manifest)
                        UnityEngine.Object.DestroyImmediate(previous, true);
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(visual);
            }
        }

        private static Mesh MakeMesh(Part part, string name)
        {
            int count = part.vertices.Length / 5;
            var points = new Vector3[count];
            var uv = new Vector2[count];
            var indices = new int[count];
            for (int i = 0; i < count; i++)
            {
                int start = 5 * i;
                points[i] = new Vector3(part.vertices[start], part.vertices[start + 1], part.vertices[start + 2]);
                uv[i] = new Vector2(part.vertices[start + 3], part.vertices[start + 4]);
                indices[i] = i;
            }
            var mesh = new Mesh { name = name, indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = points;
            mesh.uv = uv;
            mesh.triangles = indices;
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
