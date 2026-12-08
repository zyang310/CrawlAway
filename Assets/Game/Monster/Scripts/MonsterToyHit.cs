using System.Collections.Generic;
using EscapeKitchen.Interaction;
using EscapeKitchen.Stealth;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace EscapeKitchen.Monster
{
    /// <summary>
    /// Throw a toy at the monster to daze it: it stands still for a moment, then chases more slowly
    /// for a little while. The monster has no collider, so a hit is a thrown toy passing through its
    /// body (a capsule around the NavMeshAgent). Each throw can hit once. Any <see cref="Grabbable"/>
    /// counts, so blocks, ducks, balls and teddies all work.
    /// </summary>
    [RequireComponent(typeof(MonsterChase), typeof(NavMeshAgent))]
    [DisallowMultipleComponent]
    public sealed class MonsterToyHit : MonoBehaviour
    {
        [Tooltip("Seconds the monster stands still after a hit.")]
        [SerializeField, Min(0f)] float stunSeconds = 2.5f;
        [Tooltip("Seconds it then moves at reduced speed (while chasing).")]
        [SerializeField, Min(0f)] float slowSeconds = 2f;
        [Tooltip("Its chase speed while slowed, as a fraction of normal.")]
        [SerializeField, Range(0.1f, 1f)] float slowSpeedMultiplier = 0.5f;

        [Header("What counts as a hit")]
        [Tooltip("A toy counts as thrown for this long after the hand lets go, in seconds.")]
        [SerializeField, Min(0.1f)] float thrownWindow = 2.5f;
        [Tooltip("Slower than this (m/s) it's rolling or resting, not flying.")]
        [SerializeField, Min(0f)] float minHitSpeed = 0.8f;
        [Tooltip("Extra reach around the monster's body, in metres. VR throws are rough, so be generous.")]
        [SerializeField, Min(0f)] float hitPadding = 0.2f;

        [Header("Feedback")]
        [Tooltip("Optional sound played at the monster when it's hit (the toy also squeaks/clacks).")]
        [SerializeField] AudioClip hitSound;
        [SerializeField, Range(0f, 1f)] float hitVolume = 0.9f;

        [Header("Testing")]
        [Tooltip("In the Editor: the T key dazes the monster as if hit.")]
        [SerializeField] bool keyboardInEditor = true;

        MonsterChase chase;
        NavMeshAgent agent;
        readonly Dictionary<Grabbable, float> _usedThrows = new Dictionary<Grabbable, float>();

        void Awake()
        {
            chase = GetComponent<MonsterChase>();
            agent = GetComponent<NavMeshAgent>();
        }

        void Update()
        {
            if (Application.isEditor && keyboardInEditor && Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
            {
                Debug.Log($"{name}: dazed by the T key.", this);
                Daze();
            }
        }

        void FixedUpdate()
        {
            Vector3 bottom = transform.position + Vector3.up * 0.1f;
            Vector3 top = transform.position + Vector3.up * Mathf.Max(0.3f, agent.height);
            float reach = agent.radius + hitPadding;

            var toys = Grabbable.All;
            for (int i = toys.Count - 1; i >= 0; i--)
            {
                var toy = toys[i];
                if (!toy || toy.IsHeld || !toy.Body || toy.Body.isKinematic) continue;
                if (Time.time - toy.LastReleaseTime > thrownWindow) continue;
                if (_usedThrows.TryGetValue(toy, out float used) && Mathf.Approximately(used, toy.LastReleaseTime)) continue;

                Vector3 velocity = toy.Body.linearVelocity;
                if (velocity.magnitude < minHitSpeed) continue;
                if (DistanceToSegment(toy.Body.worldCenterOfMass, bottom, top) > reach) continue;

                _usedThrows[toy] = toy.LastReleaseTime;
                OnHit(toy, velocity);
            }
        }

        void OnHit(Grabbable toy, Vector3 velocity)
        {
            Debug.Log($"{name}: hit by thrown {toy.name}.", this);
            Daze();

            // The monster has no collider, so bounce the toy off it by hand.
            toy.Body.linearVelocity = -velocity * 0.25f + Vector3.up * 0.6f;
            if (toy.TryGetComponent<NoiseMaker>(out var noise)) noise.MakeNoise();
            if (hitSound) AudioSource.PlayClipAtPoint(hitSound, transform.position + Vector3.up * agent.height * 0.6f, hitVolume);
        }

        void Daze() => chase.Stun(stunSeconds, slowSeconds, slowSpeedMultiplier);

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return Vector3.Distance(p, a + ab * t);
        }
    }
}
