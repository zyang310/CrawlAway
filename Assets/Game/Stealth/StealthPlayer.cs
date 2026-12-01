using EscapeKitchen.Player;
using UnityEngine;

namespace EscapeKitchen.Stealth
{
    /// <summary>
    /// Finds the player rig for the stealth scripts (hiding spots, squeaky toys) so each of them
    /// doesn't search the scene on its own. Looks again at most once a second while there's no player.
    /// </summary>
    public static class StealthPlayer
    {
        static readonly PlayerHand[] s_noHands = new PlayerHand[0];
        static CrawlLocomotion s_locomotion;
        static PlayerHand[] s_hands = s_noHands;
        static float s_nextSearch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_locomotion = null;
            s_hands = s_noHands;
            s_nextSearch = 0f;
        }

        public static CrawlLocomotion Locomotion
        {
            get
            {
                if (IsLive(s_locomotion)) return s_locomotion;
                // realtimeSinceStartup keeps counting in edit mode and while paused; unscaledTime doesn't.
                if (Time.realtimeSinceStartup < s_nextSearch) return null;
                s_nextSearch = Time.realtimeSinceStartup + 1f;
                s_locomotion = Object.FindAnyObjectByType<CrawlLocomotion>();
                s_hands = s_locomotion
                    ? s_locomotion.GetComponentsInChildren<PlayerHand>(true)
                    : Object.FindObjectsByType<PlayerHand>(FindObjectsInactive.Exclude);
                return IsLive(s_locomotion) ? s_locomotion : null;
            }
        }

        // Not isActiveAndEnabled: that stays false until OnEnable has run, which never happens in
        // edit mode (editor tools and tests) and not yet during other scripts' Awake.
        static bool IsLive(CrawlLocomotion loco) => loco && loco.enabled && loco.gameObject.activeInHierarchy;

        /// <summary>The player's tracked hands (empty if there's no player).</summary>
        public static PlayerHand[] Hands => Locomotion ? s_hands : s_noHands;

        /// <summary>World-space centre of the player's body capsule.</summary>
        public static bool TryGetBodyCentre(out Vector3 centre)
        {
            var loco = Locomotion;
            if (!loco)
            {
                centre = default;
                return false;
            }
            var body = loco.Body;
            centre = body.transform.TransformPoint(body.center);
            return true;
        }

        /// <summary>
        /// The player's body capsule as a segment (bottom and top sphere centres) plus radius,
        /// in world space. The CharacterController capsule always stands upright.
        /// </summary>
        public static bool TryGetBodyCapsule(out Vector3 bottom, out Vector3 top, out float radius)
        {
            var loco = Locomotion;
            if (!loco)
            {
                bottom = top = default;
                radius = 0f;
                return false;
            }
            var body = loco.Body;
            Vector3 scale = body.transform.lossyScale;
            radius = body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float half = Mathf.Max(body.height * Mathf.Abs(scale.y) * 0.5f - radius, 0f);
            Vector3 centre = body.transform.TransformPoint(body.center);
            bottom = centre - Vector3.up * half;
            top = centre + Vector3.up * half;
            return true;
        }
    }
}
