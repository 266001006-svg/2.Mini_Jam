#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ForestShip.Editor
{
    /// <summary>
    /// Safely adds 3 layered Tilemaps under ForestShipMap -> BlockGrid WITHOUT touching
    /// your existing window, Sprite Mask, parallax script, or already-painted tiles:
    ///   - GroundTilemap            (floor, sortingOrder 0, with TilemapCollider2D)
    ///   - BackgroundTilemap        (background, sortingOrder -12, no collider)
    ///   - BackgroundObjectsTilemap (objects in front of background, sortingOrder -6, no collider)
    /// </summary>
    public static class ForestShipTilemapLayers
    {
        private const string MapRootName = "ForestShipMap";
        private const string GridName = "BlockGrid";

        [MenuItem("Tools/Setup 3 Layered Tilemaps")]
        public static void SetupLayers()
        {
            var mapRoot = GameObject.Find(MapRootName);
            Transform gridTransform = null;

            if (mapRoot != null)
            {
                var found = mapRoot.transform.Find(GridName);
                if (found != null) gridTransform = found;
            }

            if (gridTransform == null)
            {
                var existingGrid = Object.FindFirstObjectByType<Grid>();
                if (existingGrid != null)
                {
                    gridTransform = existingGrid.transform;
                }
                else
                {
                    var gridGo = new GameObject(GridName);
                    Undo.RegisterCreatedObjectUndo(gridGo, "Create BlockGrid");
                    if (mapRoot != null) gridGo.transform.SetParent(mapRoot.transform, false);
                    gridGo.transform.position = new Vector3(-8.888889f, -5f, 0f);
                    var grid = gridGo.AddComponent<Grid>();
                    grid.cellSize = new Vector3(0.888889f, 0.888889f, 0f);
                    gridTransform = gridGo.transform;
                }
            }

            EnsureTilemap(gridTransform, "BackgroundTilemap", sortingOrder: -12, withCollider: false);
            EnsureTilemap(gridTransform, "BackgroundObjectsTilemap", sortingOrder: -6, withCollider: false);
            EnsureTilemap(gridTransform, "GroundTilemap", sortingOrder: 0, withCollider: true);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[ForestShipTilemapLayers] Ensured BackgroundTilemap (-12), BackgroundObjectsTilemap (-6), and GroundTilemap (0).");
        }

        [MenuItem("Tools/Fix Extra Tilemap Grid")]
        public static void FixExtraTilemapGrid()
        {
            var blockGrid = GameObject.Find(GridName);
            if (blockGrid == null)
            {
                Debug.LogError("[ForestShipTilemapLayers] Could not find BlockGrid.");
                return;
            }

            // Find any separate Grid object that isn't BlockGrid
            var grids = Object.FindObjectsByType<Grid>(FindObjectsSortMode.None);
            int moved = 0;
            foreach (var g in grids)
            {
                if (g.gameObject == blockGrid) continue;
                // Move every child Tilemap into BlockGrid
                for (int i = g.transform.childCount - 1; i >= 0; i--)
                {
                    var child = g.transform.GetChild(i);
                    if (child.GetComponent<Tilemap>() != null)
                    {
                        Undo.SetTransformParent(child, blockGrid.transform, "Move Tilemap to BlockGrid");
                        child.localPosition = Vector3.zero;
                        moved++;
                    }
                }
                if (g.transform.childCount == 0)
                {
                    Undo.DestroyObjectImmediate(g.gameObject);
                }
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[ForestShipTilemapLayers] Moved {moved} Tilemap(s) into BlockGrid and removed empty extra Grid(s).");
        }

        private static GameObject EnsureTilemap(Transform parent, string name, int sortingOrder, bool withCollider)
        {
            Transform existing = parent.Find(name);
            GameObject go;

            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, "Create " + name);
                go.transform.SetParent(parent, false);
            }

            if (go.GetComponent<Tilemap>() == null)
            {
                Undo.AddComponent<Tilemap>(go);
            }

            var renderer = go.GetComponent<TilemapRenderer>();
            if (renderer == null)
            {
                renderer = Undo.AddComponent<TilemapRenderer>(go);
            }
            renderer.sortingOrder = sortingOrder;

            if (withCollider && go.GetComponent<TilemapCollider2D>() == null)
            {
                Undo.AddComponent<TilemapCollider2D>(go);
            }

            return go;
        }
    }
}
#endif
