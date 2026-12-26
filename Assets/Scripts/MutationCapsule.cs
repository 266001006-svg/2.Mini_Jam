using UnityEngine;
using UnityEngine.Events;

namespace MiniJam.World
{
    public enum MutationCapsuleState
    {
        Ready,
        Open,
        Active
    }

    [RequireComponent(typeof(SpriteRenderer))]
    public class MutationCapsule : MonoBehaviour, IInteractable
    {
        [Header("Mutation Capsule Sprites")]
        [SerializeField] private Sprite readySprite;
        [SerializeField] private Sprite openSprite;
        [SerializeField] private Sprite activeSprite;

        [Header("State & Interaction")]
        [SerializeField] private MutationCapsuleState currentState = MutationCapsuleState.Ready;
        [SerializeField] private string interactionPrompt = "Mutasyon Kapsülünü Kullan";
        [SerializeField] private UnityEvent onInteract;

        private SpriteRenderer _spriteRenderer;

        public MutationCapsuleState CurrentState => currentState;
        public string InteractionPrompt => interactionPrompt;
        public bool CanInteract => true;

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

        public void Interact()
        {
            if (currentState == MutationCapsuleState.Ready)
                SetState(MutationCapsuleState.Open);
            else if (currentState == MutationCapsuleState.Open)
                SetState(MutationCapsuleState.Active);

            onInteract?.Invoke();
        }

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
