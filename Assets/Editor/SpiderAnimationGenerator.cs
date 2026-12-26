#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ForestShip.Editor
{
    /// <summary>
    /// Automatically generates AnimationClips (.anim) and AnimatorControllers (.controller)
    /// for Spider and SpiderHumanoid from their sprite frames inside Assets/Art/Enemies/.
    /// Run via: Tools -> Generate Spider Animations
    /// </summary>
    public static class SpiderAnimationGenerator
    {
        private static readonly Regex FrameRegex = new Regex(@"^(.+)_(\d+)$", RegexOptions.Compiled);

        [MenuItem("Tools/Generate Spider Animations")]
        public static void GenerateAll()
        {
            GenerateForEnemy("Spider", "Assets/Art/Enemies/Spider");
            GenerateForEnemy("SpiderHumanoid", "Assets/Art/Enemies/SpiderHumanoid");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SpiderAnimationGenerator] Finished generating animations and controllers for Spider and SpiderHumanoid!");
        }

        private static void GenerateForEnemy(string enemyName, string enemyFolder)
        {
            string spritesFolder = enemyFolder + "/Sprites";
            if (!AssetDatabase.IsValidFolder(spritesFolder))
            {
                Debug.LogWarning("[SpiderAnimationGenerator] Folder not found: " + spritesFolder);
                return;
            }

            string animFolder = enemyFolder + "/Animations";
            if (!AssetDatabase.IsValidFolder(animFolder))
            {
                AssetDatabase.CreateFolder(enemyFolder, "Animations");
            }

            string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { spritesFolder });
            var groups = new Dictionary<string, List<(int index, Sprite sprite)>>();

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string fileName = Path.GetFileNameWithoutExtension(path);

                // Skip standalone projectile sprites (e.g. Web_01_Ball)
                if (!fileName.StartsWith(enemyName + "_")) continue;

                var match = FrameRegex.Match(fileName);
                if (!match.Success) continue;

                string clipName = match.Groups[1].Value;
                if (!int.TryParse(match.Groups[2].Value, out int frameIndex)) continue;

                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) continue;

                if (!groups.ContainsKey(clipName))
                    groups[clipName] = new List<(int, Sprite)>();

                groups[clipName].Add((frameIndex, sprite));
            }

            if (groups.Count == 0)
            {
                Debug.LogWarning("[SpiderAnimationGenerator] No matching sprite frames found for " + enemyName);
                return;
            }

            string controllerPath = $"{animFolder}/{enemyName}.controller";
            if (File.Exists(controllerPath))
            {
                AssetDatabase.DeleteAsset(controllerPath);
            }
            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var rootSm = controller.layers[0].stateMachine;

            AnimatorState defaultState = null;

            foreach (var kvp in groups.OrderBy(k => k.Key))
            {
                string clipName = kvp.Key;
                var frames = kvp.Value.OrderBy(f => f.index).Select(f => f.sprite).ToList();

                bool shouldLoop = clipName.Contains("_Idle_") || clipName.Contains("_Walk_");
                float fps = clipName.Contains("_Idle_") ? 5f
                          : clipName.Contains("_Walk_") ? 8f
                          : clipName.Contains("_Attack_") ? 10f
                          : clipName.Contains("_Death_") ? 7f
                          : 6f;

                var clip = new AnimationClip { frameRate = fps };
                var binding = new EditorCurveBinding
                {
                    type = typeof(SpriteRenderer),
                    path = "",
                    propertyName = "m_Sprite"
                };

                var keyframes = new ObjectReferenceKeyframe[frames.Count];
                for (int i = 0; i < frames.Count; i++)
                {
                    keyframes[i] = new ObjectReferenceKeyframe
                    {
                        time = i / fps,
                        value = frames[i]
                    };
                }
                AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);

                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = shouldLoop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);

                string clipPath = $"{animFolder}/{clipName}.anim";
                if (File.Exists(clipPath))
                {
                    AssetDatabase.DeleteAsset(clipPath);
                }
                AssetDatabase.CreateAsset(clip, clipPath);

                var state = rootSm.AddState(clipName);
                state.motion = clip;

                if (clipName == $"{enemyName}_Idle_Right" || (defaultState == null && clipName.Contains("_Idle_")))
                {
                    defaultState = state;
                }
            }

            if (defaultState != null)
            {
                rootSm.defaultState = defaultState;
            }

            EditorUtility.SetDirty(controller);
            Debug.Log($"[SpiderAnimationGenerator] Created {groups.Count} clips and {controllerPath}");
        }
    }
}
#endif
