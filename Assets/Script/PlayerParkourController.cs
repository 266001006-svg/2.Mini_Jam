using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MiniJam.Parkour
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CapsuleCollider2D))]
    public class PlayerParkourController : MonoBehaviour
    {
        [Header("Input (New Input System)")]
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private string actionMapName = "Player";

        [Header("Layers & Collision")]
        [SerializeField] private LayerMask groundLayer = ~0;
        [SerializeField] private float groundCheckDistance = 0.08f;
        [SerializeField] private float groundCheckWidthFactor = 0.82f;

        [Header("Horizontal Movement")]
        [SerializeField] private float moveSpeed = 8.5f;
        [SerializeField] private float groundAcceleration = 65f;
        [SerializeField] private float groundDeceleration = 75f;
        [SerializeField] private float airAcceleration = 45f;
        [SerializeField] private float airDeceleration = 28f;

        [Header("Jump & Double Jump")]
        [SerializeField] private float jumpForce = 14.5f;
        [SerializeField] private float doubleJumpForce = 13.0f;
        [SerializeField] private int maxAirJumps = 1;
        [SerializeField] private float coyoteTime = 0.12f;
        [SerializeField] private float jumpBufferTime = 0.12f;
        [SerializeField] [Range(0.1f, 1f)] private float jumpCutMultiplier = 0.5f;

        [Header("Gravity")]
        [SerializeField] private float baseGravityScale = 3.2f;
        [SerializeField] private float fallGravityMultiplier = 1.65f;
        [SerializeField] private float maxFallSpeed = 22f;

        [Header("Dash")]
        [SerializeField] private float dashSpeed = 21f;
        [SerializeField] private float dashDuration = 0.16f;
        [SerializeField] private float dashCooldown = 0.55f;
        [SerializeField] private bool allowAirDash = true;

        [Header("Visual Feedback")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private SpriteRenderer visualRenderer;
        [SerializeField] private Color dashTintColor = new Color(0.55f, 0.95f, 1f, 1f);

        private Rigidbody2D rb;
        private CapsuleCollider2D capsule;
        private PlayerHealth health;

        private InputAction moveAction;
        private InputAction jumpAction;
        private InputAction dashAction;

        private Vector3 standingVisualScale = Vector3.one;
        private Color baseVisualColor = Color.white;

        private Vector2 moveInput;
        private bool jumpCutApplied;

        private bool isGrounded;
        private bool wasGrounded;
        private float coyoteTimer;
        private float jumpBufferTimer;
        private int airJumpsRemaining;

        private bool isDashing;
        private float dashTimer;
        private float dashCooldownTimer;
        private bool airDashAvailable;
        private int dashDirection = 1;

        private float knockbackTimer;

        public bool IsGrounded => isGrounded;
        public bool IsDashing => isDashing;
        public int FacingDirection { get; private set; } = 1;
        public float MoveInputX => moveInput.x;
        public float DashCooldownNormalized => dashCooldown <= 0f ? 0f : Mathf.Clamp01(dashCooldownTimer / dashCooldown);
        public Vector2 Velocity => rb != null ? rb.linearVelocity : Vector2.zero;

        public event Action OnJumped;
        public event Action OnDoubleJumped;
        public event Action OnDashed;
        public event Action OnLanded;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            capsule = GetComponent<CapsuleCollider2D>();
            health = GetComponent<PlayerHealth>();

            rb.freezeRotation = true;
            rb.gravityScale = baseGravityScale;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            if (visualRoot == null)
            {
                Transform childVisual = transform.Find("Visual");
                visualRoot = childVisual != null ? childVisual : transform;
            }

            if (visualRoot != transform)
            {
                standingVisualScale = new Vector3(
                    Mathf.Abs(visualRoot.localScale.x),
                    visualRoot.localScale.y,
                    visualRoot.localScale.z
                );
            }

            if (visualRenderer == null)
            {
                visualRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (visualRenderer != null)
            {
                baseVisualColor = visualRenderer.color;
            }

            airJumpsRemaining = maxAirJumps;
            airDashAvailable = true;
        }

        private void OnEnable()
        {
            BindInputActions();
        }

        private void OnDisable()
        {
            UnbindInputActions();
        }

        private void BindInputActions()
        {
            InputActionAsset asset = inputActions != null ? inputActions : InputSystem.actions;
            if (asset == null)
            {
                return;
            }

            InputActionMap map = asset.FindActionMap(actionMapName, throwIfNotFound: false);
            if (map == null)
            {
                return;
            }

            moveAction = map.FindAction("Move", throwIfNotFound: false);
            jumpAction = map.FindAction("Jump", throwIfNotFound: false);
            dashAction = map.FindAction("Dash", throwIfNotFound: false);

            map.Enable();

            if (jumpAction != null)
            {
                jumpAction.performed += HandleJumpPerformed;
                jumpAction.canceled += HandleJumpCanceled;
            }

            if (dashAction != null)
            {
                dashAction.performed += HandleDashPerformed;
            }
        }

        private void UnbindInputActions()
        {
            if (jumpAction != null)
            {
                jumpAction.performed -= HandleJumpPerformed;
                jumpAction.canceled -= HandleJumpCanceled;
            }

            if (dashAction != null)
            {
                dashAction.performed -= HandleDashPerformed;
            }
        }

        private void HandleJumpPerformed(InputAction.CallbackContext ctx)
        {
            jumpBufferTimer = jumpBufferTime;
        }

        private void HandleJumpCanceled(InputAction.CallbackContext ctx)
        {
            ApplyJumpCut();
        }

        private void ApplyJumpCut()
        {
            if (!jumpCutApplied && rb != null && rb.linearVelocity.y > 0f && !isDashing)
            {
                jumpCutApplied = true;
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpCutMultiplier);
            }
        }

        private void HandleDashPerformed(InputAction.CallbackContext ctx)
        {
            TryStartDash();
        }

        public void ApplyKnockback(Vector2 impulse, float controlLockTime = 0.16f)
        {
            if (isDashing)
            {
                EndDash();
            }

            knockbackTimer = Mathf.Max(knockbackTimer, controlLockTime);
            rb.linearVelocity = impulse;
        }

        public void ResetState()
        {
            isDashing = false;
            dashTimer = 0f;
            dashCooldownTimer = 0f;
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            knockbackTimer = 0f;
            jumpCutApplied = false;
            airJumpsRemaining = maxAirJumps;
            airDashAvailable = true;
            rb.gravityScale = baseGravityScale;
        }

        private Vector2 ReadMoveInput()
        {
            Vector2 input = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;

            Keyboard kbd = Keyboard.current;
            if (kbd != null)
            {
                float kx = 0f;
                if (kbd.aKey.isPressed || kbd.leftArrowKey.isPressed) kx -= 1f;
                if (kbd.dKey.isPressed || kbd.rightArrowKey.isPressed) kx += 1f;

                if (Mathf.Abs(kx) > Mathf.Abs(input.x)) input.x = kx;
            }

            return input;
        }

        private void PollDirectKeyboardActions()
        {
            Keyboard kbd = Keyboard.current;
            if (kbd == null) return;

            if (kbd.spaceKey.wasPressedThisFrame || kbd.wKey.wasPressedThisFrame || kbd.upArrowKey.wasPressedThisFrame)
            {
                jumpBufferTimer = jumpBufferTime;
            }

            bool jumpReleased = kbd.spaceKey.wasReleasedThisFrame || kbd.wKey.wasReleasedThisFrame || kbd.upArrowKey.wasReleasedThisFrame;
            bool anyJumpStillHeld = kbd.spaceKey.isPressed || kbd.wKey.isPressed || kbd.upArrowKey.isPressed;
            if (jumpReleased && !anyJumpStillHeld)
            {
                ApplyJumpCut();
            }

            if (kbd.leftShiftKey.wasPressedThisFrame)
            {
                TryStartDash();
            }
        }

        private void Update()
        {
            if (health != null && health.IsDead)
            {
                moveInput = Vector2.zero;
                return;
            }

            moveInput = ReadMoveInput();
            PollDirectKeyboardActions();

            if (Mathf.Abs(moveInput.x) > 0.1f && !isDashing)
            {
                FacingDirection = moveInput.x > 0f ? 1 : -1;
            }

            if (coyoteTimer > 0f) coyoteTimer -= Time.deltaTime;
            if (jumpBufferTimer > 0f) jumpBufferTimer -= Time.deltaTime;
            if (dashCooldownTimer > 0f) dashCooldownTimer -= Time.deltaTime;
            if (knockbackTimer > 0f) knockbackTimer -= Time.deltaTime;

            UpdateVisuals();
        }

        private void FixedUpdate()
        {
            if (health != null && health.IsDead)
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                return;
            }

            CheckGrounded();

            if (isDashing)
            {
                TickDash();
                return;
            }

            ProcessJumpBuffer();
            ApplyHorizontalMovement();
            ApplyGravityTuning();
        }

        private void CheckGrounded()
        {
            wasGrounded = isGrounded;

            Bounds b = capsule.bounds;
            Vector2 boxCenter = new Vector2(b.center.x, b.min.y - groundCheckDistance * 0.5f);
            Vector2 boxSize = new Vector2(b.size.x * groundCheckWidthFactor, groundCheckDistance);

            Collider2D hit = Physics2D.OverlapBox(boxCenter, boxSize, 0f, groundLayer);
            isGrounded = hit != null && hit != capsule;

            if (isGrounded)
            {
                coyoteTimer = coyoteTime;
                airJumpsRemaining = maxAirJumps;
                airDashAvailable = true;

                if (!wasGrounded)
                {
                    OnLanded?.Invoke();
                }
            }
        }

        private void TryStartDash()
        {
            if (health != null && health.IsDead) return;
            if (isDashing || dashCooldownTimer > 0f) return;
            if (!isGrounded && (!allowAirDash || !airDashAvailable)) return;

            isDashing = true;
            dashTimer = dashDuration;
            dashCooldownTimer = dashCooldown;

            if (!isGrounded)
            {
                airDashAvailable = false;
            }

            if (Mathf.Abs(moveInput.x) > 0.1f)
            {
                dashDirection = moveInput.x > 0f ? 1 : -1;
                FacingDirection = dashDirection;
            }
            else
            {
                dashDirection = FacingDirection;
            }

            rb.gravityScale = 0f;
            rb.linearVelocity = new Vector2(dashDirection * dashSpeed, 0f);
            OnDashed?.Invoke();
        }

        private void TickDash()
        {
            dashTimer -= Time.fixedDeltaTime;
            rb.linearVelocity = new Vector2(dashDirection * dashSpeed, 0f);

            if (dashTimer <= 0f)
            {
                EndDash();
            }
        }

        private void EndDash()
        {
            isDashing = false;
            rb.gravityScale = baseGravityScale;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.55f, rb.linearVelocity.y);
        }

        private void ProcessJumpBuffer()
        {
            if (jumpBufferTimer <= 0f) return;

            if (coyoteTimer > 0f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
                jumpCutApplied = false;
                coyoteTimer = 0f;
                jumpBufferTimer = 0f;
                OnJumped?.Invoke();
            }
            else if (airJumpsRemaining > 0)
            {
                airJumpsRemaining--;
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, doubleJumpForce);
                jumpCutApplied = false;
                jumpBufferTimer = 0f;
                OnDoubleJumped?.Invoke();
            }
        }

        private void ApplyHorizontalMovement()
        {
            if (knockbackTimer > 0f)
            {
                return;
            }

            float targetSpeed = moveInput.x * moveSpeed;

            float accelRate;
            if (isGrounded)
            {
                accelRate = Mathf.Abs(targetSpeed) > 0.01f ? groundAcceleration : groundDeceleration;
            }
            else
            {
                accelRate = Mathf.Abs(targetSpeed) > 0.01f ? airAcceleration : airDeceleration;
            }

            float newVelX = Mathf.MoveTowards(rb.linearVelocity.x, targetSpeed, accelRate * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector2(newVelX, rb.linearVelocity.y);
        }

        private void ApplyGravityTuning()
        {
            if (rb.linearVelocity.y < -0.01f)
            {
                rb.gravityScale = baseGravityScale * fallGravityMultiplier;
                if (rb.linearVelocity.y < -maxFallSpeed)
                {
                    rb.linearVelocity = new Vector2(rb.linearVelocity.x, -maxFallSpeed);
                }
            }
            else
            {
                rb.gravityScale = baseGravityScale;
            }
        }

        private void UpdateVisuals()
        {
            if (visualRoot != null && visualRoot != transform)
            {
                visualRoot.localScale = new Vector3(
                    standingVisualScale.x * FacingDirection,
                    standingVisualScale.y,
                    standingVisualScale.z
                );
            }

            if (visualRenderer != null && (health == null || !health.IsInvulnerable))
            {
                visualRenderer.color = isDashing ? dashTintColor : baseVisualColor;
            }
        }

        private void OnDrawGizmosSelected()
        {
            CapsuleCollider2D col = capsule != null ? capsule : GetComponent<CapsuleCollider2D>();
            if (col == null) return;

            Bounds b = col.bounds;
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(
                new Vector3(b.center.x, b.min.y - groundCheckDistance * 0.5f, 0f),
                new Vector3(b.size.x * groundCheckWidthFactor, groundCheckDistance, 0f)
            );
        }
    }
}
