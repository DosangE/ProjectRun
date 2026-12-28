using UnityEngine;

namespace ProtoHarness.ChainRush.Visuals
{
    // Presentation only: faces the body along the heading and leans it from motor state. The motor never touches
    // visuals, so it can run headless. Only the body turns: the root carries the physics capsule, and turning it
    // between ticks changes the physics results by an ULP, which breaks bit-for-bit replay and rollback.
    // Runs before RunnerAnimation (120) and GrappleController (150) so the hand-mounted chain sees this frame's lean.
    [DefaultExecutionOrder(100)]
    public sealed class RunnerTilt : MonoBehaviour
    {
        // Time constant (1/e decay) for smoothing rollback position corrections on the visual model only (PROPOSAL_M7 8-14 (8)).
        public const float SmoothTimeSeconds = 0.1f;
        private const float VisualOffsetEpsilonSqr = 1e-8f;

        [SerializeField] private RunnerMotor motor;
        [SerializeField] private Transform body;
        private Vector3 restLocalPosition;
        private Vector3 visualOffset;
        private bool visualOffsetApplied;
        private float swingBlend;
        private float insideSign = 1f;
        // The body's renderers that were showing at Start (after every Awake, so after RunnerLook picked the face), which
        // the respawn blink turns off and on (RespawnLook). The model's faces are not among them: the blink hides the
        // selected face by itself (RunnerVisual.SetFaceShown), so a face hidden for the look never comes back on.
        // Renderers made later (the chain's mesh) or hidden by their owner then are never touched.
        private Renderer[] blinking;
        private RunnerVisual visual;
        private bool blinkHidden;
        private StateEdge respawn;

        // The runner's visual model (also what a network race copies to draw the other racer, RemoteGhost).
        public Transform Body => body;
        // Whether the respawn blink has the model hidden right now.
        public bool BlinkHidden => blinkHidden;
        // Remaining world-space offset applied to the visual model only; never touches the physics root.
        public Vector3 VisualOffset => visualOffset;

        private void Awake()
        {
            if (motor == null || body == null)
            {
                Debug.LogError("RunnerTilt: motor and body must be assigned.", this);
                enabled = false;
                return;
            }
            restLocalPosition = body.localPosition;
        }

        // Shifts only the visual model by `worldDelta` so a rollback jump eases out over SmoothTimeSeconds.
        public void AddVisualOffset(Vector3 worldDelta)
        {
            if (float.IsNaN(worldDelta.x) || float.IsInfinity(worldDelta.x)
                || float.IsNaN(worldDelta.y) || float.IsInfinity(worldDelta.y)
                || float.IsNaN(worldDelta.z) || float.IsInfinity(worldDelta.z))
                throw new System.ArgumentException("RunnerTilt: visual offset must be finite.", nameof(worldDelta));
            visualOffset += worldDelta;
            if (visualOffset.sqrMagnitude < VisualOffsetEpsilonSqr) ClearVisualOffset();
            else ApplyVisualOffset();
        }

        // Snaps the visual model back to the physics root immediately (respawn, reset, or disable).
        public void ClearVisualOffset()
        {
            visualOffset = Vector3.zero;
            if (!visualOffsetApplied) return;
            visualOffsetApplied = false;
            if (body != null) body.localPosition = restLocalPosition;
        }

        private void ApplyVisualOffset()
        {
            if (body == null) return;
            Vector3 restWorld = body.parent != null ? body.parent.TransformPoint(restLocalPosition) : restLocalPosition;
            body.position = restWorld + visualOffset;
            visualOffsetApplied = true;
        }

        // Start, not Awake: RaceAssembler dresses the model in its look in its Awake, and which renderers show depends on it.
        private void Start()
        {
            visual = body.GetComponentInChildren<RunnerVisual>(true);
            Renderer[] all = body.GetComponentsInChildren<Renderer>(true);
            int showing = 0;
            for (int i = 0; i < all.Length; i++)
            {
                bool face = visual != null && (all[i] == visual.ClosedFace || all[i] == visual.OpenFace);
                if (all[i].enabled && !face) all[showing++] = all[i];
            }
            blinking = new Renderer[showing];
            System.Array.Copy(all, blinking, showing);
        }

        // Motor state only changes on ticks, so recomputing every frame yields the tick's value.
        // World rotation, so a root already turned in the scene (the circuit's start line) is not added on top.
        // A corner swing slews the body into the curve like a drifting kart (SwingLook), blended in and out.
        private void LateUpdate()
        {
            bool swinging = motor.IsSwinging;
            if (swinging) insideSign = SwingLook.InsideSign(motor.transform.position, motor.Heading, motor.SwingAnchor);
            swingBlend = SwingLook.Blend(swingBlend, swinging, Time.deltaTime);
            float slip = insideSign * SwingLook.SlipAngle * swingBlend;
            body.rotation = Quaternion.Euler(0f, motor.Heading + slip, 0f) * Evaluate(motor.Velocity, motor.Steer);
            if (visualOffsetApplied)
            {
                float dt = Time.deltaTime;
                if (dt > 0f) visualOffset *= Mathf.Exp(-dt / SmoothTimeSeconds);
                if (visualOffset.sqrMagnitude < VisualOffsetEpsilonSqr) ClearVisualOffset();
                else ApplyVisualOffset();
            }
            bool held = motor.IsRespawning;
            respawn.Update(held, Time.time);
            SetBlinkHidden(held && !RespawnLook.Shown(respawn.Since(Time.time)));
        }

        // A model never stays hidden or offset because this stopped mid-blink or mid-correction.
        private void OnDisable()
        {
            if (blinking != null) SetBlinkHidden(false);
            ClearVisualOffset();
        }

        private void SetBlinkHidden(bool hidden)
        {
            if (hidden == blinkHidden) return;
            blinkHidden = hidden;
            for (int i = 0; i < blinking.Length; i++) blinking[i].enabled = !hidden;
            if (visual != null) visual.SetFaceShown(!hidden);
        }

        public static Quaternion Evaluate(Vector3 velocity, float steer)
            => Quaternion.Euler(velocity.y * -0.9f, steer * 12f, steer * -16f);
    }
}
