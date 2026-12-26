#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ForestShip.Editor
{
    /// <summary>
    /// Places both dramatic full-height foreground structures (steel vine pillars, giant vine ropes,
    /// vertical conduit cables) AND smaller atmospheric greenery (trailing vines, hanging lamps,
    /// floor tufts) in front of everything (sortingOrder 14-17) across the 116x26 two-hill map.
    /// Run via: Tools -> Add Foreground Objects
    /// </summary>
    public static class ForestShipForeground
    {
        private const string FgRoot = "Assets/Sprites/Environment/Foreground/";
        private const float CellSize = 32f / 36f;

        [MenuItem("Tools/Add Foreground Objects")]
        public static void AddForeground()
        {
            var mapRoot = GameObject.Find("ForestShipMap");
            var gridGo = GameObject.Find("BlockGrid");
            if (gridGo == null)
            {
                Debug.LogError("[ForestShipForeground] Could not find BlockGrid.");
                return;
            }

            var existing = GameObject.Find("ForegroundObjects");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            var fgParent = new GameObject("ForegroundObjects");
            Undo.RegisterCreatedObjectUndo(fgParent, "Add Foreground Objects");
            if (mapRoot != null) fgParent.transform.SetParent(mapRoot.transform, false);

            Vector3 origin = gridGo.transform.position;
            Vector3 At(float col, float row) =>
                new Vector3(origin.x + col * CellSize, origin.y + row * CellSize, 0f);

            // --- Full-height vertical foreground framing props (span floor to ceiling!) ---
            Spawn(fgParent.transform, "FG_PillarVines_Left",   "fg_pillar_vines.png",          At(2f,  7.0f),  1.15f, 17);
            Spawn(fgParent.transform, "FG_GiantVine_01",       "fg_giant_vine_rope.png",       At(17f, 12.0f), 1.35f, 16);
            Spawn(fgParent.transform, "FG_CableCluster_Mid",   "fg_hanging_cable_cluster.png", At(46f, 8.8f),  1.25f, 16);
            Spawn(fgParent.transform, "FG_PillarVines_Center", "fg_pillar_vines.png",          At(61f, 9.5f),  1.30f, 17);
            Spawn(fgParent.transform, "FG_GiantVine_02",       "fg_giant_vine_rope.png",       At(94f, 12.0f), 1.35f, 16);
            Spawn(fgParent.transform, "FG_CableCluster_Right", "fg_hanging_cable_cluster.png", At(112f, 6.8f), 1.15f, 16);

            // --- Hanging canopy vine clusters along the arched ceiling ---
            Spawn(fgParent.transform, "FG_VineCluster_01", "fg_vine_cluster.png", At(14f, 19.2f), 1.25f, 15);
            Spawn(fgParent.transform, "FG_VineCluster_02", "fg_vine_cluster.png", At(33f, 21.8f), 1.35f, 15);
            Spawn(fgParent.transform, "FG_VineCluster_03", "fg_vine_cluster.png", At(53f, 15.2f), 1.20f, 15);
            Spawn(fgParent.transform, "FG_VineCluster_04", "fg_vine_cluster.png", At(76f, 23.0f), 1.35f, 15);
            Spawn(fgParent.transform, "FG_VineCluster_05", "fg_vine_cluster.png", At(95f, 19.5f), 1.25f, 15);

            // --- Hanging sci-fi emerald grow-light lamps ---
            Spawn(fgParent.transform, "FG_Lamp_01", "fg_hanging_lamp.png", At(26f, 22.1f), 1.15f, 14);
            Spawn(fgParent.transform, "FG_Lamp_02", "fg_hanging_lamp.png", At(53f, 15.2f), 1.10f, 14);
            Spawn(fgParent.transform, "FG_Lamp_03", "fg_hanging_lamp.png", At(80f, 23.1f), 1.15f, 14);
            Spawn(fgParent.transform, "FG_Lamp_04", "fg_hanging_lamp.png", At(104f, 15.5f), 1.10f, 14);

            // --- Lush foreground floor tufts framing the valleys ---
            Spawn(fgParent.transform, "FG_Tuft_01", "fg_floor_tuft.png", At(5f, 0.8f), 1.30f, 16);
            Spawn(fgParent.transform, "FG_Tuft_02", "fg_floor_tuft.png", At(49f, 0.8f), 1.35f, 16);
            Spawn(fgParent.transform, "FG_Tuft_03", "fg_floor_tuft.png", At(58f, 0.8f), 1.25f, 16);
            Spawn(fgParent.transform, "FG_Tuft_04", "fg_floor_tuft.png", At(101f, 0.8f), 1.30f, 16);
            Spawn(fgParent.transform, "FG_Tuft_05", "fg_floor_tuft.png", At(110f, 0.8f), 1.20f, 16);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[ForestShipForeground] Added full-height pillars, giant vines, cables, lamps, and tufts under ForestShipMap/ForegroundObjects!");
        }

        private static void Spawn(Transform parent, string name, string file, Vector3 pos, float scale, int sortingOrder)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(FgRoot + file);
            if (sprite == null)
            {
                Debug.LogWarning("[ForestShipForeground] Missing sprite: " + FgRoot + file);
                return;
            }

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
        }
    }
}
#endif
