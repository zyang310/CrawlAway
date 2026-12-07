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
        }

        void Update()
        {
            ClearShake();
            if (caught || !agent.isOnNavMesh || !player.isActiveAndEnabled) return;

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

            if (hidden || distance >= escapeRadius)
            {
                StopChase();
                return;
            }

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

        IEnumerator Jumpscare()
        {
            caught = true;
            player.enabled = false;
            agent.enabled = false;
            const float jumpscareScale = 1.5f;
            transform.localScale *= jumpscareScale;
            Vector3 forward = Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = player.transform.forward;
            transform.SetPositionAndRotation(eye.transform.position + forward * 0.75f,
                Quaternion.LookRotation(-forward));
            float top = float.NegativeInfinity;
            foreach (var renderer in GetComponentsInChildren<Renderer>())
                top = Mathf.Max(top, renderer.bounds.max.y);
            if (!float.IsNegativeInfinity(top))
                transform.position += Vector3.up * (eye.transform.position.y + 0.25f - top);

            var scareLight = new GameObject("Jumpscare Light").AddComponent<Light>();
            scareLight.transform.SetParent(eye.transform, false);
            scareLight.type = LightType.Point;
            scareLight.color = new Color(1f, 0.13f, 0.09f);
            scareLight.range = 3f;
            scareLight.intensity = 4f;
            screamSource.Stop();
            screamSource.Play();
            yield return new WaitForSecondsRealtime(1.25f);
            SceneManager.LoadScene(gameObject.scene.path);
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
