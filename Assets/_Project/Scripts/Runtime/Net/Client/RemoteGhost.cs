using System;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Visuals;
using ProtoHarness.Net.Protocol;
using UnityEngine;

namespace ProtoHarness.Net.Client
{
    // Shows another racer as a copy of the local runner's model dressed in that racer's own look (RunnerLook), following
    // a RemoteInterpolator. Before the first message arrives it stands Idle on its start grid pose. The copy has no
    // collider and creates no audio, effects or chain line; the local simulation never reads it. Its Animator is driven
    // in Update at order 120 (after RaceClient at 50 and before Unity's internal animation update, matching
    // RunnerAnimation) with the shared RunnerAnimation.SelectPose / PlaybackSpeed rules; the root stays upright while
    // the body turns to the received heading with SwingLook slip and RunnerTilt lean, and blinks during respawn with
    // RespawnLook. Once that racer's run has ended or it has left, Hide switches it off for good.
    [DefaultExecutionOrder(120)]
    public sealed class RemoteGhost : MonoBehaviour
    {
        private RemoteInterpolator interpolator;
        private Transform body;
        private Transform copyTransform;
        private RunnerVisual visual;
        private Animator animator;
        private Renderer[] blinking;
        private Quaternion bodyRotation = Quaternion.identity;
        private RunnerAnimation.Pose currentPose = RunnerAnimation.Pose.Idle;
        private bool hasPosition;
        private float clock;
        private float landUntil;
        private float bumpUntil;
        private bool wasGrounded;
        private byte lastBump;
        private float swingBlend;
        private float insideSign = 1f;
        private StateEdge respawn;
        private bool blinkHidden;
        private float shownTick;
        private float stillFor;
        // How long the display clock may stand (messages late or stopped) before the model stops mid-stride with it.
        private const float StillSeconds = 0.25f;

        public Vector3 Position => body != null ? body.position : default;
        public bool HasPosition => hasPosition;
        // False once hidden; the model then stays where it was and no longer follows.
        public bool Visible => body != null && body.gameObject.activeSelf;
        public RunnerAnimation.Pose CurrentPose => currentPose;
        public bool BlinkHidden => blinkHidden;
        public Animator Animator => animator;
        public RunnerVisual Visual => visual;
        public Transform Model => copyTransform;

        // model: the local runner's visual (RunnerTilt.Body). Stands at the origin facing forward until the first message.
        public void Initialize(RemoteInterpolator interpolator, Transform model)
            => Initialize(interpolator, model, null, new Pose(Vector3.zero, Quaternion.identity));

        // model: the local runner's visual (RunnerTilt.Body). profile: the remote racer's profile whose Look is applied
        // (null or Look-less keeps the copied model, matching RaceAssembler). startPose: where the ghost stands Idle
        // before the first message arrives.
        public void Initialize(RemoteInterpolator interpolator, Transform model, RunnerProfile profile, Pose startPose)
        {
            if (interpolator == null) throw new ArgumentNullException(nameof(interpolator));
            if (model == null) throw new ArgumentNullException(nameof(model));
            if (body != null) throw new InvalidOperationException("RemoteGhost: already initialized.");
            if (!IsFinite(startPose.position)) throw new ArgumentException("RemoteGhost: start position must be finite.", nameof(startPose));
            if (!IsValidRotation(startPose.rotation)) throw new ArgumentException("RemoteGhost: start rotation must be a valid quaternion.", nameof(startPose));
            RunnerVisual sourceVisual = model.GetComponentInChildren<RunnerVisual>(true);
            if (sourceVisual == null || sourceVisual.Animator == null)
                throw new ArgumentException("RemoteGhost: the model has no RunnerVisual with an Animator.", nameof(model));
            RunnerVisual wantedLook = null;
            if (profile != null && profile.Look != null)
            {
                wantedLook = profile.Look.GetComponentInChildren<RunnerVisual>(true);
                if (wantedLook == null)
                    throw new ArgumentException($"RemoteGhost: the look '{profile.Look.name}' has no RunnerVisual.", nameof(profile));
                if (!wantedLook.TryValidate(out string lookError))
                    throw new ArgumentException(lookError, nameof(profile));
            }

            // OpenFaceSelected is not serialized, so Instantiate triggers Awake and defaults the copy to the closed face.
            bool openFace = sourceVisual.OpenFaceSelected;
            Transform root = new GameObject("Remote racer").transform;
            try
            {
                root.SetParent(transform, false);
                root.SetPositionAndRotation(startPose.position, Quaternion.identity);
                GameObject copy = Instantiate(model.gameObject, root, false);
                copy.name = model.name;
                Transform copiedModel = copy.transform;
                copiedModel.localPosition = model.localPosition;
                copiedModel.localScale = model.localScale;
                copiedModel.rotation = startPose.rotation;
                copy.SetActive(true);
                RunnerVisual copiedVisual = copy.GetComponentInChildren<RunnerVisual>(true);
                if (copiedVisual == null || copiedVisual.Animator == null)
                    throw new InvalidOperationException("RemoteGhost: the copied model has no RunnerVisual with an Animator.");
                Animator copiedAnimator = copiedVisual.Animator;
                copiedAnimator.applyRootMotion = false;
                if (wantedLook != null) RunnerLook.Apply(copiedVisual, wantedLook, openFace);
                else copiedVisual.Select(openFace);

                // Visual only: it must never collide, even in the frame before the colliders are destroyed.
                foreach (Collider collider in copy.GetComponentsInChildren<Collider>(true))
                {
                    collider.enabled = false;
                    Destroy(collider);
                }

                // Same respawn-blink renderer set as RunnerTilt: enabled non-face renderers only; faces go via SetFaceShown.
                Renderer[] all = copy.GetComponentsInChildren<Renderer>(true);
                int showing = 0;
                for (int i = 0; i < all.Length; i++)
                {
                    bool face = all[i] == copiedVisual.ClosedFace || all[i] == copiedVisual.OpenFace;
                    if (all[i].enabled && !face) all[showing++] = all[i];
                }
                blinking = new Renderer[showing];
                Array.Copy(all, blinking, showing);

                this.interpolator = interpolator;
                body = root;
                copyTransform = copiedModel;
                visual = copiedVisual;
                animator = copiedAnimator;
                bodyRotation = startPose.rotation;
                currentPose = RunnerAnimation.Pose.Idle;
                animator.speed = 1f;
                animator.SetInteger(RunnerAnimation.StateParameter, (int)RunnerAnimation.Pose.Idle);
                animator.SetFloat(RunnerAnimation.SpeedParameter, 1f);
            }
            finally
            {
                if (body == null) Destroy(root.gameObject);
            }
        }

