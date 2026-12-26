#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ForestShip.Editor
{
    /// <summary>
    /// One-click helper to rebuild or reset the Forest / Greenery Spaceship Habitat 2D map
    /// using the 32x32 modular floor/ceiling tileset, logarithmic arc ceiling, and 96x96 metal block.
    /// Run via: Tools -> Rebuild Forest Ship Map
    /// </summary>
    public static class ForestShipMapBuilder
    {
        private const string SpriteRoot = "Assets/Sprites/Environment/";
        private const string BlockSpriteRoot = "Assets/Sprites/Environment/Blocks/";
        private const string BlockTileRoot = "Assets/Tiles/Blocks/";
        private const string RootObjectName = "ForestShipMap";
        private const int TotalCols = 20;

        [MenuItem("Tools/Rebuild Forest Ship Map")]
        public static void RebuildMap()
        {
            var existing = GameObject.Find(RootObjectName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            var root = new GameObject(RootObjectName);
            Undo.RegisterCreatedObjectUndo(root, "Rebuild Forest Ship Map");

            // Setup Camera
            var cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                cam.backgroundColor = new Color(0.055f, 0.071f, 0.067f, 1f);
                cam.transform.position = new Vector3(0f, 0f, -10f);
            }

            // Background bulkhead shifted down to sit flush on the 2-row 32x32 floor
            CreateSpriteChild(root.transform, "BackgroundBulkhead", SpriteRoot + "bg_bulkhead.png",
                new Vector3(0f, 0.666667f, 0f), Vector3.one, -10);

            // Space outside background behind the transparent window frame (520x220 @ 72 PPU)
            CreateSpriteChild(root.transform, "SpaceOutside", SpriteRoot + "space_outside.png",
                new Vector3(-2.569444f, 0.388889f, 0f), Vector3.one, -9);

            // Window frame with inner drop shadow & glass sheen (transparent center)
            CreateSpriteChild(root.transform, "WindowFrame", SpriteRoot + "window_frame.png",
                new Vector3(-2.569444f, 0.388889f, 0f), Vector3.one, -8);

            // Background ferns seated behind the top grass row
            CreateSpriteChild(root.transform, "FernCluster_Left", SpriteRoot + "prop_fern_cluster.png",
                new Vector3(-5.708333f, -2.777778f, 0f), Vector3.one, -5);
            CreateSpriteChild(root.transform, "FernCluster_Mid", SpriteRoot + "prop_fern_cluster.png",
                new Vector3(1.583333f, -2.805556f, 0f), Vector3.one, -5);
            CreateSpriteChild(root.transform, "FernCluster_Right", SpriteRoot + "prop_fern_cluster.png",
                new Vector3(4.333333f, -2.868056f, 0f), new Vector3(0.8125f, 0.8125f, 1f), -5);

            // Shared 32x32 Block Grid (32 / 36 PPU = 0.888889 units per cell; 20 cols across 16:9)
            var gridGo = new GameObject("BlockGrid");
            gridGo.transform.SetParent(root.transform, false);
            gridGo.transform.position = new Vector3(-8.888889f, -5.0f, 0f);
            var grid = gridGo.AddComponent<Grid>();
            grid.cellSize = new Vector3(0.888889f, 0.888889f, 0f);

            // Floor Tilemap (32x32 cubes with alternating fill/top variants)
            var floorGo = new GameObject("GroundTilemap");
            floorGo.transform.SetParent(gridGo.transform, false);
            var floorTm = floorGo.AddComponent<Tilemap>();
            var floorRend = floorGo.AddComponent<TilemapRenderer>();
            floorRend.sortingOrder = 0;
            floorGo.AddComponent<TilemapCollider2D>();

            var fillTile = LoadTile("block_floor_fill");
            var topTile = LoadTile("block_floor_top");
            if (fillTile != null && topTile != null)
            {
                for (int x = -1; x <= 20; x++)
                {
                    floorTm.SetTile(new Vector3Int(x, 0, 0), fillTile);
                    floorTm.SetTile(new Vector3Int(x, 1, 0), topTile);
                }
            }

            // Logarithmic Arc Ceiling Tilemap
            var ceilGo = new GameObject("CeilingArcTilemap");
            ceilGo.transform.SetParent(gridGo.transform, false);
            var ceilTm = ceilGo.AddComponent<Tilemap>();
            var ceilRend = ceilGo.AddComponent<TilemapRenderer>();
            ceilRend.sortingOrder = 2;
            ceilGo.AddComponent<TilemapCollider2D>();

            var cFill = LoadTile("block_ceiling_fill");
            var cEdge = LoadTile("block_ceiling_edge");
            var cLeft = LoadTile("block_ceiling_corner_left");
            var cRight = LoadTile("block_ceiling_corner_right");
            if (cFill != null && cEdge != null && cLeft != null && cRight != null)
            {
                for (int col = 0; col < TotalCols; col++)
                {
                    int cy = CeilingBottomRow(col);
                    int leftCy = col > 0 ? CeilingBottomRow(col - 1) : cy;
                    int rightCy = col < TotalCols - 1 ? CeilingBottomRow(col + 1) : cy;
                    for (int row = cy; row < 12; row++)
                    {
                        TileBase t = cFill;
                        if (row == cy)
                        {
                            if (leftCy > cy && rightCy <= cy) t = cLeft;
                            else if (rightCy > cy && leftCy <= cy) t = cRight;
                            else t = cEdge;
                        }
                        ceilTm.SetTile(new Vector3Int(col, row, 0), t);
                    }
                }
            }

            // Left boundary wall with BoxCollider2D
            var wallLeft = CreateSpriteChild(root.transform, "WallLeft", SpriteRoot + "wall_left.png",
                new Vector3(-8.930556f, 0f, 0f), Vector3.one, 5);
            if (wallLeft != null)
            {
                var colL = wallLeft.AddComponent<BoxCollider2D>();
                colL.offset = new Vector2(0.05f, 0f);
                colL.size = new Vector2(1.45f, 10f);
            }

            // Right boundary wall with centered slightly tilted exit door
            var wallRight = CreateSpriteChild(root.transform, "WallRight_ExitDoor", SpriteRoot + "wall_right_door.png",
                new Vector3(7.694444f, 0f, 0f), Vector3.one, 5);
            if (wallRight != null)
            {
                var colR = wallRight.AddComponent<BoxCollider2D>();
                colR.offset = new Vector2(0.35f, 0f);
                colR.size = new Vector2(2.3f, 10f);

                var doorTrigger = new GameObject("ExitDoorTrigger");
                doorTrigger.transform.SetParent(wallRight.transform, false);
                doorTrigger.transform.localPosition = new Vector3(0f, -1f, 0f);
                var trig = doorTrigger.AddComponent<BoxCollider2D>();
                trig.isTrigger = true;
                trig.size = new Vector2(1.5f, 3.1f);
                doorTrigger.AddComponent<StageExitDoor>();
            }

            // Sample 96x96 blocky metal prop snapped onto exact 3x3 cells in the ground
            CreateSpriteChild(root.transform, "MetalBlock96_Sample", BlockSpriteRoot + "metal_block_96.png",
                new Vector3(-3.111111f, -4.555556f, 0f), Vector3.one, 1);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[ForestShipMapBuilder] Rebuilt Forest Ship Map with 32x32 tileset and logarithmic arc ceiling.");
        }

        private static int CeilingBottomRow(int col)
        {
            int d = Mathf.Min(col, (TotalCols - 1) - col);
            return Mathf.RoundToInt(6f + 1.85f * Mathf.Log(1f + d));
        }

        private static TileBase LoadTile(string name)
        {
            return AssetDatabase.LoadAssetAtPath<TileBase>(BlockTileRoot + name + ".asset");
        }

        private static GameObject CreateSpriteChild(
            Transform parent, string name, string assetPath,
            Vector3 localPos, Vector3 localScale, int sortingOrder)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null)
            {
                Debug.LogWarning("[ForestShipMapBuilder] Sprite not found: " + assetPath);
                return null;
            }

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            return go;
        }
    }
}
#endif
