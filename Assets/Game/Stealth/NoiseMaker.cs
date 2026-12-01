using EscapeKitchen.Interaction;
using EscapeKitchen.Player;
using UnityEngine;
using UnityEngine.Events;

namespace EscapeKitchen.Stealth
{
    /// <summary>
    /// Something that makes a noise the monster can hear: a squeaky toy that squeaks when the baby
    /// crawls into it or puts a hand on it, or a block that clacks when thrown and it lands.
    /// Plays a clip and reports the noise through <see cref="NoiseEvents"/>.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    [DisallowMultipleComponent]
    public class NoiseMaker : MonoBehaviour
    {
        [Tooltip("One is picked at random each time.")]
        [SerializeField] AudioClip[] clips = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] float volume = 0.9f;
        [SerializeField] Vector2 pitchRange = new Vector2(0.9f, 1.15f);
        [Tooltip("How far away the monster can hear it, in metres.")]
        [SerializeField] float noiseRadius = 6f;
        [Tooltip("Shortest time between two noises, in seconds.")]
        [SerializeField] float cooldown = 0.4f;

        [Header("What sets it off")]
        [Tooltip("The baby's body crawls into it.")]
        [SerializeField] bool whenBodyTouches = true;
        [Tooltip("A hand presses on it (a palm comes within this many metres of it). 0 = off.")]
        [SerializeField] float handReach = 0.04f;
        [Tooltip("It hits something at least this fast, in m/s (thrown, knocked off a table). 0 = off.")]
        [SerializeField] float impactSpeed = 1.2f;
        [Tooltip("Picking it up squeezes it (needs a Grabbable).")]
        [SerializeField] bool whenGrabbed = false;

        public UnityEvent onNoise = new UnityEvent();

        AudioSource _audio;
        Collider[] _colliders;
        Grabbable _grabbable;
        float _nextAllowed;
        bool _bodyTouching;
        bool _handTouching;

        void Reset()
        {
            var audio = GetComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.rolloffMode = AudioRolloffMode.Logarithmic;
            audio.minDistance = 0.4f;
            audio.maxDistance = 15f;
        }

        void Awake()
        {
            _audio = GetComponent<AudioSource>();
            _audio.playOnAwake = false;
            _colliders = GetComponentsInChildren<Collider>();
            _grabbable = GetComponent<Grabbable>();
        }

        void OnEnable()
        {
            if (_grabbable) _grabbable.onGrabbed.AddListener(OnGrabbed);
        }

        void OnDisable()
        {
            if (_grabbable) _grabbable.onGrabbed.RemoveListener(OnGrabbed);
        }

        void OnGrabbed(PlayerHand hand)
        {
            if (whenGrabbed) MakeNoise();
        }

        void Update()
        {
            if (_grabbable && _grabbable.IsHeld)
            {
                _bodyTouching = _handTouching = false;
                return;
            }

            if (whenBodyTouches)
            {
                bool touching = BodyTouches();
                if (touching && !_bodyTouching) MakeNoise();
                _bodyTouching = touching;
            }

            if (handReach > 0f)
            {
                bool touching = HandTouches();
                if (touching && !_handTouching) MakeNoise(0.8f);
                _handTouching = touching;
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            if (impactSpeed <= 0f) return;
            float speed = collision.relativeVelocity.magnitude;
            if (speed < impactSpeed) return;
            MakeNoise(Mathf.Clamp(speed / (impactSpeed * 2f), 0.5f, 1f));
        }

        /// <summary>Squeak/clack now (if the cooldown allows) and tell the monster.</summary>
        /// <param name="strength">0-1: scales the volume and how far it carries.</param>
        public void MakeNoise(float strength = 1f)
        {
            if (Time.time < _nextAllowed) return;
            _nextAllowed = Time.time + cooldown;
            strength = Mathf.Clamp01(strength);

            if (clips.Length > 0)
            {
                var clip = clips[Random.Range(0, clips.Length)];
                if (clip)
                {
                    _audio.pitch = Random.Range(pitchRange.x, pitchRange.y);
                    _audio.PlayOneShot(clip, volume * strength);
                }
            }
            NoiseEvents.Emit(transform.position, noiseRadius * strength, gameObject);
            onNoise.Invoke();
        }

        bool BodyTouches()
        {
            if (!StealthPlayer.TryGetBodyCapsule(out Vector3 bottom, out Vector3 top, out float radius)) return false;
            foreach (var c in _colliders)
            {
                if (!c || !c.enabled || c.isTrigger) continue;
                Vector3 onAxis = ClosestOnSegment(bottom, top, c.bounds.center);
                Vector3 onToy = c.ClosestPoint(onAxis);
                if ((onToy - onAxis).sqrMagnitude <= Sq(radius + 0.03f)) return true;
            }
            return false;
        }

        bool HandTouches()
        {
            foreach (var hand in StealthPlayer.Hands)
            {
                if (!hand || !hand.IsTracked) continue;
                Vector3 palm = hand.PalmPosition;
                foreach (var c in _colliders)
                {
                    if (!c || !c.enabled || c.isTrigger) continue;
                    if ((c.ClosestPoint(palm) - palm).sqrMagnitude <= handReach * handReach) return true;
                }
            }
            return false;
        }

        static Vector3 ClosestOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float len = ab.sqrMagnitude;
            if (len < 1e-8f) return a;
            return a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / len);
        }

        static float Sq(float x) => x * x;
    }
}
