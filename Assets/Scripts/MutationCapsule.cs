using UnityEngine;

namespace MiniJam.World
{
    public enum MutationCapsuleState
    {
        Ready,
        Open,
        Active
    }

    [RequireComponent(typeof(SpriteRenderer))]
    public class MutationCapsule : MonoBehaviour
    {
        [Header("Mutation Capsule Sprites")]
        [SerializeField] private Sprite readySprite;
        [SerializeField] private Sprite openSprite;
        [SerializeField] private Sprite activeSprite;

        [Header("State")]
        [SerializeField] private MutationCapsuleState currentState = MutationCapsuleState.Ready;

        private SpriteRenderer _spriteRenderer;

        public MutationCapsuleState CurrentState => currentState;

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
            ApplyStateVisual();
        }

        private void OnValidate()
        {
            if (_spriteRenderer == null)
                _spriteRenderer = GetComponent<SpriteRenderer>();
            ApplyStateVisual();
        }

        public void SetSprites(Sprite ready, Sprite open, Sprite active)
        {
            readySprite = ready;
            openSprite = open;
            activeSprite = active;
            ApplyStateVisual();
        }

        public void SetState(MutationCapsuleState newState)
        {
            currentState = newState;
            ApplyStateVisual();
        }

        public void SetReady() => SetState(MutationCapsuleState.Ready);
        public void OpenCapsule() => SetState(MutationCapsuleState.Open);
        public void ActivateMutation() => SetState(MutationCapsuleState.Active);

        private void ApplyStateVisual()
        {
            if (_spriteRenderer == null)
                return;

            Sprite target = currentState switch
            {
                MutationCapsuleState.Ready => readySprite,
                MutationCapsuleState.Open => openSprite,
                MutationCapsuleState.Active => activeSprite,
                _ => readySprite
            };

            if (target != null)
                _spriteRenderer.sprite = target;
        }
    }
}
