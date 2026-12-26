using MiniJam.Combat;
using UnityEngine;

namespace MiniJam.Enemies.Robot
{
    public class LaserRobotVisuals : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private LaserRobotController controller;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private LineRenderer telegraphLine;
        [SerializeField] private LineRenderer laserBeamLine;

        [Header("Directional Sprites (Right / Left / Front Turn)")]
        [SerializeField] private Sprite rightSprite;
        [SerializeField] private Sprite leftSprite;
        [SerializeField] private Sprite frontSprite;
        [Min(0.02f)] [SerializeField] private float turnTransitionDuration = 0.09f;

        [Header("Eye Laser Rig & Pixel Laser FX")]
        [SerializeField] private Transform firePoint;
        [SerializeField] private SpriteRenderer eyeGlowRenderer;
        [SerializeField] private SpriteRenderer laserMuzzleRenderer;
        [SerializeField] private Sprite[] laserMuzzleSprites;
        [SerializeField] private Texture2D[] laserBeamTextures;
        [SerializeField] private float pixelLaserPpu = 128f;
        [SerializeField] private float pixelLaserScale = 1.0f;
        [SerializeField] private Vector2 eyeLocalOffsetRight = new Vector2(0.21f, 1.55f);
        [SerializeField] private float eyeGlowMaxScale = 0.85f;

        [Header("Telegraph & Laser Appearance")]
        [SerializeField] private float telegraphMinWidth = 0.045f;
        [SerializeField] private float telegraphMaxWidth = 0.09f;
        [SerializeField] private float laserBeamWidth = 0.28f;
        [SerializeField] private Color telegraphColor = new Color(0.95f, 0.14f, 0.14f, 0.85f);
        [SerializeField] private Color telegraphLockColor = new Color(1f, 0.35f, 0.2f, 1f);
        [SerializeField] private Color laserCoreColor = new Color(1f, 0.22f, 0.18f, 1f);
        [SerializeField] private Color critLaserCoreColor = new Color(1f, 0.78f, 0.12f, 1f);

        [Header("State Feedback")]
        [SerializeField] private Color hurtTintColor = new Color(1f, 0.55f, 0.55f, 1f);
        [SerializeField] private Color deadTintColor = new Color(0.45f, 0.45f, 0.5f, 0.5f);

        [Header("Audio")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip laserFireSfxOverride;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int IsAimingHash = Animator.StringToHash("IsAiming");
        private static readonly int IsDeadHash = Animator.StringToHash("IsDead");
        private static readonly int FacingHash = Animator.StringToHash("Facing");
        private static readonly int FireTriggerHash = Animator.StringToHash("Fire");
        private static readonly int TurnTriggerHash = Animator.StringToHash("Turn");
        private static readonly int HurtTriggerHash = Animator.StringToHash("Hurt");

        private Vector3 _baseVisualScale = Vector3.one;
        private Material _runtimeFallbackMaterial;
        private MaterialPropertyBlock _telegraphPropBlock;
        private MaterialPropertyBlock _beamPropBlock;
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private float _beamFlashTimer;
        private float _beamFlashDuration = 0.14f;
        private float _turnTimer;
        private float _hurtFlashTimer;
        private bool _lastBeamWasCritical;
        private Vector2 _lastShotStart;
        private Vector2 _lastShotEnd;

        private bool _hasSpeedParam;
        private bool _hasIsAimingParam;
        private bool _hasIsDeadParam;
        private bool _hasFacingParam;
        private bool _hasFireParam;
        private bool _hasTurnParam;
        private bool _hasHurtParam;

        private bool HasActiveAnimator => animator != null && animator.runtimeAnimatorController != null;

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponentInParent<LaserRobotController>();
            }

            if (visualRoot == null)
            {
                visualRoot = transform;
            }

            _baseVisualScale = new Vector3(
                Mathf.Abs(visualRoot.localScale.x),
                visualRoot.localScale.y,
                visualRoot.localScale.z);

            _telegraphPropBlock = new MaterialPropertyBlock();
            _beamPropBlock = new MaterialPropertyBlock();
            EnsureLineRenderers();
            EnsureMuzzleRenderer();
            EnsureSfxSource();
            CacheAnimatorParameters();

