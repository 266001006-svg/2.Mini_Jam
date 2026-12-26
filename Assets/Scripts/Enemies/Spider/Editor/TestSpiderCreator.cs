using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MiniJam.Enemies.Spider.Editor
{
    [InitializeOnLoad]
    public static class TestSpiderCreator
    {
        private const string PlaceholderFolder = "Assets/Art/Placeholders";
        private const string PlaceholderSpritePath = "Assets/Art/Placeholders/WhiteSquare.png";
        private const string ConfigFolder = "Assets/Data/Enemies";
        private const string HumanoidConfigPath = "Assets/Data/Enemies/DefaultSpiderHumanoidConfig.asset";
        private const string SpiderConfigPath = "Assets/Data/Enemies/DefaultSpiderConfig.asset";

        private const string PrefabFolder = "Assets/Prefabs/Enemies";
        private const string WebProjectilePrefabPath = "Assets/Prefabs/Enemies/WebProjectile.prefab";
        private const string HumanoidPrefabPath = "Assets/Prefabs/Enemies/SpiderHumanoid.prefab";
        private const string SpiderPrefabPath = "Assets/Prefabs/Enemies/Spider.prefab";

        private const string TestScenePath = "Assets/Scenes/SpiderTestScene.unity";

        static TestSpiderCreator()
        {
            EditorApplication.delayCall += RunFirstTimeAutoSetup;
        }

        private static void RunFirstTimeAutoSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            // Only run automatically once until all assets & test scene exist.
            bool needsBuild =
                AssetDatabase.LoadAssetAtPath<GameObject>(HumanoidPrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(SpiderPrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(WebProjectilePrefabPath) == null ||
                !File.Exists(Path.GetFullPath(TestScenePath));

            if (!needsBuild)
            {
                return;
            }

            BuildAllAssetsAndTestScene(openTestScene: false);
        }

        [MenuItem("Tools/Mini Jam/Build Spider (enemy2) Assets & Test Scene")]
        public static void BuildAllAssetsAndTestSceneMenu()
        {
            BuildAllAssetsAndTestScene(openTestScene: true);
        }

        [MenuItem("Tools/Mini Jam/Create Spider (enemy2) Test Arena In Current Scene")]
        public static void CreateTestArenaInCurrentSceneMenu()
        {
            EnsureRequiredTags();
            BuildPrefabs();
            GameObject arena = BuildTestArenaHierarchy(Vector3.zero);
            Selection.activeGameObject = arena;
            FocusSceneViewOnSelection();
        }

        [MenuItem("Tools/Mini Jam/Create Spider Humanoid (enemy2)")]
        public static void CreateSpiderHumanoidMenu()
        {
            EnsureRequiredTags();
            BuildPrefabs();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HumanoidPrefabPath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = new Vector3(6f, 0.2f, 0f);
            Undo.RegisterCreatedObjectUndo(instance, "Create Spider Humanoid");
            Selection.activeGameObject = instance;
            FocusSceneViewOnSelection();
        }

        [MenuItem("Tools/Mini Jam/Create Spider (enemy2)")]
        public static void CreateSpiderMenu()
        {
            EnsureRequiredTags();
            BuildPrefabs();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpiderPrefabPath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = new Vector3(3f, 0.2f, 0f);
            Undo.RegisterCreatedObjectUndo(instance, "Create Spider");
            Selection.activeGameObject = instance;
            FocusSceneViewOnSelection();
        }

        public static void BuildAllAssetsAndTestScene(bool openTestScene)
        {
            EnsureRequiredTags();
            SpiderAnimationBuilder.BuildSpiderHumanoidAnimatorController();
            SpiderAnimationBuilder.BuildSpiderAnimatorController();
            BuildPrefabs();
            CreateOrUpdateTestScene(openTestScene);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MiniJam] enemy2 SpiderHumanoid, Spider, WebProjectile (damage), animations, prefabs, and SpiderTestScene are ready.");
        }

        private static void EnsureRequiredTags()
        {
            EnsureTagExists("enemy2");
            EnsureTagExists("damage");
            EnsureTagExists("Enemy");
        }

        private static void BuildPrefabs()
        {
            SpiderAnimationBuilder.EnsureFolder(PrefabFolder);

            SpiderHumanoidConfig humConfig = EnsureHumanoidConfig();
            SpiderConfig spiderConfig = EnsureSpiderConfig();

            SpiderAnimationBuilder.LoadWebFxSprites(out Sprite webBall, out Sprite webCast, out Sprite webTrap, out Sprite webBreak);
            AnimatorController humAnim = AssetDatabase.LoadAssetAtPath<AnimatorController>(SpiderAnimationBuilder.HumanoidControllerPath)
                ?? SpiderAnimationBuilder.BuildSpiderHumanoidAnimatorController();
            AnimatorController spiderAnim = AssetDatabase.LoadAssetAtPath<AnimatorController>(SpiderAnimationBuilder.SpiderControllerPath)
                ?? SpiderAnimationBuilder.BuildSpiderAnimatorController();

            GameObject webPrefab = CreateOrReplaceWebProjectilePrefab(webBall, webTrap, webBreak);
            WebProjectile webProjComp = webPrefab.GetComponent<WebProjectile>();

            CreateOrReplaceHumanoidPrefab(humConfig, humAnim, webProjComp, webBall, webCast, webTrap, webBreak);
            CreateOrReplaceSpiderPrefab(spiderConfig, spiderAnim);
        }

        private static GameObject CreateOrReplaceWebProjectilePrefab(Sprite ball, Sprite trap, Sprite breakSprite)
        {
            GameObject root = new GameObject("WebProjectile");
            root.tag = "damage";

            Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;

            CircleCollider2D col = root.AddComponent<CircleCollider2D>();
            col.radius = 0.28f;
            col.isTrigger = true;

            GameObject visual = new GameObject("Sprite");
            visual.transform.SetParent(root.transform, false);
            SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = ball;
            sr.sortingOrder = 10;

            WebProjectile proj = root.AddComponent<WebProjectile>();
            SerializedObject so = new SerializedObject(proj);
            so.FindProperty("spriteRenderer").objectReferenceValue = sr;
            so.FindProperty("ballSprite").objectReferenceValue = ball;
            so.FindProperty("trapSprite").objectReferenceValue = trap;
            so.FindProperty("breakSprite").objectReferenceValue = breakSprite;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, WebProjectilePrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void CreateOrReplaceHumanoidPrefab(
            SpiderHumanoidConfig config,
            AnimatorController animController,
            WebProjectile webProjectilePrefab,
            Sprite webBall,
            Sprite webCast,
            Sprite webTrap,
            Sprite webBreak)
        {
            Sprite defaultSprite = SpiderAnimationBuilder.LoadCharacterSprite(
                SpiderAnimationBuilder.HumanoidSpritesDir + "/Idle/SpiderHumanoid_Idle_Left_01.png");

            GameObject root = new GameObject("SpiderHumanoid");
            root.tag = "enemy2";

            Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            BoxCollider2D col = root.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.85f, 1.65f);

            SpiderHumanoidController controller = root.AddComponent<SpiderHumanoidController>();

            GameObject visualsObj = new GameObject("Visuals");
            visualsObj.transform.SetParent(root.transform, false);
            visualsObj.transform.localPosition = new Vector3(0f, -0.825f, 0f);

            GameObject bodyObj = new GameObject("Body");
            bodyObj.transform.SetParent(visualsObj.transform, false);
            SpriteRenderer bodyRenderer = bodyObj.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = defaultSprite;
            bodyRenderer.sortingOrder = 3;

            GameObject firePointObj = new GameObject("FirePoint");
            firePointObj.transform.SetParent(visualsObj.transform, false);
            firePointObj.transform.localPosition = new Vector3(-0.68f, 1.05f, 0f);

            GameObject castVfxObj = new GameObject("WebCastVFX");
            castVfxObj.transform.SetParent(visualsObj.transform, false);
            SpriteRenderer castVfxRenderer = castVfxObj.AddComponent<SpriteRenderer>();
            castVfxRenderer.sprite = webCast;
            castVfxRenderer.sortingOrder = 6;
            castVfxRenderer.enabled = false;

            Animator animator = visualsObj.AddComponent<Animator>();
            animator.runtimeAnimatorController = animController;

            SpiderHumanoidVisuals visuals = visualsObj.AddComponent<SpiderHumanoidVisuals>();

            SerializedObject ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("config").objectReferenceValue = config;
            ctrlSo.FindProperty("webProjectilePrefab").objectReferenceValue = webProjectilePrefab;
            ctrlSo.FindProperty("firePoint").objectReferenceValue = null;
            ctrlSo.FindProperty("webBallSprite").objectReferenceValue = webBall;
            ctrlSo.FindProperty("webTrapSprite").objectReferenceValue = webTrap;
            ctrlSo.FindProperty("webBreakSprite").objectReferenceValue = webBreak;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject visSo = new SerializedObject(visuals);
            visSo.FindProperty("controller").objectReferenceValue = controller;
            visSo.FindProperty("animator").objectReferenceValue = animator;
            visSo.FindProperty("bodyRenderer").objectReferenceValue = bodyRenderer;
            visSo.FindProperty("webCastVfxRenderer").objectReferenceValue = castVfxRenderer;
            visSo.FindProperty("webCastSprite").objectReferenceValue = webCast;
            visSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, HumanoidPrefabPath);
            Object.DestroyImmediate(root);
        }

        private static void CreateOrReplaceSpiderPrefab(SpiderConfig config, AnimatorController animController)
        {
            Sprite defaultSprite = SpiderAnimationBuilder.LoadCharacterSprite(
                SpiderAnimationBuilder.SpiderSpritesDir + "/Idle/Spider_Idle_Left_01.png");

            GameObject root = new GameObject("Spider");
            root.tag = "enemy2";

            Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            BoxCollider2D col = root.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.95f, 0.72f);

            SpiderController controller = root.AddComponent<SpiderController>();

            GameObject attackHitboxObj = new GameObject("AttackHitbox");
            attackHitboxObj.tag = "damage";
            attackHitboxObj.transform.SetParent(root.transform, false);
            attackHitboxObj.transform.localPosition = new Vector3(-config.attackHitboxOffset.x, config.attackHitboxOffset.y, 0f);
            CircleCollider2D hitboxCol = attackHitboxObj.AddComponent<CircleCollider2D>();
            hitboxCol.radius = config.attackHitboxRadius;
            hitboxCol.isTrigger = true;
            SpiderAttackHitbox attackHitbox = attackHitboxObj.AddComponent<SpiderAttackHitbox>();
            attackHitboxObj.SetActive(false);

            GameObject visualsObj = new GameObject("Visuals");
            visualsObj.transform.SetParent(root.transform, false);
            visualsObj.transform.localPosition = new Vector3(0f, -0.36f, 0f);

            GameObject bodyObj = new GameObject("Body");
            bodyObj.transform.SetParent(visualsObj.transform, false);
            SpriteRenderer bodyRenderer = bodyObj.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = defaultSprite;
            bodyRenderer.sortingOrder = 4;

            Animator animator = visualsObj.AddComponent<Animator>();
            animator.runtimeAnimatorController = animController;

            SpiderVisuals visuals = visualsObj.AddComponent<SpiderVisuals>();

            SerializedObject ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("config").objectReferenceValue = config;
            ctrlSo.FindProperty("attackHitbox").objectReferenceValue = attackHitbox;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject visSo = new SerializedObject(visuals);
            visSo.FindProperty("controller").objectReferenceValue = controller;
            visSo.FindProperty("animator").objectReferenceValue = animator;
            visSo.FindProperty("bodyRenderer").objectReferenceValue = bodyRenderer;
            visSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, SpiderPrefabPath);
            Object.DestroyImmediate(root);
        }

        private static void CreateOrUpdateTestScene(bool openTestScene)
        {
            Scene previousScene = SceneManager.GetActiveScene();
            string previousPath = previousScene.path;
            bool previousDirty = previousScene.isDirty;

            // Never discard unsaved edits in the user's currently open scene when auto-running.
            if (!openTestScene && previousDirty)
            {
                Debug.Log("[MiniJam] Prefabs & animations ready. Use 'Tools/Mini Jam/Build Spider (enemy2) Assets & Test Scene' to generate/open SpiderTestScene.");
                return;
            }

            Scene testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.position = new Vector3(0f, 1.2f, -10f);
            Camera cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.5f;
            cam.backgroundColor = new Color(0.90f, 0.94f, 0.96f, 1f);
            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<UniversalAdditionalCameraData>();

            GameObject lightObj = new GameObject("Global Light 2D");
            Light2D globalLight = lightObj.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.intensity = 1f;

            BuildTestArenaHierarchy(Vector3.zero);

            SpiderAnimationBuilder.EnsureFolder("Assets/Scenes");
            EditorSceneManager.SaveScene(testScene, TestScenePath);

            if (!openTestScene && !string.IsNullOrEmpty(previousPath) && File.Exists(Path.GetFullPath(previousPath)))
            {
                EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
            }
        }

        private static GameObject BuildTestArenaHierarchy(Vector3 origin)
        {
            Sprite squareSprite = EnsurePlaceholderSprite();
            GameObject humanoidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HumanoidPrefabPath);
            GameObject spiderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpiderPrefabPath);

            GameObject arenaRoot = new GameObject("Spider_TestArena");
            arenaRoot.transform.position = origin;
            Undo.RegisterCreatedObjectUndo(arenaRoot, "Create Spider Test Arena");

            CreateSolidBlock("Ground_Main", origin + new Vector3(0f, -1.6f, 0f), new Vector2(26f, 1.2f), new Color(0.68f, 0.78f, 0.82f, 1f), squareSprite, arenaRoot.transform);
            CreateSolidBlock("Wall_Left", origin + new Vector3(-12.5f, 1.0f, 0f), new Vector2(1f, 6f), new Color(0.55f, 0.66f, 0.72f, 1f), squareSprite, arenaRoot.transform);
            CreateSolidBlock("Wall_Right", origin + new Vector3(12.5f, 1.0f, 0f), new Vector2(1f, 6f), new Color(0.55f, 0.66f, 0.72f, 1f), squareSprite, arenaRoot.transform);

            GameObject player = CreateTestPlayer(origin + new Vector3(-5.5f, 0.0f, 0f), squareSprite, arenaRoot.transform);

            if (humanoidPrefab != null)
            {
                GameObject humanoid = (GameObject)PrefabUtility.InstantiatePrefab(humanoidPrefab, arenaRoot.transform);
                humanoid.name = "SpiderHumanoid_enemy2";
                humanoid.transform.position = origin + new Vector3(5.8f, 0.1f, 0f);
                SerializedObject humSo = new SerializedObject(humanoid.GetComponent<SpiderHumanoidController>());
                humSo.FindProperty("targetOverride").objectReferenceValue = player.transform;
                humSo.ApplyModifiedPropertiesWithoutUndo();
            }

            if (spiderPrefab != null)
            {
                GameObject spider1 = (GameObject)PrefabUtility.InstantiatePrefab(spiderPrefab, arenaRoot.transform);
                spider1.name = "Spider_enemy2_A";
                spider1.transform.position = origin + new Vector3(2.2f, -0.3f, 0f);
                SerializedObject s1So = new SerializedObject(spider1.GetComponent<SpiderController>());
                s1So.FindProperty("targetOverride").objectReferenceValue = player.transform;
                s1So.ApplyModifiedPropertiesWithoutUndo();

                GameObject spider2 = (GameObject)PrefabUtility.InstantiatePrefab(spiderPrefab, arenaRoot.transform);
                spider2.name = "Spider_enemy2_B";
                spider2.transform.position = origin + new Vector3(4.0f, -0.3f, 0f);
                SerializedObject s2So = new SerializedObject(spider2.GetComponent<SpiderController>());
                s2So.FindProperty("targetOverride").objectReferenceValue = player.transform;
                s2So.ApplyModifiedPropertiesWithoutUndo();
            }

            return arenaRoot;
        }

        private static GameObject CreateTestPlayer(Vector3 position, Sprite squareSprite, Transform parent)
        {
            GameObject player = new GameObject("TestPlayer");
            player.tag = "Player";
            player.transform.SetParent(parent, false);
            player.transform.position = position;

            Rigidbody2D rb = player.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            BoxCollider2D col = player.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.85f, 1.55f);

            GameObject body = new GameObject("Body");
            body.transform.SetParent(player.transform, false);
            body.transform.localScale = new Vector3(0.85f, 1.55f, 1f);
            SpriteRenderer sr = body.AddComponent<SpriteRenderer>();
            sr.sprite = squareSprite;
            sr.color = new Color(0.24f, 0.62f, 0.92f, 1f);
            sr.sortingOrder = 5;

            SpiderTestPlayer testCtrl = player.AddComponent<SpiderTestPlayer>();
            SerializedObject so = new SerializedObject(testCtrl);
            so.FindProperty("bodyRenderer").objectReferenceValue = sr;
            so.ApplyModifiedPropertiesWithoutUndo();

            return player;
        }

        private static GameObject CreateSolidBlock(string name, Vector3 position, Vector2 size, Color color, Sprite sprite, Transform parent)
        {
            GameObject block = new GameObject(name);
            block.transform.SetParent(parent, false);
            block.transform.position = position;
            block.transform.localScale = new Vector3(size.x, size.y, 1f);

            SpriteRenderer sr = block.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = 0;

            block.AddComponent<BoxCollider2D>();
            return block;
        }

        private static Sprite EnsurePlaceholderSprite()
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderSpritePath);
            if (existing != null)
            {
                return existing;
            }

            SpiderAnimationBuilder.EnsureFolder(PlaceholderFolder);

            Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[16 * 16];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(255, 255, 255, 255);
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            byte[] pngData = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            File.WriteAllBytes(Path.GetFullPath(PlaceholderSpritePath), pngData);
            AssetDatabase.ImportAsset(PlaceholderSpritePath, ImportAssetOptions.ForceUpdate);

            if (AssetImporter.GetAtPath(PlaceholderSpritePath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 16f;
                importer.filterMode = FilterMode.Point;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderSpritePath);
        }

        private static SpiderHumanoidConfig EnsureHumanoidConfig()
        {
            SpiderHumanoidConfig existing = AssetDatabase.LoadAssetAtPath<SpiderHumanoidConfig>(HumanoidConfigPath);
            if (existing != null)
            {
                return existing;
            }

            SpiderAnimationBuilder.EnsureFolder(ConfigFolder);
            SpiderHumanoidConfig config = ScriptableObject.CreateInstance<SpiderHumanoidConfig>();
            AssetDatabase.CreateAsset(config, HumanoidConfigPath);
            AssetDatabase.SaveAssets();
            return config;
        }

        private static SpiderConfig EnsureSpiderConfig()
        {
            SpiderConfig existing = AssetDatabase.LoadAssetAtPath<SpiderConfig>(SpiderConfigPath);
            if (existing != null)
            {
                return existing;
            }

            SpiderAnimationBuilder.EnsureFolder(ConfigFolder);
            SpiderConfig config = ScriptableObject.CreateInstance<SpiderConfig>();
            AssetDatabase.CreateAsset(config, SpiderConfigPath);
            AssetDatabase.SaveAssets();
            return config;
        }

        private static void EnsureTagExists(string tagName)
        {
            Object[] tagAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagAssets == null || tagAssets.Length == 0)
            {
                return;
            }

            SerializedObject tagManager = new SerializedObject(tagAssets[0]);
            SerializedProperty tagsProp = tagManager.FindProperty("tags");
            for (int i = 0; i < tagsProp.arraySize; i++)
            {
                if (tagsProp.GetArrayElementAtIndex(i).stringValue == tagName)
                {
                    return;
                }
            }

            int newIndex = tagsProp.arraySize;
            tagsProp.InsertArrayElementAtIndex(newIndex);
            tagsProp.GetArrayElementAtIndex(newIndex).stringValue = tagName;
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void FocusSceneViewOnSelection()
        {
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.FrameSelected();
            }
        }
    }
}
