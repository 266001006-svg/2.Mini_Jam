#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ForestShip.Editor
{
    /// <summary>
    /// Automatically creates a ready-to-use native Unity 6 Tile Palette prefab containing
    /// all 32x32 floor/ceiling blocks and the 96x96 metal block.
    /// Also runnable manually via: Tools -> Create Forest Ship Tile Palette
    /// </summary>
    [InitializeOnLoad]
    public static class ForestShipPaletteCreator
    {
        private const string PaletteFolder = "Assets/Tiles";
        private const string PaletteName = "ForestShipPalette";
        private const string PalettePath = PaletteFolder + "/" + PaletteName + ".prefab";
        private const string BlockTileRoot = "Assets/Tiles/Blocks/";

        static ForestShipPaletteCreator()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(PalettePath) && AssetDatabase.LoadAssetAtPath<TileBase>(BlockTileRoot + "block_floor_top.asset") != null)
                {
                    CreatePalette();
                }
            };
        }

        [MenuItem("Tools/Create Forest Ship Tile Palette")]
        public static void CreatePalette()
        {
            if (!AssetDatabase.IsValidFolder(PaletteFolder))
            {
                AssetDatabase.CreateFolder("Assets", "Tiles");
            }

            if (File.Exists(PalettePath))
            {
                AssetDatabase.DeleteAsset(PalettePath);
            }

            // Create an official native Unity Tile Palette prefab
            var paletteGo = GridPaletteUtility.CreateNewPalette(
                PaletteFolder,
                PaletteName,
                GridLayout.CellLayout.Rectangle,
                GridPalette.CellSizing.Automatic,
                new Vector3(0.888889f, 0.888889f, 0f),
                GridLayout.CellSwizzle.XYZ
            );

            if (paletteGo == null)
            {
                Debug.LogError("[ForestShipPaletteCreator] Failed to create palette at " + PalettePath);
                return;
            }

            var path = AssetDatabase.GetAssetPath(paletteGo);
            var root = PrefabUtility.LoadPrefabContents(path);
            var tilemap = root.GetComponentInChildren<Tilemap>();
            if (tilemap != null)
            {
                // --- Floor Set: 3x3 corner-side-fill (uniform brightness) ---
                SetTile(tilemap, 0, 8, "block_floor_top_left");
                SetTile(tilemap, 1, 8, "block_floor_top");
                SetTile(tilemap, 2, 8, "block_floor_top_right");

                SetTile(tilemap, 0, 7, "block_floor_left");
                SetTile(tilemap, 1, 7, "block_floor_fill");
                SetTile(tilemap, 2, 7, "block_floor_right");

                SetTile(tilemap, 0, 6, "block_floor_bottom_left");
                SetTile(tilemap, 1, 6, "block_floor_bottom");
                SetTile(tilemap, 2, 6, "block_floor_bottom_right");

                // --- Floor GD-style Caps / Strips / Inner Corners ---
                SetTile(tilemap, 4, 8, "block_floor_single");
                SetTile(tilemap, 5, 8, "block_floor_horiz_left");
                SetTile(tilemap, 6, 8, "block_floor_horiz_mid");
                SetTile(tilemap, 7, 8, "block_floor_horiz_right");

                SetTile(tilemap, 4, 7, "block_floor_vert_top");
                SetTile(tilemap, 5, 7, "block_floor_vert_mid");
                SetTile(tilemap, 6, 7, "block_floor_vert_bottom");

                SetTile(tilemap, 4, 6, "block_floor_inner_tl");
                SetTile(tilemap, 5, 6, "block_floor_inner_tr");
                SetTile(tilemap, 6, 6, "block_floor_inner_bl");
                SetTile(tilemap, 7, 6, "block_floor_inner_br");

                // --- Ceiling Set: 3x3 corner-side-fill ---
                SetTile(tilemap, 0, 4, "block_ceiling_top_left");
                SetTile(tilemap, 1, 4, "block_ceiling_top");
                SetTile(tilemap, 2, 4, "block_ceiling_top_right");

                SetTile(tilemap, 0, 3, "block_ceiling_left");
                SetTile(tilemap, 1, 3, "block_ceiling_fill");
                SetTile(tilemap, 2, 3, "block_ceiling_right");

                SetTile(tilemap, 0, 2, "block_ceiling_bottom_left");
                SetTile(tilemap, 1, 2, "block_ceiling_bottom");
                SetTile(tilemap, 2, 2, "block_ceiling_bottom_right");

                // --- Ceiling GD-style Caps / Strips / Inner Corners ---
                SetTile(tilemap, 4, 4, "block_ceiling_single");
                SetTile(tilemap, 5, 4, "block_ceiling_horiz_left");
                SetTile(tilemap, 6, 4, "block_ceiling_horiz_mid");
                SetTile(tilemap, 7, 4, "block_ceiling_horiz_right");

                SetTile(tilemap, 4, 3, "block_ceiling_vert_top");
                SetTile(tilemap, 5, 3, "block_ceiling_vert_mid");
                SetTile(tilemap, 6, 3, "block_ceiling_vert_bottom");

                SetTile(tilemap, 4, 2, "block_ceiling_inner_tl");
                SetTile(tilemap, 5, 2, "block_ceiling_inner_tr");
                SetTile(tilemap, 6, 2, "block_ceiling_inner_bl");
                SetTile(tilemap, 7, 2, "block_ceiling_inner_br");

                // Stepped arch underside helpers + 96x96 metal block + new calm floor fill variants
                SetTile(tilemap, 0, 0, "block_ceiling_corner_left");
                SetTile(tilemap, 1, 0, "block_ceiling_edge");
                SetTile(tilemap, 2, 0, "block_ceiling_corner_right");
                SetTile(tilemap, 4, 0, "metal_block_96");

                SetTile(tilemap, 5, 0, "block_floor_fill_plain");
                SetTile(tilemap, 6, 0, "block_floor_fill_v2");
                SetTile(tilemap, 7, 0, "block_floor_fill_v3");
                SetTile(tilemap, 8, 0, "block_floor_fill_v4");

                SetTile(tilemap, 5, -1, "block_ceiling_fill_plain");
                SetTile(tilemap, 6, -1, "block_ceiling_fill_v2");
                SetTile(tilemap, 7, -1, "block_ceiling_fill_v3");
                SetTile(tilemap, 8, -1, "block_ceiling_fill_v4");

                tilemap.CompressBounds();
            }

            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[ForestShipPaletteCreator] Created Tile Palette at " + path);
        }

        private static void SetTile(Tilemap tm, int x, int y, string name)
        {
            var tile = AssetDatabase.LoadAssetAtPath<TileBase>(BlockTileRoot + name + ".asset");
            if (tile != null)
            {
                tm.SetTile(new Vector3Int(x, y, 0), tile);
            }
        }
    }
}
#endif
