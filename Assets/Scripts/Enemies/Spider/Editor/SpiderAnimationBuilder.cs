using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MiniJam.Enemies.Spider.Editor
{
    public static class SpiderAnimationBuilder
    {
        public const string HumanoidSpritesDir = "Assets/Art/Enemies/SpiderHumanoid/Sprites";
        public const string HumanoidAnimDir = "Assets/Art/Enemies/SpiderHumanoid/Animations";
        public const string HumanoidControllerPath = HumanoidAnimDir + "/SpiderHumanoid.controller";

        public const string SpiderSpritesDir = "Assets/Art/Enemies/Spider/Sprites";
        public const string SpiderAnimDir = "Assets/Art/Enemies/Spider/Animations";
        public const string SpiderControllerPath = SpiderAnimDir + "/Spider.controller";

        public const string WebFxDir = HumanoidSpritesDir + "/WebFX";
        public const string WebBallPath = WebFxDir + "/Web_01_Ball.png";
        public const string WebCastPath = WebFxDir + "/Web_02_Cast.png";
        public const string WebTrapPath = WebFxDir + "/Web_03_Trap.png";
        public const string WebBreakPath = WebFxDir + "/Web_04_Break.png";

        [MenuItem("Tools/Mini Jam/Build Spider (enemy2) Animations")]
        public static void BuildAllSpiderAnimationsMenu()
        {
            AnimatorController humanoidController = BuildSpiderHumanoidAnimatorController();
            AnimatorController spiderController = BuildSpiderAnimatorController();
            RebindSceneAnimators(humanoidController, spiderController);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MiniJam] SpiderHumanoid and Spider (enemy2) animations and controllers built.");
        }

        public static void LoadWebFxSprites(out Sprite ball, out Sprite cast, out Sprite trap, out Sprite breakSprite)
        {
            ball = LoadSprite(WebBallPath, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), 256f);
            cast = LoadSprite(WebCastPath, SpriteAlignment.Custom, new Vector2(0.10f, 0.5f), 256f);
            trap = LoadSprite(WebTrapPath, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), 256f);
            breakSprite = LoadSprite(WebBreakPath, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), 256f);
        }

        public static Sprite LoadCharacterSprite(string assetPath, float ppu = 256f)
        {
            return LoadSprite(assetPath, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f), ppu);
        }

        private static Sprite LoadSprite(string assetPath, SpriteAlignment alignment, Vector2 pivot, float ppu)
        {
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
                if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (!Mathf.Approximately(importer.spritePixelsPerUnit, ppu)) { importer.spritePixelsPerUnit = ppu; changed = true; }
                if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }

                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                if (settings.spriteAlignment != (int)alignment ||
                    Vector2.Distance(settings.spritePivot, pivot) > 0.001f)
                {
                    settings.spriteAlignment = (int)alignment;
                    settings.spritePivot = pivot;
                    importer.SetTextureSettings(settings);
                    changed = true;
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        public static AnimatorController BuildSpiderHumanoidAnimatorController()
        {
            EnsureFolder(HumanoidAnimDir);
            LoadWebFxSprites(out _, out _, out _, out _);

            Sprite[] idleR = LoadSequence(HumanoidSpritesDir + "/Idle/SpiderHumanoid_Idle_Right_", 3);
            Sprite[] idleL = LoadSequence(HumanoidSpritesDir + "/Idle/SpiderHumanoid_Idle_Left_", 3);
            Sprite[] walkR = LoadSequence(HumanoidSpritesDir + "/Walk/SpiderHumanoid_Walk_Right_", 4);
            Sprite[] walkL = LoadSequence(HumanoidSpritesDir + "/Walk/SpiderHumanoid_Walk_Left_", 4);
            Sprite[] atkR = LoadSequence(HumanoidSpritesDir + "/Attack/SpiderHumanoid_Attack_Right_", 3);
            Sprite[] atkL = LoadSequence(HumanoidSpritesDir + "/Attack/SpiderHumanoid_Attack_Left_", 3);
            Sprite[] hurtR = LoadSequence(HumanoidSpritesDir + "/Hurt/SpiderHumanoid_Hurt_Right_", 1);
            Sprite[] hurtL = LoadSequence(HumanoidSpritesDir + "/Hurt/SpiderHumanoid_Hurt_Left_", 1);
            Sprite[] deathR = LoadSequence(HumanoidSpritesDir + "/Death/SpiderHumanoid_Death_Right_", 4);
            Sprite[] deathL = LoadSequence(HumanoidSpritesDir + "/Death/SpiderHumanoid_Death_Left_", 4);

            AnimationClip clipIdleR = CreateLoopSequenceClip(HumanoidAnimDir + "/SpiderHumanoid_Idle_Right.anim", idleR, 0.24f);
            AnimationClip clipIdleL = CreateLoopSequenceClip(HumanoidAnimDir + "/SpiderHumanoid_Idle_Left.anim", idleL, 0.24f);
            AnimationClip clipWalkR = CreateLoopSequenceClip(HumanoidAnimDir + "/SpiderHumanoid_Walk_Right.anim", walkR, 0.13f);
            AnimationClip clipWalkL = CreateLoopSequenceClip(HumanoidAnimDir + "/SpiderHumanoid_Walk_Left.anim", walkL, 0.13f);

            AnimationClip clipAtkR = CreateTimedClip(HumanoidAnimDir + "/SpiderHumanoid_Attack_Right.anim", false,
                (0.00f, atkR[0]), (0.24f, atkR[1]), (0.46f, atkR[2]), (0.54f, atkR[2]));
            AnimationClip clipAtkL = CreateTimedClip(HumanoidAnimDir + "/SpiderHumanoid_Attack_Left.anim", false,
                (0.00f, atkL[0]), (0.24f, atkL[1]), (0.46f, atkL[2]), (0.54f, atkL[2]));

            AnimationClip clipHurtR = CreateTimedClip(HumanoidAnimDir + "/SpiderHumanoid_Hurt_Right.anim", false,
                (0.00f, hurtR[0]), (0.20f, hurtR[0]));
            AnimationClip clipHurtL = CreateTimedClip(HumanoidAnimDir + "/SpiderHumanoid_Hurt_Left.anim", false,
                (0.00f, hurtL[0]), (0.20f, hurtL[0]));

            AnimationClip clipDeathR = CreateTimedClip(HumanoidAnimDir + "/SpiderHumanoid_Death_Right.anim", false,
                (0.00f, deathR[0]), (0.12f, deathR[1]), (0.26f, deathR[2]), (0.42f, deathR[3]), (0.60f, deathR[3]));
            AnimationClip clipDeathL = CreateTimedClip(HumanoidAnimDir + "/SpiderHumanoid_Death_Left.anim", false,
                (0.00f, deathL[0]), (0.12f, deathL[1]), (0.26f, deathL[2]), (0.42f, deathL[3]), (0.60f, deathL[3]));

            return BuildDirectionalEnemyController(
                HumanoidControllerPath,
                clipIdleR, clipIdleL,
                clipWalkR, clipWalkL,
                clipAtkR, clipAtkL,
                clipHurtR, clipHurtL,
                clipDeathR, clipDeathL,
                defaultFacingRight: false);
        }

        public static AnimatorController BuildSpiderAnimatorController()
        {
            EnsureFolder(SpiderAnimDir);

            Sprite[] idleR = LoadSequence(SpiderSpritesDir + "/Idle/Spider_Idle_Right_", 2);
            Sprite[] idleL = LoadSequence(SpiderSpritesDir + "/Idle/Spider_Idle_Left_", 2);
            Sprite[] walkR = LoadSequence(SpiderSpritesDir + "/Walk/Spider_Walk_Right_", 4);
            Sprite[] walkL = LoadSequence(SpiderSpritesDir + "/Walk/Spider_Walk_Left_", 4);
            Sprite[] atkR = LoadSequence(SpiderSpritesDir + "/Attack/Spider_Attack_Right_", 4);
            Sprite[] atkL = LoadSequence(SpiderSpritesDir + "/Attack/Spider_Attack_Left_", 4);
            Sprite[] hurtR = LoadSequence(SpiderSpritesDir + "/Hurt/Spider_Hurt_Right_", 1);
            Sprite[] hurtL = LoadSequence(SpiderSpritesDir + "/Hurt/Spider_Hurt_Left_", 1);
            Sprite[] deathR = LoadSequence(SpiderSpritesDir + "/Death/Spider_Death_Right_", 4);
            Sprite[] deathL = LoadSequence(SpiderSpritesDir + "/Death/Spider_Death_Left_", 4);

            AnimationClip clipIdleR = CreateLoopSequenceClip(SpiderAnimDir + "/Spider_Idle_Right.anim", idleR, 0.28f);
            AnimationClip clipIdleL = CreateLoopSequenceClip(SpiderAnimDir + "/Spider_Idle_Left.anim", idleL, 0.28f);
            AnimationClip clipWalkR = CreateLoopSequenceClip(SpiderAnimDir + "/Spider_Walk_Right.anim", walkR, 0.10f);
            AnimationClip clipWalkL = CreateLoopSequenceClip(SpiderAnimDir + "/Spider_Walk_Left.anim", walkL, 0.10f);

            AnimationClip clipAtkR = CreateTimedClip(SpiderAnimDir + "/Spider_Attack_Right.anim", false,
                (0.00f, atkR[0]), (0.16f, atkR[1]), (0.24f, atkR[2]), (0.40f, atkR[3]), (0.50f, atkR[3]));
            AnimationClip clipAtkL = CreateTimedClip(SpiderAnimDir + "/Spider_Attack_Left.anim", false,
                (0.00f, atkL[0]), (0.16f, atkL[1]), (0.24f, atkL[2]), (0.40f, atkL[3]), (0.50f, atkL[3]));

            AnimationClip clipHurtR = CreateTimedClip(SpiderAnimDir + "/Spider_Hurt_Right.anim", false,
                (0.00f, hurtR[0]), (0.18f, hurtR[0]));
            AnimationClip clipHurtL = CreateTimedClip(SpiderAnimDir + "/Spider_Hurt_Left.anim", false,
                (0.00f, hurtL[0]), (0.18f, hurtL[0]));

            AnimationClip clipDeathR = CreateTimedClip(SpiderAnimDir + "/Spider_Death_Right.anim", false,
                (0.00f, deathR[0]), (0.12f, deathR[1]), (0.26f, deathR[2]), (0.40f, deathR[3]), (0.58f, deathR[3]));
            AnimationClip clipDeathL = CreateTimedClip(SpiderAnimDir + "/Spider_Death_Left.anim", false,
                (0.00f, deathL[0]), (0.12f, deathL[1]), (0.26f, deathL[2]), (0.40f, deathL[3]), (0.58f, deathL[3]));

            return BuildDirectionalEnemyController(
                SpiderControllerPath,
                clipIdleR, clipIdleL,
                clipWalkR, clipWalkL,
                clipAtkR, clipAtkL,
                clipHurtR, clipHurtL,
                clipDeathR, clipDeathL,
                defaultFacingRight: false);
        }

        private static AnimatorController BuildDirectionalEnemyController(
            string controllerPath,
            AnimationClip idleR, AnimationClip idleL,
            AnimationClip walkR, AnimationClip walkL,
            AnimationClip atkR, AnimationClip atkL,
            AnimationClip hurtR, AnimationClip hurtL,
            AnimationClip deathR, AnimationClip deathL,
            bool defaultFacingRight)
        {
            AnimatorController controller = GetOrResetController(controllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Facing", AnimatorControllerParameterType.Int);
            controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState sIdleR = AddState(sm, "Idle_Right", idleR, new Vector3(260, 40, 0));
            AnimatorState sIdleL = AddState(sm, "Idle_Left", idleL, new Vector3(260, 220, 0));
            AnimatorState sWalkR = AddState(sm, "Walk_Right", walkR, new Vector3(520, 40, 0));
            AnimatorState sWalkL = AddState(sm, "Walk_Left", walkL, new Vector3(520, 220, 0));
            AnimatorState sAtkR = AddState(sm, "Attack_Right", atkR, new Vector3(780, 40, 0));
            AnimatorState sAtkL = AddState(sm, "Attack_Left", atkL, new Vector3(780, 220, 0));
            AnimatorState sHurtR = AddState(sm, "Hurt_Right", hurtR, new Vector3(780, -80, 0));
            AnimatorState sHurtL = AddState(sm, "Hurt_Left", hurtL, new Vector3(780, 340, 0));
            AnimatorState sDeathR = AddState(sm, "Death_Right", deathR, new Vector3(1040, 40, 0));
            AnimatorState sDeathL = AddState(sm, "Death_Left", deathL, new Vector3(1040, 220, 0));

            sm.defaultState = defaultFacingRight ? sIdleR : sIdleL;

            AddConditionTransition(sIdleR, sWalkR, false, 0.02f, ("Speed", AnimatorConditionMode.Greater, 0.12f));
            AddConditionTransition(sWalkR, sIdleR, false, 0.03f, ("Speed", AnimatorConditionMode.Less, 0.12f));
            AddConditionTransition(sIdleL, sWalkL, false, 0.02f, ("Speed", AnimatorConditionMode.Greater, 0.12f));
            AddConditionTransition(sWalkL, sIdleL, false, 0.03f, ("Speed", AnimatorConditionMode.Less, 0.12f));

            AddConditionTransition(sIdleR, sIdleL, false, 0.01f, ("Facing", AnimatorConditionMode.Less, 0f));
            AddConditionTransition(sIdleL, sIdleR, false, 0.01f, ("Facing", AnimatorConditionMode.Greater, 0f));
            AddConditionTransition(sWalkR, sWalkL, false, 0.01f, ("Facing", AnimatorConditionMode.Less, 0f));
            AddConditionTransition(sWalkL, sWalkR, false, 0.01f, ("Facing", AnimatorConditionMode.Greater, 0f));

            AddAnyTransition(sm, sAtkR,
                ("Attack", AnimatorConditionMode.If, 0f),
                ("Facing", AnimatorConditionMode.Greater, 0f),
                ("IsDead", AnimatorConditionMode.IfNot, 0f));
            AddAnyTransition(sm, sAtkL,
                ("Attack", AnimatorConditionMode.If, 0f),
                ("Facing", AnimatorConditionMode.Less, 0f),
                ("IsDead", AnimatorConditionMode.IfNot, 0f));
            AddExitTransition(sAtkR, sIdleR);
            AddExitTransition(sAtkL, sIdleL);

            AddAnyTransition(sm, sHurtR,
                ("Hurt", AnimatorConditionMode.If, 0f),
                ("Facing", AnimatorConditionMode.Greater, 0f),
                ("IsDead", AnimatorConditionMode.IfNot, 0f));
            AddAnyTransition(sm, sHurtL,
                ("Hurt", AnimatorConditionMode.If, 0f),
                ("Facing", AnimatorConditionMode.Less, 0f),
                ("IsDead", AnimatorConditionMode.IfNot, 0f));
            AddExitTransition(sHurtR, sIdleR);
            AddExitTransition(sHurtL, sIdleL);

            AddAnyTransition(sm, sDeathR,
                ("IsDead", AnimatorConditionMode.If, 0f),
                ("Facing", AnimatorConditionMode.Greater, 0f));
            AddAnyTransition(sm, sDeathL,
                ("IsDead", AnimatorConditionMode.If, 0f),
                ("Facing", AnimatorConditionMode.Less, 0f));

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void RebindSceneAnimators(AnimatorController humanoidController, AnimatorController spiderController)
        {
            foreach (SpiderHumanoidController hum in Object.FindObjectsByType<SpiderHumanoidController>(FindObjectsSortMode.None))
            {
                Animator anim = hum.GetComponentInChildren<Animator>();
                if (anim != null && humanoidController != null)
                {
                    anim.runtimeAnimatorController = humanoidController;
                    EditorUtility.SetDirty(anim);
                }
            }

            foreach (SpiderController spi in Object.FindObjectsByType<SpiderController>(FindObjectsSortMode.None))
            {
                Animator anim = spi.GetComponentInChildren<Animator>();
                if (anim != null && spiderController != null)
                {
                    anim.runtimeAnimatorController = spiderController;
                    EditorUtility.SetDirty(anim);
                }
            }
        }

        private static Sprite[] LoadSequence(string prefix, int count)
        {
            Sprite[] arr = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                string path = $"{prefix}{(i + 1):D2}.png";
                arr[i] = LoadCharacterSprite(path, 256f);
            }

            return arr;
        }

        private static AnimationClip CreateLoopSequenceClip(string path, Sprite[] frames, float stepSeconds)
        {
            AnimationClip clip = CreateOrReplaceClip(path, true);
            (float, Sprite)[] keys = new (float, Sprite)[frames.Length + 1];
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = (i * stepSeconds, frames[i]);
            }

            keys[frames.Length] = (frames.Length * stepSeconds, frames[0]);
            SetSpriteKeyframes(clip, "Body", keys);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimationClip CreateTimedClip(string path, bool loop, params (float time, Sprite sprite)[] frames)
        {
            AnimationClip clip = CreateOrReplaceClip(path, loop);
            SetSpriteKeyframes(clip, "Body", frames);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimatorController GetOrResetController(string path)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                return AnimatorController.CreateAnimatorControllerAtPath(path);
            }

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
            t.duration = 0.01f;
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
            t.exitTime = 0.96f;
            t.duration = 0.02f;
        }

        public static void EnsureFolder(string assetFolderPath)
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
