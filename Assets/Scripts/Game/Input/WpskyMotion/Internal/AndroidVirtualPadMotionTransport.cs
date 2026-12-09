using System;
using System.Globalization;
using UnityEngine;

namespace Wpsky.Pose.Internal
{
    internal sealed class AndroidVirtualPadMotionTransport : IVirtualPadMotionTransport
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        [Serializable] sealed class WireFrame
        {
            public int playerSlot;
            public bool isValid;
            public double relativeTiltDegrees;
            public string sequence;
        }
        public bool IsSupported {
            get {
                try {
                    using (var host = new AndroidJavaClass("com.wpsky.android.game.runtime.RemoteMotionSnapshot"))
                        return host.CallStatic<bool>("isSupported");
                } catch (AndroidJavaException) { return false; }
            }
        }
        public bool SetRequested(int playerSlot, bool requested)
        {
            try {
                using (var host = new AndroidJavaClass("com.wpsky.android.game.runtime.RemoteMotionSnapshot"))
                    return host.CallStatic<bool>("setMotionRequested", playerSlot, requested);
            } catch (AndroidJavaException) { return false; }
        }
        public MotionFrame Read(int playerSlot)
        {
            try {
                using (var host = new AndroidJavaClass("com.wpsky.android.game.runtime.RemoteMotionSnapshot")) {
                    string raw = host.CallStatic<string>("readFrame", playerSlot);
                    var dto = JsonUtility.FromJson<WireFrame>(raw);
                    long sequence;
                    if (dto != null && dto.playerSlot == playerSlot &&
                        long.TryParse(dto.sequence, NumberStyles.None, CultureInfo.InvariantCulture, out sequence) && sequence >= 0) {
                        float angle = (float)dto.relativeTiltDegrees;
                        // A double just below 180 may round upward when converted to float.
                        if (dto.isValid && dto.relativeTiltDegrees < 180.0 && angle >= 180f) angle = 179.99998f;
                        return new MotionFrame(playerSlot, dto.isValid, angle, sequence);
                    }
                }
            } catch (AndroidJavaException) { }
              catch (ArgumentException) { }
            return new MotionFrame(playerSlot, false, 0f, 0);
        }
#else
        public bool IsSupported { get { return false; } }
        public bool SetRequested(int playerSlot, bool requested) { return false; }
        public MotionFrame Read(int playerSlot) { return new MotionFrame(playerSlot, false, 0f, 0); }
#endif
    }
}
