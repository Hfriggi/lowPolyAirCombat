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
        private static readonly Color32[] CoastColors =
        {
            new(105, 123, 97, 255), new(114, 131, 103, 255), new(124, 137, 110, 255),
            new(127, 133, 120, 255), new(167, 158, 129, 255)
        };
        private static readonly Color32[] ValleyColors =
        {
            new(159, 132, 101, 255), new(171, 141, 106, 255), new(181, 151, 112, 255),
            new(146, 109, 91, 255), new(169, 132, 104, 255)
        };
        private static readonly Color32 Sea = new(54, 99, 115, 255);

        internal static void Create(Transform root, bool valley)
        {
            var asphalt = Material("Pista", new Color32(63, 69, 72, 255));
            var concrete = Material("Concreto", new Color32(112, 122, 119, 255));
            var white = Material("Marcação", new Color32(231, 230, 205, 255));
            var yellow = Material("Amarelo táxi", new Color32(216, 181, 73, 255));
            var shed = Material("Hangar", new Color32(125, 146, 137, 255));
            var roof = Material("Telhado", new Color32(76, 88, 88, 255));
            var colors = valley ? ValleyColors : CoastColors;
            var vegetation = new Material[colors.Length];
            for (int i = 0; i < colors.Length; i++)
                vegetation[i] = Material((valley ? "Serra " : "Ilha ") + i, colors[i]);

            var terrain = new GameObject(valley ? "Serra Âmbar" : "Ilha da Bruma");
            terrain.transform.SetParent(root, false);
            terrain.layer = GroundLayer;
            Mesh mesh = BuildTerrain(valley);
            string terrainPath = FlightLabSetup.Local + (valley ? "/TerrainValley.asset" : "/Terrain.asset");
            var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(terrainPath);
            if (savedMesh)
            {
                EditorUtility.CopySerialized(mesh, savedMesh);
                UnityEngine.Object.DestroyImmediate(mesh);
                mesh = savedMesh;
            }
            else
                AssetDatabase.CreateAsset(mesh, terrainPath);

            terrain.AddComponent<MeshFilter>().sharedMesh = mesh;
            terrain.AddComponent<MeshRenderer>().sharedMaterials = vegetation;
            terrain.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (valley)
                Box(root, "Planície exterior", new Vector3(0f, -35f, 0f), new Vector3(35000f, 1f, 35000f), vegetation[0], true);
            else
                Box(root, "Mar", new Vector3(0f, -13f, 0f), new Vector3(26000f, 1f, 26000f), Material("Mar", Sea, 0.10f), true);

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

        private static Mesh BuildTerrain(bool valley)
        {
            const int width = 71;
            float spacing = FlightMapOverlay.HalfExtent * 2f / (width - 1);
            var random = new System.Random(valley ? 381 : 724);
            var points = new Vector3[width, width];
            for (int z = 0; z < width; z++)
            for (int x = 0; x < width; x++)
            {
                float px = (x - (width - 1) / 2f) * spacing + (float)(random.NextDouble() - 0.5) * 32f;
                float pz = (z - (width - 1) / 2f) * spacing + (float)(random.NextDouble() - 0.5) * 32f;
                points[x, z] = new Vector3(px, Height(px, pz, valley), pz);
            }

            var vertices = new System.Collections.Generic.List<Vector3>();
            var faces = new System.Collections.Generic.List<int>[5];
            for (int i = 0; i < faces.Length; i++)
                faces[i] = new System.Collections.Generic.List<int>();

            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 center = (a + b + c) / 3f;
                int colour = Band(center.x, center.z, center.y, valley);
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

            var mesh = new Mesh { name = valley ? "Terreno da serra" : "Terreno costeiro", subMeshCount = faces.Length };
            mesh.SetVertices(vertices);
            for (int i = 0; i < faces.Length; i++)
                mesh.SetTriangles(faces[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float Height(float x, float z, bool valley)
        {
            float field = Mathf.SmoothStep(0f, 1f, Mathf.Max(Mathf.InverseLerp(255f, 680f, Mathf.Abs(x)),
                Mathf.InverseLerp(1430f, 1840f, Mathf.Abs(z))));
            float detail = Mathf.Clamp01(Mathf.PerlinNoise(x * 0.0013f + 230f, z * 0.0013f + 58f));
            if (valley)
            {
                float bend = Mathf.Sin(z * 0.0011f) * 860f;
                float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise((x + bend) * 0.00071f + 65f, z * 0.00047f + 47f) * 2f - 1f);
                float walls = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(650f, 2300f, Mathf.Abs(x + bend * 0.45f)));
                return field * (31f + walls * (Mathf.Pow(Mathf.Clamp01(ridge), 2.4f) * 535f + detail * 66f)) - 0.36f;
            }

            float broad = Mathf.Clamp01(Mathf.PerlinNoise(x * 0.00066f + 17f, z * 0.00066f + 41f));
            float radius = Mathf.Sqrt(x * x / (3120f * 3120f) + z * z / (3250f * 3250f));
            float coast = radius + (detail - 0.5f) * 0.14f;
            float height = field * (4f + Mathf.Pow(broad, 2.8f) * 409f + detail * 16f);
            return Mathf.Lerp(height - 0.36f, -49f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.80f, 1.07f, coast)));
        }

        private static int Band(float x, float z, float height, bool valley)
        {
            if (!valley && height < -3f)
                return 4;
            if (height >= (valley ? 225f : 120f))
                return 3;
            float zone = Mathf.PerlinNoise(x * 0.00145f + 130f, z * 0.00145f + 89f);
            return zone < 0.43f ? 0 : zone < 0.60f ? 1 : 2;
        }

        internal static Texture2D BuildMap(bool valley)
        {
            const int size = 320;
            var map = new Texture2D(size, size, TextureFormat.RGB24, false)
            {
                name = valley ? "Mapa da Serra Âmbar" : "Mapa da Ilha da Bruma",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            float step = FlightMapOverlay.HalfExtent * 2f / size;
            var colors = valley ? ValleyColors : CoastColors;
            for (int row = 0; row < size; row++)
            for (int col = 0; col < size; col++)
            {
                float x = (col + 0.5f) * step - FlightMapOverlay.HalfExtent;
                float z = (row + 0.5f) * step - FlightMapOverlay.HalfExtent;
                float altitude = Height(x, z, valley);
                Color rgb = !valley && altitude < -12.5f ? Sea : colors[Band(x, z, altitude, valley)];
                float light = Mathf.Clamp((altitude - Height(x - step, z + step, valley)) * 0.011f, -0.19f, 0.17f);
                rgb *= 0.77f + light;
                if (Mathf.Abs(x) <= 54f && z >= RunwayStart && z <= RunwayEnd)
                    rgb = new Color32(234, 216, 171, 255);
                if (col % 40 == 0 || row % 40 == 0)
                    rgb *= 0.93f;
                pixels[row * size + col] = rgb;
            }
            map.SetPixels32(pixels);
            map.Apply(false);
            string path = FlightLabSetup.Local + (valley ? "/ValleyMap.asset" : "/CoastMap.asset");
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(map, path);
                return map;
            }
            EditorUtility.CopySerialized(map, existing);
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(map);
            return existing;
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
