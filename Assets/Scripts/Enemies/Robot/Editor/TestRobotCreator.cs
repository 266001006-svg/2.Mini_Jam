using System.IO;
using MiniJam.Enemies.Boss;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MiniJam.Enemies.Robot.Editor
{
    public static class TestRobotCreator
    {
        private const string PlaceholderFolder = "Assets/Art/Placeholders";
        private const string PlaceholderSpritePath = "Assets/Art/Placeholders/WhiteSquare.png";
        private const string LaserMaterialPath = "Assets/Art/Placeholders/LaserLineMat.mat";
        private const string ConfigFolder = "Assets/Data/Enemies";
        private const string DefaultConfigPath = "Assets/Data/Enemies/DefaultMeleeRobotConfig.asset";
        private const string DefaultLaserConfigPath = "Assets/Data/Enemies/DefaultLaserRobotConfig.asset";
        private const string DefaultBossConfigPath = "Assets/Data/Enemies/DefaultBossConfig.asset";

        [MenuItem("Tools/Mini Jam/Create Test Melee Robot")]
        public static void CreateTestRobotMenu()
        {
            MeleeRobotConfig config = EnsureDefaultConfig();
            GameObject robot = CreateTestRobot(new Vector3(3f, 0.6f, 0f), config);
            Selection.activeGameObject = robot;
            FocusSceneViewOnSelection();
        }

        [MenuItem("Tools/Mini Jam/Create Test Laser Robot")]
        public static void CreateTestLaserRobotMenu()
        {
            LaserRobotConfig laserConfig = EnsureDefaultLaserConfig();
            Material laserMat = EnsureLaserMaterial();
            GameObject laserRobot = CreateTestLaserRobot(new Vector3(6.8f, 0.6f, 0f), laserConfig, laserMat);
            Selection.activeGameObject = laserRobot;
            FocusSceneViewOnSelection();
        }

        [MenuItem("Tools/Mini Jam/Create Test Boss")]
        public static void CreateTestBossMenu()
        {
            BossConfig bossConfig = EnsureDefaultBossConfig();
            Material laserMat = EnsureLaserMaterial();
            GameObject boss = CreateTestBoss(new Vector3(6f, 1.1f, 0f), bossConfig, laserMat);
            Selection.activeGameObject = boss;
            FocusSceneViewOnSelection();
        }

        [MenuItem("Tools/Mini Jam/Delete Test Boss")]
        public static void DeleteTestBossMenu()
        {
            int removed = 0;

            foreach (BossController boss in Object.FindObjectsByType<BossController>(FindObjectsSortMode.None))
            {
                if (boss != null)
                {
                    Undo.DestroyObjectImmediate(boss.gameObject);
                    removed++;
                }
            }

            GameObject namedBoss = GameObject.Find("TestBoss");
            if (namedBoss != null)
            {
                Undo.DestroyObjectImmediate(namedBoss);
                removed++;
            }

            Debug.Log(removed > 0
                ? $"[MiniJam] Removed {removed} TestBoss object(s) from the scene."
                : "[MiniJam] No TestBoss found in the scene.");
        }

        [MenuItem("Tools/Mini Jam/Create Melee Robot Test Arena")]
        public static void CreateTestArenaMenu()
        {
            DeleteOldBoxMobsInScene();

            Sprite squareSprite = EnsurePlaceholderSprite();
            MeleeRobotConfig config = EnsureDefaultConfig();
            LaserRobotConfig laserConfig = EnsureDefaultLaserConfig();
            Material laserMat = EnsureLaserMaterial();

            GameObject arenaRoot = new GameObject("Robots_TestArena");
            Undo.RegisterCreatedObjectUndo(arenaRoot, "Create Robot Test Arena");

            CreateSolidBlock("Ground_Main", new Vector3(1f, -1.5f, 0f), new Vector2(22f, 1.2f), new Color(0.75f, 0.84f, 0.88f, 1f), squareSprite, arenaRoot.transform);
            CreateSolidBlock("Wall_RightStop", new Vector3(11.5f, 0.1f, 0f), new Vector2(1f, 2.6f), new Color(0.62f, 0.72f, 0.78f, 1f), squareSprite, arenaRoot.transform);
            CreateSolidBlock("Platform_Upper", new Vector3(-4.5f, 1.4f, 0f), new Vector2(4.5f, 0.6f), new Color(0.7f, 0.82f, 0.86f, 1f), squareSprite, arenaRoot.transform);

            GameObject meleeRobot = CreateTestRobot(new Vector3(2.8f, 0.1f, 0f), config, arenaRoot.transform);
            GameObject laserRobot = CreateTestLaserRobot(new Vector3(7.2f, 0.1f, 0f), laserConfig, laserMat, arenaRoot.transform);

            SerializedObject laserSo = new SerializedObject(laserRobot.GetComponent<LaserRobotController>());
            laserSo.FindProperty("frontAlly").objectReferenceValue = meleeRobot.transform;
            laserSo.ApplyModifiedPropertiesWithoutUndo();

            Selection.activeGameObject = meleeRobot;
            FocusSceneViewOnSelection();
        }

        [MenuItem("Tools/Mini Jam/Delete Old Box Mobs")]
        public static void DeleteOldBoxMobsInScene()
        {
            int removed = 0;

            foreach (MeleeRobotController melee in Object.FindObjectsByType<MeleeRobotController>(FindObjectsSortMode.None))
            {
                if (melee != null && IsLegacyBoxMob(melee.transform))
                {
                    Undo.DestroyObjectImmediate(melee.gameObject);
                    removed++;
                }
            }

            foreach (LaserRobotController laser in Object.FindObjectsByType<LaserRobotController>(FindObjectsSortMode.None))
            {
                if (laser != null && IsLegacyBoxMob(laser.transform))
                {
                    Undo.DestroyObjectImmediate(laser.gameObject);
                    removed++;
                }
            }

            foreach (BossController boss in Object.FindObjectsByType<BossController>(FindObjectsSortMode.None))
            {
                if (boss != null && IsLegacyBoxMob(boss.transform))
                {
                    Undo.DestroyObjectImmediate(boss.gameObject);
                    removed++;
                }
            }

            GameObject oldPlayer = GameObject.Find("TestPlayer");
            if (oldPlayer != null)
            {
                Undo.DestroyObjectImmediate(oldPlayer);
                removed++;
            }

            GameObject oldArena = GameObject.Find("MeleeRobot_TestArena");
            if (oldArena != null)
            {
                Undo.DestroyObjectImmediate(oldArena);
                removed++;
            }

            if (removed > 0)
            {
                Debug.Log($"[MiniJam] Removed {removed} legacy box placeholder object(s) from the scene.");
            }
        }

        private static bool IsLegacyBoxMob(Transform root)
        {
            if (root.Find("Visuals/Body_Placeholder") != null ||
                root.Find("Visuals/Fist_Placeholder") != null ||
                root.Find("Visuals/Visor_Placeholder") != null ||
                root.Find("Visuals/Lens_Placeholder") != null)
            {
                return true;
            }

            Animator anim = root.GetComponentInChildren<Animator>();
            return anim == null || anim.runtimeAnimatorController == null;
        }

        private static GameObject CreateTestRobot(Vector3 position, MeleeRobotConfig config, Transform parent = null)
        {
            EnsureTagExists("Enemy");

            Sprite rightSprite = MobAnimationBuilder.LoadMobSprite(MobAnimationBuilder.MeleeRightPath, true, 256f, true);
            Sprite leftSprite = MobAnimationBuilder.LoadMobSprite(MobAnimationBuilder.MeleeLeftPath, true, 256f, true);
            Sprite frontSprite = MobAnimationBuilder.LoadMobSprite(MobAnimationBuilder.MeleeFrontPath, true, 256f, true);
            Sprite hookVfx = MobAnimationBuilder.LoadMobSprite(MobAnimationBuilder.MeleeHookVfxPath, false, 128f, false);
            Sprite straightVfx = MobAnimationBuilder.LoadMobSprite(MobAnimationBuilder.MeleeStraightVfxPath, false, 128f, false);
            AnimatorController meleeAnimController = AssetDatabase.LoadAssetAtPath<AnimatorController>(MobAnimationBuilder.MeleeControllerPath)
                ?? MobAnimationBuilder.BuildMeleeAnimatorController();

            GameObject root = new GameObject("MeleeMob");
            Undo.RegisterCreatedObjectUndo(root, "Create Melee Mob");
            root.tag = "Enemy";
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            BoxCollider2D collider = root.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.95f, 1.8f);

            MeleeRobotController controller = root.AddComponent<MeleeRobotController>();

            GameObject visualsObj = new GameObject("Visuals");
            visualsObj.transform.SetParent(root.transform, false);
            visualsObj.transform.localPosition = new Vector3(0f, -0.9f, 0f);

            GameObject bodyObj = new GameObject("Body");
            bodyObj.transform.SetParent(visualsObj.transform, false);
            SpriteRenderer bodyRenderer = bodyObj.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = frontSprite != null ? frontSprite : rightSprite;
            bodyRenderer.sortingOrder = 2;

            GameObject punchVfxObj = new GameObject("PunchVFX");
            punchVfxObj.transform.SetParent(visualsObj.transform, false);
            SpriteRenderer punchVfxRenderer = punchVfxObj.AddComponent<SpriteRenderer>();
            punchVfxRenderer.sortingOrder = 5;
            punchVfxRenderer.enabled = false;

            Animator animator = visualsObj.AddComponent<Animator>();
            animator.runtimeAnimatorController = meleeAnimController;

            MeleeRobotVisuals visuals = visualsObj.AddComponent<MeleeRobotVisuals>();

            SerializedObject controllerSo = new SerializedObject(controller);
            controllerSo.FindProperty("config").objectReferenceValue = config;
            controllerSo.FindProperty("punchOrigin").objectReferenceValue = null;
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject visualsSo = new SerializedObject(visuals);
            visualsSo.FindProperty("controller").objectReferenceValue = controller;
            visualsSo.FindProperty("visualRoot").objectReferenceValue = visualsObj.transform;
            visualsSo.FindProperty("animator").objectReferenceValue = animator;
            visualsSo.FindProperty("bodyRenderer").objectReferenceValue = bodyRenderer;
            visualsSo.FindProperty("rightSprite").objectReferenceValue = rightSprite;
            visualsSo.FindProperty("leftSprite").objectReferenceValue = leftSprite;
            visualsSo.FindProperty("frontSprite").objectReferenceValue = frontSprite;
            visualsSo.FindProperty("punchVfxRenderer").objectReferenceValue = punchVfxRenderer;
            visualsSo.FindProperty("hookVfxSprite").objectReferenceValue = hookVfx;
            visualsSo.FindProperty("straightVfxSprite").objectReferenceValue = straightVfx;
            visualsSo.ApplyModifiedPropertiesWithoutUndo();

            return root;
        }

        private static GameObject CreateTestLaserRobot(
            Vector3 position,
            LaserRobotConfig config,
            Material lineMaterial,
            Transform parent = null)
        {
            EnsureTagExists("Enemy");

            Sprite rightSprite = MobAnimationBuilder.LoadMobSprite(MobAnimationBuilder.LaserRightPath, true, 256f, true);
            Sprite leftSprite = MobAnimationBuilder.LoadMobSprite(MobAnimationBuilder.LaserLeftPath, true, 256f, true);
            Sprite frontSprite = MobAnimationBuilder.LoadMobSprite(MobAnimationBuilder.LaserFrontPath, true, 256f, true);
            Sprite eyeGlowSprite = MobAnimationBuilder.LoadMobSprite(MobAnimationBuilder.LaserEyeGlowPath, false, 128f, false);
            AnimatorController laserAnimController = AssetDatabase.LoadAssetAtPath<AnimatorController>(MobAnimationBuilder.LaserControllerPath)
                ?? MobAnimationBuilder.BuildLaserAnimatorController();

            GameObject root = new GameObject("LaserMob");
            Undo.RegisterCreatedObjectUndo(root, "Create Laser Mob");
            root.tag = "Enemy";
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            BoxCollider2D collider = root.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.85f, 1.65f);

            LaserRobotController controller = root.AddComponent<LaserRobotController>();

            GameObject visualsObj = new GameObject("Visuals");
            visualsObj.transform.SetParent(root.transform, false);
            visualsObj.transform.localPosition = new Vector3(0f, -0.825f, 0f);

            GameObject bodyObj = new GameObject("Body");
            bodyObj.transform.SetParent(visualsObj.transform, false);
            SpriteRenderer bodyRenderer = bodyObj.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = frontSprite != null ? frontSprite : leftSprite;
            bodyRenderer.sortingOrder = 2;

            GameObject firePointObj = new GameObject("FirePoint");
            firePointObj.transform.SetParent(visualsObj.transform, false);
            firePointObj.transform.localPosition = new Vector3(-0.21f, 1.55f, 0f);

            GameObject eyeGlowObj = new GameObject("EyeGlow");
            eyeGlowObj.transform.SetParent(visualsObj.transform, false);
            eyeGlowObj.transform.localPosition = firePointObj.transform.localPosition;
            SpriteRenderer eyeGlowRenderer = eyeGlowObj.AddComponent<SpriteRenderer>();
            eyeGlowRenderer.sprite = eyeGlowSprite;
            eyeGlowRenderer.sortingOrder = 6;
            eyeGlowRenderer.enabled = false;

            LineRenderer telegraphLine = CreateLineChild(visualsObj.transform, "TelegraphLine", lineMaterial, 10);
            LineRenderer beamLine = CreateLineChild(visualsObj.transform, "LaserBeamLine", lineMaterial, 11);

            Animator animator = visualsObj.AddComponent<Animator>();
            animator.runtimeAnimatorController = laserAnimController;

            LaserRobotVisuals visuals = visualsObj.AddComponent<LaserRobotVisuals>();

            SerializedObject controllerSo = new SerializedObject(controller);
            controllerSo.FindProperty("config").objectReferenceValue = config;
            controllerSo.FindProperty("firePoint").objectReferenceValue = firePointObj.transform;
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject visualsSo = new SerializedObject(visuals);
            visualsSo.FindProperty("controller").objectReferenceValue = controller;
            visualsSo.FindProperty("visualRoot").objectReferenceValue = visualsObj.transform;
            visualsSo.FindProperty("animator").objectReferenceValue = animator;
            visualsSo.FindProperty("telegraphLine").objectReferenceValue = telegraphLine;
            visualsSo.FindProperty("laserBeamLine").objectReferenceValue = beamLine;
            visualsSo.FindProperty("bodyRenderer").objectReferenceValue = bodyRenderer;
            visualsSo.FindProperty("rightSprite").objectReferenceValue = rightSprite;
            visualsSo.FindProperty("leftSprite").objectReferenceValue = leftSprite;
            visualsSo.FindProperty("frontSprite").objectReferenceValue = frontSprite;
            visualsSo.FindProperty("firePoint").objectReferenceValue = firePointObj.transform;
            visualsSo.FindProperty("eyeGlowRenderer").objectReferenceValue = eyeGlowRenderer;
            visualsSo.ApplyModifiedPropertiesWithoutUndo();

            MobAnimationBuilder.LoadLaserFxAssets(out Sprite[] muzzleSprites, out Texture2D[] beamTextures);
            MobAnimationBuilder.AssignLaserFxProperties(visuals, muzzleSprites, beamTextures);

            return root;
        }

        private static GameObject CreateTestBoss(
            Vector3 position,
            BossConfig config,
            Material lineMaterial,
            Transform parent = null)
        {
            EnsureTagExists("Boss");

            Sprite idleLeft = MobAnimationBuilder.LoadMobSprite(MobAnimationBuilder.BossIdleLeft01Path, true, MobAnimationBuilder.BossPixelsPerUnit, true);
            AnimatorController bossAnimController = AssetDatabase.LoadAssetAtPath<AnimatorController>(MobAnimationBuilder.BossControllerPath)
                ?? MobAnimationBuilder.BuildBossAnimatorController();

            GameObject root = new GameObject("Boss");
            Undo.RegisterCreatedObjectUndo(root, "Create Boss");
            root.tag = "Boss";
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3f;
            rb.mass = 4f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            // 2x the size of the player character (~2.25 units tall).
            BoxCollider2D collider = root.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(1.45f, 2.25f);

            BossController controller = root.AddComponent<BossController>();

            GameObject visualsObj = new GameObject("Visuals");
            visualsObj.transform.SetParent(root.transform, false);
            visualsObj.transform.localPosition = new Vector3(0f, -1.125f, 0f);

            GameObject bodyObj = new GameObject("Body");
            bodyObj.transform.SetParent(visualsObj.transform, false);
            SpriteRenderer bodyRenderer = bodyObj.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = idleLeft;
            bodyRenderer.sortingOrder = 2;

            GameObject eyeFirePointObj = new GameObject("EyeFirePoint");
            eyeFirePointObj.transform.SetParent(visualsObj.transform, false);
            eyeFirePointObj.transform.localPosition = new Vector3(-0.14f, 2.08f, 0f);

            LineRenderer telegraphLine = CreateLineChild(visualsObj.transform, "BossTelegraphLine", lineMaterial, 10);
            LineRenderer beamLine = CreateLineChild(visualsObj.transform, "BossLaserBeamLine", lineMaterial, 11);

            Animator animator = visualsObj.AddComponent<Animator>();
            animator.runtimeAnimatorController = bossAnimController;

            BossVisuals visuals = visualsObj.AddComponent<BossVisuals>();

            SerializedObject controllerSo = new SerializedObject(controller);
            controllerSo.FindProperty("config").objectReferenceValue = config;
            controllerSo.FindProperty("eyeFirePoint").objectReferenceValue = eyeFirePointObj.transform;
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject visualsSo = new SerializedObject(visuals);
            visualsSo.FindProperty("controller").objectReferenceValue = controller;
            visualsSo.FindProperty("visualRoot").objectReferenceValue = visualsObj.transform;
            visualsSo.FindProperty("animator").objectReferenceValue = animator;
            visualsSo.FindProperty("bodyRenderer").objectReferenceValue = bodyRenderer;
            visualsSo.FindProperty("telegraphLine").objectReferenceValue = telegraphLine;
            visualsSo.FindProperty("laserBeamLine").objectReferenceValue = beamLine;
            visualsSo.ApplyModifiedPropertiesWithoutUndo();

            MobAnimationBuilder.LoadLaserFxAssets(out Sprite[] muzzleSprites, out Texture2D[] beamTextures);
            MobAnimationBuilder.AssignLaserFxProperties(visuals, muzzleSprites, beamTextures);

            return root;
        }

        private static LineRenderer CreateLineChild(Transform parent, string name, Material material, int sortingOrder)
        {
            GameObject lineObj = new GameObject(name);
            lineObj.transform.SetParent(parent, false);
            LineRenderer lr = lineObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.numCapVertices = 4;
            lr.sortingOrder = sortingOrder;
            lr.sharedMaterial = material;
            lr.enabled = false;
            return lr;
        }

        private static void FocusSceneViewOnSelection()
        {
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.FrameSelected();
            }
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

        private static GameObject CreateSolidBlock(string name, Vector3 position, Vector2 size, Color color, Sprite sprite, Transform parent)
        {
            GameObject block = new GameObject(name);
            block.transform.SetParent(parent, false);
            block.transform.position = position;
            block.transform.localScale = new Vector3(size.x, size.y, 1f);

            SpriteRenderer sr = block.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;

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

            EnsureFolder(PlaceholderFolder);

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

            string fullPath = Path.GetFullPath(PlaceholderSpritePath);
            File.WriteAllBytes(fullPath, pngData);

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

        private static MeleeRobotConfig EnsureDefaultConfig()
        {
            MeleeRobotConfig existing = AssetDatabase.LoadAssetAtPath<MeleeRobotConfig>(DefaultConfigPath);
            if (existing != null)
            {
                return existing;
            }

            EnsureFolder(ConfigFolder);

            MeleeRobotConfig config = ScriptableObject.CreateInstance<MeleeRobotConfig>();
            AssetDatabase.CreateAsset(config, DefaultConfigPath);
            AssetDatabase.SaveAssets();
            return config;
        }

        private static LaserRobotConfig EnsureDefaultLaserConfig()
        {
            LaserRobotConfig existing = AssetDatabase.LoadAssetAtPath<LaserRobotConfig>(DefaultLaserConfigPath);
            if (existing != null)
            {
                return existing;
            }

            EnsureFolder(ConfigFolder);

            LaserRobotConfig config = ScriptableObject.CreateInstance<LaserRobotConfig>();
            AssetDatabase.CreateAsset(config, DefaultLaserConfigPath);
            AssetDatabase.SaveAssets();
            return config;
        }

        private static BossConfig EnsureDefaultBossConfig()
        {
            BossConfig existing = AssetDatabase.LoadAssetAtPath<BossConfig>(DefaultBossConfigPath);
            if (existing != null)
            {
                return existing;
            }

            EnsureFolder(ConfigFolder);

            BossConfig config = ScriptableObject.CreateInstance<BossConfig>();
            AssetDatabase.CreateAsset(config, DefaultBossConfigPath);
            AssetDatabase.SaveAssets();
            return config;
        }

        private static Material EnsureLaserMaterial()
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(LaserMaterialPath);
            if (existing != null)
            {
                return existing;
            }

            EnsureFolder(PlaceholderFolder);

            Shader spriteShader = Shader.Find("Sprites/Default");
            Material mat = new Material(spriteShader);
            AssetDatabase.CreateAsset(mat, LaserMaterialPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
