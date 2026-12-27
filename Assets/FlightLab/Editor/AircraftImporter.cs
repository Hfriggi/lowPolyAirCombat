using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LowPolyAirCombat.Editor
{
    internal static class AircraftImporter
    {
        internal const string SteamBundle = @"C:\Program Files (x86)\Steam\steamapps\workshop\content\1347550\3443641237\assetsGlobal Skies Collection";
        internal const string PrefabPath = "Assets/FlightLab/Local/F-15E.prefab";
        private const string Model = "assets/mod/gsc/us/f-15e.fbx";
        private const string Palette = "assets/mod/gsc/us/f-15epallete.png";

        internal static GameObject GetOrImport(string bundlePath)
        {
            var cached = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var fuselage = cached ? cached.transform.Find("Fuselage") : null;
            var cachedPaint = fuselage ? fuselage.GetComponent<MeshRenderer>().sharedMaterial : null;
            var cachedData = cachedPaint ? AssetDatabase.GetAssetPath(cachedPaint) : null;
            var cachedPalette = cachedPaint
                ? AssetDatabase.LoadAllAssetsAtPath(cachedData).OfType<Texture2D>().FirstOrDefault()
                : null;
            if (cachedPalette && cachedPalette.isReadable)
            {
                BindPalette(cachedPaint, cachedPalette);
                return cached;
            }

            if (!File.Exists(bundlePath))
                throw new FileNotFoundException("Pacote do F-15E não encontrado. Defina FLIGHTLAB_F15_BUNDLE ou selecione o arquivo no menu do FlightLab.", bundlePath);

            var bundle = AssetBundle.LoadFromFile(bundlePath);
            if (!bundle)
                throw new InvalidOperationException("Não foi possível abrir o AssetBundle do F-15E.");

            GameObject visual = null;
            try
            {
                var aircraft = bundle.LoadAsset<GameObject>(Model);
                var palette = bundle.LoadAsset<Texture2D>(Palette);
                if (!aircraft || !palette)
                    throw new InvalidOperationException("A malha ou a textura do F-15E não está disponível no pacote.");

                var paletteCopy = CopyPalettePixels(palette);
                paletteCopy.name = "Paleta F-15E";
                paletteCopy.filterMode = FilterMode.Point;
                paletteCopy.wrapMode = TextureWrapMode.Clamp;

                // Repair copies created before the bundle's texture pixels were saved.
                if (cachedPaint)
                {
                    if (cachedPalette)
                    {
                        EditorUtility.CopySerialized(paletteCopy, cachedPalette);
                        EditorUtility.SetDirty(cachedPalette);
                        UnityEngine.Object.DestroyImmediate(paletteCopy);
                    }
                    else
                    {
                        AssetDatabase.AddObjectToAsset(paletteCopy, cachedData);
                        cachedPalette = paletteCopy;
                    }
                    BindPalette(cachedPaint, cachedPalette);
                    return cached;
                }

                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader)
                    throw new InvalidOperationException("Shader URP Lit não disponível para o F-15E.");

                var paint = new Material(shader) { name = "F-15E · Pintura" };
                paint.SetFloat("_Smoothness", 0.12f);
                var glass = new Material(shader) { name = "F-15E · Canopy" };
                glass.SetColor("_BaseColor", new Color32(46, 55, 62, 255));
                glass.SetFloat("_Smoothness", 0.62f);

                string data = AssetDatabase.GenerateUniqueAssetPath(FlightLabSetup.Local + "/F-15E Visual.asset");
                AssetDatabase.CreateAsset(paint, data);
                AssetDatabase.AddObjectToAsset(paletteCopy, data);
                AssetDatabase.AddObjectToAsset(glass, data);
                BindPalette(paint, paletteCopy);

                var meshes = new Dictionary<Mesh, Mesh>();
                visual = new GameObject("F-15E");
                CopyVisual(aircraft.transform, visual.transform, paint, glass, data, meshes);
                if (meshes.Count == 0)
                    throw new InvalidOperationException("Nenhuma malha renderizável foi encontrada no F-15E.");

                AssetDatabase.SaveAssets();
                var prefab = PrefabUtility.SaveAsPrefabAsset(visual, PrefabPath);
                if (!prefab)
                    throw new InvalidOperationException("Falha ao salvar o prefab local do F-15E.");
                Debug.Log($"FLIGHTLAB F15: {meshes.Count} malhas e textura importadas.");
                return prefab;
            }
            finally
            {
                if (visual)
                    UnityEngine.Object.DestroyImmediate(visual);
                bundle.Unload(true);
            }
        }

        private static void BindPalette(Material paint, Texture2D palette)
        {
            paint.SetTexture("_BaseMap", palette);
            EditorUtility.SetDirty(paint);
            AssetDatabase.SaveAssets();
        }

        internal static Texture2D FindPalette(GameObject aircraft)
        {
            if (!aircraft)
                return null;
            foreach (var material in aircraft.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials))
                if (material && material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap") is Texture2D palette)
                    return palette;
            return null;
        }

        private static Texture2D CopyPalettePixels(Texture2D source)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("A importação da textura do F-15E exige o Unity com GPU ativa, sem -nographics.");
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                texture.Apply(false);
                return texture;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static void CopyVisual(Transform source, Transform target, Material paint, Material glass,
            string data, Dictionary<Mesh, Mesh> meshes)
        {
            target.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            target.localScale = source.localScale;
            if (source.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh &&
                source.TryGetComponent<MeshRenderer>(out var renderer))
            {
                Mesh original = filter.sharedMesh;
                if (!meshes.TryGetValue(original, out var copy))
                {
                    copy = UnityEngine.Object.Instantiate(original);
                    copy.name = original.name;
                    meshes.Add(original, copy);
                    AssetDatabase.AddObjectToAsset(copy, data);
                }

                target.gameObject.AddComponent<MeshFilter>().sharedMesh = copy;
                var localRenderer = target.gameObject.AddComponent<MeshRenderer>();
                string targetName = target.name.ToLowerInvariant();
                localRenderer.sharedMaterials = Array.ConvertAll(renderer.sharedMaterials, material =>
                    targetName.Contains("canopy") || (material && material.name.IndexOf("canopy", StringComparison.OrdinalIgnoreCase) >= 0)
                        ? glass
                        : paint);
                localRenderer.enabled = renderer.enabled;
            }

            foreach (Transform child in source)
            {
                // The original supplies separate collision meshes and a planar game-specific shadow.
                if (child.name.StartsWith("C_", StringComparison.Ordinal) || child.name == "Shadow")
                    continue;
                var part = new GameObject(child.name);
                part.transform.SetParent(target, false);
                part.SetActive(child.gameObject.activeSelf);
                CopyVisual(child, part.transform, paint, glass, data, meshes);
            }
        }
    }
}
