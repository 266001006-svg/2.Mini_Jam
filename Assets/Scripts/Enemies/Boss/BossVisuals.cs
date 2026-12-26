using MiniJam.Combat;
using UnityEngine;

namespace MiniJam.Enemies.Boss
{
    public class BossVisuals : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BossController controller;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private LineRenderer telegraphLine;
        [SerializeField] private LineRenderer laserBeamLine;

        [Header("Pixel Eye Laser FX")]
        [SerializeField] private SpriteRenderer laserMuzzleRenderer;
        [SerializeField] private Sprite[] laserMuzzleSprites;
        [SerializeField] private Texture2D[] laserBeamTextures;
        [SerializeField] private float pixelLaserPpu = 128f;
        [SerializeField] private float pixelLaserScale = 1.6f;

        [Header("Fallback Line Appearance")]
        [SerializeField] private float telegraphMinWidth = 0.055f;
        [SerializeField] private float telegraphMaxWidth = 0.11f;
        [SerializeField] private float laserBaseWidth = 0.34f;
        [SerializeField] private float laserWidthPerTick = 0.045f;
        [SerializeField] private Color telegraphColor = new Color(0.95f, 0.12f, 0.12f, 0.85f);
        [SerializeField] private Color telegraphLockColor = new Color(1f, 0.38f, 0.18f, 1f);
        [SerializeField] private Color laserBeamColor = new Color(1f, 0.16f, 0.14f, 1f);
        [SerializeField] private Color laserRampHotColor = new Color(1f, 0.78f, 0.18f, 1f);

        [Header("State Feedback")]
        [SerializeField] private Color hurtTintColor = new Color(1f, 0.55f, 0.55f, 1f);
        [SerializeField] private Color deadTintColor = new Color(0.7f, 0.7f, 0.75f, 0.9f);

        [Header("Audio")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip punchSfxOverride;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int FacingHash = Animator.StringToHash("Facing");
        private static readonly int IsLaserChargingHash = Animator.StringToHash("IsLaserCharging");
        private static readonly int IsLaserFiringHash = Animator.StringToHash("IsLaserFiring");
        private static readonly int IsDashingHash = Animator.StringToHash("IsDashing");
        private static readonly int IsDeadHash = Animator.StringToHash("IsDead");
        private static readonly int DashTriggerHash = Animator.StringToHash("Dash");
        private static readonly int HurtTriggerHash = Animator.StringToHash("Hurt");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private Vector3 _baseVisualScale = Vector3.one;
        private Material _runtimeFallbackMaterial;
        private MaterialPropertyBlock _telegraphPropBlock;
        private MaterialPropertyBlock _beamPropBlock;
        private float _hurtFlashTimer;
        private float _fadeOutTimer;
        private Vector2 _lastBeamEnd;

        private bool _hasSpeedParam;
        private bool _hasFacingParam;
        private bool _hasIsLaserChargingParam;
        private bool _hasIsLaserFiringParam;
        private bool _hasIsDashingParam;
        private bool _hasIsDeadParam;
        private bool _hasDashParam;
        private bool _hasHurtParam;

        private bool HasActiveAnimator => animator != null && animator.runtimeAnimatorController != null;

        private bool HasPixelLaserAssets =>
            laserMuzzleSprites != null && laserMuzzleSprites.Length >= 4 &&
            laserBeamTextures != null && laserBeamTextures.Length >= 4 &&
            laserMuzzleSprites[0] != null && laserBeamTextures[0] != null;

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponentInParent<BossController>();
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
        }

