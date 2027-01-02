using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace LowPolyAirCombat
{
    public sealed class MapPackWorld : MonoBehaviour
    {
        private const string SuperSimpleTerrainShader = "MapGenerator/Super Simple Terrain";
        private const string SuperSimpleTerrainAddShader = "Hidden/MapGenerator/Super Simple Terrain (Add Pass)";

        private sealed class LoadedBundle
        {
            internal AssetBundle Asset;
            internal Shader TerrainShader;
            internal int Users;
        }

        private sealed class LoadedTile
        {
            internal GameObject Instance;
            internal Terrain Terrain;
            internal string[] Bundles;
        }

        // Load two tiles ahead; keep a wider ring to avoid reloading while crossing a boundary.
        private const int LoadRadius = 2;
        private const int RetainRadius = 3;
        [SerializeField] private Material terrainShaderReference;
        private readonly Dictionary<string, LoadedBundle> bundles = new(StringComparer.Ordinal);
        private readonly Dictionary<string, LoadedTile> activeTiles = new(StringComparer.Ordinal);
        private MapPack pack;
        private MapPack.Airport airport;
        private Transform aircraft;
        private Action<Exception> reportFailure;

        public void Configure(Material terrainMaterial) => terrainShaderReference = terrainMaterial;

        internal Pose Prepare(MapPack selection, MapPack.Airport departure, Action<Exception> onFailure)
        {
            pack = selection;
            airport = departure;
            reportFailure = onFailure;
            if (!pack.UsesSuperSimpleTerrain)
                CheckMaterial(terrainShaderReference, "referência URP Terrain/Lit do jogo");
            ReloadDeparture();
            if (airport == null)
                return FindGroundStart();

            var spawn = airport.Spawn;
            if (!Physics.Raycast(spawn + Vector3.up * 5f, Vector3.down, out var hit, 12f,
                    MapPack.GroundMask, QueryTriggerInteraction.Ignore) ||
                Mathf.Abs(hit.point.y - airport.y) > .6f)
                throw new InvalidDataException($"Sem solo válido no ponto de partida {airport.Label}.");
            Debug.Log($"MapPack: {pack.Data.displayName} · {airport.Label} · {airport.lengthM:0} m · {activeTiles.Count} blocos iniciais · solo camada {hit.collider.gameObject.layer}.");
            return new Pose(spawn, Quaternion.Euler(0f, airport.heading, 0f));
        }

        internal void Track(Transform target) => aircraft = target;

        internal void ReloadDeparture()
        {
            var center = airport == null ? Cell(Vector3.zero) :
                new Vector2Int(pack.Tiles[airport.tileId].column, pack.Tiles[airport.tileId].row);
            foreach (var tile in Nearby(center, 1))
                Show(tile);
            if (airport != null)
                Show(pack.Tiles[airport.runwayTileId]);
            Physics.SyncTransforms();
        }

        private Pose FindGroundStart()
        {
            // Airport-free maps still support a ground start on the flattest sampled point near the center.
            float stride = pack.Data.region.gameTileSizeM / 12f;
            RaycastHit best = default;
            float bestScore = float.NegativeInfinity;
            for (int z = -6; z <= 6; z++)
            for (int x = -6; x <= 6; x++)
            {
                var point = new Vector3(x * stride, 0f, z * stride);
                if (!Physics.Raycast(point + Vector3.up * 10000f, Vector3.down, out var hit, 20000f,
                        MapPack.GroundMask, QueryTriggerInteraction.Ignore))
                    continue;
                float score = hit.normal.y - (x * x + z * z) * .0002f;
                if (score > bestScore)
                {
                    best = hit;
                    bestScore = score;
                }
            }
            if (!best.collider)
                throw new InvalidDataException("Sem solo para uma partida no centro do mapa.");
            return new Pose(best.point + Vector3.up * 2.145f, Quaternion.identity);
        }

        private void FixedUpdate()
        {
            if (!aircraft)
                return;

            try
            {
                var cell = Cell(aircraft.position);
                // Load at most one additional tile per tick, closest first.
                var next = Nearby(cell, LoadRadius)
                    .Where(tile => !activeTiles.ContainsKey(tile.id))
                    .OrderBy(tile => (tile.column - cell.x) * (tile.column - cell.x) + (tile.row - cell.y) * (tile.row - cell.y))
                    .FirstOrDefault();
                if (next != null)
                    Show(next);
                foreach (string id in activeTiles.Keys.ToArray())
                {
                    var tile = pack.Tiles[id];
                    if (Mathf.Abs(tile.column - cell.x) > RetainRadius || Mathf.Abs(tile.row - cell.y) > RetainRadius)
                        Hide(id);
                }
            }
            catch (Exception error)
            {
                aircraft = null;
                reportFailure(error);
            }
        }

        private Vector2Int Cell(Vector3 position)
        {
            var region = pack.Data.region;
            float half = region.gameSideM / 2f;
            return new Vector2Int(Mathf.FloorToInt((position.x + half) / region.gameTileSizeM),
                Mathf.FloorToInt((position.z + half) / region.gameTileSizeM));
        }

        private IEnumerable<MapPack.Tile> Nearby(Vector2Int cell, int radius)
        {
            int side = pack.Data.region.tilesPerSide;
            for (int row = Mathf.Max(0, cell.y - radius); row <= Mathf.Min(side - 1, cell.y + radius); row++)
            for (int col = Mathf.Max(0, cell.x - radius); col <= Mathf.Min(side - 1, cell.x + radius); col++)
                yield return pack.Data.tiles[row * side + col];
        }

        private void Show(MapPack.Tile tile)
        {
            if (activeTiles.ContainsKey(tile.id))
                return;
            var order = DependencyOrder(tile.bundleId);
            int acquired = 0;
            GameObject instance = null;
            try
            {
                for (; acquired < order.Length; acquired++)
                    Acquire(order[acquired]);
                var prefab = bundles[tile.bundleId].Asset.LoadAsset<GameObject>(tile.assetName);
                if (!prefab || prefab.layer != MapPack.GroundLayer || prefab.transform.localScale != Vector3.one ||
                    !prefab.TryGetComponent<Terrain>(out var terrain) ||
                    !prefab.TryGetComponent<TerrainCollider>(out var collider) || !collider.enabled ||
                    !terrain.terrainData || collider.terrainData != terrain.terrainData ||
                    Mathf.Abs(terrain.terrainData.size.x - tile.sizeM) >= .1f ||
                    Mathf.Abs(terrain.terrainData.size.z - tile.sizeM) >= .1f ||
                    terrain.terrainData.heightmapResolution != pack.Data.resolution)
                    throw new InvalidDataException($"Terreno ou colisor inválido no bloco {tile.id}.");
                var shader = CheckMaterial(terrain.materialTemplate, $"terreno {tile.id}");
                if (pack.UsesSuperSimpleTerrain &&
                    (shader != bundles[pack.TerrainShaderBundleId].TerrainShader || !terrain.drawInstanced))
                    throw new InvalidDataException($"Material de terreno inválido em {tile.id}: " +
                        $"esperado {SuperSimpleTerrainShader} do bundle compartilhado, com Terrain instancing.");
                foreach (var mesh in prefab.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var material in mesh.sharedMaterials)
                        CheckMaterial(material, $"{tile.id}/{mesh.name}");

                instance = Instantiate(prefab, tile.Position, Quaternion.identity, transform);
                activeTiles.Add(tile.id, new LoadedTile
                {
                    Instance = instance, Terrain = instance.GetComponent<Terrain>(), Bundles = order
                });
                Connect(tile);
            }
            catch
            {
                if (activeTiles.ContainsKey(tile.id))
                    Hide(tile.id);
                else
                {
                    if (instance)
                        Destroy(instance);
                    for (int i = acquired - 1; i >= 0; i--)
                        Release(order[i]);
                }
                throw;
            }
        }

        private static Shader CheckMaterial(Material material, string context)
        {
            if (!material)
                throw new InvalidDataException($"Material ausente ou inválido: {context}. Verifique as dependências do bundle.");
            var shader = material.shader;
            CheckShader(shader, $"material {material.name} ({context})");
            return shader;
        }

        private static void CheckShader(Shader shader, string context)
        {
            if (!shader || shader.name == "Hidden/InternalErrorShader")
                throw new InvalidDataException($"Shader ausente: {context}. Verifique o bundle compartilhado.");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null && !shader.isSupported)
                throw new InvalidDataException($"Shader não suportado: {shader.name} ({context}, {SystemInfo.graphicsDeviceType}).");
        }

        private static Shader LoadTerrainShader(AssetBundle bundle, string id)
        {
            var shader = bundle.LoadAsset<Shader>("supersimpleterrain");
            var addPass = bundle.LoadAsset<Shader>("supersimpleterrainadd");
            CheckShader(shader, $"{SuperSimpleTerrainShader} em {id}");
            CheckShader(addPass, $"{SuperSimpleTerrainAddShader} em {id}");
            if (shader.name != SuperSimpleTerrainShader || addPass.name != SuperSimpleTerrainAddShader)
                throw new InvalidDataException($"Shader inesperado no bundle {id}: {shader.name} / {addPass.name}.");
            return shader;
        }

        private string[] DependencyOrder(string id)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var pending = new Stack<string>();
            pending.Push(id);
            while (pending.TryPop(out string current))
                if (visited.Add(current))
                    foreach (string dependency in pack.Bundles[current].dependencies)
                        pending.Push(dependency);
            return visited.OrderBy(bundle => pack.BundleOrder[bundle]).ToArray();
        }

        private void Acquire(string id)
        {
            if (!bundles.TryGetValue(id, out var loaded))
            {
                var bundle = pack.Bundles[id];
                pack.Verify(bundle);
                var asset = AssetBundle.LoadFromFile(pack.BundlePath(bundle));
                if (!asset)
                    throw new InvalidDataException($"Unity não conseguiu abrir {bundle.path}.");
                try
                {
                    var shader = id == pack.TerrainShaderBundleId ? LoadTerrainShader(asset, id) : null;
                    bundles.Add(id, loaded = new LoadedBundle { Asset = asset, TerrainShader = shader });
                }
                catch
                {
                    asset.Unload(true);
                    throw;
                }
            }
            loaded.Users++;
        }

        private void Release(string id)
        {
            var loaded = bundles[id];
            if (--loaded.Users == 0)
            {
                bundles.Remove(id);
                loaded.Asset.Unload(true);
            }
        }

        private Terrain TerrainAt(int column, int row)
        {
            int side = pack.Data.region.tilesPerSide;
            if (column < 0 || column >= side || row < 0 || row >= side)
                return null;
            return activeTiles.TryGetValue(pack.Data.tiles[row * side + column].id, out var tile) ? tile.Terrain : null;
        }

        private void Connect(MapPack.Tile tile)
        {
            int x = tile.column, z = tile.row;
            SetNeighbors(x, z);
            SetNeighbors(x - 1, z);
            SetNeighbors(x + 1, z);
            SetNeighbors(x, z - 1);
            SetNeighbors(x, z + 1);
        }

        private void SetNeighbors(int x, int z)
        {
            var terrain = TerrainAt(x, z);
            if (terrain)
                terrain.SetNeighbors(TerrainAt(x - 1, z), TerrainAt(x, z + 1), TerrainAt(x + 1, z), TerrainAt(x, z - 1));
        }

        private void Hide(string id)
        {
            if (!activeTiles.Remove(id, out var tile))
                return;
            if (tile.Instance)
            {
                tile.Instance.SetActive(false);
                Destroy(tile.Instance);
            }
            Connect(pack.Tiles[id]);
            for (int i = tile.Bundles.Length - 1; i >= 0; i--)
                Release(tile.Bundles[i]);
        }

        private void OnDestroy()
        {
            // At application shutdown Unity may have already destroyed the native bundle.
            foreach (var entry in bundles.OrderByDescending(pair => pack.BundleOrder[pair.Key]))
                if (entry.Value.Asset)
                    entry.Value.Asset.Unload(true);
            bundles.Clear();
            activeTiles.Clear();
        }
    }
}
