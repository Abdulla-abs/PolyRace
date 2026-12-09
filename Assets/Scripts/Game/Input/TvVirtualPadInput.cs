using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Wpsky.Pose;

namespace Game.Input
{
    // The host owns routing, seats and stale-input clearing. This single-player game reads seat 1 only.
    public sealed class TvVirtualPadInput : MonoBehaviour
    {
        public bool Connected { get; private set; }
        public bool OwnsRacerInput { get; private set; }
        public int Keys { get; private set; }
        public int Hat { get; private set; } = 15;
        public float Steering { get; private set; }
        public Gamepad Device { get; private set; }
        bool suspended;
        GamepadState lastState;
        bool statePublished;
        float nextLogAt;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaClass host;
        bool hostMissingLogged;
        float retryHostAt;
        float nextCapabilityAt;
        bool motionSupported;
        bool motionRequested;

        void OnEnable() { InputSystem.onBeforeUpdate += Poll; }
        void OnDisable()
        {
            InputSystem.onBeforeUpdate -= Poll;
            ReleaseMotion();
            Clear();
            if (Device != null) InputSystem.RemoveDevice(Device);
            Device = null;
            if (host != null) host.Dispose();
            host = null;
        }

        void ReleaseMotion()
        {
            if (!motionRequested) return;
            bool accepted = VirtualPadMotion.SetMotionRequested(1, false);
            motionRequested = false;
            nextCapabilityAt = 0f;
            Debug.Log("[POLYRACE_PAD] motion_request slot=1 requested=false accepted=" + accepted);
        }

        void Poll()
        {
            // Never publish device input from an Editor, fixed, or before-render update.
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (suspended) { Clear(); return; }
            if (host == null && Time.unscaledTime < retryHostAt) return;
            try
            {
                if (host == null) host = new AndroidJavaClass("com.wpsky.android.game.runtime.RemoteInputSnapshot");
                bool connected = host.CallStatic<bool>("isPlayerConnected", 1);
                int keys = 0, hat = 15;
                if (connected)
                {
                    // Only accept a consistent snapshot if the host callback changed it during JNI reads.
                    int before = host.CallStatic<int>("getSequence", 1);
                    keys = host.CallStatic<int>("getUdpKeyStatus", 1);
                    hat = host.CallStatic<int>("getUdpHatStatus", 1);
                    if (before != host.CallStatic<int>("getSequence", 1)) return;
                }
                if (Connected != connected)
                {
                    Debug.Log("[POLYRACE_PAD] seat=1 connected=" + connected);
                    nextCapabilityAt = 0f;
                }
                Connected = connected;
                if (connected) OwnsRacerInput = true;
                Keys = connected ? keys : 0;
                Hat = connected ? hat : 15;
                if (Time.unscaledTime >= nextCapabilityAt)
                {
                    nextCapabilityAt = Time.unscaledTime + 2f;
                    motionSupported = VirtualPadMotion.IsSupported;
                    if (motionSupported && !motionRequested)
                    {
                        motionRequested = VirtualPadMotion.SetMotionRequested(1, true);
                        Debug.Log("[POLYRACE_PAD] motion_request slot=1 requested=true accepted=" + motionRequested);
                    }
                }
                MotionFrame motion = default(MotionFrame);
                bool valid = connected && motionSupported && VirtualPadMotion.TryRead(1, out motion);
                // Read regardless of button activity; tilt never becomes menu navigation.
                Steering = valid
                    ? VirtualPadMotion.MapSteering(motion, 2f, 60f, 1f) : 0f;
                if (connected && Device == null)
                    Device = InputSystem.AddDevice<Gamepad>("PolyRaceVirtualPad");
                Publish(BuildState(Keys, Hat));
                if (Time.unscaledTime >= nextLogAt)
                {
                    nextLogAt = Time.unscaledTime + 2f;
                    Debug.Log("[POLYRACE_PAD] seat=1 connected=" + connected +
                        " motionSupported=" + motionSupported + " requested=" + motionRequested + " valid=" + valid +
                        " sequence=" + motion.Sequence + " degrees=" + motion.RelativeTiltDegrees +
                        " keys=" + Keys + " hat=" + Hat + " steering=" + Steering +
                        " selected=" + (UnityEngine.EventSystems.EventSystem.current != null &&
                            UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject != null
                            ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.name : "none"));
                }
            }
            catch (AndroidJavaException error)
            {
                Clear();
                if (host != null) host.Dispose();
                host = null;
                retryHostAt = Time.unscaledTime + 2f;
                if (!hostMissingLogged)
                {
                    hostMissingLogged = true;
                    Debug.LogWarning("[POLYRACE_PAD] host snapshot unavailable: " + error.Message);
                }
            }
        }
#endif

        void OnApplicationPause(bool paused)
        {
            suspended = paused;
            if (paused)
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                ReleaseMotion();
#endif
                Clear();
            }
        }

        void Clear()
        {
            Connected = false;
            Keys = 0;
            Hat = 15;
            Steering = 0f;
            Publish(default(GamepadState));
        }

        void Publish(GamepadState state)
        {
            // Idle refreshes must not take focus away from mouse/keyboard or retrigger submit.
            if (Device == null || (statePublished && state.buttons == lastState.buttons &&
                state.leftStick == lastState.leftStick)) return;
            InputSystem.QueueStateEvent(Device, state);
            lastState = state;
            statePublished = true;
        }

        public bool TryReadRacerAction(InputAction action, out float value)
        {
            value = 0f;
            if (!OwnsRacerInput) return false;
            switch (action)
            {
                case InputAction.Steer: value = Steering; return true;
                case InputAction.Accelerate:
                case InputAction.Boost: value = (Keys & 1) != 0 ? 1f : 0f; return true;
                case InputAction.Brake: value = (Keys & 2) != 0 ? 1f : 0f; return true;
                default: return false;
            }
        }

        public static GamepadState BuildState(int keys, int hat)
        {
            var state = new GamepadState()
                .WithButton(GamepadButton.South, (keys & 1) != 0)
                .WithButton(GamepadButton.East, (keys & 2) != 0)
                // Phone MENU uses Select (bit 10); both MENU and START open the existing pause flow.
                .WithButton(GamepadButton.Start, (keys & ((1 << 10) | (1 << 11))) != 0);
            state.leftStick = HatVector(hat);
            return state;
        }

        public static Vector2 HatVector(int hat)
        {
            switch (hat)
            {
                case 0: return Vector2.up;
                case 1: return new Vector2(1, 1);
                case 2: return Vector2.right;
                case 3: return new Vector2(1, -1);
                case 4: return Vector2.down;
                case 5: return new Vector2(-1, -1);
                case 6: return Vector2.left;
                case 7: return new Vector2(-1, 1);
                default: return Vector2.zero;
            }
        }
    }
}
