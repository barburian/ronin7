using Ronin7.Core;
using UnityEngine;
using UnityEngine.XR;

namespace Ronin7.Player
{
    /// <summary>Fire-and-forget controller haptics via the stable UnityEngine.XR device API.
    /// The amplitude is scaled by the player's Haptic Intensity setting (P6-02); 0 sends nothing.</summary>
    public static class Haptics
    {
        // Device lookup per node is cached (InputDevice is a struct) and re-fetched only once it goes invalid.
        private static InputDevice left, right;
        private static bool leftImpulse, rightImpulse;
        // SendHapticImpulse replaces what's playing, so a same-frame weak tick (sword impact 0.35) wiped a strong pulse
        // (posture break 1.0/0.2 s, blade clash 1.0/0.15 s). A weaker pulse now waits for the stronger one to end.
        private static float leftAmp, leftUntil, rightAmp, rightUntil;

        internal static bool ShouldSend(float amp, float now, float playingAmp, float playingUntil) =>
            now >= playingUntil || amp >= playingAmp;

        public static void Pulse(XRNode node, float amplitude, float duration)
        {
            amplitude = ComfortOptions.HapticAmplitude(amplitude, GameSettings.Active.HapticIntensity);
            if (!ComfortOptions.HapticAudible(amplitude)) return;

            if (node == XRNode.LeftHand) { if (Send(node, ref left, ref leftImpulse, ref leftAmp, ref leftUntil, amplitude, duration)) return; }
            else if (node == XRNode.RightHand) { if (Send(node, ref right, ref rightImpulse, ref rightAmp, ref rightUntil, amplitude, duration)) return; }
            else
            {
                var d = InputDevices.GetDeviceAtXRNode(node);
                if (d.isValid && d.TryGetHapticCapabilities(out var c) && c.supportsImpulse) d.SendHapticImpulse(0u, amplitude, duration);
            }
        }

        private static bool Send(XRNode node, ref InputDevice device, ref bool impulse, ref float playingAmp, ref float playingUntil, float amplitude, float duration)
        {
            float now = Time.unscaledTime;
            if (!ShouldSend(amplitude, now, playingAmp, playingUntil)) return true;
            if (!device.isValid)
            {
                device = InputDevices.GetDeviceAtXRNode(node);
                impulse = device.isValid && device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse;
            }
            if (impulse) { device.SendHapticImpulse(0u, amplitude, duration); playingAmp = amplitude; playingUntil = now + duration; }
            return true;
        }
    }
}
