using EscapeKitchen.Interaction;
using UnityEngine;
using UnityEngine.AI;

namespace EscapeKitchen.Monster
{
    /// <summary>
    /// Walks the monster around a fixed loop of stops on the NavMesh. At each stop it stands still
    /// for a moment and looks left and right, then walks on to the next one. After the last stop it
    /// goes back to the first, forever.
    ///
    /// The stops are the children of <see cref="route"/>, in order. Move them in the Scene view to
    /// change the path; add or remove children to add or remove stops.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [DisallowMultipleComponent]
    public class MonsterPatrol : MonoBehaviour
    {
        [Tooltip("The stops to visit, as the children of this object, in order. Loops back to the first.")]
        [SerializeField] Transform route;
        [Tooltip("Walking speed in metres per second.")]
        [SerializeField, Min(0.1f)] float walkSpeed = 1.1f;
        [Tooltip("How long to stand at each stop, in seconds (a random value between x and y).")]
        [SerializeField] Vector2 pauseSeconds = new Vector2(2f, 3.5f);
        [Tooltip("How far to turn its head (its whole body) left and right while standing at a stop, in degrees.")]
        [SerializeField, Range(0f, 120f)] float lookAroundAngle = 50f;
        [Tooltip("How close to a stop counts as arrived, in metres.")]
        [SerializeField, Min(0.05f)] float arriveDistance = 0.35f;

        [Header("Animation")]
        [Tooltip("The monster model's Animator. Empty = the first Animator in the children.")]
        [SerializeField] Animator animator;
        [SerializeField] string idleState = "Idle";
        [SerializeField] string walkState = "Walk";
        [Tooltip("Cross-fade time between idle and walk, in seconds.")]
        [SerializeField, Min(0f)] float blendTime = 0.25f;
        [Tooltip("The speed the walk animation was made for, so faster or slower walking speeds the animation up or down.")]
        [SerializeField, Min(0.1f)] float walkAnimationSpeed = 1.1f;

        NavMeshAgent _agent;
        int _stop = -1;
        bool _waiting;
        float _waitStarted;
        float _waitEnds;
        float _waitYaw;
        int _idleHash, _walkHash;

        /// <summary>The stop the monster is walking to or standing at (-1 before it starts).</summary>
        public int CurrentStop => _stop;
        /// <summary>True while it's standing at a stop.</summary>
        public bool IsWaiting => _waiting;
        public Transform Route => route;

        void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            if (!animator) animator = GetComponentInChildren<Animator>();
            _idleHash = Animator.StringToHash(idleState);
            _walkHash = Animator.StringToHash(walkState);
        }

        void OnEnable()
        {
            if (!route || route.childCount == 0)
            {
                Debug.LogWarning($"{name}: MonsterPatrol has no route stops, so it will stand still.", this);
                return;
            }
            if (!_agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out var hit, 2f, NavMesh.AllAreas))
                _agent.Warp(hit.position);
            if (!_agent.isOnNavMesh)
            {
                Debug.LogWarning($"{name}: MonsterPatrol isn't on the NavMesh. Bake the NavMesh (Monster NavMesh object).", this);
                return;
            }
            _agent.speed = walkSpeed;
            // Start with the nearest stop so it doesn't cross the house first.
            GoTo(_stop < 0 ? NearestStop() : _stop);
        }

        void Update()
        {
            if (!_agent.isOnNavMesh || !route || route.childCount == 0) return;
            _agent.speed = walkSpeed;

            if (_waiting)
            {
                // Look left, then right, then back to centre over the pause.
                float t = Mathf.InverseLerp(_waitStarted, _waitEnds, Time.time);
                float yaw = _waitYaw + Mathf.Sin(t * Mathf.PI * 2f) * lookAroundAngle;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, yaw, 0f), Time.deltaTime * 4f);
                if (Time.time >= _waitEnds) GoTo((_stop + 1) % route.childCount);
                return;
            }

            OpenDoorAhead();

            if (animator && animator.isActiveAndEnabled)
                animator.speed = Mathf.Clamp(_agent.velocity.magnitude / walkAnimationSpeed, 0.4f, 1.6f);

            if (!_agent.pathPending && _agent.remainingDistance <= arriveDistance)
                StartWaiting();
            else if (!_agent.pathPending && _agent.pathStatus == NavMeshPathStatus.PathInvalid)
                GoTo((_stop + 1) % route.childCount); // can't reach this stop: skip it
        }

        internal void OpenDoorAhead()
        {
            Vector3 direction = Vector3.ProjectOnPlane(_agent.desiredVelocity, Vector3.up);
            if (direction.sqrMagnitude < 0.001f) return;

            Vector3 origin = _agent.nextPosition + Vector3.up * (_agent.height * 0.5f);
            float reach = _agent.radius + 0.12f;
            if (Physics.Raycast(origin, direction.normalized, out var hit, reach,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.collider.TryGetComponent<PushOpenDoor>(out var door))
            {
                door.OpenAwayFrom(origin);
            }
        }

        internal void PlayChaseWalk() => Play(_walkHash);
        internal void PlayIdle() => Play(_idleHash);

        void GoTo(int stop)
        {
            _stop = stop;
            _waiting = false;
            _agent.updateRotation = true;
            _agent.isStopped = false;
            _agent.SetDestination(route.GetChild(stop).position);
            Play(_walkHash);
        }

        void StartWaiting()
        {
            _waiting = true;
            _agent.isStopped = true;
            _agent.updateRotation = false;
            _waitStarted = Time.time;
            _waitEnds = Time.time + Random.Range(Mathf.Min(pauseSeconds.x, pauseSeconds.y), Mathf.Max(pauseSeconds.x, pauseSeconds.y));
            _waitYaw = transform.eulerAngles.y;
            if (animator) animator.speed = 1f;
            Play(_idleHash);
        }

        void Play(int state)
        {
            if (animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController)
                animator.CrossFadeInFixedTime(state, blendTime);
        }

        int NearestStop()
        {
            int best = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < route.childCount; i++)
            {
                float d = (route.GetChild(i).position - transform.position).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        void OnDrawGizmos()
        {
            if (!route || route.childCount == 0) return;
            Gizmos.color = new Color(1f, 0.25f, 0.2f, 0.9f);
            for (int i = 0; i < route.childCount; i++)
            {
                Vector3 a = route.GetChild(i).position, b = route.GetChild((i + 1) % route.childCount).position;
                Gizmos.DrawWireSphere(a, 0.25f);
                Gizmos.DrawLine(a + Vector3.up * 0.05f, b + Vector3.up * 0.05f);
            }
        }
    }
}
