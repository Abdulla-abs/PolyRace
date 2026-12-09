using System;
using UnityEngine;

namespace Wpsky.Pose
{
    /// <summary>Physical phone seat, independent of camera participants. Motion v2 automatic-collection source preview.</summary>
    public readonly struct MotionFrame
    {
        public int PlayerSlot { get; }
        public bool IsValid { get; }
        public float RelativeTiltDegrees { get; }
        public long Sequence { get; }
        public MotionFrame(int playerSlot, bool isValid, float relativeTiltDegrees, long sequence)
        {
            if (playerSlot < 1 || playerSlot > 2) throw new ArgumentOutOfRangeException(nameof(playerSlot));
            if (sequence < 0) throw new ArgumentOutOfRangeException(nameof(sequence));
            if (float.IsNaN(relativeTiltDegrees) || float.IsInfinity(relativeTiltDegrees) ||
                (isValid && (relativeTiltDegrees < -180f || relativeTiltDegrees >= 180f)) ||
                (!isValid && relativeTiltDegrees != 0f)) throw new ArgumentOutOfRangeException(nameof(relativeTiltDegrees));
            PlayerSlot = playerSlot; IsValid = isValid;
            RelativeTiltDegrees = relativeTiltDegrees; Sequence = sequence;
        }
    }

    internal interface IVirtualPadMotionTransport
    {
        bool IsSupported { get; }
        bool SetRequested(int playerSlot, bool requested);
        MotionFrame Read(int playerSlot);
    }

    /// <summary>Unity main-thread polling; no GameInputSession, camera enrollment or Input.gyro dependency.</summary>
    public static class VirtualPadMotion
    {
        static IVirtualPadMotionTransport transport = new Internal.AndroidVirtualPadMotionTransport();
        static readonly MotionFrame[] cached = new MotionFrame[2];
        static readonly int[] cachedAt = { -1, -1 };
        public static bool IsSupported { get { return transport.IsSupported; } }

        /// <summary>Requests collection for this seat. Acceptance does not imply a valid sensor sample.</summary>
        public static bool SetMotionRequested(int playerSlot, bool requested)
        {
            if (playerSlot < 1 || playerSlot > 2) throw new ArgumentOutOfRangeException(nameof(playerSlot));
            bool accepted = transport.SetRequested(playerSlot, requested);
            cachedAt[playerSlot - 1] = -1;
            return accepted;
        }

        public static bool TryRead(int playerSlot, out MotionFrame frame)
        {
            if (playerSlot < 1 || playerSlot > 2) throw new ArgumentOutOfRangeException(nameof(playerSlot));
            int index = playerSlot - 1;
            if (cachedAt[index] != Time.frameCount) {
                cached[index] = transport.Read(playerSlot);
                cachedAt[index] = Time.frameCount;
            }
            frame = cached[index];
            return frame.IsValid;
        }

        public static float MapSteering(MotionFrame frame, float deadZoneDegrees, float fullScaleDegrees, float exponent)
        {
            if (!Finite(deadZoneDegrees) || deadZoneDegrees < 0f) throw new ArgumentOutOfRangeException(nameof(deadZoneDegrees));
            if (!Finite(fullScaleDegrees) || fullScaleDegrees <= deadZoneDegrees) throw new ArgumentOutOfRangeException(nameof(fullScaleDegrees));
            if (!Finite(exponent) || exponent <= 0f) throw new ArgumentOutOfRangeException(nameof(exponent));
            if (!frame.IsValid) return 0f;
            float x = Mathf.Clamp01((Mathf.Abs(frame.RelativeTiltDegrees) - deadZoneDegrees) / (fullScaleDegrees - deadZoneDegrees));
            return Mathf.Sign(frame.RelativeTiltDegrees) * Mathf.Pow(x, exponent);
        }
        static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }

        // Editor tests may inject a transport; production never synthesizes phone readings.
        internal static void SetTransport(IVirtualPadMotionTransport value)
        {
            transport = value ?? new Internal.AndroidVirtualPadMotionTransport();
            cachedAt[0] = cachedAt[1] = -1;
        }
    }
}