        // The racer's run has ended: its last position is no longer where it is. Safe to call again.
        public void Hide()
        {
            if (body == null) throw new InvalidOperationException("RemoteGhost: call Initialize before Hide.");
            SetBlinkHidden(false);
            body.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (blinking != null) SetBlinkHidden(false);
        }

        private void Update()
        {
            if (interpolator == null || !Visible) return;
            float dt = Time.deltaTime;
            interpolator.Advance(dt, 1f / Ticks.Seconds);
            if (!interpolator.TryEvaluate(out Vector3 position, out RemoteState state)) return;

            clock += dt;
            // Without new messages the racer stays where it is; its legs must not run on there.
            stillFor = hasPosition && interpolator.DisplayTick == shownTick ? stillFor + dt : 0f;
            shownTick = interpolator.DisplayTick;
            animator.speed = stillFor > StillSeconds ? 0f : 1f;
            bool grounded = (state.Status & RemoteState.Flags.Grounded) != 0;
            bool swinging = (state.Status & RemoteState.Flags.Swinging) != 0;
            bool grappling = (state.Status & RemoteState.Flags.Grappling) != 0;
            bool boosting = (state.Status & RemoteState.Flags.Boosting) != 0;
            bool respawning = (state.Status & RemoteState.Flags.Respawning) != 0;

            if (!hasPosition)
            {
                // First received state sets the baseline: neither landing nor bump plays on it.
                wasGrounded = grounded;
                lastBump = state.Bump;
                hasPosition = true;
            }
            else
            {
                if (grounded && !wasGrounded) landUntil = clock + RunnerAnimation.LandSeconds;
                wasGrounded = grounded;
                if (state.Bump != lastBump)
                {
                    bumpUntil = clock + RunnerAnimation.BumpSeconds;
                    lastBump = state.Bump;
                }
            }

            RunnerAnimation.Pose next = RunnerAnimation.SelectPose(
                respawning, clock < bumpUntil, swinging, grappling, grounded, clock < landUntil, boosting, state.ForwardSpeed);
            SetPose(next, RunnerAnimation.PlaybackSpeed(next, state.ForwardSpeed));

            body.position = position;
            if (swinging) insideSign = (state.Status & RemoteState.Flags.InsideRight) != 0 ? 1f : -1f;
            swingBlend = SwingLook.Blend(swingBlend, swinging, dt);
            float slip = insideSign * SwingLook.SlipAngle * swingBlend;
            bodyRotation = Quaternion.Euler(0f, state.Heading + slip, 0f)
                * RunnerTilt.Evaluate(new Vector3(0f, state.VerticalSpeed, 0f), state.Steer);
            copyTransform.rotation = bodyRotation;

            respawn.Update(respawning, clock);
            SetBlinkHidden(respawning && !RespawnLook.Shown(respawn.Since(clock)));
        }

        // Reapply body rotation after Unity's internal animation update, matching RunnerTilt.LateUpdate.
        private void LateUpdate()
        {
            if (copyTransform != null && Visible) copyTransform.rotation = bodyRotation;
        }

        private void SetPose(RunnerAnimation.Pose pose, float playbackSpeed)
        {
            if (pose != currentPose)
            {
                currentPose = pose;
                animator.SetInteger(RunnerAnimation.StateParameter, (int)pose);
            }
            animator.SetFloat(RunnerAnimation.SpeedParameter, playbackSpeed);
        }

        private void SetBlinkHidden(bool hidden)
        {
            if (hidden == blinkHidden) return;
            blinkHidden = hidden;
            for (int i = 0; i < blinking.Length; i++) blinking[i].enabled = !hidden;
            if (visual != null) visual.SetFaceShown(!hidden);
        }

        private static bool IsFinite(Vector3 value)
            => !float.IsNaN(value.x) && !float.IsInfinity(value.x)
            && !float.IsNaN(value.y) && !float.IsInfinity(value.y)
            && !float.IsNaN(value.z) && !float.IsInfinity(value.z);

        private static bool IsValidRotation(Quaternion value)
        {
            float lengthSquared = value.x * value.x + value.y * value.y + value.z * value.z + value.w * value.w;
            return lengthSquared > 0f && !float.IsInfinity(lengthSquared);
        }
    }
}
