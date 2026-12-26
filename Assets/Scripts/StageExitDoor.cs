using UnityEngine;
using UnityEngine.SceneManagement;

namespace ForestShip
{
    /// <summary>
    /// Placed on the slightly tilted exit door on the right wall.
    /// Triggers loading the next stage when a GameObject tagged "Player" enters the trigger zone.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class StageExitDoor : MonoBehaviour
    {
        [Tooltip("Name of the next stage scene to load (must be added to Build Settings).")]
        [SerializeField] private string nextSceneName = "";

        [Tooltip("If true, loads the next scene automatically when the Player enters the trigger.")]
        [SerializeField] private bool autoLoadOnEnter = true;

        private void Reset()
        {
            var col = GetComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.4f, 3.6f);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!autoLoadOnEnter || string.IsNullOrEmpty(nextSceneName))
                return;

            if (other.CompareTag("Player"))
            {
                LoadNextStage();
            }
        }

        public void LoadNextStage()
        {
            if (string.IsNullOrEmpty(nextSceneName))
            {
                Debug.LogWarning($"[StageExitDoor] Next scene name is empty on {name}.");
                return;
            }
            SceneManager.LoadScene(nextSceneName);
        }

        private void OnDrawGizmosSelected()
        {
            var col = GetComponent<BoxCollider2D>();
            if (col == null) return;
            Gizmos.color = new Color(0.42f, 0.95f, 0.65f, 0.45f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(col.offset, col.size);
            Gizmos.color = new Color(0.56f, 1.0f, 0.75f, 0.9f);
            Gizmos.DrawWireCube(col.offset, col.size);
        }
    }
}
