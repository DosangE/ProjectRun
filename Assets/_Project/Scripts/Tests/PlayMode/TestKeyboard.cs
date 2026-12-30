using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ProtoHarness.Tests.PlayMode
{
    // A keyboard of the test's own that reaches the game wherever the focus is. Without the Game view's focus the input package
    // disables keyboards and hands their keys to the editor, so presses were lost whenever the editor was behind another window
    // (docs/DECISIONS.md 2026-12-30). It leaves both alone only with these two settings together; they are put back by Dispose,
    // and by the package itself when play ends.
    // Dispose in TearDown: when a nested coroutine throws, or on a timeout, the test runner never runs the finally (or using) of
    // the test around it.
    internal sealed class TestKeyboard : IDisposable
    {
        private readonly Keyboard before;
        private readonly Keyboard keyboard;
        private readonly InputSettings.BackgroundBehavior background;
        private readonly InputSettings.EditorInputBehaviorInPlayMode editorInput;
        private readonly bool focusedAtFirst;
        private Key[] held = Array.Empty<Key>();

        public TestKeyboard()
        {
            before = Keyboard.current;
            focusedAtFirst = Application.isFocused;
            InputSettings settings = InputSystem.settings;
            background = settings.backgroundBehavior;
            editorInput = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();
        }

        // From the next frame on these keys are down and no others; without any, all are let go.
        public void Hold(params Key[] keys)
        {
            held = keys;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        }

        // A frame or more after Hold: the game sees those keys down and no others. Without this, "the key does nothing" also passes
        // when the key never arrived, or was still down from the press before.
        public void AssertHeld()
        {
            string down = string.Join("+", keyboard.allKeys.Where(key => key != null && key.isPressed).Select(key => key.keyCode).OrderBy(key => key));
            string expected = string.Join("+", held.OrderBy(key => key));
            Assert.That(Keyboard.current == keyboard && down == expected, Is.True,
                $"The game should see '{expected}' down but sees '{down}': current keyboard {Keyboard.current?.name ?? "none"}, the test's {keyboard.name} (enabled {keyboard.enabled}), focused {Application.isFocused}.");
        }

        public void Dispose()
        {
            InputSettings settings = InputSystem.settings;
            settings.backgroundBehavior = background;
            settings.editorInputBehaviorInPlayMode = editorInput;
            InputSystem.RemoveDevice(keyboard);
            before?.MakeCurrent();
            TestContext.WriteLine($"test keyboard: focused {focusedAtFirst} at first, {Application.isFocused} at the end");
        }
    }
}
