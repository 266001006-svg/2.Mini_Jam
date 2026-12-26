using UnityEngine;
using UnityEngine.Events;

namespace MiniJam.World
{
    public enum BossDoorState
    {
        Locked,
        Unlocked,
        Open
    }

    [RequireComponent(typeof(SpriteRenderer))]
    public class BossDoor : MonoBehaviour, IInteractable
    {
        [Header("Boss Room Door Sprites")]
        [SerializeField] private Sprite lockedSprite;
        [SerializeField] private Sprite unlockedSprite;
        [SerializeField] private Sprite openSprite;

        [Header("State & Interaction")]
        [SerializeField] private BossDoorState currentState = BossDoorState.Locked;
        [SerializeField] private string lockedPrompt = "Kapı Kilitli";
        [SerializeField] private string unlockedPrompt = "Boss Odasına Gir";
        [SerializeField] private UnityEvent onInteract;

        private SpriteRenderer _spriteRenderer;

        public BossDoorState CurrentState => currentState;
        public string InteractionPrompt => currentState == BossDoorState.Locked ? lockedPrompt : unlockedPrompt;
        public bool CanInteract => currentState != BossDoorState.Locked;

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

        public void SetSprites(Sprite locked, Sprite unlocked, Sprite open)
        {
            lockedSprite = locked;
            unlockedSprite = unlocked;
            openSprite = open;
            ApplyStateVisual();
        }

        public void SetState(BossDoorState newState)
        {
            currentState = newState;
            ApplyStateVisual();
        }

        public void Unlock() => SetState(BossDoorState.Unlocked);
        public void Open() => SetState(BossDoorState.Open);
        public void Lock() => SetState(BossDoorState.Locked);

        public void Interact()
        {
            if (currentState == BossDoorState.Unlocked)
            {
                Open();
            }
            onInteract?.Invoke();
        }

        private void ApplyStateVisual()
        {
            if (_spriteRenderer == null)
                return;

            Sprite target = currentState switch
            {
                BossDoorState.Locked => lockedSprite,
                BossDoorState.Unlocked => unlockedSprite,
                BossDoorState.Open => openSprite,
                _ => lockedSprite
            };

            if (target != null)
                _spriteRenderer.sprite = target;
        }
    }
}
