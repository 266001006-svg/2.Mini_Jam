using System;
using UnityEngine;

namespace MiniJam.Parkour
{
    [Serializable]
    public class SpriteAnimClip
    {
        public string name;
        public Sprite[] frames;
        public float[] frameDurationsSec;
        public bool loop = true;
        public float fallbackFps = 10f;

        public float GetDuration(int index)
        {
            if (frameDurationsSec != null && index >= 0 && index < frameDurationsSec.Length && frameDurationsSec[index] > 0f)
            {
                return frameDurationsSec[index];
            }
            return fallbackFps > 0f ? 1f / fallbackFps : 0.1f;
        }
    }

    public class PlayerSpriteAnimator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private PlayerParkourController controller;
        [SerializeField] private PlayerPipeAttack pipeAttack;
        [SerializeField] private PlayerHealth playerHealth;

        [Header("Animation Clips")]
        [SerializeField] private SpriteAnimClip idleClip = new SpriteAnimClip { name = "Idle", loop = true, fallbackFps = 6f };
        [SerializeField] private SpriteAnimClip runClip = new SpriteAnimClip { name = "Run", loop = true, fallbackFps = 13.33f };
        [SerializeField] private SpriteAnimClip crouchClip = new SpriteAnimClip { name = "Crouch", loop = true, fallbackFps = 6f };
        [SerializeField] private SpriteAnimClip jumpClip = new SpriteAnimClip { name = "Jump", loop = false, fallbackFps = 10.7f };
        [SerializeField] private SpriteAnimClip fallClip = new SpriteAnimClip { name = "Fall", loop = true, fallbackFps = 8.33f };
        [SerializeField] private SpriteAnimClip pipeAttackClip = new SpriteAnimClip { name = "PipeAttack", loop = false, fallbackFps = 12.77f };
        [SerializeField] private SpriteAnimClip pistolAttackClip = new SpriteAnimClip { name = "PistolAttack", loop = false, fallbackFps = 12.9f };
        [SerializeField] private SpriteAnimClip hitClip = new SpriteAnimClip { name = "Hit", loop = false, fallbackFps = 8.33f };
        [SerializeField] private SpriteAnimClip deathClip = new SpriteAnimClip { name = "Death", loop = false, fallbackFps = 7.5f };

        [Header("Thresholds")]
        [SerializeField] private float runSpeedThreshold = 0.25f;
        [SerializeField] private float hitAnimDuration = 0.24f;

        private SpriteAnimClip currentClip;
        private int currentFrame;
        private float frameTimer;
        private float hitAnimTimer;
        private bool playingAttack;

        public bool HasCrouchClip => HasFrames(crouchClip);

        private void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerParkourController>();
            if (pipeAttack == null) pipeAttack = GetComponent<PlayerPipeAttack>();
            if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
            if (targetRenderer == null) targetRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        private void OnEnable()
        {
            if (pipeAttack != null)
            {
                pipeAttack.OnAttackStarted += HandlePipeAttackStarted;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDamaged += HandleDamaged;
                playerHealth.OnDied += HandleDied;
                playerHealth.OnRespawned += HandleRespawned;
            }
        }

        private void OnDisable()
        {
            if (pipeAttack != null)
            {
                pipeAttack.OnAttackStarted -= HandlePipeAttackStarted;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDamaged -= HandleDamaged;
                playerHealth.OnDied -= HandleDied;
                playerHealth.OnRespawned -= HandleRespawned;
            }
        }

        private void Start()
        {
            PlayClip(idleClip, restart: true);
        }

        private void HandlePipeAttackStarted()
        {
            playingAttack = true;
            PlayClip(pipeAttackClip, restart: true);
        }

        private void HandleDamaged(int amount)
        {
            if (playerHealth != null && playerHealth.IsDead) return;
            hitAnimTimer = hitAnimDuration;
            playingAttack = false;
            PlayClip(hitClip, restart: true);
        }

        private void HandleDied()
        {
            playingAttack = false;
            hitAnimTimer = 0f;
            PlayClip(deathClip, restart: true);
        }

        private void HandleRespawned()
        {
            playingAttack = false;
            hitAnimTimer = 0f;
            PlayClip(idleClip, restart: true);
        }

        public void PlayPistolAttack()
        {
            playingAttack = true;
            PlayClip(pistolAttackClip, restart: true);
        }

        private void Update()
        {
            if (hitAnimTimer > 0f)
            {
                hitAnimTimer -= Time.deltaTime;
            }

            SelectStateClip();
            AdvanceFrame();
        }

        private void SelectStateClip()
        {
            if (playerHealth != null && playerHealth.IsDead)
            {
                PlayClip(deathClip, restart: false);
                return;
            }

            if (hitAnimTimer > 0f && HasFrames(hitClip))
            {
                PlayClip(hitClip, restart: false);
                return;
            }

            if (playingAttack)
            {
                bool attackStillRunning = (pipeAttack != null && pipeAttack.IsAttacking) ||
                                          (currentClip != null && currentClip.frames != null && currentFrame < currentClip.frames.Length - 1);
                if (attackStillRunning)
                {
                    return;
                }
                playingAttack = false;
            }

            if (controller == null)
            {
                PlayClip(idleClip, restart: false);
                return;
            }

            if (!controller.IsGrounded)
            {
                if (controller.Velocity.y > 0.2f && HasFrames(jumpClip))
                {
                    PlayClip(jumpClip, restart: false);
                }
                else if (HasFrames(fallClip))
                {
                    PlayClip(fallClip, restart: false);
                }
                return;
            }

            if ((controller.IsCrouching || controller.IsSliding) && HasFrames(crouchClip))
            {
                PlayClip(crouchClip, restart: false);
                return;
            }

            if ((Mathf.Abs(controller.Velocity.x) > runSpeedThreshold || Mathf.Abs(controller.MoveInputX) > 0.1f) && HasFrames(runClip))
            {
                PlayClip(runClip, restart: false);
            }
            else
            {
                PlayClip(idleClip, restart: false);
            }
        }

        private void PlayClip(SpriteAnimClip clip, bool restart)
        {
            if (!HasFrames(clip)) return;
            if (!restart && currentClip == clip) return;

            currentClip = clip;
            currentFrame = 0;
            frameTimer = 0f;
            ApplyCurrentSprite();
        }

        private void AdvanceFrame()
        {
            if (!HasFrames(currentClip)) return;

            frameTimer += Time.deltaTime;
            float dur = currentClip.GetDuration(currentFrame);

            while (frameTimer >= dur)
            {
                frameTimer -= dur;
                if (currentFrame + 1 < currentClip.frames.Length)
                {
                    currentFrame++;
                }
                else if (currentClip.loop)
                {
                    currentFrame = 0;
                }
                else
                {
                    currentFrame = currentClip.frames.Length - 1;
                    frameTimer = 0f;
                    break;
                }

                ApplyCurrentSprite();
                dur = currentClip.GetDuration(currentFrame);
            }
        }

        private void ApplyCurrentSprite()
        {
            if (targetRenderer != null && HasFrames(currentClip))
            {
                targetRenderer.sprite = currentClip.frames[currentFrame];
            }
        }

        private static bool HasFrames(SpriteAnimClip clip)
        {
            return clip != null && clip.frames != null && clip.frames.Length > 0;
        }
    }
}
