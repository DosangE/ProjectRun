using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProtoHarness.ChainRush.Flow.Maker
{
    // Free camera for the in-game track maker (circuit maker 2-B): right-drag to look, middle-drag (or Shift+right)
    // to pan, wheel to zoom, WASD/QE to fly, 1/2/3 for top/isometric/start presets, F to focus. Uses Input System only.
    public sealed class TrackEditorCamera
    {
        private const float BaseMoveSpeed = 65f;
        private const float FastMultiplier = 2.5f;
        private const float LookSensitivity = 0.22f;
        private const float PanSensitivity = 0.2f;
        private const float ZoomSpeed = 14f;
        private const float MinPitch = -85f;
        private const float MaxPitch = 85f;

        private readonly Camera camera;
        private Vector3 position;
        private float yaw;
        private float pitch;

        public TrackEditorCamera(Camera camera)
        {
            this.camera = camera ?? throw new ArgumentNullException(nameof(camera));
            SetIsometric(Vector3.zero, 120f);
        }

        public Vector3 Position => position;
        public float Yaw => yaw;
        public float Pitch => pitch;

        public void SetTopDown(Vector3 center, float radius)
        {
            float height = Mathf.Max(60f, radius * 2.1f);
            position = new Vector3(center.x, center.y + height, center.z - 0.1f);
            yaw = 0f;
            pitch = 85f;
            Apply();
        }

        public void SetIsometric(Vector3 center, float radius)
        {
            float dist = Mathf.Max(70f, radius * 1.45f);
            position = center + new Vector3(-dist * 0.65f, dist * 0.85f, -dist * 0.65f);
            LookAt(center);
        }

        public void SetStartLine()
        {
            position = new Vector3(0f, 7f, -18f);
            yaw = 0f;
            pitch = 14f;
            Apply();
        }

        public void FocusOn(Vector3 target, float distance = 55f)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 forward = rot * Vector3.forward;
            position = target - forward * Mathf.Max(15f, distance);
            Apply();
        }

        public void Tick(float dt, bool pointerOverUi, bool typingText, Vector3 boundsCenter, float boundsRadius, Vector3 focusPoint)
        {
            if (dt <= 0f) return;
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            bool shift = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
            bool changed = false;

            if (mouse != null && !pointerOverUi)
            {
                Vector2 delta = mouse.delta.ReadValue();
                if (mouse.middleButton.isPressed || (shift && mouse.rightButton.isPressed))
                {
                    if (delta.sqrMagnitude > 0f)
                    {
                        Transform tr = camera.transform;
                        float panScale = PanSensitivity * (shift ? FastMultiplier : 1f);
                        position += (-tr.right * delta.x - tr.up * delta.y) * panScale;
                        changed = true;
                    }
                }
                else if (mouse.rightButton.isPressed)
                {
                    if (delta.sqrMagnitude > 0f)
                    {
                        yaw += delta.x * LookSensitivity;
                        pitch = Mathf.Clamp(pitch - delta.y * LookSensitivity, MinPitch, MaxPitch);
                        changed = true;
                    }
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    float step = Mathf.Sign(scroll) * ZoomSpeed * (shift ? FastMultiplier : 1f);
                    position += camera.transform.forward * step;
                    changed = true;
                }
            }

            if (keyboard != null && !typingText)
            {
                Vector3 move = Vector3.zero;
                Transform tr = camera.transform;
                if (keyboard.wKey.isPressed) move += tr.forward;
                if (keyboard.sKey.isPressed) move -= tr.forward;
                if (keyboard.dKey.isPressed) move += tr.right;
                if (keyboard.aKey.isPressed) move -= tr.right;
                if (keyboard.eKey.isPressed) move += Vector3.up;
                if (keyboard.qKey.isPressed) move -= Vector3.up;
                if (move.sqrMagnitude > 0f)
                {
                    float speed = BaseMoveSpeed * (shift ? FastMultiplier : 1f);
                    position += move.normalized * (speed * dt);
                    changed = true;
                }

                if (keyboard.digit1Key.wasPressedThisFrame) { SetTopDown(boundsCenter, boundsRadius); return; }
                if (keyboard.digit2Key.wasPressedThisFrame) { SetIsometric(boundsCenter, boundsRadius); return; }
                if (keyboard.digit3Key.wasPressedThisFrame) { SetStartLine(); return; }
                if (keyboard.fKey.wasPressedThisFrame) { FocusOn(focusPoint); return; }
            }

            if (changed) Apply();
        }

        private void LookAt(Vector3 target)
        {
            Vector3 dir = target - position;
            if (dir.sqrMagnitude < 1e-4f)
            {
                Apply();
                return;
            }
            dir.Normalize();
            yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg, MinPitch, MaxPitch);
            Apply();
        }

        private void Apply()
        {
            camera.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
        }
    }
}
