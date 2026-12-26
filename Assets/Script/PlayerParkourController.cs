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
        [SerializeField] private bool allowDownKeyCrouch = true;

        [Header("Layers & Collision")]
        [SerializeField] private LayerMask groundLayer = ~0;
        [SerializeField] private float groundCheckDistance = 0.08f;
        [SerializeField] private float groundCheckWidthFactor = 0.82f;
        [SerializeField] private float ceilingCheckPadding = 0.04f;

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

        [Header("Crouch & Slide")]
        [SerializeField] private float crouchMoveSpeed = 4.2f;
        [SerializeField] private float slideSpeed = 13.5f;
        [SerializeField] private float slideDuration = 0.42f;
        [SerializeField] private float slideMinEntrySpeed = 4.5f;
        [SerializeField] private float slideCooldown = 0.25f;
        [SerializeField] private float crouchHeightRatio = 0.5f;

        [Header("Visual Feedback")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private SpriteRenderer visualRenderer;
        [SerializeField] private Transform handPivot;
        [SerializeField] private bool visualPivotAtFeet = true;
        [SerializeField] private Sprite spriteFacingRight;
        [SerializeField] private Sprite spriteFacingLeft;
        [SerializeField] private Sprite spriteIdle;
        [SerializeField] private bool showIdleSpriteWhenStill = true;
        [SerializeField] private Color dashTintColor = new Color(0.55f, 0.95f, 1f, 1f);
        [SerializeField] private float visualLerpSpeed = 18f;

        private Rigidbody2D rb;
        private CapsuleCollider2D capsule;
        private PlayerHealth health;
        private PlayerPipeAttack pipeAttack;
        private PlayerSpriteAnimator spriteAnimator;

        private InputAction moveAction;
        private InputAction jumpAction;
        private InputAction dashAction;
        private InputAction crouchAction;

        private Vector2 standingColliderSize;
        private Vector2 standingColliderOffset;
        private Vector2 crouchColliderSize;
        private Vector2 crouchColliderOffset;
        private Vector3 standingVisualScale = Vector3.one;
        private Vector3 standingVisualLocalPos = Vector3.zero;
        private Vector3 baseHandLocalPos = new Vector3(0.42f, -0.05f, -0.02f);
        private Vector3 baseHandLocalScale = Vector3.one;
        private Color baseVisualColor = Color.white;

        private Vector2 moveInput;
        private bool crouchButtonHeld;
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

        private bool isCrouching;
        private bool isSliding;
        private float slideTimer;
        private float slideCooldownTimer;
        private int slideDirection = 1;

        private float knockbackTimer;

        public bool IsGrounded => isGrounded;
        public bool IsDashing => isDashing;
        public bool IsCrouching => isCrouching;
        public bool IsSliding => isSliding;
        public int FacingDirection { get; private set; } = 1;
        public float MoveInputX => moveInput.x;
        public float DashCooldownNormalized => dashCooldown <= 0f ? 0f : Mathf.Clamp01(dashCooldownTimer / dashCooldown);
        public Vector2 Velocity => rb != null ? rb.linearVelocity : Vector2.zero;

        public event Action OnJumped;
        public event Action OnDoubleJumped;
        public event Action OnDashed;
        public event Action OnSlideStarted;
        public event Action OnLanded;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            capsule = GetComponent<CapsuleCollider2D>();
            health = GetComponent<PlayerHealth>();
            pipeAttack = GetComponent<PlayerPipeAttack>();
            spriteAnimator = GetComponent<PlayerSpriteAnimator>();

            rb.freezeRotation = true;
            rb.gravityScale = baseGravityScale;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            standingColliderSize = capsule.size;
            standingColliderOffset = capsule.offset;

            float crouchHeight = Mathf.Max(standingColliderSize.x, standingColliderSize.y * crouchHeightRatio);
            float heightDiff = standingColliderSize.y - crouchHeight;
            crouchColliderSize = new Vector2(standingColliderSize.x, crouchHeight);
            crouchColliderOffset = new Vector2(standingColliderOffset.x, standingColliderOffset.y - heightDiff * 0.5f);

            if (visualRoot == null)
            {
                Transform childVisual = transform.Find("Visual");
                visualRoot = childVisual != null ? childVisual : transform;
            }

            if (visualRoot != transform)
            {
                standingVisualScale = visualRoot.localScale;
                standingVisualLocalPos = visualRoot.localPosition;
            }

            if (handPivot == null && visualRoot != null)
            {
                handPivot = visualRoot.Find("HandPivot");
            }

            if (handPivot != null)
            {
                baseHandLocalPos = handPivot.localPosition;
                baseHandLocalScale = handPivot.localScale;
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
            crouchAction = map.FindAction("Crouch", throwIfNotFound: false);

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

            if (crouchAction != null)
            {
                crouchAction.performed += HandleCrouchPerformed;
                crouchAction.canceled += HandleCrouchCanceled;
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

            if (crouchAction != null)
            {
                crouchAction.performed -= HandleCrouchPerformed;
                crouchAction.canceled -= HandleCrouchCanceled;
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

        private void HandleCrouchPerformed(InputAction.CallbackContext ctx)
        {
            crouchButtonHeld = true;
            TryStartSlide();
        }

        private void HandleCrouchCanceled(InputAction.CallbackContext ctx)
        {
            crouchButtonHeld = false;
        }

        public void ApplyKnockback(Vector2 impulse, float controlLockTime = 0.16f)
        {
            if (isDashing)
            {
                EndDash();
            }

            isSliding = false;
            knockbackTimer = Mathf.Max(knockbackTimer, controlLockTime);
            rb.linearVelocity = impulse;
        }

        public void ResetState()
        {
            isDashing = false;
            isSliding = false;
            isCrouching = false;
            crouchButtonHeld = false;
            dashTimer = 0f;
            dashCooldownTimer = 0f;
            slideTimer = 0f;
            slideCooldownTimer = 0f;
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            knockbackTimer = 0f;
            airJumpsRemaining = maxAirJumps;
            airDashAvailable = true;
            rb.gravityScale = baseGravityScale;
            ApplyColliderState(false);
        }

        private bool IsCrouchInputHeld()
        {
            bool actionHeld = crouchAction != null ? crouchAction.IsPressed() : crouchButtonHeld;
            bool kbdHeld = false;
            Keyboard kbd = Keyboard.current;
            if (kbd != null)
            {
                kbdHeld = kbd.cKey.isPressed || kbd.leftCtrlKey.isPressed ||
                          (allowDownKeyCrouch && (kbd.sKey.isPressed || kbd.downArrowKey.isPressed));
            }
            return actionHeld || kbdHeld || (allowDownKeyCrouch && moveInput.y < -0.5f);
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

                float ky = 0f;
                if (kbd.sKey.isPressed || kbd.downArrowKey.isPressed) ky -= 1f;
                if (kbd.wKey.isPressed || kbd.upArrowKey.isPressed) ky += 1f;

                if (Mathf.Abs(kx) > Mathf.Abs(input.x)) input.x = kx;
                if (Mathf.Abs(ky) > Mathf.Abs(input.y)) input.y = ky;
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

            if (kbd.cKey.wasPressedThisFrame || kbd.leftCtrlKey.wasPressedThisFrame ||
                (allowDownKeyCrouch && (kbd.sKey.wasPressedThisFrame || kbd.downArrowKey.wasPressedThisFrame)))
            {
                TryStartSlide();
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

            if (Mathf.Abs(moveInput.x) > 0.1f && !isDashing && !isSliding)
            {
                FacingDirection = moveInput.x > 0f ? 1 : -1;
            }

            if (coyoteTimer > 0f) coyoteTimer -= Time.deltaTime;
            if (jumpBufferTimer > 0f) jumpBufferTimer -= Time.deltaTime;
            if (dashCooldownTimer > 0f) dashCooldownTimer -= Time.deltaTime;
            if (slideCooldownTimer > 0f) slideCooldownTimer -= Time.deltaTime;
            if (knockbackTimer > 0f) knockbackTimer -= Time.deltaTime;

            bool wantsCrouch = IsCrouchInputHeld();
            if (wantsCrouch && !isCrouching && !isSliding && isGrounded && Mathf.Abs(rb.linearVelocity.x) >= slideMinEntrySpeed)
            {
                TryStartSlide();
            }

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

            UpdateCrouchAndSlide();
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

        private bool HasCeilingOverhead()
        {
            float crouchTopY = transform.position.y + crouchColliderOffset.y + crouchColliderSize.y * 0.5f;
            float standingTopY = transform.position.y + standingColliderOffset.y + standingColliderSize.y * 0.5f;
            float checkHeight = Mathf.Max(0.1f, standingTopY - crouchTopY - ceilingCheckPadding);

            Vector2 center = new Vector2(transform.position.x + standingColliderOffset.x, crouchTopY + checkHeight * 0.5f + ceilingCheckPadding * 0.5f);
            Vector2 size = new Vector2(standingColliderSize.x * 0.82f, checkHeight);

            Collider2D hit = Physics2D.OverlapBox(center, size, 0f, groundLayer);
            return hit != null && hit != capsule;
        }

        private void TryStartDash()
        {
            if (health != null && health.IsDead) return;
            if (isDashing || dashCooldownTimer > 0f) return;
            if (!isGrounded && (!allowAirDash || !airDashAvailable)) return;

            isDashing = true;
            isSliding = false;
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

        private void TryStartSlide()
        {
            if (isDashing || isSliding || !isGrounded || slideCooldownTimer > 0f)
            {
                return;
            }

            if (Mathf.Abs(rb.linearVelocity.x) < slideMinEntrySpeed && Mathf.Abs(moveInput.x) < 0.2f)
            {
                return;
            }

            isSliding = true;
            isCrouching = true;
            slideTimer = slideDuration;
            slideCooldownTimer = slideCooldown;
            slideDirection = Mathf.Abs(moveInput.x) > 0.1f ? (moveInput.x > 0f ? 1 : -1) : FacingDirection;
            FacingDirection = slideDirection;

            ApplyColliderState(true);
            rb.linearVelocity = new Vector2(slideDirection * slideSpeed, rb.linearVelocity.y);
            OnSlideStarted?.Invoke();
        }

        private void UpdateCrouchAndSlide()
        {
            bool wantsCrouch = IsCrouchInputHeld();

            if (isSliding)
            {
                slideTimer -= Time.fixedDeltaTime;
                if (!isGrounded || slideTimer <= 0f || !wantsCrouch)
                {
                    isSliding = false;
                }
            }

            bool shouldBeCrouched = isSliding || (isGrounded && wantsCrouch);
            if (!shouldBeCrouched && isCrouching && HasCeilingOverhead())
            {
                shouldBeCrouched = true;
            }

            if (shouldBeCrouched != isCrouching)
            {
                isCrouching = shouldBeCrouched;
                ApplyColliderState(isCrouching);
            }
        }

        private void ApplyColliderState(bool crouched)
        {
            capsule.size = crouched ? crouchColliderSize : standingColliderSize;
            capsule.offset = crouched ? crouchColliderOffset : standingColliderOffset;
        }

        private void ProcessJumpBuffer()
        {
            if (jumpBufferTimer <= 0f) return;

            if (isCrouching && HasCeilingOverhead())
            {
                return;
            }

            if (coyoteTimer > 0f)
            {
                isSliding = false;
                if (isCrouching)
                {
                    isCrouching = false;
                    ApplyColliderState(false);
                }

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

            if (isSliding)
            {
                float slideTarget = slideDirection * crouchMoveSpeed;
                float nextX = Mathf.MoveTowards(rb.linearVelocity.x, slideTarget, 20f * Time.fixedDeltaTime);
                rb.linearVelocity = new Vector2(nextX, rb.linearVelocity.y);
                return;
            }

            float targetMaxSpeed = isCrouching ? crouchMoveSpeed : moveSpeed;
            float targetSpeed = moveInput.x * targetMaxSpeed;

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
            bool usingSpriteAnimator = spriteAnimator != null && spriteAnimator.enabled;
            bool useDirectionalSprites = !usingSpriteAnimator && visualRenderer != null && (spriteFacingRight != null || spriteFacingLeft != null);

            if (useDirectionalSprites)
            {
                bool isAttacking = pipeAttack != null && pipeAttack.IsAttacking;
                bool isStillIdle = showIdleSpriteWhenStill && spriteIdle != null &&
                                   isGrounded && !isDashing && !isSliding && !isCrouching && !isAttacking &&
                                   Mathf.Abs(moveInput.x) < 0.05f && Mathf.Abs(rb.linearVelocity.x) < 0.25f;

                if (isStillIdle)
                {
                    visualRenderer.sprite = spriteIdle;
                }
                else if (FacingDirection >= 0 && spriteFacingRight != null)
                {
                    visualRenderer.sprite = spriteFacingRight;
                }
                else if (FacingDirection < 0 && spriteFacingLeft != null)
                {
                    visualRenderer.sprite = spriteFacingLeft;
                }
            }

            if (visualRoot != null && visualRoot != transform)
            {
                bool hasDedicatedCrouchSprite = usingSpriteAnimator && spriteAnimator.HasCrouchClip;
                float targetHeightScale = (isCrouching && !hasDedicatedCrouchSprite) ? crouchHeightRatio : 1f;
                float targetWidthScale = hasDedicatedCrouchSprite
                    ? 1f
                    : (isSliding ? 1.22f : (isCrouching ? 1.10f : 1f));
                float flipX = useDirectionalSprites ? 1f : FacingDirection;

                float curAbsX = Mathf.Abs(visualRoot.localScale.x);
                float nextAbsX = Mathf.Lerp(curAbsX, Mathf.Abs(standingVisualScale.x) * targetWidthScale, Time.deltaTime * visualLerpSpeed);
                float nextY = Mathf.Lerp(visualRoot.localScale.y, standingVisualScale.y * targetHeightScale, Time.deltaTime * visualLerpSpeed);
                visualRoot.localScale = new Vector3(nextAbsX * flipX, nextY, standingVisualScale.z);

                float targetTilt = isSliding ? -12f * FacingDirection : 0f;
                Quaternion targetRot = Quaternion.Euler(0f, 0f, targetTilt);
                visualRoot.localRotation = Quaternion.Lerp(visualRoot.localRotation, targetRot, Time.deltaTime * visualLerpSpeed);

                float yOffset = (!visualPivotAtFeet && isCrouching) ? (crouchColliderOffset.y - standingColliderOffset.y) : 0f;
                Vector3 targetPos = standingVisualLocalPos + new Vector3(0f, yOffset, 0f);
                visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, targetPos, Time.deltaTime * visualLerpSpeed);
            }

            if (useDirectionalSprites && handPivot != null)
            {
                handPivot.localPosition = new Vector3(Mathf.Abs(baseHandLocalPos.x) * FacingDirection, baseHandLocalPos.y, baseHandLocalPos.z);
                handPivot.localScale = new Vector3(Mathf.Abs(baseHandLocalScale.x) * FacingDirection, baseHandLocalScale.y, baseHandLocalScale.z);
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
