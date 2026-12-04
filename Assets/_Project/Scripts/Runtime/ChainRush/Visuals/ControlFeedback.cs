using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProtoHarness.ChainRush.Visuals
{
    // Presentation only: reads the current motor and grapple on each frame and never writes simulation state.
    // A rollback repeating a tick is harmless: these local edges and renderers are never read by the simulation.
    // GrappleController (150) refreshes its offered pole before this presentation reads it. This is the one place that
    // notices the control moments; ChainRushHud reads them from here (Since*) for its screen effects.
    [DefaultExecutionOrder(200)]
    public sealed class ControlFeedback : MonoBehaviour
    {
        private const int RingCount = 4;
        private const int CirclePoints = 48;
        private const int ReadyRing = 0, BoostRing = 1, AnchorRing = 2, SwingRing = 3;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private ChainRushGame game;
        private RunnerMotor player;
        private GrappleController grapple;
        private Transform runner;
        private CharacterController capsule;
        private GameObject effectsRoot;
        private Material material;
        private MaterialPropertyBlock tint;
        private LineRenderer[] rings;
        private float[] burstAt;
        private SpeedTrails speedTrails;
        private SwingEffects swingEffects;
        // A booster is either action a gauge slot buys, watched apart: the slingshot can still be pulling when the grapple
        // it leads into is empowered with a second slot, and that second spend must show too (review 2026-10-29).
        private StateEdge slingPull;
        private StateEdge empower;
        private StateEdge hook;
        private StateEdge swing;
        private StateEdge poleReady;
        private StateEdge draft;
        private float draftWind;
        // The swing's end has no edge of its own: it snaps the chain unless a respawn cut it.
        private bool wasSwinging;
        private Vector3 swingBite;
        private bool swingEnded;
        private float swingEndedAt;
        private bool boosted;
        private float boostedAt;
        private int spentBoostSlot = -1;
        // A booster lasts while the slingshot pulls or carries, or the grapple is empowered; the screen's edges hold that long.
        private bool boosting;
        private bool boostEnded;
        private float boostEndedAt;
        // A slot filling is noticed by the gauge's whole part rising; slotsKnown is false until the run's first frame has
        // taken the gauge as it stands, so a run starting with slots does not pop them.
        private bool slotsKnown;
        private int lastSlots;
        private bool slotGained;
        private float slotGainedAt;
        private int gainedSlot = -1;
        // A miss is noticed by its mark moving later, not by JustMissed turning on: a second miss while the first still
        // shows (it lasts 0.75 s and nothing stops another press) must shake again (review 2026-10-29).
        private int lastMissUntil;
        private bool missed;
        private float missedAt;
        // A boost pad is noticed by its carry jumping up, not turning on: the climb's pads come 30 m apart, before the
        // last one's carry is gone (Palm Coast).
        private float lastPadCarry;
        private bool padHit;
        private float padAt;
        private bool initialized;

        public bool AllowPoleReady { get; set; } = true;
        public bool PoleReadyShown => rings != null && rings[ReadyRing].enabled;
        public bool TrailEmitting => speedTrails != null && speedTrails.BoostTailEmitting;
        public bool SwingSparksEmitting => swingEffects != null && swingEffects.SparksEmitting;
        public bool HandSparksEmitting => swingEffects != null && swingEffects.HandSparksEmitting;
        public bool ChainSnapShown => swingEffects != null && swingEffects.SnapShown;
        public bool SwingTailEmitting => speedTrails != null && speedTrails.SwingTailEmitting;
        public bool SwingBoostTailEmitting => speedTrails != null && speedTrails.SwingBoostTailEmitting;
        public bool WindLinesShown => speedTrails != null && speedTrails.WindLinesShown;
        public int WindLinesOn => speedTrails != null ? speedTrails.WindLinesOn : 0;
        public bool LayerTailsEmitting => speedTrails != null && speedTrails.LayerTailsEmitting;
        public SpeedTrails.Style TrailStyle => speedTrails != null ? speedTrails.Current : SpeedTrails.Style.None;

        // Seconds since each moment on Time.time, negative when it has not happened in this run.
        public float SinceBoost(float now) => boosted ? now - boostedAt : -1f;
        public float SinceHook(float now) => hook.Since(now);
        public float SinceSwing(float now) => swing.Since(now);
        public float SinceMiss(float now) => missed ? now - missedAt : -1f;
        public float SincePoleReady(float now) => poleReady.Since(now);
        // Seconds since a draft's boost last started (Motion.Slipstream).
        public float SinceDraft(float now) => draft.Since(now);
        // How open the air parting over the screen is, 0 to 1 (FeedbackLook.DraftWindTarget, smoothed).
        public float DraftWind => draftWind;
        public float SincePad(float now) => padHit ? now - padAt : -1f;
        // The gauge slot the last booster emptied (the whole slots left after spending it), -1 before any.
        public int SpentBoostSlot => spentBoostSlot;
        // Whether a booster is on in this frame, and seconds since the last one ended (negative while on or before any).
        public bool Boosting => boosting;
        public float SinceBoostEnd(float now) => boostEnded && !boosting ? now - boostEndedAt : -1f;
        // Seconds since a gauge slot last filled (negative before any in this run), and which slot it was, -1 before any.
        public float SinceSlotGained(float now) => slotGained ? now - slotGainedAt : -1f;
        public int GainedSlot => gainedSlot;

        // Allocate every renderer and its geometry once; the HUD adds this component after validating its references.
        public void Initialize(ChainRushGame game, RunnerMotor player, GrappleController grapple)
        {
            if (game == null) throw new ArgumentNullException(nameof(game));
            if (player == null) throw new ArgumentNullException(nameof(player));
            if (grapple == null) throw new ArgumentNullException(nameof(grapple));
            if (this.game != null) throw new InvalidOperationException("ControlFeedback: already initialized.");
            this.game = game;
            this.player = player;
            this.grapple = grapple;
            runner = player.transform;
            if (!player.TryGetComponent(out capsule))
            {
                Debug.LogError("ControlFeedback: the runner requires a CharacterController.", this);
                enabled = false;
                return;
            }
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("ControlFeedback: the URP Lit shader is required.", this);
                enabled = false;
                return;
            }
            // The same transparent URP Lit setup as GhostRunner, with emission for the mint light.
            material = new Material(shader) { name = "Control feedback (runtime)" };
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_Smoothness", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_EMISSION");
            material.renderQueue = (int)RenderQueue.Transparent;
            tint = new MaterialPropertyBlock();
            effectsRoot = new GameObject("Control feedback");
            effectsRoot.transform.SetParent(transform, false);
            rings = new LineRenderer[RingCount];
            burstAt = new float[RingCount];
            var circle = new Vector3[CirclePoints];
            for (int i = 0; i < CirclePoints; i++)
            {
                float angle = i * Mathf.PI * 2f / CirclePoints;
                circle[i] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            }
            for (int i = 0; i < RingCount; i++)
            {
                rings[i] = MakeLine("Feedback ring " + i, CirclePoints, true);
                rings[i].SetPositions(circle);
            }
            rings[ReadyRing].widthMultiplier = FeedbackLook.PoleReadyWidth;
            speedTrails = new SpeedTrails(runner, material);
            swingEffects = new SwingEffects(effectsRoot.transform, material);
            initialized = true;
        }

        private LineRenderer MakeLine(string name, int points, bool loop)
        {
            var root = new GameObject(name);
            root.transform.SetParent(effectsRoot.transform, false);
            var line = root.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.useWorldSpace = false;
            line.loop = loop;
            line.positionCount = points;
            line.widthMultiplier = 0.075f;
            line.enabled = false;
            return line;
        }

        private void Start()
        {
            if (initialized) return;
            Debug.LogError("ControlFeedback: Initialize was not called, or it failed, before the first frame.", this);
            enabled = false;
        }

        private void LateUpdate()
        {
            if (!initialized)
            {
                // Turned back on after a failed Initialize: there is nothing to draw with.
                Debug.LogError("ControlFeedback: enabled without a successful Initialize.", this);
                enabled = false;
                return;
            }
            if (!game.IsRunning || game.IsPaused)
            {
                HideAll();
                // A pause keeps the watched states, so resuming cannot fire a second impact for the same action.
                if (!game.IsPaused) ForgetRun();
                return;
            }
            float now = Time.time;
            bool fired = slingPull.Update(player.IsSlingPulling, now);
            bool empowered = empower.Update(game.Racer.GrappleEmpowered, now);
            if (fired || empowered)
            {
                boosted = true;
                boostedAt = now;
                spentBoostSlot = Mathf.FloorToInt(player.Gauge);
                Vector3 feet = runner.TransformPoint(capsule.center - Vector3.up * (capsule.height * 0.5f));
                StartRing(BoostRing, feet + Vector3.up * 0.08f, Quaternion.identity, now);
            }
            bool boostingNow = game.Racer.SlingTicks > 0 || game.Racer.GrappleEmpowered;
            if (boosting && !boostingNow)
            {
                boostEnded = true;
                boostEndedAt = now;
            }
            boosting = boostingNow;
            int slots = Mathf.FloorToInt(player.Gauge);
            if (slotsKnown && slots > lastSlots)
            {
                slotGained = true;
                slotGainedAt = now;
                gainedSlot = Mathf.Min(slots, (int)RacerState.MaxGauge) - 1;
            }
            slotsKnown = true;
            lastSlots = slots;
            int missUntil = game.Racer.MissUntilTick;
            if (missUntil > lastMissUntil)
            {
                missed = true;
                missedAt = now;
            }
            lastMissUntil = missUntil;
            float padCarry = game.Racer.BoostZoneCarrySpeed;
            if (padCarry > lastPadCarry + 0.5f)
            {
                padHit = true;
                padAt = now;
            }
            lastPadCarry = padCarry;
            draft.Update(player.IsDrafting, now);
            float wind = FeedbackLook.DraftWindTarget(player.DraftCharge, player.IsDrafting);
            draftWind = Mathf.MoveTowards(draftWind, wind, (wind > draftWind ? FeedbackLook.DraftWindRise : FeedbackLook.DraftWindFall) * Time.deltaTime);
            if (hook.Update(grapple.IsAttached, now))
                StartRing(AnchorRing, grapple.AnchorPosition, Quaternion.FromToRotation(Vector3.up, -player.Facing), now);
            bool swinging = player.IsSwinging;
            if (swinging) swingBite = SwingLook.PoleBite(game.Racer.SwingCenter);
            Vector3 body = runner.TransformPoint(capsule.center);
            if (swing.Update(swinging, now))
            {
                StartRing(SwingRing, swingBite, Quaternion.identity, now);
                swingEffects.Hook(swingBite, body);
            }
            bool respawning = player.IsRespawning;
            if (wasSwinging && !swinging && !respawning)
            {
                swingEffects.Snap(swingBite, body, now);
                swingEnded = true;
                swingEndedAt = now;
            }
            wasSwinging = swinging;
            if (respawning)
            {
                swingEnded = false;
                swingEffects.Hide();
                speedTrails.Hide();
            }
            else
            {
                swingEffects.Present(swinging, swingBite, body, now);
                bool swingTail = swinging || (swingEnded && now - swingEndedAt < FeedbackLook.SwingTailAfter);
                bool booster = boosting;
                float padShare = FeedbackLook.PadShare(game.Racer.BoostZoneCarrySpeed, player.RunSpeed, player.BoostZoneSpeed);
                speedTrails.Present(SpeedTrails.StyleOf(swingTail, booster, padShare > 0f), padShare, player.Facing, now, player.IsDrafting);
            }
            bool ready = AllowPoleReady && grapple.HasPoleCandidate && !grapple.IsAttached && !player.IsSwinging && !player.IsHookCoolingDown;
            poleReady.Update(ready, now);
            rings[ReadyRing].enabled = ready;
            if (ready)
            {
                Vector3 bite = SwingLook.PoleBite(grapple.PoleCandidate);
                float since = poleReady.Since(now);
                rings[ReadyRing].transform.SetPositionAndRotation(bite, Quaternion.identity);
                rings[ReadyRing].transform.localScale = Vector3.one * FeedbackLook.PoleReadyRadius(since);
                // The same action yellow as the pole's mark on the HUD (ChainRushHud.DrawPoleMark).
                Color color = Color.Lerp(NightUi.Action, Color.white, FeedbackLook.Fade(since, FeedbackLook.PoleEnterTime));
                color.a = 0.8f;
                SetTint(rings[ReadyRing], color);
            }
            UpdateRing(BoostRing, now, FeedbackLook.BoostRingTime, 0.5f, 3.5f, false);
            UpdateRing(AnchorRing, now, FeedbackLook.HookRingTime, 0.5f, 2f, true);
            UpdateRing(SwingRing, now, FeedbackLook.HookRingTime, SwingLook.PoleThickness * 0.5f, 2.6f, true);
        }

        // Between runs: a new run starts with no moments behind it. The miss mark is taken as it stands, so a mark left
        // from before is not mistaken for a new miss.
        private void ForgetRun()
        {
            slingPull = empower = hook = swing = poleReady = draft = default;
            draftWind = 0f;
            boosted = missed = padHit = wasSwinging = swingEnded = false;
            boosting = boostEnded = slotsKnown = slotGained = false;
            spentBoostSlot = gainedSlot = -1;
            lastMissUntil = game.Racer.MissUntilTick;
            lastPadCarry = game.Racer.BoostZoneCarrySpeed;
        }

        private void StartRing(int index, Vector3 center, Quaternion rotation, float now)
        {
            burstAt[index] = now;
            rings[index].transform.SetPositionAndRotation(center, rotation);
            rings[index].enabled = true;
        }

        private void UpdateRing(int index, float now, float duration, float startRadius, float endRadius, bool whiteStart)
        {
            LineRenderer ring = rings[index];
            if (!ring.enabled) return;
            float fade = FeedbackLook.Fade(now - burstAt[index], duration);
            ring.enabled = fade > 0f;
            if (!ring.enabled) return;
            ring.transform.localScale = Vector3.one * Mathf.Lerp(endRadius, startRadius, fade);
            Color color = whiteStart ? Color.Lerp(NightUi.Accent, Color.white, fade) : NightUi.Accent;
            color.a = fade;
            SetTint(ring, color);
        }

        // SetPropertyBlock copies the values, so all renderers can reuse this one cached block and shared material.
        private void SetTint(Renderer renderer, Color color)
        {
            tint.SetColor(BaseColorId, color);
            tint.SetColor(EmissionColorId, new Color(color.r * 2f, color.g * 2f, color.b * 2f, 1f));
            renderer.SetPropertyBlock(tint);
        }

        private void HideAll()
        {
            if (rings != null)
                for (int i = 0; i < rings.Length; i++) rings[i].enabled = false;
            if (swingEffects != null) swingEffects.Hide();
            if (speedTrails != null) speedTrails.Hide();
        }

        private void OnDisable() => HideAll();

        private void OnDestroy()
        {
            if (swingEffects != null) swingEffects.Dispose();
            if (speedTrails != null) speedTrails.Dispose();
            if (effectsRoot != null) Destroy(effectsRoot);
            if (material != null) Destroy(material);
        }
    }
}
