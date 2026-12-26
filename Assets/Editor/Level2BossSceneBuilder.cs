#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace ForestShip.Editor
{
    /// <summary>
    /// Creates a brand-new boss fight scene (Assets/Scenes/Level2SceneBoss.unity)
    /// following the exact same forest/greenery spaceship habitat style as Level2Scene:
    ///   - Wide, decently flat arena floor (42 columns) ideal for dashing/laser boss fights
    ///   - Grand high single-arch dome ceiling with subtle-grid high-contrast hull tiles
    ///   - Seamlessly repeating darkened bulkhead background
    ///   - 3 masked parallax space windows
    ///   - Full-height edge foreground props (leaving the center arena completely readable)
    ///   - Boss pre-placed facing left with its Animator controller wired up
    /// Run via: Tools -> Create Level2SceneBoss
    /// </summary>
    public static class Level2BossSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Level2SceneBoss.unity";
        private const string EnvRoot = "Assets/Sprites/Environment/";
        private const string BlockTileRoot = "Assets/Tiles/Blocks/";
        private const string FgRoot = "Assets/Sprites/Environment/Foreground/";
        private const int MapW = 42;
        private const int MapH = 18;
        private const float CellSize = 32f / 36f;

        [MenuItem("Tools/Create Level2SceneBoss")]
        public static void CreateBossScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Main Camera (orthographic 2D, centered on the arena)
            float worldW = MapW * CellSize;
            float worldH = MapH * CellSize;
            Vector3 origin = new Vector3(-8.888889f, -5.0f, 0f);
            Vector3 At(float col, float row) =>
                new Vector3(origin.x + col * CellSize, origin.y + row * CellSize, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(origin.x + worldW * 0.35f, origin.y + 6.5f * CellSize, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.055f, 0.071f, 0.067f, 1f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            // 2. Global Light 2D (matches URP 2D setup)
            var lightGo = new GameObject("Global Light 2D");
            var light2D = lightGo.AddComponent<Light2D>();
            light2D.lightType = Light2D.LightType.Global;
            light2D.intensity = 1f;
            light2D.color = Color.white;

            // 3. Root container
            var root = new GameObject("ForestShipBossMap");

            // 4. Seamlessly repeating darkened bulkhead background
            var bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EnvRoot + "bg_bulkhead.png");
            if (bgSprite != null)
            {
                var bgGo = new GameObject("BackgroundBulkhead");
                bgGo.transform.SetParent(root.transform, false);
                bgGo.transform.position = new Vector3(origin.x + worldW * 0.5f, origin.y + worldH * 0.5f, 0f);
                var bgSr = bgGo.AddComponent<SpriteRenderer>();
                bgSr.sprite = bgSprite;
                bgSr.drawMode = SpriteDrawMode.Tiled;
                bgSr.size = new Vector2(worldW + 6f, worldH + 6f);
                bgSr.sortingOrder = -10;
            }

            // 5. BlockGrid with layered tilemaps
            var gridGo = new GameObject("BlockGrid");
            gridGo.transform.SetParent(root.transform, false);
            gridGo.transform.position = origin;
            var grid = gridGo.AddComponent<Grid>();
            grid.cellSize = new Vector3(CellSize, CellSize, 0f);

            var bgTmGo = new GameObject("BackgroundTilemap");
            bgTmGo.transform.SetParent(gridGo.transform, false);
            bgTmGo.AddComponent<Tilemap>();
            bgTmGo.AddComponent<TilemapRenderer>().sortingOrder = -12;

            var bgObjTmGo = new GameObject("BackgroundObjectsTilemap");
            bgObjTmGo.transform.SetParent(gridGo.transform, false);
            bgObjTmGo.AddComponent<Tilemap>();
            bgObjTmGo.AddComponent<TilemapRenderer>().sortingOrder = -6;

            var floorGo = new GameObject("GroundTilemap");
            floorGo.transform.SetParent(gridGo.transform, false);
            var floorTm = floorGo.AddComponent<Tilemap>();
            floorGo.AddComponent<TilemapRenderer>().sortingOrder = 0;
            floorGo.AddComponent<TilemapCollider2D>();

            var ceilGo = new GameObject("CeilingArcTilemap");
            ceilGo.transform.SetParent(gridGo.transform, false);
            var ceilTm = ceilGo.AddComponent<Tilemap>();
            ceilGo.AddComponent<TilemapRenderer>().sortingOrder = 2;
            ceilGo.AddComponent<TilemapCollider2D>();

            // Build solid grids: decently flat floor (rows 0..1 across entire arena!)
            // + grand smooth single-arch dome ceiling
            bool[,] floorSolid = new bool[MapH, MapW];
            bool[,] ceilSolid = new bool[MapH, MapW];
            for (int x = 0; x < MapW; x++)
            {
                int floorTop = 1; // completely flat boss fighting floor
                float norm = (x - (MapW - 1) * 0.5f) / ((MapW - 1) * 0.5f); // -1..+1
                int ceilBot = Mathf.RoundToInt(15.2f - 6.8f * norm * norm);
                ceilBot = Mathf.Clamp(ceilBot, 8, MapH - 2);

                for (int y = 0; y < MapH; y++)
                {
                    floorSolid[y, x] = (y <= floorTop);
                    ceilSolid[y, x] = (y >= ceilBot);
                }
            }

            var cache = new Dictionary<string, TileBase>();
            for (int y = 0; y < MapH; y++)
            {
                for (int x = 0; x < MapW; x++)
                {
                    if (floorSolid[y, x])
                    {
                        string tName = PickAutoTile("block_floor", floorSolid, x, y, true, false);
                        if (tName == "block_floor_fill")
                        {
                            int h = ((x * 73856093) ^ (y * 19349663)) & 0x7FFFFFFF;
                            int m = h % 11;
                            tName = m < 6 ? "block_floor_fill_plain"
                                  : m == 6 ? "block_floor_fill"
                                  : m == 7 ? "block_floor_fill_v2"
                                  : m == 8 ? "block_floor_fill_v3"
                                  : "block_floor_fill_v4";
                        }
                        floorTm.SetTile(new Vector3Int(x, y, 0), GetTile(cache, tName));
                    }

                    if (ceilSolid[y, x])
                    {
                        string tName = PickAutoTile("block_ceiling", ceilSolid, x, y, false, true);
                        if (tName == "block_ceiling_fill")
                        {
                            int h = ((x * 83492791) ^ (y * 297121507)) & 0x7FFFFFFF;
                            int m = h % 12;
                            tName = m < 7 ? "block_ceiling_fill_plain"
                                  : m == 7 ? "block_ceiling_fill"
                                  : m == 8 ? "block_ceiling_fill_v2"
                                  : m == 9 ? "block_ceiling_fill_v3"
                                  : "block_ceiling_fill_v4";
                        }
                        ceilTm.SetTile(new Vector3Int(x, y, 0), GetTile(cache, tName));
                    }
                }
            }
            floorTm.CompressBounds();
            ceilTm.CompressBounds();

            // 6. Three masked parallax space windows spanning the dome
            CreateMaskedWindow(root.transform, "Window_BossLeft", At(8.5f, 7.2f));
            CreateMaskedWindow(root.transform, "Window_BossCenter", At(21.0f, 8.8f));
            CreateMaskedWindow(root.transform, "Window_BossRight", At(33.5f, 7.2f));

            // 7. Side boundary walls (with taller exit airlock door on the right)
            var wallLeft = SpawnSprite(root.transform, "WallLeft", EnvRoot + "wall_left.png",
                new Vector3(origin.x - 0.5f, origin.y + 5f, 0f), new Vector3(1f, 1.8f, 1f), 5);
            if (wallLeft != null)
            {
                var c = wallLeft.AddComponent<BoxCollider2D>();
                c.offset = new Vector2(0.05f, 0f);
                c.size = new Vector2(1.45f, 10f);
            }

            var wallRight = SpawnSprite(root.transform, "WallRight_ExitDoor", EnvRoot + "wall_right_door.png",
                new Vector3(origin.x + worldW + 0.5f, origin.y + 5f, 0f), Vector3.one, 5);
            if (wallRight != null)
            {
                var c = wallRight.AddComponent<BoxCollider2D>();
                c.offset = new Vector2(0.35f, 0f);
                c.size = new Vector2(2.3f, 10f);
                var trigGo = new GameObject("ExitDoorTrigger");
                trigGo.transform.SetParent(wallRight.transform, false);
                trigGo.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                var trig = trigGo.AddComponent<BoxCollider2D>();
                trig.isTrigger = true;
                trig.size = new Vector2(1.5f, 4.0f);
                trigGo.AddComponent<StageExitDoor>();
            }

            // 8. Atmospheric foreground framing (edges only — center stays crystal clear for boss!)
            var fg = new GameObject("ForegroundObjects");
            fg.transform.SetParent(root.transform, false);
            SpawnSprite(fg.transform, "FG_Pillar_Left",  FgRoot + "fg_pillar_vines.png", At(1.5f, 6.5f), Vector3.one * 1.15f, 17);
            SpawnSprite(fg.transform, "FG_Pillar_Right", FgRoot + "fg_pillar_vines.png", At(40.2f, 6.5f), Vector3.one * 1.15f, 17);
            SpawnSprite(fg.transform, "FG_Vine_Left",    FgRoot + "fg_vine_cluster.png", At(6.0f, 12.2f), Vector3.one * 1.15f, 15);
            SpawnSprite(fg.transform, "FG_Vine_Right",   FgRoot + "fg_vine_cluster.png", At(36.0f, 12.2f), Vector3.one * 1.15f, 15);
            SpawnSprite(fg.transform, "FG_Lamp_Left",    FgRoot + "fg_hanging_lamp.png", At(13.0f, 14.3f), Vector3.one * 1.1f, 14);
            SpawnSprite(fg.transform, "FG_Lamp_Center",  FgRoot + "fg_hanging_lamp.png", At(21.0f, 15.2f), Vector3.one * 1.15f, 14);
            SpawnSprite(fg.transform, "FG_Lamp_Right",   FgRoot + "fg_hanging_lamp.png", At(29.0f, 14.3f), Vector3.one * 1.1f, 14);
            SpawnSprite(fg.transform, "FG_Tuft_Left",    FgRoot + "fg_floor_tuft.png", At(3.5f, 0.8f), Vector3.one * 1.25f, 16);
            SpawnSprite(fg.transform, "FG_Tuft_Right",   FgRoot + "fg_floor_tuft.png", At(38.0f, 0.8f), Vector3.one * 1.25f, 16);

            // 9. Pre-place Boss facing left on the flat arena floor
            var bossSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Enemies/Boss/Sprites/Idle/Boss_Idle_Left_01.png");
            var bossCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Art/Enemies/Boss/Animations/Boss.controller");
            var bossGo = new GameObject("Boss");
            bossGo.transform.position = At(29f, 4.5f);
            var bossSr = bossGo.AddComponent<SpriteRenderer>();
            if (bossSprite != null) bossSr.sprite = bossSprite;
            bossSr.sortingOrder = 6;
            if (bossCtrl != null)
            {
                var anim = bossGo.AddComponent<Animator>();
                anim.runtimeAnimatorController = bossCtrl;
            }

            // 10. Save scene and register in Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            Debug.Log("[Level2BossSceneBuilder] Created and saved " + ScenePath + "!");
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void CreateMaskedWindow(Transform parent, string groupName, Vector3 worldPos)
        {
            var spaceSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EnvRoot + "space_outside.png");
            var frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(EnvRoot + "window_frame.png");
            if (spaceSprite == null || frameSprite == null) return;

            var group = new GameObject(groupName);
            group.transform.SetParent(parent, false);
            group.transform.position = worldPos;

            var spaceGo = new GameObject("SpaceOutside");
            spaceGo.transform.SetParent(group.transform, false);
            var spaceSr = spaceGo.AddComponent<SpriteRenderer>();
            spaceSr.sprite = spaceSprite;
            spaceSr.sortingOrder = -9;
            spaceSr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            spaceGo.AddComponent<WindowSpaceParallax>();

            var frameGo = new GameObject("WindowFrame");
            frameGo.transform.SetParent(group.transform, false);
            var frameSr = frameGo.AddComponent<SpriteRenderer>();
            frameSr.sprite = frameSprite;
            frameSr.sortingOrder = -8;

            var maskGo = new GameObject("Sprite Mask");
            maskGo.transform.SetParent(frameGo.transform, false);
            maskGo.transform.localScale = new Vector3(0.96f, 0.90f, 1f);
            maskGo.AddComponent<SpriteMask>().sprite = spaceSprite;
        }

        private static GameObject SpawnSprite(Transform parent, string name, string path, Vector3 pos, Vector3 scale, int order)
        {
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sp == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = order;
            return go;
        }

        private static string PickAutoTile(string prefix, bool[,] grid, int x, int y, bool clampBot, bool clampTop)
        {
            bool Solid(int cx, int cy)
            {
                if (cx < 0 || cx >= MapW) return true;
                if (cy < 0) return clampBot;
                if (cy >= MapH) return clampTop;
                return grid[cy, cx];
            }
            bool u = Solid(x, y + 1), d = Solid(x, y - 1), l = Solid(x - 1, y), r = Solid(x + 1, y);
            if (!u && !d && !l && !r) return prefix + "_single";
            if (!u && !d) return !l ? prefix + "_horiz_left" : !r ? prefix + "_horiz_right" : prefix + "_horiz_mid";
            if (!l && !r) return !u ? prefix + "_vert_top" : !d ? prefix + "_vert_bottom" : prefix + "_vert_mid";
            if (!u && !l) return prefix + "_top_left";
            if (!u && !r) return prefix + "_top_right";
            if (!d && !l) return prefix + "_bottom_left";
            if (!d && !r) return prefix + "_bottom_right";
            if (!u) return prefix + "_top";
            if (!d) return prefix + "_bottom";
            if (!l) return prefix + "_left";
            if (!r) return prefix + "_right";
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
    }
}
#endif