            if (eyeGlowRenderer != null)
            {
                eyeGlowRenderer.enabled = false;
            }
        }

        private void OnEnable()
        {
            if (controller == null)
            {
                return;
            }

            controller.OnStateChanged += HandleStateChanged;
            controller.OnFacingChanged += HandleFacingChanged;
            controller.OnLaserFired += HandleLaserFired;
            controller.OnDamaged += HandleDamaged;
            controller.OnDied += HandleDied;

            ApplyFacing(controller.FacingDirection, false);
            ApplyTint(controller.CurrentState);
        }

        private void OnDisable()
        {
            if (controller == null)
            {
                return;
            }

            controller.OnStateChanged -= HandleStateChanged;
            controller.OnFacingChanged -= HandleFacingChanged;
            controller.OnLaserFired -= HandleLaserFired;
            controller.OnDamaged -= HandleDamaged;
            controller.OnDied -= HandleDied;
        }

        private void OnDestroy()
        {
            if (_runtimeFallbackMaterial != null)
            {
                Destroy(_runtimeFallbackMaterial);
            }
        }

        private void Update()
        {
            if (controller == null)
            {
                return;
            }

            float dt = Time.deltaTime;

            if (animator != null)
            {
                if (_hasSpeedParam) animator.SetFloat(SpeedHash, controller.HorizontalSpeed);
                if (_hasFacingParam) animator.SetInteger(FacingHash, controller.FacingDirection);
                if (_hasIsAimingParam) animator.SetBool(IsAimingHash, controller.CurrentState == LaserRobotState.Telegraph || controller.CurrentState == LaserRobotState.Firing);
            }

            if (_hurtFlashTimer > 0f)
            {
                _hurtFlashTimer -= dt;
                if (_hurtFlashTimer <= 0f)
                {
                    ApplyTint(controller.CurrentState);
                }
            }

            if (_turnTimer > 0f)
            {
                _turnTimer -= dt;
                if (_turnTimer <= 0f && !HasActiveAnimator)
                {
                    UpdateDirectionalSprite();
                }
            }
        }

        private void LateUpdate()
        {
            if (controller == null)
            {
                return;
            }

            controller.RefreshBeamPreview();
            UpdateEyeAnchorAndGlow();
            UpdateLaserVisuals();
        }

        private bool HasPixelLaserAssets =>
            laserMuzzleSprites != null && laserMuzzleSprites.Length >= 4 &&
            laserBeamTextures != null && laserBeamTextures.Length >= 4 &&
            laserMuzzleSprites[0] != null && laserBeamTextures[0] != null;

        private void UpdateLaserVisuals()
        {
            if (HasPixelLaserAssets)
            {
                UpdatePixelLaserVisuals();
            }
            else
            {
                UpdateTelegraphLine();
                UpdateLaserBeamLine();
            }
        }

        private void UpdatePixelLaserVisuals()
        {
            if (!controller.IsAlive)
            {
                DisableAllBeamRenderers();
                return;
            }

            if (_beamFlashTimer > 0f)
            {
                _beamFlashTimer -= Time.deltaTime;
                float t = Mathf.Clamp01(_beamFlashTimer / _beamFlashDuration);

                int stage = t > 0.55f ? 2 : (t > 0.24f ? 1 : 3);
                Color tint = _lastBeamWasCritical ? new Color(1f, 0.88f, 0.4f, 1f) : Color.white;
                float scale = _lastBeamWasCritical ? pixelLaserScale * 1.25f : pixelLaserScale;

                if (telegraphLine != null) telegraphLine.enabled = false;
                RenderPixelBeam(laserBeamLine, _beamPropBlock, controller.GetFireOrigin(), _lastShotEnd, stage, tint, scale, -0.1f);
                return;
            }

            if (laserBeamLine != null) laserBeamLine.enabled = false;

            if (controller.IsTelegraphActive)
            {
                int stage = 0;
                Color tint = Color.white;
                if (controller.IsAimLocked)
                {
                    float pulse = Mathf.PingPong(Time.time * 16f, 1f);
                    tint.a = Mathf.Lerp(0.45f, 1f, pulse);
                }

                RenderPixelBeam(telegraphLine, _telegraphPropBlock, controller.CurrentBeamStart, controller.CurrentBeamEnd, stage, tint, pixelLaserScale, -0.05f);
                return;
            }

            DisableAllBeamRenderers();
        }

        private void RenderPixelBeam(LineRenderer lr, MaterialPropertyBlock mpb, Vector2 start, Vector2 end, int stage, Color tint, float scale, float zOffset)
        {
            Vector2 delta = end - start;
            float dist = delta.magnitude;
            if (dist < 0.05f)
            {
                DisableAllBeamRenderers();
                return;
            }

            Vector2 dir = delta / dist;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            Sprite muzzleSprite = laserMuzzleSprites[stage];
            Texture2D beamTex = laserBeamTextures[stage];

            float muzzleUnits = muzzleSprite != null ? (muzzleSprite.rect.width / pixelLaserPpu) * scale : 0.6f;

            if (laserMuzzleRenderer != null && muzzleSprite != null)
            {
                laserMuzzleRenderer.enabled = true;
                laserMuzzleRenderer.sprite = muzzleSprite;
                laserMuzzleRenderer.color = tint;
                laserMuzzleRenderer.transform.position = new Vector3(start.x, start.y, zOffset - 0.01f);
                laserMuzzleRenderer.transform.rotation = Quaternion.Euler(0f, 0f, angle);

                float xScale = dist < muzzleUnits ? (dist / Mathf.Max(0.01f, muzzleUnits)) * scale : scale;
                laserMuzzleRenderer.transform.localScale = new Vector3(xScale, scale, 1f);
            }

            if (lr != null && beamTex != null)
            {
                float beamStartOffset = Mathf.Min(dist, muzzleUnits * 0.62f);
                if (dist - beamStartOffset > 0.02f)
                {
                    lr.enabled = true;
                    Vector2 beamStart = start + dir * beamStartOffset;
                    lr.SetPosition(0, new Vector3(beamStart.x, beamStart.y, zOffset));
                    lr.SetPosition(1, new Vector3(end.x, end.y, zOffset));

                    float beamWidth = (beamTex.height / pixelLaserPpu) * scale;
                    lr.startWidth = beamWidth;
                    lr.endWidth = beamWidth;
                    lr.startColor = tint;
                    lr.endColor = tint;
                    lr.textureMode = LineTextureMode.Tile;

                    lr.GetPropertyBlock(mpb);
                    mpb.SetTexture(MainTexId, beamTex);
                    lr.SetPropertyBlock(mpb);
                }
                else
                {
                    lr.enabled = false;
                }
            }
        }

        private void DisableAllBeamRenderers()
        {
            if (telegraphLine != null) telegraphLine.enabled = false;
            if (laserBeamLine != null) laserBeamLine.enabled = false;
            if (laserMuzzleRenderer != null) laserMuzzleRenderer.enabled = false;
        }

        private void EnsureMuzzleRenderer()
        {
            if (laserMuzzleRenderer != null)
            {
                laserMuzzleRenderer.enabled = false;
                return;
            }

            GameObject child = new GameObject("LaserMuzzleFX");
            child.transform.SetParent(transform, false);
            laserMuzzleRenderer = child.AddComponent<SpriteRenderer>();
            laserMuzzleRenderer.sortingOrder = 12;
            laserMuzzleRenderer.enabled = false;
        }

        private void UpdateEyeAnchorAndGlow()
        {
            if (firePoint != null && !HasActiveAnimator)
            {
                int dir = controller.FacingDirection;
                firePoint.localPosition = new Vector3(eyeLocalOffsetRight.x * dir, eyeLocalOffsetRight.y, 0f);
            }

            if (eyeGlowRenderer == null)
            {
                return;
            }

            bool active = !HasPixelLaserAssets && controller.IsAlive && (controller.IsTelegraphActive || _beamFlashTimer > 0f);
            eyeGlowRenderer.enabled = active;
            if (!active)
            {
                return;
            }

            Vector2 eyeWorld = controller.GetFireOrigin();
            eyeGlowRenderer.transform.position = new Vector3(eyeWorld.x, eyeWorld.y, transform.position.z - 0.06f);

            if (_beamFlashTimer > 0f)
            {
                float flashT = Mathf.Clamp01(_beamFlashTimer / _beamFlashDuration);
                float scale = eyeGlowMaxScale * (1.25f + 0.5f * flashT);
                eyeGlowRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                eyeGlowRenderer.color = _lastBeamWasCritical ? critLaserCoreColor : Color.white;
            }
            else
            {
                float progress = controller.TelegraphProgress;
                float pulse = controller.IsAimLocked ? (0.75f + 0.35f * Mathf.PingPong(Time.time * 18f, 1f)) : 1f;
                float scale = Mathf.Lerp(0.2f, eyeGlowMaxScale, progress) * pulse;
                eyeGlowRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                eyeGlowRenderer.color = Color.Lerp(telegraphColor, telegraphLockColor, progress);
            }
        }

        private void UpdateTelegraphLine()
        {
            if (telegraphLine == null)
            {
                return;
            }

            bool showTelegraph = controller.IsAlive && controller.IsTelegraphActive;
            telegraphLine.enabled = showTelegraph;
            if (!showTelegraph)
            {
                return;
            }

            Vector3 start = new Vector3(controller.CurrentBeamStart.x, controller.CurrentBeamStart.y, -0.05f);
            Vector3 end = new Vector3(controller.CurrentBeamEnd.x, controller.CurrentBeamEnd.y, -0.05f);
            telegraphLine.SetPosition(0, start);
            telegraphLine.SetPosition(1, end);

            float width = Mathf.Lerp(telegraphMinWidth, telegraphMaxWidth, controller.TelegraphProgress);
            Color lineColor = telegraphColor;

            if (controller.IsAimLocked)
            {
                float pulse = Mathf.PingPong(Time.time * 18f, 1f);
                lineColor = Color.Lerp(telegraphColor, telegraphLockColor, pulse);
                lineColor.a = Mathf.Lerp(0.35f, 1f, pulse);
            }

            telegraphLine.startWidth = width;
            telegraphLine.endWidth = width;
            telegraphLine.startColor = lineColor;
            telegraphLine.endColor = lineColor;
        }

        private void UpdateLaserBeamLine()
        {
            if (laserBeamLine == null)
            {
                return;
            }

            if (_beamFlashTimer <= 0f)
            {
                laserBeamLine.enabled = false;
                return;
            }

            _beamFlashTimer -= Time.deltaTime;
            float t = Mathf.Clamp01(_beamFlashTimer / _beamFlashDuration);

            laserBeamLine.enabled = true;
            Vector2 liveOrigin = controller.GetFireOrigin();
            laserBeamLine.SetPosition(0, new Vector3(liveOrigin.x, liveOrigin.y, -0.1f));
            laserBeamLine.SetPosition(1, new Vector3(_lastShotEnd.x, _lastShotEnd.y, -0.1f));

            float width = (_lastBeamWasCritical ? laserBeamWidth * 1.45f : laserBeamWidth) * t;
            Color color = _lastBeamWasCritical ? critLaserCoreColor : laserCoreColor;
            color.a = t;

            laserBeamLine.startWidth = width;
            laserBeamLine.endWidth = width;
            laserBeamLine.startColor = Color.Lerp(color, Color.white, t * 0.45f);
            laserBeamLine.endColor = color;
        }

        private void HandleStateChanged(LaserRobotState previous, LaserRobotState current)
        {
            ApplyTint(current);

            if (animator != null && _hasIsAimingParam)
            {
                animator.SetBool(IsAimingHash, current == LaserRobotState.Telegraph || current == LaserRobotState.Firing);
            }
        }

        private void HandleFacingChanged(int facingDirection)
        {
            ApplyFacing(facingDirection, true);
        }

        private void HandleLaserFired(Vector2 start, Vector2 end, int shotIndex)
        {
            _lastShotStart = start;
            _lastShotEnd = end;
            _lastBeamWasCritical = controller != null && controller.LastShotWasCritical;
            _beamFlashDuration = controller.Config != null ? Mathf.Max(0.18f, controller.Config.beamVisualDuration) : 0.22f;
            _beamFlashTimer = _beamFlashDuration;

            if (animator != null && _hasFireParam)
            {
                animator.SetTrigger(FireTriggerHash);
            }

            PlayLaserFireSfx(shotIndex);
        }

        private void EnsureSfxSource()
        {
            if (sfxSource == null)
            {
                sfxSource = GetComponent<AudioSource>();
            }

            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
                sfxSource.spatialBlend = 0.75f;
                sfxSource.rolloffMode = AudioRolloffMode.Linear;
                sfxSource.minDistance = 14f;
                sfxSource.maxDistance = 30f;
            }
        }

        private void PlayLaserFireSfx(int shotIndex)
        {
            AudioClip clip = laserFireSfxOverride != null
                ? laserFireSfxOverride
                : (controller != null && controller.Config != null ? controller.Config.laserFireSfx : null);

            if (clip == null)
            {
                return;
            }

            EnsureSfxSource();
            float volume = controller != null && controller.Config != null ? controller.Config.laserFireSfxVolume : 0.85f;
            float pitchVar = controller != null && controller.Config != null ? controller.Config.laserFireSfxPitchVariance : 0.06f;

            // If clip is a longer sustained laser sound, avoid muddy overlapping during rapid multi-shot bursts
            if (clip.length > 1.5f && shotIndex > 0 && sfxSource.isPlaying)
            {
                return;
            }

            sfxSource.pitch = pitchVar > 0f ? 1f + Random.Range(-pitchVar, pitchVar) : 1f;
            if (clip.length > 1.5f)
            {
                sfxSource.clip = clip;
                sfxSource.volume = volume;
                sfxSource.Play();
            }
            else
            {
                sfxSource.PlayOneShot(clip, volume);
            }
        }

        private void HandleDamaged(DamageInfo info, float currentHp, float maxHp)
        {
            _hurtFlashTimer = 0.12f;
            if (bodyRenderer != null && controller.IsAlive)
            {
                bodyRenderer.color = hurtTintColor;
            }

            if (animator != null && _hasHurtParam)
            {
                animator.SetTrigger(HurtTriggerHash);
            }
        }

        private void HandleDied()
        {
            _beamFlashTimer = 0f;
            DisableAllBeamRenderers();
            if (eyeGlowRenderer != null) eyeGlowRenderer.enabled = false;

            ApplyTint(LaserRobotState.Dead);

            if (animator != null && _hasIsDeadParam)
            {
                animator.SetBool(IsDeadHash, true);
            }
        }

        private void ApplyFacing(int facingDirection, bool playTurnTransition)
        {
            if (visualRoot != null)
            {
                visualRoot.localScale = _baseVisualScale;
            }

            if (HasActiveAnimator)
            {
                if (_hasFacingParam) animator.SetInteger(FacingHash, facingDirection);
                if (playTurnTransition && _hasTurnParam) animator.SetTrigger(TurnTriggerHash);
                return;
            }

            if (playTurnTransition && frontSprite != null && bodyRenderer != null)
            {
                _turnTimer = turnTransitionDuration;
                bodyRenderer.sprite = frontSprite;
            }
            else
            {
                UpdateDirectionalSprite();
            }
        }

        private void UpdateDirectionalSprite()
        {
            if (bodyRenderer == null || controller == null)
            {
                return;
            }

            Sprite target = (controller.CurrentState == LaserRobotState.Idle && frontSprite != null)
                ? frontSprite
                : (controller.FacingDirection >= 0 ? rightSprite : leftSprite);
            if (target != null)
            {
                bodyRenderer.sprite = target;
            }
        }

        private void ApplyTint(LaserRobotState state)
        {
            if (bodyRenderer != null)
            {
                bodyRenderer.color = state == LaserRobotState.Dead ? deadTintColor : Color.white;
            }
        }

        private void EnsureLineRenderers()
        {
            if (telegraphLine == null)
            {
                telegraphLine = CreateChildLineRenderer("TelegraphLine", 10);
            }

            if (laserBeamLine == null)
            {
                laserBeamLine = CreateChildLineRenderer("LaserBeamLine", 11);
            }

            ConfigureLineRenderer(telegraphLine, 10);
            ConfigureLineRenderer(laserBeamLine, 11);
        }

        private LineRenderer CreateChildLineRenderer(string childName, int sortingOrder)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            LineRenderer lr = child.AddComponent<LineRenderer>();
            ConfigureLineRenderer(lr, sortingOrder);
            return lr;
        }

        private void ConfigureLineRenderer(LineRenderer lr, int sortingOrder)
        {
            if (lr == null)
            {
                return;
            }

            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.numCapVertices = 4;
            lr.sortingOrder = sortingOrder;
            lr.enabled = false;

            if (lr.sharedMaterial == null)
            {
                if (_runtimeFallbackMaterial == null)
                {
                    Shader spriteShader = Shader.Find("Sprites/Default");
                    if (spriteShader != null)
                    {
                        _runtimeFallbackMaterial = new Material(spriteShader);
                    }
                }

                if (_runtimeFallbackMaterial != null)
                {
                    lr.sharedMaterial = _runtimeFallbackMaterial;
                }
            }
        }

        private void CacheAnimatorParameters()
        {
            if (animator == null)
            {
                return;
            }

            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.nameHash == SpeedHash) _hasSpeedParam = true;
                else if (param.nameHash == IsAimingHash) _hasIsAimingParam = true;
                else if (param.nameHash == IsDeadHash) _hasIsDeadParam = true;
                else if (param.nameHash == FacingHash) _hasFacingParam = true;
                else if (param.nameHash == FireTriggerHash) _hasFireParam = true;
                else if (param.nameHash == TurnTriggerHash) _hasTurnParam = true;
                else if (param.nameHash == HurtTriggerHash) _hasHurtParam = true;
            }
        }
    }
}
