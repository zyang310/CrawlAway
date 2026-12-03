using System;
using UnityEngine;

namespace EscapeKitchen.Stealth
{
    /// <summary>A sound the monster could hear.</summary>
    public readonly struct Noise
    {
        /// <summary>Where it happened.</summary>
        public readonly Vector3 Position;
        /// <summary>How far away it can be heard, in metres.</summary>
        public readonly float Radius;
        /// <summary>What made it (a squeaky toy, a thrown block). May be null.</summary>
        public readonly GameObject Source;
        /// <summary>Time.time when it happened.</summary>
        public readonly float Time;

        public Noise(Vector3 position, float radius, GameObject source, float time)
        {
            Position = position;
            Radius = radius;
            Source = source;
            Time = time;
        }

        /// <summary>True if someone standing at <paramref name="listener"/> is close enough to hear it.</summary>
        public bool IsAudibleFrom(Vector3 listener) => (listener - Position).sqrMagnitude <= Radius * Radius;
    }

    /// <summary>
    /// The game's "something made a noise" channel. Anything noisy (NoiseMaker on a squeaky toy,
    /// a falling object, the player) calls <see cref="Emit"/>; the monster subscribes to
    /// <see cref="Emitted"/> and walks over to investigate the ones it can hear.
    /// </summary>
    public static class NoiseEvents
    {
        /// <summary>Raised for every noise, wherever it is. Check <see cref="Noise.IsAudibleFrom"/>.</summary>
        public static event Action<Noise> Emitted;

        /// <summary>The most recent noise (check <see cref="HasNoise"/> first), for AI that polls instead of subscribing.</summary>
        public static Noise Last { get; private set; }
        public static bool HasNoise { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Emitted = null;
            Last = default;
            HasNoise = false;
        }

        /// <summary>Report a noise at <paramref name="position"/> that carries <paramref name="radius"/> metres.</summary>
        public static void Emit(Vector3 position, float radius, GameObject source = null)
        {
            if (radius <= 0f) return;
            var noise = new Noise(position, radius, source, UnityEngine.Time.time);
            Last = noise;
            HasNoise = true;
            Emitted?.Invoke(noise);
        }
    }
}
