#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ForestShip.Editor
{
    /// <summary>
    /// Builds the large 64x22 arched cavern map matching the user's silhouette sketch,
    /// using full Geometry Dash-style auto-tiling (outer corners, sides, inner concave corners,
    /// strips, caps, and fills) and a seamlessly repeating X+Y BackgroundBulkhead.
    /// Preserves your existing SpaceOutside, WindowFrame, Sprite Mask, and parallax script.
    /// Run via: Tools -> Build Big Arc Map
    /// </summary>
    public static class ForestShipArcMapBuilder
    {
        private const int MapW = 64;
        private const int MapH = 22;
        private const float CellSize = 32f / 36f; // 0.888889 units per block
        private const string BlockTileRoot = "Assets/Tiles/Blocks/";

        // Sampled directly from the user's arc silhouette sketch (0 = bottom row, 21 = top row)
        private static readonly int[] FloorTop = new int[]
        {
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 4, 4, 5,
            6, 6, 7, 7, 8, 8, 8, 9, 9, 9, 8, 8, 8, 8, 7, 7,
            6, 6, 5, 4, 4, 3, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0
        };

        private static readonly int[] CeilBot = new int[]
        {
            6, 8, 10, 11, 11, 12, 12, 12, 13, 13, 13, 13, 14, 14, 15, 15,
            15, 16, 16, 17, 17, 17, 17, 17, 18, 18, 18, 18, 18, 18, 18, 18,
            18, 18, 17, 17, 17, 16, 15, 15, 14, 14, 13, 13, 12, 12, 11, 11,
            10, 10, 9, 9, 9, 9, 9, 9, 9, 9, 9, 10, 10, 10, 10, 10
        };

        [MenuItem("Tools/Build Big Arc Map")]
        public static void BuildArcMap()
        {
            // Ensure layered tilemaps exist first
            ForestShipTilemapLayers.SetupLayers();

            var mapRoot = GameObject.Find("ForestShipMap");
            var gridGo = GameObject.Find("BlockGrid");
            if (gridGo == null)
            {
                Debug.LogError("[ForestShipArcMapBuilder] Could not find BlockGrid.");
                return;
            }

            Vector3 origin = gridGo.transform.position;
            float worldW = MapW * CellSize;
            float worldH = MapH * CellSize;

            // 1. Tile the seamless BackgroundBulkhead across the entire 64x22 cavern!
            var bgGo = GameObject.Find("BackgroundBulkhead");
            if (bgGo != null)
            {
                var bgSr = bgGo.GetComponent<SpriteRenderer>();
                if (bgSr != null && bgSr.sprite != null)
                {
                    Undo.RecordObject(bgGo.transform, "Resize BackgroundBulkhead");
                    Undo.RecordObject(bgSr, "Tile BackgroundBulkhead");
                    bgGo.transform.localScale = Vector3.one;
                    bgSr.drawMode = SpriteDrawMode.Tiled;
                    bgSr.size = new Vector2(worldW + 6f, worldH + 6f);
                    bgSr.sortingOrder = -10;
                    bgGo.transform.position = new Vector3(
                        origin.x + worldW * 0.5f,
                        origin.y + worldH * 0.5f,
                        0f
                    );
                }
            }

            // 2. Build solid grids
            bool[,] floorSolid = new bool[MapH, MapW];
            bool[,] ceilSolid = new bool[MapH, MapW];
            for (int x = 0; x < MapW; x++)
            {
                for (int y = 0; y < MapH; y++)
                {
                    floorSolid[y, x] = (y <= FloorTop[x]);
                    ceilSolid[y, x] = (y >= CeilBot[x]);
                }
            }

            // 3. Auto-tile GroundTilemap & CeilingArcTilemap
            var cache = new Dictionary<string, TileBase>();
            var floorTm = FindTilemap("GroundTilemap");
            if (floorTm != null)
            {
                Undo.RecordObject(floorTm, "Build Arc Floor");
                floorTm.ClearAllTiles();
                for (int y = 0; y < MapH; y++)
                {
                    for (int x = 0; x < MapW; x++)
                    {
                        if (!floorSolid[y, x]) continue;
                        string tileName = PickAutoTile("block_floor", floorSolid, x, y, clampBottomSolid: true, clampTopSolid: false);
                        if (tileName == "block_floor_fill")
                        {
                            // Deterministic natural mix: mostly calm plain fill + subtle variants
                            int h = ((x * 73856093) ^ (y * 19349663)) & 0x7FFFFFFF;
                            int mod = h % 11;
                            if (mod < 6) tileName = "block_floor_fill_plain";
                            else if (mod == 6) tileName = "block_floor_fill";
                            else if (mod == 7) tileName = "block_floor_fill_v2";
                            else if (mod == 8) tileName = "block_floor_fill_v3";
                            else tileName = "block_floor_fill_v4";
                        }
                        floorTm.SetTile(new Vector3Int(x, y, 0), GetTile(cache, tileName));
                    }
                }
                floorTm.CompressBounds();
            }

            var ceilTm = FindTilemap("CeilingArcTilemap");
            if (ceilTm == null && mapRoot != null)
            {
                var cGo = new GameObject("CeilingArcTilemap");
                cGo.transform.SetParent(gridGo.transform, false);
                ceilTm = cGo.AddComponent<Tilemap>();
                cGo.AddComponent<TilemapRenderer>().sortingOrder = 2;
                cGo.AddComponent<TilemapCollider2D>();
            }
            if (ceilTm != null)
            {
                Undo.RecordObject(ceilTm, "Build Arc Ceiling");
                ceilTm.ClearAllTiles();
                for (int y = 0; y < MapH; y++)
                {
                    for (int x = 0; x < MapW; x++)
                    {
                        if (!ceilSolid[y, x]) continue;
                        string tileName = PickAutoTile("block_ceiling", ceilSolid, x, y, clampBottomSolid: false, clampTopSolid: true);
                        if (tileName == "block_ceiling_fill")
                        {
                            // Deterministic natural mix: mostly calm plain hull + subtle vents/bolts/moss
                            int h = ((x * 83492791) ^ (y * 297121507)) & 0x7FFFFFFF;
                            int mod = h % 12;
                            if (mod < 7) tileName = "block_ceiling_fill_plain";
                            else if (mod == 7) tileName = "block_ceiling_fill";
                            else if (mod == 8) tileName = "block_ceiling_fill_v2";
                            else if (mod == 9) tileName = "block_ceiling_fill_v3";
                            else tileName = "block_ceiling_fill_v4";
                        }
                        ceilTm.SetTile(new Vector3Int(x, y, 0), GetTile(cache, tileName));
                    }
                }
                ceilTm.CompressBounds();
            }

            // 4. Reposition side boundary walls to frame the full 64-block wide cavern
            var wallLeft = GameObject.Find("WallLeft");
            if (wallLeft != null)
            {
                Undo.RecordObject(wallLeft.transform, "Move WallLeft");
                wallLeft.transform.position = new Vector3(origin.x - 0.5f, origin.y + 5f, 0f);
                wallLeft.transform.localScale = new Vector3(1f, 2.1f, 1f);
            }

            var wallRight = GameObject.Find("WallRight_ExitDoor");
            if (wallRight != null)
            {
                Undo.RecordObject(wallRight.transform, "Move WallRight_ExitDoor");
                wallRight.transform.position = new Vector3(origin.x + worldW + 0.5f, origin.y + 5f, 0f);
                wallRight.transform.localScale = new Vector3(1f, 1f, 1f);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[ForestShipArcMapBuilder] Built {MapW}x{MapH} arched map with repeating bulkhead background!");
        }

        [MenuItem("Tools/Add Extra Windows")]
        public static void AddExtraWindows()
        {
            var mapRoot = GameObject.Find("ForestShipMap");
            var gridGo = GameObject.Find("BlockGrid");
            if (gridGo == null)
            {
                Debug.LogError("[ForestShipArcMapBuilder] Could not find BlockGrid.");
                return;
            }

            Vector3 origin = gridGo.transform.position;
            Transform parent = mapRoot != null ? mapRoot.transform : null;

            // Middle top: high inside the arched dome above the floor hill (col ~26, row ~13.5)
            Vector3 midTopPos = new Vector3(origin.x + 26f * CellSize, origin.y + 13.5f * CellSize, 0f);
            CreateMaskedWindow(parent, "Window_MiddleTop", midTopPos);

            // Right bottom: inside the wide valley approaching the right exit door (col ~50, row ~4.2)
            Vector3 rightBotPos = new Vector3(origin.x + 50f * CellSize, origin.y + 4.2f * CellSize, 0f);
            CreateMaskedWindow(parent, "Window_RightBottom", rightBotPos);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[ForestShipArcMapBuilder] Added Window_MiddleTop and Window_RightBottom with Sprite Masks and parallax.");
        }

        private static void CreateMaskedWindow(Transform parent, string groupName, Vector3 worldPos)
        {
            var existing = GameObject.Find(groupName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            var spaceSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Environment/space_outside.png");
            var frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Environment/window_frame.png");
            if (spaceSprite == null || frameSprite == null)
            {
                Debug.LogWarning("[ForestShipArcMapBuilder] Missing space_outside.png or window_frame.png.");
                return;
            }

            var group = new GameObject(groupName);
            Undo.RegisterCreatedObjectUndo(group, "Create " + groupName);
            if (parent != null) group.transform.SetParent(parent, false);
            group.transform.position = worldPos;

            // Space outside (masked + infinite parallax)
            var spaceGo = new GameObject("SpaceOutside");
            spaceGo.transform.SetParent(group.transform, false);
            var spaceSr = spaceGo.AddComponent<SpriteRenderer>();
            spaceSr.sprite = spaceSprite;
            spaceSr.sortingOrder = -9;
            spaceSr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            spaceGo.AddComponent<WindowSpaceParallax>();

            // Window frame with inner drop shadow & glass sheen
            var frameGo = new GameObject("WindowFrame");
            frameGo.transform.SetParent(group.transform, false);
            var frameSr = frameGo.AddComponent<SpriteRenderer>();
            frameSr.sprite = frameSprite;
            frameSr.sortingOrder = -8;

            // Sprite Mask clipping the stars cleanly inside the frame
            var maskGo = new GameObject("Sprite Mask");
            maskGo.transform.SetParent(frameGo.transform, false);
            maskGo.transform.localScale = new Vector3(0.96f, 0.90f, 1f);
            var mask = maskGo.AddComponent<SpriteMask>();
            mask.sprite = spaceSprite;
        }

        private static string PickAutoTile(
            string prefix, bool[,] grid, int x, int y,
            bool clampBottomSolid, bool clampTopSolid)
        {
            bool Solid(int cx, int cy)
            {
                if (cx < 0 || cx >= MapW) return true;
                if (cy < 0) return clampBottomSolid;
                if (cy >= MapH) return clampTopSolid;
                return grid[cy, cx];
            }

            bool u = Solid(x, y + 1);
            bool d = Solid(x, y - 1);
            bool l = Solid(x - 1, y);
            bool r = Solid(x + 1, y);

            if (!u && !d && !l && !r) return prefix + "_single";
            if (!u && !d)
            {
                if (!l) return prefix + "_horiz_left";
                if (!r) return prefix + "_horiz_right";
                return prefix + "_horiz_mid";
            }
            if (!l && !r)
            {
                if (!u) return prefix + "_vert_top";
                if (!d) return prefix + "_vert_bottom";
                return prefix + "_vert_mid";
            }
            if (!u && !l) return prefix + "_top_left";
            if (!u && !r) return prefix + "_top_right";
            if (!d && !l) return prefix + "_bottom_left";
            if (!d && !r) return prefix + "_bottom_right";
            if (!u) return prefix + "_top";
            if (!d) return prefix + "_bottom";
            if (!l) return prefix + "_left";
            if (!r) return prefix + "_right";

            // Inner concave corners (Geometry Dash-style L-joints)
            if (!Solid(x - 1, y + 1)) return prefix + "_inner_tl";
            if (!Solid(x + 1, y + 1)) return prefix + "_inner_tr";
            if (!Solid(x - 1, y - 1)) return prefix + "_inner_bl";
            if (!Solid(x + 1, y - 1)) return prefix + "_inner_br";

            return prefix + "_fill";
        }

        private static TileBase GetTile(Dictionary<string, TileBase> cache, string name)
        {
            if (cache.TryGetValue(name, out var t)) return t;
            t = AssetDatabase.LoadAssetAtPath<TileBase>(BlockTileRoot + name + ".asset");
            cache[name] = t;
            return t;
        }

        private static Tilemap FindTilemap(string name)
        {
            var go = GameObject.Find(name);
            return go != null ? go.GetComponent<Tilemap>() : null;
        }
    }
}
#endif
