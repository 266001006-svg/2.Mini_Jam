using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MiniJam.Enemies.Robot.Editor
{
    public static class MobAnimationBuilder
    {
        public const string MeleeSpritesDir = "Assets/Art/Enemies/MeleeRobot/Sprites";
        public const string MeleeAnimDir = "Assets/Art/Enemies/MeleeRobot/Animations";
        public const string LaserSpritesDir = "Assets/Art/Enemies/LaserRobot/Sprites";
        public const string LaserAnimDir = "Assets/Art/Enemies/LaserRobot/Animations";

        public const string MeleeRightPath = MeleeSpritesDir + "/MeleeMob_Right.png";
        public const string MeleeLeftPath = MeleeSpritesDir + "/MeleeMob_Left.png";
        public const string MeleeFrontPath = MeleeSpritesDir + "/MeleeMob_Front.png";
        public const string MeleeHookVfxPath = MeleeSpritesDir + "/Melee_HookArc.png";
        public const string MeleeStraightVfxPath = MeleeSpritesDir + "/Melee_StraightImpact.png";
        public const string MeleeControllerPath = MeleeAnimDir + "/MeleeMob.controller";

        public const string LaserRightPath = LaserSpritesDir + "/LaserMob_Right.png";
        public const string LaserLeftPath = LaserSpritesDir + "/LaserMob_Left.png";
        public const string LaserFrontPath = LaserSpritesDir + "/LaserMob_Front.png";
        public const string LaserEyeGlowPath = LaserSpritesDir + "/Laser_EyeGlow.png";
        public const string LaserFxDir = LaserSpritesDir + "/LaserFX";
        public const string LaserControllerPath = LaserAnimDir + "/LaserMob.controller";

        public static readonly string[] LaserMuzzlePaths =
        {
            LaserFxDir + "/LaserMuzzle_01_Telegraph.png",
            LaserFxDir + "/LaserMuzzle_02_Mid.png",
            LaserFxDir + "/LaserMuzzle_03_Full.png",
            LaserFxDir + "/LaserMuzzle_04_Fade.png",
        };

        public static readonly string[] LaserBeamTexPaths =
        {
            LaserFxDir + "/LaserBeamTex_01_Telegraph.png",
            LaserFxDir + "/LaserBeamTex_02_Mid.png",
            LaserFxDir + "/LaserBeamTex_03_Full.png",
            LaserFxDir + "/LaserBeamTex_04_Fade.png",
        };

        [MenuItem("Tools/Mini Jam/Build Mob Animations")]
        public static void BuildAllMobAnimationsMenu()
        {
            AnimatorController meleeController = BuildMeleeAnimatorController();
            AnimatorController laserController = BuildLaserAnimatorController();
            RebindSceneMobAnimators(meleeController, laserController);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MiniJam] Frame-by-frame PNG sprites, AnimatorControllers, and scene mob references updated.");
        }

        private static void RebindSceneMobAnimators(AnimatorController meleeController, AnimatorController laserController)
        {
            LoadLaserFxAssets(out Sprite[] muzzleSprites, out Texture2D[] beamTextures);

            foreach (MeleeRobotController melee in Object.FindObjectsByType<MeleeRobotController>(FindObjectsSortMode.None))
            {
                Animator anim = melee.GetComponentInChildren<Animator>();
                if (anim != null && meleeController != null)
                {
                    anim.runtimeAnimatorController = meleeController;
                    EditorUtility.SetDirty(anim);
                }
            }

            foreach (LaserRobotController laser in Object.FindObjectsByType<LaserRobotController>(FindObjectsSortMode.None))
            {
                Animator anim = laser.GetComponentInChildren<Animator>();
                if (anim != null && laserController != null)
                {
                    anim.runtimeAnimatorController = laserController;
                    EditorUtility.SetDirty(anim);
                }

                LaserRobotVisuals visuals = laser.GetComponentInChildren<LaserRobotVisuals>();
                if (visuals != null)
                {
                    AssignLaserFxProperties(visuals, muzzleSprites, beamTextures);
                }
            }
        }

        public static void LoadLaserFxAssets(out Sprite[] muzzleSprites, out Texture2D[] beamTextures)
        {
            muzzleSprites = new Sprite[LaserMuzzlePaths.Length];
            for (int i = 0; i < LaserMuzzlePaths.Length; i++)
            {
                muzzleSprites[i] = LoadLeftPivotSprite(LaserMuzzlePaths[i], 128f);
            }

            beamTextures = new Texture2D[LaserBeamTexPaths.Length];
            for (int i = 0; i < LaserBeamTexPaths.Length; i++)
            {
                beamTextures[i] = LoadPixelBeamTexture(LaserBeamTexPaths[i]);
            }
        }

        public static void AssignLaserFxProperties(Object visualsComponent, Sprite[] muzzleSprites, Texture2D[] beamTextures)
        {
            SerializedObject so = new SerializedObject(visualsComponent);
            SerializedProperty muzzleProp = so.FindProperty("laserMuzzleSprites");
            if (muzzleProp != null)
            {
                muzzleProp.arraySize = muzzleSprites.Length;
                for (int i = 0; i < muzzleSprites.Length; i++)
                {
                    muzzleProp.GetArrayElementAtIndex(i).objectReferenceValue = muzzleSprites[i];
                }
            }

            SerializedProperty texProp = so.FindProperty("laserBeamTextures");
            if (texProp != null)
            {
                texProp.arraySize = beamTextures.Length;
                for (int i = 0; i < beamTextures.Length; i++)
                {
                    texProp.GetArrayElementAtIndex(i).objectReferenceValue = beamTextures[i];
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(visualsComponent);
        }

        private static Sprite LoadLeftPivotSprite(string assetPath, float ppu)
        {
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
                if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (!Mathf.Approximately(importer.spritePixelsPerUnit, ppu)) { importer.spritePixelsPerUnit = ppu; changed = true; }
                if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }

                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                Vector2 targetPivot = new Vector2(0.05f, 0.5f);
                if (settings.spriteAlignment != (int)SpriteAlignment.Custom ||
                    Vector2.Distance(settings.spritePivot, targetPivot) > 0.001f)
                {
                    settings.spriteAlignment = (int)SpriteAlignment.Custom;
                    settings.spritePivot = targetPivot;
                    importer.SetTextureSettings(settings);
                    changed = true;
                }

                if (changed) importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Texture2D LoadPixelBeamTexture(string assetPath)
        {
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
                if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
                if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
                if (importer.wrapModeU != TextureWrapMode.Repeat) { importer.wrapModeU = TextureWrapMode.Repeat; changed = true; }
                if (importer.wrapModeV != TextureWrapMode.Clamp) { importer.wrapModeV = TextureWrapMode.Clamp; changed = true; }
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }

                if (changed) importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        public static Sprite LoadMobSprite(string assetPath, bool bottomPivot = true, float pixelsPerUnit = 256f, bool pixelArt = true)
        {
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    changed = true;
                }

                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    changed = true;
                }

                if (!Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit))
                {
                    importer.spritePixelsPerUnit = pixelsPerUnit;
                    changed = true;
                }

                FilterMode desiredFilter = pixelArt ? FilterMode.Point : FilterMode.Bilinear;
                if (importer.filterMode != desiredFilter)
                {
                    importer.filterMode = desiredFilter;
                    changed = true;
                }

                if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    changed = true;
                }

                if (bottomPivot)
                {
                    TextureImporterSettings settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    if (settings.spriteAlignment != (int)SpriteAlignment.BottomCenter ||
                        Vector2.Distance(settings.spritePivot, new Vector2(0.5f, 0f)) > 0.001f)
                    {
                        settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
                        settings.spritePivot = new Vector2(0.5f, 0f);
                        importer.SetTextureSettings(settings);
                        changed = true;
                    }
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        public static AnimatorController BuildMeleeAnimatorController()
        {
            EnsureFolder(MeleeAnimDir);

            Sprite right = LoadMobSprite(MeleeRightPath, true, 256f, true);
            Sprite left = LoadMobSprite(MeleeLeftPath, true, 256f, true);
            Sprite front = LoadMobSprite(MeleeFrontPath, true, 256f, true);
            LoadMobSprite(MeleeHookVfxPath, false, 128f, false);
            LoadMobSprite(MeleeStraightVfxPath, false, 128f, false);

            Sprite[] walkR = LoadSequence(MeleeSpritesDir + "/Walk/MeleeMob_Walk_Right_", 4, right);
            Sprite[] walkL = LoadSequence(MeleeSpritesDir + "/Walk/MeleeMob_Walk_Left_", 4, left);

            Sprite[] rHookR = LoadSequence(MeleeSpritesDir + "/Attacks/MeleeMob_RightHook_Right_", 2, right);
            Sprite[] rHookL = LoadSequence(MeleeSpritesDir + "/Attacks/MeleeMob_RightHook_Left_", 2, left);
            Sprite[] lHookR = LoadSequence(MeleeSpritesDir + "/Attacks/MeleeMob_LeftHook_Right_", 2, right);
            Sprite[] lHookL = LoadSequence(MeleeSpritesDir + "/Attacks/MeleeMob_LeftHook_Left_", 2, left);
            Sprite[] straightR = LoadSequence(MeleeSpritesDir + "/Attacks/MeleeMob_Straight_Right_", 2, right);
            Sprite[] straightL = LoadSequence(MeleeSpritesDir + "/Attacks/MeleeMob_Straight_Left_", 2, left);

            AnimationClip idleRight = CreateIdleClip(MeleeAnimDir + "/Melee_Idle_Right.anim", front != null ? front : right);
            AnimationClip idleLeft = CreateIdleClip(MeleeAnimDir + "/Melee_Idle_Left.anim", front != null ? front : left);
            AnimationClip walkRight = CreateFrameWalkClip(MeleeAnimDir + "/Melee_Walk_Right.anim", walkR, 0.13f);
            AnimationClip walkLeft = CreateFrameWalkClip(MeleeAnimDir + "/Melee_Walk_Left.anim", walkL, 0.13f);
            AnimationClip turnRtoL = CreateTurnClip(MeleeAnimDir + "/Melee_Turn_RightToLeft.anim", right, front, left);
            AnimationClip turnLtoR = CreateTurnClip(MeleeAnimDir + "/Melee_Turn_LeftToRight.anim", left, front, right);

            AnimationClip rightHookR = CreateAttackFrameClip(MeleeAnimDir + "/Melee_RightHook_Right.anim", rHookR[0], rHookR[1], right, 0.14f, 0.36f);
            AnimationClip rightHookL = CreateAttackFrameClip(MeleeAnimDir + "/Melee_RightHook_Left.anim", rHookL[0], rHookL[1], left, 0.14f, 0.36f);
            AnimationClip leftHookR = CreateAttackFrameClip(MeleeAnimDir + "/Melee_LeftHook_Right.anim", lHookR[0], lHookR[1], right, 0.14f, 0.36f);
            AnimationClip leftHookL = CreateAttackFrameClip(MeleeAnimDir + "/Melee_LeftHook_Left.anim", lHookL[0], lHookL[1], left, 0.14f, 0.36f);
            AnimationClip straightPunchR = CreateAttackFrameClip(MeleeAnimDir + "/Melee_StraightPunch_Right.anim", straightR[0], straightR[1], right, 0.14f, 0.40f);
            AnimationClip straightPunchL = CreateAttackFrameClip(MeleeAnimDir + "/Melee_StraightPunch_Left.anim", straightL[0], straightL[1], left, 0.14f, 0.40f);

            AnimatorController controller = GetOrResetController(MeleeControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsChasing", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Facing", AnimatorControllerParameterType.Int);
            controller.AddParameter("ComboStep", AnimatorControllerParameterType.Int);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Turn", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState sIdleR = AddState(sm, "Idle_Right", idleRight, new Vector3(260, 40, 0));
            AnimatorState sIdleL = AddState(sm, "Idle_Left", idleLeft, new Vector3(260, 260, 0));
            AnimatorState sWalkR = AddState(sm, "Walk_Right", walkRight, new Vector3(520, 40, 0));
            AnimatorState sWalkL = AddState(sm, "Walk_Left", walkLeft, new Vector3(520, 260, 0));
            AnimatorState sTurnRtoL = AddState(sm, "Turn_RightToLeft", turnRtoL, new Vector3(120, 150, 0));
            AnimatorState sTurnLtoR = AddState(sm, "Turn_LeftToRight", turnLtoR, new Vector3(400, 150, 0));

            AnimatorState sHookRR = AddState(sm, "RightHook_Right", rightHookR, new Vector3(800, -40, 0));
            AnimatorState sHookLR = AddState(sm, "LeftHook_Right", leftHookR, new Vector3(800, 30, 0));
            AnimatorState sStraightR = AddState(sm, "StraightPunch_Right", straightPunchR, new Vector3(800, 100, 0));

            AnimatorState sHookRL = AddState(sm, "RightHook_Left", rightHookL, new Vector3(800, 200, 0));
            AnimatorState sHookLL = AddState(sm, "LeftHook_Left", leftHookL, new Vector3(800, 270, 0));
            AnimatorState sStraightL = AddState(sm, "StraightPunch_Left", straightPunchL, new Vector3(800, 340, 0));

            sm.defaultState = sIdleR;

            AddConditionTransition(sIdleR, sWalkR, false, 0.03f, ("Speed", AnimatorConditionMode.Greater, 0.15f));
            AddConditionTransition(sWalkR, sIdleR, false, 0.04f, ("Speed", AnimatorConditionMode.Less, 0.15f));
            AddConditionTransition(sIdleL, sWalkL, false, 0.03f, ("Speed", AnimatorConditionMode.Greater, 0.15f));
            AddConditionTransition(sWalkL, sIdleL, false, 0.04f, ("Speed", AnimatorConditionMode.Less, 0.15f));

            AddAnyTransition(sm, sTurnRtoL, ("Turn", AnimatorConditionMode.If, 0f), ("Facing", AnimatorConditionMode.Less, 0f));
            AddAnyTransition(sm, sTurnLtoR, ("Turn", AnimatorConditionMode.If, 0f), ("Facing", AnimatorConditionMode.Greater, 0f));
            AddExitTransition(sTurnRtoL, sIdleL);
            AddExitTransition(sTurnLtoR, sIdleR);

            AddConditionTransition(sIdleR, sIdleL, false, 0.02f, ("Facing", AnimatorConditionMode.Less, 0f));
            AddConditionTransition(sIdleL, sIdleR, false, 0.02f, ("Facing", AnimatorConditionMode.Greater, 0f));
            AddConditionTransition(sWalkR, sWalkL, false, 0.02f, ("Facing", AnimatorConditionMode.Less, 0f));
            AddConditionTransition(sWalkL, sWalkR, false, 0.02f, ("Facing", AnimatorConditionMode.Greater, 0f));

            AddAnyTransition(sm, sHookRR, ("Attack", AnimatorConditionMode.If, 0f), ("Facing", AnimatorConditionMode.Greater, 0f), ("ComboStep", AnimatorConditionMode.Equals, 1f));
            AddAnyTransition(sm, sHookLR, ("Attack", AnimatorConditionMode.If, 0f), ("Facing", AnimatorConditionMode.Greater, 0f), ("ComboStep", AnimatorConditionMode.Equals, 2f));
            AddAnyTransition(sm, sStraightR, ("Attack", AnimatorConditionMode.If, 0f), ("Facing", AnimatorConditionMode.Greater, 0f), ("ComboStep", AnimatorConditionMode.Equals, 3f));

            AddAnyTransition(sm, sHookRL, ("Attack", AnimatorConditionMode.If, 0f), ("Facing", AnimatorConditionMode.Less, 0f), ("ComboStep", AnimatorConditionMode.Equals, 1f));
            AddAnyTransition(sm, sHookLL, ("Attack", AnimatorConditionMode.If, 0f), ("Facing", AnimatorConditionMode.Less, 0f), ("ComboStep", AnimatorConditionMode.Equals, 2f));
            AddAnyTransition(sm, sStraightL, ("Attack", AnimatorConditionMode.If, 0f), ("Facing", AnimatorConditionMode.Less, 0f), ("ComboStep", AnimatorConditionMode.Equals, 3f));

            AddExitTransition(sHookRR, sIdleR);
            AddExitTransition(sHookLR, sIdleR);
            AddExitTransition(sStraightR, sIdleR);
            AddExitTransition(sHookRL, sIdleL);
            AddExitTransition(sHookLL, sIdleL);
            AddExitTransition(sStraightL, sIdleL);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        public static AnimatorController BuildLaserAnimatorController()
        {
            EnsureFolder(LaserAnimDir);

            Sprite right = LoadMobSprite(LaserRightPath, true, 256f, true);
            Sprite left = LoadMobSprite(LaserLeftPath, true, 256f, true);
            Sprite front = LoadMobSprite(LaserFrontPath, true, 256f, true);
            LoadMobSprite(LaserEyeGlowPath, false, 128f, false);

            Sprite[] walkR = LoadSequence(LaserSpritesDir + "/Walk/LaserMob_Walk_Right_", 4, right);
            Sprite[] walkL = LoadSequence(LaserSpritesDir + "/Walk/LaserMob_Walk_Left_", 4, left);
            Sprite[] laserR = LoadSequence(LaserSpritesDir + "/Attack/LaserMob_Laser_Right_", 4, right);
            Sprite[] laserL = LoadSequence(LaserSpritesDir + "/Attack/LaserMob_Laser_Left_", 4, left);

            AnimationClip idleRight = CreateLaserIdleClip(LaserAnimDir + "/Laser_Idle_Right.anim", front != null ? front : right, 0);
            AnimationClip idleLeft = CreateLaserIdleClip(LaserAnimDir + "/Laser_Idle_Left.anim", front != null ? front : left, 0);
            AnimationClip walkRight = CreateLaserWalkClip(LaserAnimDir + "/Laser_Walk_Right.anim", walkR, 0.14f, 1);
            AnimationClip walkLeft = CreateLaserWalkClip(LaserAnimDir + "/Laser_Walk_Left.anim", walkL, 0.14f, -1);
            AnimationClip turnRtoL = CreateLaserTurnClip(LaserAnimDir + "/Laser_Turn_RightToLeft.anim", right, front, left, 1, -1);
            AnimationClip turnLtoR = CreateLaserTurnClip(LaserAnimDir + "/Laser_Turn_LeftToRight.anim", left, front, right, -1, 1);
            AnimationClip chargeR = CreateLaserChargeFrameClip(LaserAnimDir + "/Laser_Charge_Right.anim", laserR[0], laserR[1], 1);
            AnimationClip chargeL = CreateLaserChargeFrameClip(LaserAnimDir + "/Laser_Charge_Left.anim", laserL[0], laserL[1], -1);
            AnimationClip fireR = CreateLaserFireFrameClip(LaserAnimDir + "/Laser_Fire_Right.anim", laserR[2], laserR[3], 1);
            AnimationClip fireL = CreateLaserFireFrameClip(LaserAnimDir + "/Laser_Fire_Left.anim", laserL[2], laserL[3], -1);

            AnimatorController controller = GetOrResetController(LaserControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsAiming", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Facing", AnimatorControllerParameterType.Int);
            controller.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Turn", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState sIdleR = AddState(sm, "Idle_Right", idleRight, new Vector3(260, 40, 0));
            AnimatorState sIdleL = AddState(sm, "Idle_Left", idleLeft, new Vector3(260, 260, 0));
            AnimatorState sWalkR = AddState(sm, "Walk_Right", walkRight, new Vector3(260, -60, 0));
            AnimatorState sWalkL = AddState(sm, "Walk_Left", walkLeft, new Vector3(260, 360, 0));
            AnimatorState sTurnRtoL = AddState(sm, "Turn_RightToLeft", turnRtoL, new Vector3(80, 150, 0));
            AnimatorState sTurnLtoR = AddState(sm, "Turn_LeftToRight", turnLtoR, new Vector3(440, 150, 0));
            AnimatorState sChargeR = AddState(sm, "LaserCharge_Right", chargeR, new Vector3(640, 40, 0));
            AnimatorState sChargeL = AddState(sm, "LaserCharge_Left", chargeL, new Vector3(640, 260, 0));
            AnimatorState sFireR = AddState(sm, "LaserFire_Right", fireR, new Vector3(900, 40, 0));
            AnimatorState sFireL = AddState(sm, "LaserFire_Left", fireL, new Vector3(900, 260, 0));

            sm.defaultState = sIdleL;

            AddConditionTransition(sIdleR, sWalkR, false, 0.03f, ("Speed", AnimatorConditionMode.Greater, 0.15f));
            AddConditionTransition(sWalkR, sIdleR, false, 0.04f, ("Speed", AnimatorConditionMode.Less, 0.15f));
            AddConditionTransition(sIdleL, sWalkL, false, 0.03f, ("Speed", AnimatorConditionMode.Greater, 0.15f));
            AddConditionTransition(sWalkL, sIdleL, false, 0.04f, ("Speed", AnimatorConditionMode.Less, 0.15f));

            AddAnyTransition(sm, sTurnRtoL, ("Turn", AnimatorConditionMode.If, 0f), ("Facing", AnimatorConditionMode.Less, 0f));
            AddAnyTransition(sm, sTurnLtoR, ("Turn", AnimatorConditionMode.If, 0f), ("Facing", AnimatorConditionMode.Greater, 0f));
            AddExitTransition(sTurnRtoL, sIdleL);
            AddExitTransition(sTurnLtoR, sIdleR);

            AddConditionTransition(sIdleR, sIdleL, false, 0.02f, ("Facing", AnimatorConditionMode.Less, 0f));
            AddConditionTransition(sIdleL, sIdleR, false, 0.02f, ("Facing", AnimatorConditionMode.Greater, 0f));
            AddConditionTransition(sWalkR, sWalkL, false, 0.02f, ("Facing", AnimatorConditionMode.Less, 0f));
            AddConditionTransition(sWalkL, sWalkR, false, 0.02f, ("Facing", AnimatorConditionMode.Greater, 0f));

            AddConditionTransition(sIdleR, sChargeR, false, 0.04f, ("IsAiming", AnimatorConditionMode.If, 0f));
            AddConditionTransition(sWalkR, sChargeR, false, 0.04f, ("IsAiming", AnimatorConditionMode.If, 0f));
            AddConditionTransition(sChargeR, sIdleR, false, 0.04f, ("IsAiming", AnimatorConditionMode.IfNot, 0f));
            AddConditionTransition(sIdleL, sChargeL, false, 0.04f, ("IsAiming", AnimatorConditionMode.If, 0f));
            AddConditionTransition(sWalkL, sChargeL, false, 0.04f, ("IsAiming", AnimatorConditionMode.If, 0f));
            AddConditionTransition(sChargeL, sIdleL, false, 0.04f, ("IsAiming", AnimatorConditionMode.IfNot, 0f));

            AddAnyTransition(sm, sFireR, ("Fire", AnimatorConditionMode.If, 0f), ("Facing", AnimatorConditionMode.Greater, 0f));
            AddAnyTransition(sm, sFireL, ("Fire", AnimatorConditionMode.If, 0f), ("Facing", AnimatorConditionMode.Less, 0f));
            AddExitTransition(sFireR, sChargeR);
            AddExitTransition(sFireL, sChargeL);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static Sprite[] LoadSequence(string prefix, int count, Sprite fallback)
        {
            Sprite[] arr = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                string path = $"{prefix}{(i + 1):D2}.png";
                Sprite s = LoadMobSprite(path, true, 256f, true);
                arr[i] = s != null ? s : fallback;
            }
            return arr;
        }

        private static AnimationClip CreateIdleClip(string path, Sprite sprite)
        {
            AnimationClip clip = CreateOrReplaceClip(path, true);
            SetSpriteKeyframes(clip, "Body", (0f, sprite), (0.8f, sprite));
            ResetBodyTransformCurves(clip, 0.8f);
            clip.SetCurve("Body", typeof(Transform), "m_LocalScale.y", new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.4f, 1.02f),
                new Keyframe(0.8f, 1f)));
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimationClip CreateFrameWalkClip(string path, Sprite[] frames, float stepSeconds)
        {
            AnimationClip clip = CreateOrReplaceClip(path, true);
            (float, Sprite)[] keys = new (float, Sprite)[frames.Length + 1];
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = (i * stepSeconds, frames[i]);
            }
            keys[frames.Length] = (frames.Length * stepSeconds, frames[0]);
            SetSpriteKeyframes(clip, "Body", keys);
            ResetBodyTransformCurves(clip, frames.Length * stepSeconds);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimationClip CreateTurnClip(string path, Sprite startSprite, Sprite midFrontSprite, Sprite endSprite)
        {
            AnimationClip clip = CreateOrReplaceClip(path, false);
            SetSpriteKeyframes(clip, "Body",
                (0f, startSprite),
                (0.035f, midFrontSprite != null ? midFrontSprite : endSprite),
                (0.11f, endSprite));
            ResetBodyTransformCurves(clip, 0.12f);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimationClip CreateAttackFrameClip(string path, Sprite windupFrame, Sprite strikeFrame, Sprite recoverFrame, float strikeTime, float totalTime)
        {
            AnimationClip clip = CreateOrReplaceClip(path, false);
            SetSpriteKeyframes(clip, "Body",
                (0f, windupFrame),
                (strikeTime, strikeFrame),
                (totalTime, recoverFrame));
            ResetBodyTransformCurves(clip, totalTime);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimationClip CreateLaserIdleClip(string path, Sprite sprite, int dir)
        {
            AnimationClip clip = CreateIdleClip(path, sprite);
            float eyeX = dir == 0 ? 0f : 0.211f * dir;
            float eyeY = dir == 0 ? 1.546f : 1.564f;
            SetSteppedFirePointKeyframes(clip,
                (0f, new Vector2(eyeX, eyeY)),
                (0.4f, new Vector2(eyeX, eyeY + 0.03f)),
                (0.8f, new Vector2(eyeX, eyeY)));
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimationClip CreateLaserWalkClip(string path, Sprite[] frames, float stepSeconds, int dir)
        {
            AnimationClip clip = CreateFrameWalkClip(path, frames, stepSeconds);
            SetSteppedFirePointKeyframes(clip,
                (0f * stepSeconds, new Vector2(0.279f * dir, 1.526f)),
                (1f * stepSeconds, new Vector2(0.302f * dir, 1.556f)),
                (2f * stepSeconds, new Vector2(0.277f * dir, 1.515f)),
                (3f * stepSeconds, new Vector2(0.219f * dir, 1.555f)),
                (4f * stepSeconds, new Vector2(0.279f * dir, 1.526f)));
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimationClip CreateLaserTurnClip(string path, Sprite startSprite, Sprite midFrontSprite, Sprite endSprite, int startDir, int endDir)
        {
            AnimationClip clip = CreateTurnClip(path, startSprite, midFrontSprite, endSprite);
            SetSteppedFirePointKeyframes(clip,
                (0f, new Vector2(0.211f * startDir, 1.564f)),
                (0.035f, new Vector2(0f, 1.546f)),
                (0.11f, new Vector2(0.211f * endDir, 1.564f)));
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimationClip CreateLaserChargeFrameClip(string path, Sprite chargeStart, Sprite fullCharge, int dir)
        {
            AnimationClip clip = CreateOrReplaceClip(path, true);
            SetSpriteKeyframes(clip, "Body",
                (0f, chargeStart),
                (0.18f, fullCharge),
                (0.36f, chargeStart));
            ResetBodyTransformCurves(clip, 0.36f);
            SetSteppedFirePointKeyframes(clip,
                (0f, new Vector2(0.296f * dir, 1.446f)),
                (0.18f, new Vector2(0.326f * dir, 1.362f)),
                (0.36f, new Vector2(0.296f * dir, 1.446f)));
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimationClip CreateLaserFireFrameClip(string path, Sprite fireFrame, Sprite recoilFrame, int dir)
        {
            AnimationClip clip = CreateOrReplaceClip(path, false);
            SetSpriteKeyframes(clip, "Body",
                (0f, fireFrame),
                (0.10f, recoilFrame),
                (0.22f, recoilFrame));
            ResetBodyTransformCurves(clip, 0.22f);
            SetSteppedFirePointKeyframes(clip,
                (0f, new Vector2(0.354f * dir, 1.346f)),
                (0.10f, new Vector2(-0.162f * dir, 1.549f)),
                (0.22f, new Vector2(-0.162f * dir, 1.549f)));
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void SetSteppedFirePointKeyframes(AnimationClip clip, params (float time, Vector2 pos)[] frames)
        {
            Keyframe[] xKeys = new Keyframe[frames.Length];
            Keyframe[] yKeys = new Keyframe[frames.Length];
            Keyframe[] zKeys = new Keyframe[frames.Length];

            for (int i = 0; i < frames.Length; i++)
            {
                xKeys[i] = new Keyframe(frames[i].time, frames[i].pos.x, float.PositiveInfinity, float.PositiveInfinity);
                yKeys[i] = new Keyframe(frames[i].time, frames[i].pos.y, float.PositiveInfinity, float.PositiveInfinity);
                zKeys[i] = new Keyframe(frames[i].time, 0f, float.PositiveInfinity, float.PositiveInfinity);
            }

            clip.SetCurve("FirePoint", typeof(Transform), "m_LocalPosition.x", new AnimationCurve(xKeys));
            clip.SetCurve("FirePoint", typeof(Transform), "m_LocalPosition.y", new AnimationCurve(yKeys));
            clip.SetCurve("FirePoint", typeof(Transform), "m_LocalPosition.z", new AnimationCurve(zKeys));
        }

        private static void ResetBodyTransformCurves(AnimationClip clip, float duration)
        {
            clip.SetCurve("Body", typeof(Transform), "m_LocalPosition.x", AnimationCurve.Constant(0f, duration, 0f));
            clip.SetCurve("Body", typeof(Transform), "m_LocalPosition.y", AnimationCurve.Constant(0f, duration, 0f));
            clip.SetCurve("Body", typeof(Transform), "m_LocalScale.x", AnimationCurve.Constant(0f, duration, 1f));
            clip.SetCurve("Body", typeof(Transform), "m_LocalScale.y", AnimationCurve.Constant(0f, duration, 1f));
            clip.SetCurve("Body", typeof(Transform), "m_LocalScale.z", AnimationCurve.Constant(0f, duration, 1f));
            clip.SetCurve("Body", typeof(Transform), "localEulerAnglesRaw.z", AnimationCurve.Constant(0f, duration, 0f));
        }

        private static AnimatorController GetOrResetController(string path)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                return AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            // Preserve asset GUID so existing scene/prefab Animator references never break.
            while (controller.parameters.Length > 0)
            {
                controller.RemoveParameter(0);
            }

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            sm.anyStateTransitions = new AnimatorStateTransition[0];
            sm.entryTransitions = new AnimatorTransition[0];
            foreach (ChildAnimatorState child in sm.states)
            {
                sm.RemoveState(child.state);
            }

            return controller;
        }

        private static AnimationClip CreateOrReplaceClip(string path, bool loop)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip { frameRate = 60f };
                AssetDatabase.CreateAsset(clip, path);
            }
            else
            {
                clip.ClearCurves();
                clip.frameRate = 60f;
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            return clip;
        }

        private static void SetSpriteKeyframes(AnimationClip clip, string relativePath, params (float time, Sprite sprite)[] frames)
        {
            EditorCurveBinding binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = relativePath,
                propertyName = "m_Sprite"
            };

            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = frames[i].time,
                    value = frames[i].sprite
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        }

        private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 pos)
        {
            AnimatorState state = sm.AddState(name, pos);
            state.motion = clip;
            return state;
        }

        private static void AddConditionTransition(
            AnimatorState from,
            AnimatorState to,
            bool hasExitTime,
            float duration,
            params (string param, AnimatorConditionMode mode, float threshold)[] conditions)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = hasExitTime;
            t.duration = duration;
            t.canTransitionToSelf = false;
            foreach (var c in conditions)
            {
                t.AddCondition(c.mode, c.threshold, c.param);
            }
        }

        private static void AddAnyTransition(
            AnimatorStateMachine sm,
            AnimatorState to,
            params (string param, AnimatorConditionMode mode, float threshold)[] conditions)
        {
            AnimatorStateTransition t = sm.AddAnyStateTransition(to);
            t.hasExitTime = false;
            t.duration = 0.02f;
            t.canTransitionToSelf = false;
            foreach (var c in conditions)
            {
                t.AddCondition(c.mode, c.threshold, c.param);
            }
        }

        private static void AddExitTransition(AnimatorState from, AnimatorState to)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = 0.95f;
            t.duration = 0.04f;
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
