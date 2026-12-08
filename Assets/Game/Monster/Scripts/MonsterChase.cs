using System.Collections;
using EscapeKitchen.Player;
using EscapeKitchen.Stealth;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EscapeKitchen.Monster
{
    [RequireComponent(typeof(MonsterPatrol), typeof(NavMeshAgent))]
    public sealed class MonsterChase : MonoBehaviour
    {
        [SerializeField] CrawlLocomotion player;
        [SerializeField] Camera eye;
        [SerializeField] Transform buildingShell;
        [SerializeField] AudioClip scream;
        [SerializeField] float detectionRadius = 4f;
        [SerializeField] float escapeRadius = 7f;
        [SerializeField] float chaseSpeed = 2f;
        [SerializeField] float catchRadius = 0.65f;

        [Header("Stairs")]
        [Tooltip("Stepping onto the first step makes the monster chase from wherever it is, and it doesn't give up " +
                 "(hiding and distance no longer shake it off). Every enabled collider under this object counts as the stairs. " +
                 "Empty = the object named \"Stairs\" in the building shell.")]
        [SerializeField] Transform stairs;
        [Tooltip("How far above the bottom of the stairs the player's feet must be to count as on the first step, in metres.")]
        [SerializeField] float firstStepHeight = 0.2f;

        readonly RaycastHit[] floorHits = new RaycastHit[24];
        MonsterPatrol patrol;
        NavMeshAgent agent;
        AudioSource screamSource;
        GameObject overlay;
        RawImage vignette;
        Texture2D vignetteTexture;
        Material vignetteMaterial;
        Vector3 shakeOffset;
        float resumeDetectionAt;
        bool chasing;
        bool caught;
        bool lockedOn;
        bool stunned;
        GameObject stunEffectPrefab;
        GameObject stunEffect;
        float stunnedUntil = float.NegativeInfinity;
        float slowedUntil = float.NegativeInfinity;
        float slowMultiplier = 1f;

        /// <summary>True while it's chasing the player.</summary>
        public bool IsChasing => chasing;
        /// <summary>True once the player has reached the stairs: it chases until it catches them.</summary>
        public bool IsLockedOn => lockedOn;
        /// <summary>True while it's standing dazed after being hit by a toy.</summary>
        public bool IsStunned => stunned;

        void Awake()
        {
            patrol = GetComponent<MonsterPatrol>();
            agent = GetComponent<NavMeshAgent>();
            screamSource = gameObject.AddComponent<AudioSource>();
            screamSource.playOnAwake = false;
            screamSource.loop = true;
            screamSource.clip = scream;
            screamSource.spatialBlend = 0.8f;
            screamSource.minDistance = 2f;
            screamSource.maxDistance = 12f;
            screamSource.volume = 0.85f;

            if (!stairs && buildingShell)
                foreach (var t in buildingShell.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Stairs") { stairs = t; break; }
            if (!stairs) Debug.LogWarning($"{name}: MonsterChase can't find the stairs, so reaching them won't start a chase.", this);
        }

        void Update()
        {
            ClearShake();
            if (caught) return;

            if (stunned)
            {
                if (Time.time < stunnedUntil) return;
                EndStun();
            }

            if (!agent.isOnNavMesh || !player.isActiveAndEnabled) return;

            // Reaching the stairs: it comes for you from anywhere in the house, for good.
            if (!lockedOn && IsPlayerOnStairs())
            {
                lockedOn = true;
                if (!chasing) StartChase();
            }

            Vector3 delta = player.transform.position - transform.position;
            float distance = delta.magnitude;
            bool hidden = HidingSpot.PlayerSpot != null;
            if (!chasing)
            {
                if (!hidden && Time.time >= resumeDetectionAt && distance <= detectionRadius
                    && IsInSameRoom() && HasClearPathToPlayer())
                    StartChase();
                return;
            }

            if (!lockedOn && (hidden || distance >= escapeRadius))
            {
                StopChase();
                return;
            }

            agent.speed = chaseSpeed * (Time.time < slowedUntil ? slowMultiplier : 1f);

            if (distance <= catchRadius && HasClearPathToPlayer())
            {
                StartCoroutine(Jumpscare());
                return;
            }

            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (NavMesh.SamplePosition(player.transform.position, out var target, 1f, filter))
                agent.SetDestination(target.position);
            patrol.OpenDoorAhead();
        }

        Collider FindShellFloor(Vector3 feet)
        {
            int count = Physics.RaycastNonAlloc(feet + Vector3.up * 0.25f, Vector3.down, floorHits,
                2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Collider nearest = null;
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = floorHits[i];
                if (hit.distance >= closest || hit.normal.y < 0.5f ||
                    !hit.collider.transform.IsChildOf(buildingShell) ||
                    !hit.collider.name.Contains("Floor"))
                    continue;

                nearest = hit.collider;
                closest = hit.distance;
            }
            return nearest;
        }

        bool IsInSameRoom()
        {
            var floor = FindShellFloor(transform.position);
            return floor && floor == FindShellFloor(player.transform.position);
        }

        bool HasClearPathToPlayer()
        {
            Vector3 from = transform.position + Vector3.up * 0.45f;
            Vector3 to = player.transform.position + Vector3.up * 0.28f;
            Vector3 direction = to - from;
            foreach (var hit in Physics.RaycastAll(from, direction.normalized, direction.magnitude,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(transform) &&
                    !hit.collider.transform.IsChildOf(player.transform))
                    return false;

            return true;
        }

        bool IsPlayerOnStairs()
        {
            if (!stairs) return false;
            Vector3 feet = player.transform.position;
            var ray = new Ray(feet + Vector3.up * 0.5f, Vector3.down);
            bool any = false;
            Bounds all = default;
            float highest = float.NegativeInfinity;
            foreach (var c in stairs.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || c.isTrigger) continue;
                if (!any) { all = c.bounds; any = true; } else all.Encapsulate(c.bounds);
                if (c.Raycast(ray, out var hit, 1.5f)) highest = Mathf.Max(highest, hit.point.y);
            }
            // The bottom tread is level with the floor, so "on the stairs" means on a raised step.
            return any && highest >= all.min.y + firstStepHeight;
        }

        /// <summary>
        /// Daze the monster: it stands still for <paramref name="seconds"/>, then chases at
        /// <paramref name="slowFactor"/> of its speed for <paramref name="slowFor"/> more seconds.
        /// It can't catch the player while dazed. Used by <see cref="MonsterToyHit"/>.
        /// </summary>
        public void Stun(float seconds, float slowFor = 0f, float slowFactor = 1f)
        {
            if (caught || seconds <= 0f) return;
            stunned = true;
            stunnedUntil = Mathf.Max(stunnedUntil, Time.time + seconds);
            slowedUntil = stunnedUntil + Mathf.Max(0f, slowFor);
            slowMultiplier = Mathf.Clamp(slowFactor, 0.05f, 1f);
            patrol.enabled = false;
            if (agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
            patrol.PlayIdle();
            ShowStunEffect();
            if (screamSource.isPlaying) screamSource.Pause();
        }

        /// <summary>
        /// Catch the player right now, wherever the monster is: the jumpscare, then the scene restarts.
        /// Used by the wrong-door ending (<see cref="EscapeKitchen.World.DoorEnding"/>), which passes
        /// <paramref name="restartScene"/> = false to show its own message before restarting.
        /// </summary>
        public void CatchPlayer(bool restartScene = true)
        {
            if (caught) return;
            if (!gameObject.activeInHierarchy) gameObject.SetActive(true);
            ClearStunEffect();
            stunned = false;
            StartCoroutine(Jumpscare(restartScene));
        }

        public void SetStunEffectPrefab(GameObject prefab) => stunEffectPrefab = prefab;

        void ShowStunEffect()
        {
            if (!stunEffectPrefab || stunEffect) return;

            stunEffect = Instantiate(stunEffectPrefab, transform);
            stunEffect.name = "Monster Stun Orb";
            stunEffect.transform.position = transform.position + Vector3.up * (agent.height * 0.85f);
            stunEffect.transform.localScale *= 0.65f;

            var tint = new MaterialPropertyBlock();
            foreach (var particles in stunEffect.GetComponentsInChildren<ParticleSystemRenderer>())
            {
                particles.GetPropertyBlock(tint);
                tint.SetColor("_Tint", particles.name == "Spore_Sparks" || particles.name == "Bubbles_Rising"
                    ? new Color(0.10f, 1f, 0.46f)
                    : new Color(0.08f, 0.75f, 1f));
                particles.SetPropertyBlock(tint);
            }

            var light = stunEffect.GetComponentInChildren<Light>();
            if (light)
                light.color = new Color(0.12f, 0.88f, 0.75f);
        }

        void ClearStunEffect()
        {
            if (!stunEffect) return;
            Destroy(stunEffect);
            stunEffect = null;
        }

        void EndStun()
        {
            ClearStunEffect();
            stunned = false;
            if (chasing)
            {
                agent.isStopped = false;
                patrol.PlayChaseWalk();
                screamSource.UnPause();
            }
            else
            {
                patrol.enabled = true; // picks its route back up
            }
        }

        void StartChase()
        {
            chasing = true;
            patrol.enabled = false;
            agent.speed = chaseSpeed;
            agent.updateRotation = true;
            agent.isStopped = false;
            patrol.PlayChaseWalk();
            screamSource.Play();
            if (!overlay) CreateVignette();
            overlay.SetActive(true);
        }

        void StopChase()
        {
            chasing = false;
            resumeDetectionAt = Time.time + 2f;
            screamSource.Stop();
            if (overlay) overlay.SetActive(false);
            patrol.enabled = true;
        }

        void LateUpdate()
        {
            if (!chasing) return;
            float t = Time.unscaledTime;
            shakeOffset = new Vector3(Mathf.Sin(t * 47f), Mathf.Sin(t * 63f) * 0.5f, 0f) * 0.006f;
            eye.transform.parent.localPosition += shakeOffset;
            vignette.color = new Color(0.85f, 0.015f, 0.025f, 0.9f + 0.1f * Mathf.Sin(t * 8f));
        }

        void ClearShake()
        {
            if (shakeOffset != Vector3.zero && eye && eye.transform.parent)
                eye.transform.parent.localPosition -= shakeOffset;
            shakeOffset = Vector3.zero;
        }

        IEnumerator Jumpscare(bool restartScene = true)
        {
            caught = true;
            chasing = false;
            ClearShake();
            if (overlay) overlay.SetActive(false);
            player.enabled = false;
            patrol.enabled = false;
            agent.enabled = false;
            const float jumpscareScale = 1.5f;
            transform.localScale *= jumpscareScale;
            Vector3 forward = Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = player.transform.forward;
            transform.SetPositionAndRotation(eye.transform.position + forward * 0.75f,
                Quaternion.LookRotation(-forward));
            Transform head = FindJumpscareHead();
            FrameJumpscareHead(head, forward);

            var scareLight = new GameObject("Jumpscare Light").AddComponent<Light>();
            scareLight.transform.SetParent(eye.transform, false);
            scareLight.type = LightType.Point;
            scareLight.color = new Color(1f, 0.13f, 0.09f);
            scareLight.range = 3f;
            scareLight.intensity = 4f;
            screamSource.Stop();
            screamSource.Play();
            for (float elapsed = 0f; elapsed < 1.25f; elapsed += Time.unscaledDeltaTime)
            {
                if (head) FrameJumpscareHead(head, forward);
                yield return null;
            }
            if (restartScene) SceneManager.LoadScene(gameObject.scene.path);
        }

        Transform FindJumpscareHead()
        {
            foreach (var bone in GetComponentsInChildren<Transform>())
                if (bone.name.StartsWith("head", System.StringComparison.OrdinalIgnoreCase))
                    return bone;
            return null;
        }

        void FrameJumpscareHead(Transform head, Vector3 forward)
        {
            Vector3 target = eye.transform.position + forward * 0.55f + Vector3.up * 0.04f;
            if (head)
            {
                transform.position += target - head.position;
                return;
            }

            // If the model has no head bone, align its upper body with the eye line.
            float top = float.NegativeInfinity;
            foreach (var renderer in GetComponentsInChildren<Renderer>())
                top = Mathf.Max(top, renderer.bounds.max.y);
            if (!float.IsNegativeInfinity(top))
                transform.position += Vector3.up * (target.y + 0.25f - top);
        }

        void CreateVignette()
        {
            overlay = new GameObject("Monster Chase View", typeof(RectTransform), typeof(Canvas));
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = eye;
            canvas.planeDistance = 1.5f;
            canvas.sortingOrder = 90;

            vignette = new GameObject("Red Vignette", typeof(RectTransform)).AddComponent<RawImage>();
            vignette.transform.SetParent(overlay.transform, false);
            var rect = vignette.rectTransform;
            rect.anchorMin = new Vector2(-0.15f, -0.15f);
            rect.anchorMax = new Vector2(1.15f, 1.15f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            vignette.raycastTarget = false;

            const int size = 128;
            vignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            vignetteTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var position = new Vector2(x, y) / (size - 1f) * 2f - Vector2.one;
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.60f, 0.92f, position.magnitude));
                pixels[y * size + x] = new Color(1f, 1f, 1f, edge * 0.58f);
            }
            vignetteTexture.SetPixels32(pixels);
            vignetteTexture.Apply(false, true);
            vignette.texture = vignetteTexture;
            var shader = Resources.Load<Shader>("CribIntroOverlay");
            if (shader)
            {
                vignetteMaterial = new Material(shader);
                vignette.material = vignetteMaterial;
            }
        }

        void OnDisable()
        {
            ClearShake();
            ClearStunEffect();
            if (overlay) overlay.SetActive(false);
            if (screamSource) screamSource.Stop();
        }

        void OnDestroy()
        {
            if (overlay) Destroy(overlay);
            if (vignetteTexture) Destroy(vignetteTexture);
            if (vignetteMaterial) Destroy(vignetteMaterial);
        }
    }
}
