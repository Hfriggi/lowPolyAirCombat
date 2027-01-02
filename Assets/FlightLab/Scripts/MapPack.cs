using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LowPolyAirCombat
{
    internal sealed class MapPack
    {
        internal const int GroundLayer = 8;
        internal const int GroundMask = 1 << GroundLayer;
        private const string Target = "Windows64";
        private const string UrpVersion = "17.7.0";
        internal const string UrpTerrainMode = "urp-terrain-lit";
        internal const string SuperSimpleTerrainMode = "super-simple-terrain";
        internal const string SuperSimpleTerrainVersion = "1.0.0";

        [Serializable]
        internal sealed class Manifest
        {
            public int schemaVersion, resolution;
            public string mapId, displayName, mapVersion, credits;
            public bool regionalTerrainColor;
            public string terrainShader, terrainShaderVersion;
            public Region region;
            public float verticalRangeM;
            public Compatibility compatibility;
            public Tile[] tiles;
            public Airport[] airports;
            public Bundle[] bundles;
        }

        [Serializable]
        internal sealed class Region
        {
            public float gameSideM, gameTileSizeM;
            public int tilesPerSide, tileCount;
        }

        [Serializable]
        internal sealed class Compatibility
        {
            public string unity, urp, target;
        }

        [Serializable]
        internal sealed class Tile
        {
            public string id, bundleId, assetName;
            public int row, column;
            public float x, y, z, sizeM;
            internal Vector3 Position => new(x, y, z);
        }

        [Serializable]
        internal sealed class Airport
        {
            public string id, code, displayName, runway, departureRunway, tileId, runwayTileId;
            public float x, y, z, widthM, lengthM, heading, spawnX, spawnY, spawnZ;
            internal Vector3 Spawn => new(spawnX, spawnY, spawnZ);
            internal string Label => $"{(string.IsNullOrWhiteSpace(code) ? displayName : code)} · {runway}";
        }

        [Serializable]
        internal sealed class Bundle
        {
            public string id, path, sha256;
            public long byteSize;
            public string[] dependencies;
        }

        internal string ManifestPath { get; }
        internal Manifest Data { get; }
        internal Dictionary<string, Bundle> Bundles { get; } = new(StringComparer.Ordinal);
        internal Dictionary<string, Tile> Tiles { get; } = new(StringComparer.Ordinal);
        internal Dictionary<string, int> BundleOrder { get; } = new(StringComparer.Ordinal);
        internal string Key => Data.mapId + "/" + Data.mapVersion;
        internal bool UsesSuperSimpleTerrain => Data.terrainShader == SuperSimpleTerrainMode;
        internal string TerrainShaderBundleId { get; private set; }
        private string DirectoryPath => Path.GetDirectoryName(ManifestPath);
        private static readonly byte[] ThumbnailHeader =
        {
            137, 80, 78, 71, 13, 10, 26, 10, // PNG signature
            0, 0, 0, 13, 73, 72, 68, 82     // IHDR chunk
        };

        private MapPack(string path, Manifest data)
        {
            ManifestPath = path;
            Data = data;
        }

        internal Texture2D LoadThumbnail()
        {
            const int size = 256, maxBytes = 512 * 1024;
            string path = Path.Combine(DirectoryPath, "thumbnail.png");
            if (!File.Exists(path))
                return null;

            Texture2D texture = null;
            try
            {
                RejectRedirect(path);
                using var stream = File.OpenRead(path);
                if (stream.Length is < 33 or > maxBytes)
                    return null;
                using var reader = new BinaryReader(stream);
                byte[] png = reader.ReadBytes((int)stream.Length);
                // Check dimensions before asking Unity to decode an external PNG.
                if (png.Length < 33 || !png.AsSpan(0, ThumbnailHeader.Length).SequenceEqual(ThumbnailHeader) ||
                    BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(16, 4)) != size ||
                    BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(20, 4)) != size)
                    return null;

                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = Data.displayName + " — miniatura",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                if (!texture.LoadImage(png, markNonReadable: true))
                    return null;
                var result = texture;
                texture = null; // Ownership transfers to the menu.
                return result;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or UnityException)
            {
                return null;
            }
            finally
            {
                if (texture)
                    UnityEngine.Object.Destroy(texture);
            }
        }

        internal static string InstallationFolder()
        {
            string appFolder = Path.GetDirectoryName(Application.dataPath);
            if (Application.isEditor)
                return Path.Combine(appFolder, "maps");

            var gameFolder = new DirectoryInfo(appFolder);
            var builds = gameFolder.Parent;
            var project = builds?.Parent;
            if (gameFolder.Name.Equals("FlightLab", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(builds?.Name, "Builds", StringComparison.OrdinalIgnoreCase) && project != null &&
                File.Exists(Path.Combine(project.FullName, "ProjectSettings", "ProjectVersion.txt")))
                return Path.Combine(project.FullName, "maps");

            return Path.Combine(appFolder, "maps");
        }

        internal static List<MapPack> Discover(List<string> errors)
        {
            string root = InstallationFolder();
            var latest = new Dictionary<string, MapPack>(StringComparer.Ordinal);
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (string path in FindManifests(root, errors))
            {
                string label = Path.GetRelativePath(root, Path.GetDirectoryName(path));
                try
                {
                    RejectRedirect(path);
                    var data = JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
                    if (!string.IsNullOrWhiteSpace(data?.displayName))
                        label = data.displayName;
                    var pack = Read(path, data);
                    if (!keys.Add(pack.Key))
                        throw new InvalidDataException("Há outra cópia desta versão instalada.");
                    if (!latest.TryGetValue(data.mapId, out var previous) ||
                        CompareVersions(data.mapVersion, previous.Data.mapVersion) > 0)
                        latest[data.mapId] = pack;
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                {
                    errors.Add($"{label}: {error.Message}");
                }
            }
            return latest.Values.OrderBy(pack => pack.Data.displayName, StringComparer.CurrentCulture)
                .ThenBy(pack => pack.Data.mapId, StringComparer.Ordinal).ToList();
        }

        private static int CompareVersions(string left, string right)
        {
            var leftParts = left.Split('.');
            var rightParts = right.Split('.');
            for (int i = 0; i < leftParts.Length; i++)
            {
                // Compare numeric components without assuming a fixed digit count or integer range.
                string a = leftParts[i].TrimStart('0');
                string b = rightParts[i].TrimStart('0');
                int order = a.Length.CompareTo(b.Length);
                if (order != 0)
                    return order;
                order = string.CompareOrdinal(a, b);
                if (order != 0)
                    return order;
            }
            return 0;
        }

        private static IEnumerable<string> FindManifests(string root, List<string> errors)
        {
            if (!Directory.Exists(root))
                yield break;
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                string directory = pending.Pop();
                string manifest = Path.Combine(directory, "map.json");
                bool found;
                try
                {
                    RejectRedirect(directory);
                    found = File.Exists(manifest);
                    if (!found)
                    {
                        var children = Directory.GetDirectories(directory);
                        Array.Sort(children, StringComparer.Ordinal);
                        for (int i = children.Length - 1; i >= 0; i--)
                            pending.Push(children[i]);
                        if (Path.GetFileName(directory).Equals(Target, StringComparison.OrdinalIgnoreCase))
                            errors.Add($"{Path.GetRelativePath(root, directory)}: map.json ausente.");
                    }
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    errors.Add($"{Path.GetRelativePath(root, directory)}: {error.Message}");
                    continue;
                }
                if (found)
                    yield return manifest;
            }
        }

        private static MapPack Read(string path, Manifest data)
        {
            var region = data?.region;
            if (data == null || data.schemaVersion != 1 || string.IsNullOrWhiteSpace(data.displayName) ||
                !Regex.IsMatch(data.mapId ?? "", "^[a-z0-9]+(-[a-z0-9]+)*$") ||
                !Regex.IsMatch(data.mapVersion ?? "", @"^[0-9]+\.[0-9]+\.[0-9]+$") ||
                region == null || region.tilesPerSide is < 1 or > 256 ||
                !float.IsFinite(region.gameSideM) || !float.IsFinite(region.gameTileSizeM) ||
                region.gameTileSizeM <= 0 || Mathf.Abs(region.gameSideM - region.gameTileSizeM * region.tilesPerSide) >= 0.1f ||
                data.tiles == null || data.tiles.Length != region.tilesPerSide * region.tilesPerSide ||
                data.tiles.Length != region.tileCount || data.resolution < 2 || !(data.verticalRangeM > 0) ||
                data.bundles == null || data.airports == null)
                throw new InvalidDataException("Manifesto MapPack v1 inválido.");
            if (data.compatibility?.target != Target || data.compatibility.unity != Application.unityVersion ||
                data.compatibility.urp != UrpVersion ||
                Application.platform is not (RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor))
                throw new InvalidDataException($"Pacote incompatível: requer Windows64, Unity {Application.unityVersion} e URP {UrpVersion}.");
            if (data.credits != "credits.json")
                throw new InvalidDataException("Referência a credits.json inválida.");

            var pack = new MapPack(path, data);
            pack.ValidateTerrainMode();
            RejectRedirect(Path.Combine(pack.DirectoryPath, data.credits));
            RejectRedirect(Path.Combine(pack.DirectoryPath, "bundles"));
            foreach (var bundle in data.bundles)
            {
                if (bundle == null || !Regex.IsMatch(bundle.id ?? "", "^[a-z0-9_-]+$") ||
                    bundle.path != $"bundles/{bundle.id}.bundle" || bundle.byteSize <= 0 ||
                    !Regex.IsMatch(bundle.sha256 ?? "", "^[a-f0-9]{64}$") || bundle.dependencies == null ||
                    !pack.Bundles.TryAdd(bundle.id, bundle))
                    throw new InvalidDataException($"Registro de bundle inválido: {bundle?.id}.");
                string file = pack.BundlePath(bundle);
                if (!File.Exists(file))
                    throw new InvalidDataException($"Arquivo de bundle ausente: {bundle.path}.");
                RejectRedirect(file);
                if (new FileInfo(file).Length != bundle.byteSize)
                    throw new InvalidDataException($"Bundle incompleto: {bundle.path}.");
            }
            pack.ValidateDependencies();
            for (int index = 0; index < data.tiles.Length; index++)
            {
                var tile = data.tiles[index];
                int row = index / region.tilesPerSide;
                int column = index % region.tilesPerSide;
                float half = region.gameSideM / 2;
                if (tile == null || tile.row != row || tile.column != column || tile.id != $"x{column:000}_z{row:000}" ||
                    !(Mathf.Abs(tile.x - (column * region.gameTileSizeM - half)) < .1f &&
                      Mathf.Abs(tile.z - (row * region.gameTileSizeM - half)) < .1f &&
                      Mathf.Abs(tile.sizeM - region.gameTileSizeM) < .1f) || !float.IsFinite(tile.y) ||
                    string.IsNullOrWhiteSpace(tile.assetName) || !pack.Bundles.ContainsKey(tile.bundleId ?? ""))
                    throw new InvalidDataException($"Bloco inválido: {tile?.id ?? index.ToString()}.");
                pack.Tiles.Add(tile.id, tile);
            }
            if (pack.UsesSuperSimpleTerrain)
                pack.ValidateTerrainShaderDependency();
            var airports = new HashSet<string>(StringComparer.Ordinal);
            foreach (var airport in data.airports)
            {
                if (airport == null || string.IsNullOrWhiteSpace(airport.id) || !airports.Add(airport.id) ||
                    !pack.Tiles.TryGetValue(airport.tileId ?? "", out var tile) ||
                    !pack.Tiles.ContainsKey(airport.runwayTileId ?? "") ||
                    !(airport.heading >= 0f && airport.heading < 360f &&
                      airport.widthM > 0f && airport.lengthM > 0f) ||
                    !float.IsFinite(airport.widthM) || !float.IsFinite(airport.lengthM) ||
                    !float.IsFinite(airport.x) || !float.IsFinite(airport.y) || !float.IsFinite(airport.z) ||
                    !float.IsFinite(airport.spawnY) ||
                    !(airport.spawnX >= tile.x - .1f && airport.spawnX <= tile.x + tile.sizeM + .1f &&
                      airport.spawnZ >= tile.z - .1f && airport.spawnZ <= tile.z + tile.sizeM + .1f))
                    throw new InvalidDataException($"Pista ou ponto de partida inválido: {airport?.code}.");
            }
            return pack;
        }

        private void ValidateTerrainMode()
        {
            if (string.IsNullOrEmpty(Data.terrainShader) || Data.terrainShader == UrpTerrainMode)
                return;
            if (!UsesSuperSimpleTerrain)
                throw new InvalidDataException($"Modo de shader de terreno incompatível: {Data.terrainShader}.");
            if (Data.terrainShaderVersion != SuperSimpleTerrainVersion)
                throw new InvalidDataException($"Versão incompatível de {SuperSimpleTerrainMode}: " +
                    $"{Data.terrainShaderVersion ?? "(ausente)"}; esperada {SuperSimpleTerrainVersion}.");
            if (!Data.regionalTerrainColor)
                throw new InvalidDataException($"{SuperSimpleTerrainMode} exige regionalTerrainColor no manifesto.");
        }

        private void ValidateTerrainShaderDependency()
        {
            // The v1 exporter places both shader passes in the single _shared bundle.
            var shared = Bundles.Keys.Where(id => id.EndsWith("_shared", StringComparison.Ordinal)).ToArray();
            if (shared.Length != 1)
                throw new InvalidDataException($"Dependência ausente ou ambígua: bundle _shared de {SuperSimpleTerrainMode}.");
            TerrainShaderBundleId = shared[0];
            var reachable = new HashSet<string>(StringComparer.Ordinal) { TerrainShaderBundleId };
            foreach (var id in BundleOrder.OrderBy(pair => pair.Value).Select(pair => pair.Key))
                if (Bundles[id].dependencies.Any(reachable.Contains))
                    reachable.Add(id);
            foreach (var tile in Data.tiles)
                if (!reachable.Contains(tile.bundleId))
                    throw new InvalidDataException($"Dependência ausente no bloco {tile.id}: {TerrainShaderBundleId}.");
        }

        private void ValidateDependencies()
        {
            var pending = new Dictionary<string, int>(StringComparer.Ordinal);
            var dependents = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var bundle in Bundles.Values)
            {
                pending.Add(bundle.id, bundle.dependencies.Length);
                foreach (string id in bundle.dependencies)
                {
                    if (!Bundles.ContainsKey(id ?? ""))
                        throw new InvalidDataException($"Dependência ausente: {id} ({bundle.id}).");
                    if (!dependents.TryGetValue(id, out var list))
                        dependents.Add(id, list = new List<string>());
                    list.Add(bundle.id);
                }
            }
            var ready = new Queue<string>(pending.Where(pair => pair.Value == 0).Select(pair => pair.Key));
            int visited = 0;
            while (ready.TryDequeue(out string id))
            {
                BundleOrder.Add(id, visited++);
                if (dependents.TryGetValue(id, out var list))
                    foreach (string item in list)
                        if (--pending[item] == 0)
                            ready.Enqueue(item);
            }
            if (visited != pending.Count)
                throw new InvalidDataException("Dependência cíclica entre bundles.");
        }

        private static void RejectRedirect(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException($"Atalho ou junção não aceito: {Path.GetFileName(path)}.");
        }

        internal string BundlePath(Bundle bundle) => Path.Combine(DirectoryPath, bundle.path);

        internal void Verify(Bundle bundle)
        {
            string path = BundlePath(bundle);
            RejectRedirect(Path.Combine(DirectoryPath, "bundles"));
            RejectRedirect(path);
            using var stream = File.OpenRead(path);
            using var sha = SHA256.Create();
            if (stream.Length != bundle.byteSize ||
                !BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").Equals(bundle.sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"SHA-256 ou tamanho incorreto: {bundle.path}.");
        }
    }
}
