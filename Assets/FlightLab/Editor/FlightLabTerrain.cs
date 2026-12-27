using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LowPolyAirCombat.Editor
{
    internal static class FlightLabTerrain
    {
        internal const int GroundLayer = 8;
        internal const int GroundMask = 1 << GroundLayer;
        internal const float RunwayStart = -1100f;
        internal const float RunwayEnd = 1250f;
        internal const float Surface = 0.04f;

        internal static void Create(Transform root)
        {
            var asphalt = Material("Pista", new Color32(63, 69, 72, 255));
            var concrete = Material("Concreto", new Color32(112, 122, 119, 255));
            var white = Material("Marcação", new Color32(231, 230, 205, 255));
            var yellow = Material("Amarelo táxi", new Color32(216, 181, 73, 255));
            var blue = Material("Mar", new Color32(40, 97, 119, 255), 0.22f);
            var shed = Material("Hangar", new Color32(125, 146, 137, 255));
            var roof = Material("Telhado", new Color32(76, 88, 88, 255));
            var vegetation = new[]
            {
                Material("Campo A", new Color32(102, 123, 83, 255)),
                Material("Campo B", new Color32(113, 133, 90, 255)),
                Material("Campo C", new Color32(128, 140, 101, 255)),
                Material("Colina", new Color32(119, 132, 104, 255)),
                Material("Costa", new Color32(154, 156, 114, 255))
            };

            var terrain = new GameObject("Ilha do FlightLab");
            terrain.transform.SetParent(root, false);
            terrain.layer = GroundLayer;
            Mesh mesh = BuildTerrain();
            var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(FlightLabSetup.Local + "/Terrain.asset");
            if (savedMesh)
            {
                EditorUtility.CopySerialized(mesh, savedMesh);
                UnityEngine.Object.DestroyImmediate(mesh);
                mesh = savedMesh;
            }
            else
                AssetDatabase.CreateAsset(mesh, FlightLabSetup.Local + "/Terrain.asset");

            terrain.AddComponent<MeshFilter>().sharedMesh = mesh;
            terrain.AddComponent<MeshRenderer>().sharedMaterials = vegetation;
            terrain.AddComponent<MeshCollider>().sharedMesh = mesh;
            Box(root, "Água", new Vector3(0f, -13f, 0f), new Vector3(22000f, 1f, 22000f), blue, true);

            float centre = (RunwayStart + RunwayEnd) / 2f;
            float runwayLength = RunwayEnd - RunwayStart;
            Box(root, "Pista 36/18", new Vector3(0f, Surface - 0.20f, centre), new Vector3(48f, 0.4f, runwayLength), asphalt, true);
            Box(root, "Pátio", new Vector3(-124f, Surface - 0.18f, -922f), new Vector3(142f, 0.36f, 220f), concrete, true);
            Box(root, "Acesso à pista", new Vector3(-56f, Surface - 0.18f, -939f), new Vector3(65f, 0.36f, 19f), concrete, true);
            Mark(root, "Linha de táxi", -58f, -939f, 65f, 0.32f, yellow);

            for (int side = -1; side <= 1; side += 2)
            {
                Mark(root, "Borda", 22f * side, centre, 0.5f, runwayLength - 30f, white);
                float end = side < 0 ? RunwayStart + 26f : RunwayEnd - 26f;
                for (int stripe = -3; stripe <= 3; stripe++)
                    if (stripe != 0)
                        Mark(root, "Cabeceira", stripe * 5.1f, end, 1.9f, 27f, white);
            }
            for (float z = RunwayStart + 112f; z < RunwayEnd - 100f; z += 72f)
                Mark(root, "Eixo", 0f, z, 0.75f, 32f, white);

            for (int i = 0; i < 3; i++)
            {
                float z = -994f + i * 68f;
                Box(root, "Hangar", new Vector3(-175f, 6f, z), new Vector3(34f, 12f, 40f), shed, true);
                Box(root, "Cobertura", new Vector3(-175f, 12.8f, z), new Vector3(37f, 1.6f, 43f), roof, false);
                Box(root, "Portão", new Vector3(-157.9f, 4.4f, z), new Vector3(0.28f, 8.8f, 25f), roof, false);
            }
            Box(root, "Torre", new Vector3(-81f, 8f, -765f), new Vector3(7f, 16f, 7f), shed, true);
            Box(root, "Cabine da torre", new Vector3(-81f, 17f, -765f), new Vector3(11f, 4f, 10f), roof, true);
        }

        private static Mesh BuildTerrain()
        {
            const int width = 71;
            const float spacing = 101f;
            var random = new System.Random(724);
            var points = new Vector3[width, width];
            for (int z = 0; z < width; z++)
            for (int x = 0; x < width; x++)
            {
                float px = (x - (width - 1) / 2f) * spacing + (float)(random.NextDouble() - 0.5) * 32f;
                float pz = (z - (width - 1) / 2f) * spacing + (float)(random.NextDouble() - 0.5) * 32f;
                float smallHills = Mathf.PerlinNoise(px * 0.0012f + 230f, pz * 0.0012f + 58f);
                float broadHills = Mathf.Clamp01(Mathf.PerlinNoise(px * 0.00066f + 17f, pz * 0.00066f + 41f));
                float airfield = Mathf.SmoothStep(0f, 1f, Mathf.Max(Mathf.InverseLerp(220f, 620f, Mathf.Abs(px)),
                    Mathf.InverseLerp(1430f, 1840f, Mathf.Abs(pz))));
                float coast = Mathf.Sqrt(px * px / (3050f * 3050f) + pz * pz / (3300f * 3300f));
                float height = airfield * (4f + Mathf.Pow(broadHills, 2.8f) * 375f + smallHills * 17f);
                height = Mathf.Lerp(height - 0.36f, -49f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.82f, 1.07f, coast)));
                points[x, z] = new Vector3(px, height, pz);
            }

            var vertices = new System.Collections.Generic.List<Vector3>();
            var faces = new System.Collections.Generic.List<int>[5];
            for (int i = 0; i < faces.Length; i++)
                faces[i] = new System.Collections.Generic.List<int>();

            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                float altitude = (a.y + b.y + c.y) / 3f;
                int colour = altitude < -3f ? 4 : altitude >= 87f ? 3 : random.Next(3);
                faces[colour].Add(vertices.Count);
                faces[colour].Add(vertices.Count + 1);
                faces[colour].Add(vertices.Count + 2);
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
            }

            for (int z = 0; z < width - 1; z++)
            for (int x = 0; x < width - 1; x++)
            {
                Vector3 a = points[x, z];
                Vector3 b = points[x, z + 1];
                Vector3 c = points[x + 1, z];
                Vector3 d = points[x + 1, z + 1];
                if ((x + z) % 2 == 0)
                {
                    Face(a, b, c);
                    Face(c, b, d);
                }
                else
                {
                    Face(a, b, d);
                    Face(a, d, c);
                }
            }

            var mesh = new Mesh { name = "Terreno costeiro", subMeshCount = faces.Length };
            mesh.SetVertices(vertices);
            for (int i = 0; i < faces.Length; i++)
                mesh.SetTriangles(faces[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Mark(Transform root, string name, float x, float z, float width, float length, Material material) =>
            Box(root, name, new Vector3(x, Surface + 0.012f, z), new Vector3(width, 0.012f, length), material, false);

        private static void Box(Transform root, string name, Vector3 position, Vector3 size, Material material, bool solid)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(root, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (solid)
                obj.layer = GroundLayer;
            else
                UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
        }

        internal static Material Material(string name, Color colour, float smoothness = 0f)
        {
            var path = FlightLabSetup.Local + "/TerrainMaterials.asset";
            var material = Array.Find(AssetDatabase.LoadAllAssetsAtPath(path), asset => asset.name == name) as Material;
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                if (AssetDatabase.LoadMainAssetAtPath(path))
                    AssetDatabase.AddObjectToAsset(material, path);
                else
                    AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
