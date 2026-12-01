using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace EscapeKitchen.Stealth
{
    /// <summary>
    /// A place the baby can hide: under a bed, behind a curtain, inside a box. The BoxCollider
    /// (a trigger on the Ignore Raycast layer, so it never blocks anything) marks the space. The
    /// player counts as inside once the centre of their body capsule is in the box, so a foot
    /// poking under the bed doesn't hide you.
    ///
    /// For the monster: <see cref="IsPlayerHidden"/> says whether the player is out of sight;
    /// <see cref="All"/> lists the spots to search, each with a <see cref="SearchPosition"/> to
    /// walk to and a <see cref="LookTarget"/> to look at.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public class HidingSpot : MonoBehaviour
    {
        /// <summary>Concealment at or above this counts as hidden.</summary>
        public const float HiddenThreshold = 0.75f;
        const int IgnoreRaycastLayer = 2;

        static readonly List<HidingSpot> s_all = new List<HidingSpot>();
        public static IReadOnlyList<HidingSpot> All => s_all;

        /// <summary>Raised when the player gets into any hiding spot.</summary>
        public static event Action<HidingSpot> PlayerEntered;
        /// <summary>Raised when the player leaves any hiding spot.</summary>
        public static event Action<HidingSpot> PlayerExited;

        [Tooltip("How well this hides you. 1 = can't be seen at all (under a bed, in a box). " +
                 "0.5 = seen if the monster looks straight at it (behind a sofa). " +
                 "The player counts as hidden at 0.75 or more.")]
        [SerializeField, Range(0f, 1f)] float concealment = 1f;
        [Tooltip("Where a searching monster should stand to check this spot (outside it, by the way in). " +
                 "Empty = the floor under the middle of the box.")]
        [SerializeField] Transform searchPoint;

        public UnityEvent onPlayerEntered = new UnityEvent();
        public UnityEvent onPlayerExited = new UnityEvent();

        public float Concealment
        {
            get => concealment;
            set => concealment = Mathf.Clamp01(value);
        }

        public bool ContainsPlayer { get; private set; }
        public BoxCollider Zone => _zone ? _zone : (_zone = GetComponent<BoxCollider>());

        /// <summary>Where to stand to search this spot.</summary>
        public Vector3 SearchPosition => searchPoint ? searchPoint.position : FloorCentre;
        /// <summary>The middle of the hiding space, to look (or reach) into.</summary>
        public Vector3 LookTarget => transform.TransformPoint(Zone.center);
        Vector3 FloorCentre => transform.TransformPoint(Zone.center - new Vector3(0f, Zone.size.y * 0.5f, 0f));

        /// <summary>The spot the player is in (the best one, if zones overlap), or null.</summary>
        public static HidingSpot PlayerSpot
        {
            get
            {
                HidingSpot best = null;
                foreach (var spot in s_all)
                    if (spot.ContainsPlayer && (best == null || spot.concealment > best.concealment))
                        best = spot;
                return best;
            }
        }

        /// <summary>0 = in the open, 1 = completely hidden.</summary>
        public static float PlayerConcealment
        {
            get
            {
                var spot = PlayerSpot;
                return spot ? spot.concealment : 0f;
            }
        }

        public static bool IsPlayerHidden => PlayerConcealment >= HiddenThreshold;

        BoxCollider _zone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_all.Clear();
            PlayerEntered = null;
            PlayerExited = null;
        }

        void Reset()
        {
            Zone.isTrigger = true;
            gameObject.layer = IgnoreRaycastLayer;
        }

        void Awake()
        {
            Zone.isTrigger = true;
        }

        void OnEnable()
        {
            if (!s_all.Contains(this)) s_all.Add(this);
        }

        void OnDisable()
        {
            s_all.Remove(this);
            if (ContainsPlayer) SetContainsPlayer(false);
        }

        void Update()
        {
            bool inside = StealthPlayer.TryGetBodyCentre(out Vector3 centre) && Contains(centre);
            if (inside != ContainsPlayer) SetContainsPlayer(inside);
        }

        /// <summary>True if <paramref name="worldPoint"/> is inside the hiding space.</summary>
        public bool Contains(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint) - Zone.center;
            Vector3 half = Zone.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        void SetContainsPlayer(bool inside)
        {
            ContainsPlayer = inside;
            if (inside)
            {
                onPlayerEntered.Invoke();
                PlayerEntered?.Invoke(this);
            }
            else
            {
                onPlayerExited.Invoke();
                PlayerExited?.Invoke(this);
            }
        }

        void OnDrawGizmos() => DrawZone(0.08f);
        void OnDrawGizmosSelected() => DrawZone(0.25f);

        void DrawZone(float fillAlpha)
        {
            if (!Zone) return;
            Color c = Color.Lerp(new Color(1f, 0.35f, 0.2f), new Color(0.25f, 0.9f, 0.4f), concealment);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(c.r, c.g, c.b, fillAlpha);
            Gizmos.DrawCube(Zone.center, Zone.size);
            Gizmos.color = c;
            Gizmos.DrawWireCube(Zone.center, Zone.size);
            Gizmos.matrix = Matrix4x4.identity;
            if (searchPoint)
            {
                Gizmos.DrawWireSphere(searchPoint.position, 0.1f);
                Gizmos.DrawLine(searchPoint.position, LookTarget);
            }
        }
    }
}