        private void OnEnable()
        {
            if (controller == null)
            {
                return;
            }

            controller.OnStateChanged += HandleStateChanged;
            controller.OnFacingChanged += HandleFacingChanged;
            controller.OnDashStarted += HandleDashStarted;
            controller.OnDamaged += HandleDamaged;
            controller.OnDied += HandleDied;

            ApplyFacing(controller.FacingDirection);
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
            controller.OnDashStarted -= HandleDashStarted;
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

            if (animator != null)
            {
                if (_hasSpeedParam) animator.SetFloat(SpeedHash, controller.HorizontalSpeed);
                if (_hasFacingParam) animator.SetInteger(FacingHash, controller.FacingDirection);
                if (_hasIsLaserChargingParam) animator.SetBool(IsLaserChargingHash, controller.CurrentState == BossState.LaserTelegraph);
                if (_hasIsLaserFiringParam) animator.SetBool(IsLaserFiringHash, controller.CurrentState == BossState.LaserFiring);
                if (_hasIsDashingParam) animator.SetBool(IsDashingHash, controller.CurrentState == BossState.DashWindup || controller.CurrentState == BossState.Dashing);
            }

            if (_hurtFlashTimer > 0f)
            {
                _hurtFlashTimer -= Time.deltaTime;
                if (_hurtFlashTimer <= 0f)
                {
                    ApplyTint(controller.CurrentState);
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

            if (HasPixelLaserAssets)
            {
                UpdatePixelLaserVisuals();
            }
            else
            {
                UpdateTelegraphLine();
                UpdateContinuousLaserBeam();
            }
        }

        private void UpdatePixelLaserVisuals()
        {
            if (!controller.IsAlive)
            {
                DisableAllBeamRenderers();
                return;
            }

            if (controller.IsLaserFiringActive)
            {
                _lastBeamEnd = controller.CurrentBeamEnd;
                int stage = controller.LaserConsecutiveTicks >= 2 ? 2 : 1;
                float scale = pixelLaserScale + Mathf.Min(controller.LaserConsecutiveTicks, 5) * 0.08f;
                if (telegraphLine != null) telegraphLine.enabled = false;
                RenderPixelBeam(laserBeamLine, _beamPropBlock, controller.CurrentBeamStart, controller.CurrentBeamEnd, stage, Color.white, scale, -0.1f);
                return;
            }

            if (_fadeOutTimer > 0f)
            {
                _fadeOutTimer -= Time.deltaTime;
                Color fadeTint = new Color(1f, 1f, 1f, Mathf.Clamp01(_fadeOutTimer / 0.18f));
                if (telegraphLine != null) telegraphLine.enabled = false;
                RenderPixelBeam(laserBeamLine, _beamPropBlock, controller.GetEyeFireOrigin(), _lastBeamEnd, 3, fadeTint, pixelLaserScale, -0.1f);
                return;
            }

            if (laserBeamLine != null) laserBeamLine.enabled = false;

            if (controller.IsLaserTelegraphActive)
            {
                Color tint = Color.white;
                if (controller.IsAimLocked)
                {
                    float pulse = Mathf.PingPong(Time.time * 16f, 1f);
                    tint.a = Mathf.Lerp(0.45f, 1f, pulse);
                }

                RenderPixelBeam(telegraphLine, _telegraphPropBlock, controller.CurrentBeamStart, controller.CurrentBeamEnd, 0, tint, pixelLaserScale, -0.05f);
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
            float muzzleUnits = muzzleSprite != null ? (muzzleSprite.rect.width / pixelLaserPpu) * scale : 0.8f;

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

        private void UpdateTelegraphLine()
        {
            if (telegraphLine == null) return;
            bool show = controller.IsAlive && controller.IsLaserTelegraphActive;
            telegraphLine.enabled = show;
            if (!show) return;

            telegraphLine.SetPosition(0, new Vector3(controller.CurrentBeamStart.x, controller.CurrentBeamStart.y, -0.05f));
            telegraphLine.SetPosition(1, new Vector3(controller.CurrentBeamEnd.x, controller.CurrentBeamEnd.y, -0.05f));

            float width = Mathf.Lerp(telegraphMinWidth, telegraphMaxWidth, controller.TelegraphProgress);
            Color color = telegraphColor;
            if (controller.IsAimLocked)
            {
                float pulse = Mathf.PingPong(Time.time * 18f, 1f);
                color = Color.Lerp(telegraphColor, telegraphLockColor, pulse);
                color.a = Mathf.Lerp(0.35f, 1f, pulse);
            }

            telegraphLine.startWidth = width;
            telegraphLine.endWidth = width;
            telegraphLine.startColor = color;
            telegraphLine.endColor = color;
        }

        private void UpdateContinuousLaserBeam()
        {
            if (laserBeamLine == null) return;
            bool firing = controller.IsAlive && controller.IsLaserFiringActive;
            laserBeamLine.enabled = firing;
            if (!firing) return;

            laserBeamLine.SetPosition(0, new Vector3(controller.CurrentBeamStart.x, controller.CurrentBeamStart.y, -0.1f));
            laserBeamLine.SetPosition(1, new Vector3(controller.CurrentBeamEnd.x, controller.CurrentBeamEnd.y, -0.1f));

            int rampTicks = Mathf.Clamp(controller.LaserConsecutiveTicks, 0, 6);
            float pulse = Mathf.Sin(Time.time * 36f) * 0.03f;
            float width = laserBaseWidth + (rampTicks * laserWidthPerTick) + pulse;

            float heatT = Mathf.Clamp01(rampTicks / 5f);
            Color edgeColor = Color.Lerp(laserBeamColor, laserRampHotColor, heatT);
            Color originColor = Color.Lerp(edgeColor, Color.white, 0.35f);

            laserBeamLine.startWidth = width;
            laserBeamLine.endWidth = width;
            laserBeamLine.startColor = originColor;
            laserBeamLine.endColor = edgeColor;
        }

        private void DisableAllBeamRenderers()
        {
            if (telegraphLine != null) telegraphLine.enabled = false;
            if (laserBeamLine != null) laserBeamLine.enabled = false;
            if (laserMuzzleRenderer != null) laserMuzzleRenderer.enabled = false;
        }

        private void HandleStateChanged(BossState previous, BossState current)
        {
            ApplyTint(current);

            if (previous == BossState.LaserFiring && current != BossState.LaserFiring)
            {
                _fadeOutTimer = 0.18f;
            }

            if (current == BossState.DashWindup && animator != null && _hasDashParam)
            {
                animator.SetTrigger(DashTriggerHash);
            }
        }

        private void HandleFacingChanged(int facingDirection)
        {
            ApplyFacing(facingDirection);
        }

        private void HandleDashStarted()
        {
            if (animator != null && _hasDashParam)
            {
                animator.SetTrigger(DashTriggerHash);
            }

            PlayPunchSfx();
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
                sfxSource.spatialBlend = 0.5f;
                sfxSource.rolloffMode = AudioRolloffMode.Linear;
                sfxSource.minDistance = 14f;
                sfxSource.maxDistance = 36f;
            }
        }

        private void PlayPunchSfx()
        {
            AudioClip clip = punchSfxOverride != null
                ? punchSfxOverride
                : (controller != null && controller.Config != null ? controller.Config.punchSfx : null);

            if (clip == null)
            {
                return;
            }

            EnsureSfxSource();
            float volume = controller != null && controller.Config != null ? controller.Config.punchSfxVolume : 0.95f;
            float basePitch = controller != null && controller.Config != null ? controller.Config.punchSfxBasePitch : 0.85f;
            float pitchVar = controller != null && controller.Config != null ? controller.Config.punchSfxPitchVariance : 0.06f;

            sfxSource.pitch = pitchVar > 0f ? basePitch + Random.Range(-pitchVar, pitchVar) : basePitch;
            sfxSource.PlayOneShot(clip, volume);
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
            _fadeOutTimer = 0f;
            DisableAllBeamRenderers();
            ApplyTint(BossState.Dead);

            if (animator != null && _hasIsDeadParam)
            {
                animator.SetBool(IsDeadHash, true);
            }
        }

        private void ApplyFacing(int facingDirection)
        {
            if (HasActiveAnimator)
            {
                if (visualRoot != null) visualRoot.localScale = _baseVisualScale;
                if (_hasFacingParam) animator.SetInteger(FacingHash, facingDirection);
                return;
            }

            if (visualRoot != null)
            {
                Vector3 scale = _baseVisualScale;
                scale.x = Mathf.Abs(_baseVisualScale.x) * (facingDirection >= 0 ? 1f : -1f);
                visualRoot.localScale = scale;
            }
        }

        private void ApplyTint(BossState state)
        {
            if (bodyRenderer != null)
            {
                bodyRenderer.color = state == BossState.Dead ? deadTintColor : Color.white;
            }
        }

        private void EnsureMuzzleRenderer()
        {
            if (laserMuzzleRenderer != null)
            {
                laserMuzzleRenderer.enabled = false;
                return;
            }

            GameObject child = new GameObject("BossLaserMuzzleFX");
            child.transform.SetParent(transform, false);
            laserMuzzleRenderer = child.AddComponent<SpriteRenderer>();
            laserMuzzleRenderer.sortingOrder = 12;
            laserMuzzleRenderer.enabled = false;
        }

        private void EnsureLineRenderers()
        {
            if (telegraphLine == null) telegraphLine = CreateChildLineRenderer("BossTelegraphLine", 10);
            if (laserBeamLine == null) laserBeamLine = CreateChildLineRenderer("BossLaserBeamLine", 11);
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
            if (lr == null) return;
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
                    if (spriteShader != null) _runtimeFallbackMaterial = new Material(spriteShader);
                }

                if (_runtimeFallbackMaterial != null) lr.sharedMaterial = _runtimeFallbackMaterial;
            }
        }

        private void CacheAnimatorParameters()
        {
            if (animator == null) return;
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.nameHash == SpeedHash) _hasSpeedParam = true;
                else if (param.nameHash == FacingHash) _hasFacingParam = true;
                else if (param.nameHash == IsLaserChargingHash) _hasIsLaserChargingParam = true;
                else if (param.nameHash == IsLaserFiringHash) _hasIsLaserFiringParam = true;
                else if (param.nameHash == IsDashingHash) _hasIsDashingParam = true;
                else if (param.nameHash == IsDeadHash) _hasIsDeadParam = true;
                else if (param.nameHash == DashTriggerHash) _hasDashParam = true;
                else if (param.nameHash == HurtTriggerHash) _hasHurtParam = true;
            }
        }
    }
}
