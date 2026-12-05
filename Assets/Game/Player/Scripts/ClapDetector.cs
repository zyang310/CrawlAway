using EscapeKitchen.Stealth;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EscapeKitchen.Player
{
    /// <summary>
    /// Hears the baby clap: two open, tracked hands, palms facing, coming together fast after
    /// being apart. Fists, held objects and crawling grips never count. Raises <see cref="onClap"/>
    /// (the <see cref="Headlight"/> listens) and can report the clap as a noise the monster hears.
    /// Lives on the PlayerRig root.
    /// </summary>
    [DefaultExecutionOrder(70)] // after PlayerHand (60) has read this frame's hand poses
    public class ClapDetector : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] PlayerHand leftHand;
        [SerializeField] PlayerHand rightHand;

        [Header("Detection")]
        [Tooltip("Palm centres closer than this (metres) count as touching. Palm centres sit inside " +
                 "the hand, so touching palms read a few centimetres apart.")]
        [SerializeField] float contactDistance = 0.12f;
        [Tooltip("The hands must be at least this far apart again before the next clap.")]
        [SerializeField] float armDistance = 0.22f;
        [Tooltip("How fast the hands must come together (m/s). Slowly putting the hands together isn't a clap.")]
        [SerializeField] float minClosingSpeed = 0.7f;
        [Tooltip("A fast approach this recent (seconds) still counts when the palms meet.")]
        [SerializeField] float approachWindow = 0.25f;
        [Tooltip("Shortest time between two claps (seconds).")]
        [SerializeField] float cooldown = 0.35f;
        [Tooltip("How much the palms must face each other: 1 = straight at each other, 0 = at right angles.")]
        [SerializeField, Range(-1f, 1f)] float minPalmsFacing = 0.2f;
        [Tooltip("Hand tracking often drops a hand as the palms meet. If that happens this close " +
                 "(times the contact distance) during a fast approach, count the clap anyway.")]
        [SerializeField] float lostTrackingSlack = 1.6f;

        [Header("Noise")]
        [Tooltip("How far away the monster can hear a clap, in metres. 0 = the monster can't hear it.")]
        [SerializeField] float noiseRadius = 0f;

#pragma warning disable CS0414 // only read in the Editor; kept in builds so serialization matches
        [Header("Editor testing")]
        [Tooltip("In the Editor: the C key claps.")]
        [SerializeField] bool keyboardInEditor = true;
#pragma warning restore CS0414

        public UnityEvent onClap = new UnityEvent();

        float _prevDistance = -1f;   // palm distance last frame, -1 = no valid reading
        float _lastFastApproach = float.NegativeInfinity;
        float _nextAllowed;
        bool _armed;
        Vector3 _lastMidpoint;

        void Reset()
        {
            foreach (var hand in GetComponentsInChildren<PlayerHand>(true))
            {
                if (hand.Side == PlayerHand.Handedness.Left) leftHand = hand;
                else rightHand = hand;
            }
        }

        void Update()
        {
            if (KeyboardClap()) { Clap(transform.position, Time.time); return; }
            Step(Time.time, Time.deltaTime);
        }

        /// <summary>One frame of detection (separate from Update so edit-mode tests can drive time).</summary>
        void Step(float now, float dt)
        {
            if (leftHand == null || rightHand == null) return;
            if (!leftHand.IsTracked || !rightHand.IsTracked)
            {
                // Lost a hand right as the palms met: that was the clap.
                if (_prevDistance >= 0f && _prevDistance <= contactDistance * lostTrackingSlack)
                    TryClap(now, _lastMidpoint);
                _prevDistance = -1f;
                return;
            }
            if (!IsOpen(leftHand) || !IsOpen(rightHand))
            {
                _prevDistance = -1f;
                _armed = false; // must spread open hands apart before the next clap
                return;
            }

            Vector3 l = leftHand.PalmPosition, r = rightHand.PalmPosition;
            float distance = Vector3.Distance(l, r);
            if (_prevDistance >= 0f && dt > 0f && (_prevDistance - distance) / dt >= minClosingSpeed)
                _lastFastApproach = now;
            _prevDistance = distance;
            _lastMidpoint = (l + r) * 0.5f;

            if (distance >= armDistance) _armed = true;
            else if (distance <= contactDistance && PalmsFacing()) TryClap(now, _lastMidpoint);
        }

        bool IsOpen(PlayerHand hand) => !hand.IsBusy && !hand.IsClosed(false);

        bool PalmsFacing()
        {
            // Facing palms point their normals at each other.
            Vector3 lr = rightHand.PalmPosition - leftHand.PalmPosition;
            if (lr.sqrMagnitude < 1e-6f) return true;
            lr.Normalize();
            float left = Vector3.Dot(leftHand.PalmNormal, lr);
            float right = Vector3.Dot(rightHand.PalmNormal, -lr);
            return Mathf.Min(left, right) >= minPalmsFacing;
        }

        void TryClap(float now, Vector3 where)
        {
            if (!_armed || now < _nextAllowed || now - _lastFastApproach > approachWindow) return;
            Clap(where, now);
        }

        void Clap(Vector3 where, float now)
        {
            _armed = false;
            _nextAllowed = now + cooldown;
            _lastFastApproach = float.NegativeInfinity;
            if (noiseRadius > 0f) NoiseEvents.Emit(where, noiseRadius, gameObject);
            onClap.Invoke();
        }

        bool KeyboardClap()
        {
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
            return keyboardInEditor && Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame;
#else
            return false;
#endif
        }
    }
}
