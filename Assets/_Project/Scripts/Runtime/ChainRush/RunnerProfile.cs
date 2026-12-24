using ProtoHarness.ChainRush.Track;
using UnityEngine;

namespace ProtoHarness.ChainRush
{
    // One runner's character (DESIGN.md §5-1 M2, DECISIONS 2026-10-19 "M2-b 러너 프로필"): scales on the runner values
    // saved in the scene's RunnerMotor, so a profile of all 1s runs exactly as the scene does (x * 1f is x).
    // RunnerMotor.Configure takes it before a run.
    [CreateAssetMenu(menuName = "ProtoHarness/ChainRush/Runner Profile")]
    public sealed class RunnerProfile : ScriptableObject
    {
        [SerializeField] private string displayName = "RUNNER";
        [Tooltip("Run speed and the booster speeds (slingshot pull and carry, empowered release).")]
        [SerializeField] private float topSpeedScale = 1f;
        [Tooltip("Grounded run acceleration.")]
        [SerializeField] private float accelerationScale = 1f;
        [Tooltip("How fast swinging fills the gauge: 1.2 fills a slot in 1/1.2 of the metres.")]
        [SerializeField] private float gaugeChargeScale = 1f;
        [Tooltip("For contact between runners (M7 C2). No effect until then.")]
        [SerializeField] private float weight = 1f;
        // Presentation only: RaceAssembler lends its two faces' meshes and materials to the race's runner model
        // (RunnerLook); the simulation never reads it. Empty means the scene's model as saved, by definition (not a fallback).
        [Tooltip("The runner's look: a model with a RunnerVisual on the same rig as the scene's runner model (Art/Models/Runner*.prefab, an instance of RunnerFlatFoot.fbx). Empty keeps the scene's model as saved.")]
        [SerializeField] private GameObject look;
        [Tooltip("The runner's main diagonal stripe in the lobby. Alpha must be 1.")]
        [SerializeField] private Color lobbyColor = Color.clear;
        [Tooltip("The runner's inner diagonal stripe in the lobby. Alpha must be 1.")]
        [SerializeField] private Color lobbyStripeColor = Color.clear;
        [Tooltip("The runner's selection and bar color in the lobby. Alpha must be 1.")]
        [SerializeField] private Color lobbyAccentColor = Color.clear;

        public string DisplayName => displayName;
        public float TopSpeedScale => topSpeedScale;
        public float AccelerationScale => accelerationScale;
        public float GaugeChargeScale => gaugeChargeScale;
        public float Weight => weight;
        public GameObject Look => look;
        public Color LobbyColor => lobbyColor;
        public Color LobbyStripeColor => lobbyStripeColor;
        public Color LobbyAccentColor => lobbyAccentColor;

        // Names, the model and lobby colors are presentation only and cannot change the simulation.
        public ulong StatsHash()
        {
            const ulong Domain = 0x317652454E4E5552UL; // "RUNNERv1"
            ulong hash = SeedHash.SplitMix64(Domain);
            hash = Mix(hash, topSpeedScale);
            hash = Mix(hash, accelerationScale);
            hash = Mix(hash, gaugeChargeScale);
            return Mix(hash, weight);
        }

        private static ulong Mix(ulong hash, float value)
        {
            if (value == 0f) value = 0f; // Normalize -0 as in TrackHash.
            return SeedHash.SplitMix64(hash ^ (uint)System.BitConverter.SingleToInt32Bits(value));
        }

        // Validates the display name and race values read by RunnerMotor.Configure.
        public bool TryValidate(out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(displayName)) error = $"RunnerProfile '{name}': a display name is required.";
            else if (!(topSpeedScale > 0f) || !(accelerationScale > 0f) || !(gaugeChargeScale > 0f) || !(weight > 0f))
                error = $"RunnerProfile '{name}': every scale and the weight must be positive.";
            return error == null;
        }

        public bool TryValidateLobbyColors(out string error)
        {
            string field = lobbyColor.a != 1f ? nameof(lobbyColor)
                : lobbyStripeColor.a != 1f ? nameof(lobbyStripeColor)
                : lobbyAccentColor.a != 1f ? nameof(lobbyAccentColor) : null;
            error = field == null ? null : $"RunnerProfile '{name}': {field} must have alpha 1.";
            return field == null;
        }

        private void OnValidate()
        {
            if (!TryValidate(out string error)) Debug.LogError(error, this);
            if (!TryValidateLobbyColors(out error)) Debug.LogError(error, this);
        }
    }
}
