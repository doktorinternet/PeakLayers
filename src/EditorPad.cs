using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Zorro.ControllerSupport;
using Zorro.Core;

namespace PeakLayers
{
    /// <summary>
    /// The controller while the passport is open. The game uses A, X, B, Start, the left stick and the d-pad there, so this
    /// only reads what is left: right stick, triggers, shoulders and Y. The right stick also moves between buttons in all of
    /// the game's menus, which is held back while it moves an item.
    /// </summary>
    internal sealed class EditorPad
    {
        // As the game writes them in its own texts. The same numbers fit the sprites of every kind of controller.
        public const string A = "<sprite=0 tint=1>", Y = "<sprite=3 tint=1>", Shoulders = "<sprite=4 tint=1> <sprite=5 tint=1>",
            Triggers = "<sprite=6 tint=1> <sprite=7 tint=1>", RightStick = "<sprite=17 tint=1>";

        private const float Released = 0.1f;

        private bool _listening;
        private bool _claimsStick;
        private bool _ready;
        private EventSystem _muted; // Set while its navigation is held back.

        public Vector2 Stick { get; private set; }
        /// <summary>Right trigger minus left.</summary>
        public float Triggered { get; private set; }
        /// <summary>1 for the right shoulder, -1 for the left. Both together are the game's push-to-talk, and give 0.</summary>
        public float Shoulder { get; private set; }
        public bool YPressed { get; private set; }

        public static bool InUse => Gamepad.current != null && InputHandler.GetCurrentUsedInputScheme() == InputScheme.Gamepad;

        /// <summary>The button pictures for the controller in use, chosen like the game does.</summary>
        public static TMP_SpriteAsset Sprites()
        {
            InputSpriteData data = SingletonAsset<InputSpriteData>.Instance;
            ControllerIconSetting setting = GameHandler.Instance.SettingsHandler.GetSetting<ControllerIconSetting>();
            if (setting.Value == ControllerIconSetting.IconMode.Style2) return data.ps5Sprites;
            if (setting.Value != ControllerIconSetting.IconMode.Auto) return data.xboxSprites;
            switch (InputHandler.GetGamepadType())
            {
                case GamepadType.Dualshock:
                case GamepadType.Dualsense: return data.ps5Sprites;
                case GamepadType.Switch: return data.switchSprites;
                default: return data.xboxSprites;
            }
        }

        /// <summary>Call when the passport opens. The right trigger does that, and must not rotate anything until released.</summary>
        public void Start()
        {
            _ready = false;
            if (_listening) return;
            _listening = true;
            // Runs before the game's menus handle the same input.
            InputSystem.onAfterUpdate += HoldBackNavigation;
        }

        /// <summary>Call when the passport closes. Gives the right stick back to the menus.</summary>
        public void Stop()
        {
            Clear();
            _claimsStick = false;
            Mute(false);
            if (!_listening) return;
            _listening = false;
            InputSystem.onAfterUpdate -= HoldBackNavigation;
        }

        /// <summary>Call every frame while the passport is open.</summary>
        /// <param name="claimsStick">Whether the right stick is for items now, instead of for moving between buttons.</param>
        public void Read(bool claimsStick)
        {
            Clear();
            _claimsStick = claimsStick;
            if (!InUse) return;
            Gamepad pad = Gamepad.current;
            Vector2 stick = pad.rightStick.ReadValue(); // Already has a dead zone.
            float left = pad.leftTrigger.ReadValue(), right = pad.rightTrigger.ReadValue();
            if (left < Released) left = 0f;
            if (right < Released) right = 0f;
            if (!_ready) _ready = stick == Vector2.zero && left == 0f && right == 0f;
            if (!_ready) return;
            Stick = stick * stick.magnitude; // Finer control near the middle.
            Triggered = right * right - left * left;
            Shoulder = (pad.rightShoulder.isPressed ? 1f : 0f) - (pad.leftShoulder.isPressed ? 1f : 0f);
            YPressed = pad.buttonNorth.wasPressedThisFrame;
        }

        private void Clear()
        {
            Stick = Vector2.zero;
            Triggered = Shoulder = 0f;
            YPressed = false;
        }

        private void HoldBackNavigation()
        {
            Mute(_claimsStick && InUse && Gamepad.current.rightStick.ReadValue() != Vector2.zero);
        }

        private void Mute(bool mute)
        {
            if (mute == (_muted != null)) return;
            if (mute)
            {
                EventSystem current = EventSystem.current;
                if (current == null || !current.sendNavigationEvents) return; // Not ours to switch back on.
                _muted = current;
                _muted.sendNavigationEvents = false;
            }
            else
            {
                _muted.sendNavigationEvents = true;
                _muted = null;
            }
        }
    }
}
