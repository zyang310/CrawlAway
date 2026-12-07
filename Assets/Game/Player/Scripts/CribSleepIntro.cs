using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.AI;
using EscapeKitchen.Monster;

namespace EscapeKitchen.Player
{
    public sealed class CribSleepIntro : MonoBehaviour
    {
        [SerializeField] CrawlLocomotion player;
        [SerializeField] Camera eye;
        [SerializeField] Collider mattress;
        [SerializeField] GameObject darkAtmosphere;

        [SerializeField] Collider bedroomFloor;
        [SerializeField] MonsterPatrol monster;
        [SerializeField] AudioClip happyMusic;
        [SerializeField] AudioClip scaryMusic;

        AudioSource music;
        bool readyForExit;
        bool monsterRevealed;
        bool shaking;
        float shakeStarted;
        Vector3 shakeOffset;

        Material overlayMaterial;
        Image darkness;
        Text message;
        bool completed;
        [SerializeField] GameObject poisonOrbPrefab;
        GameObject cribEffect;
        Light orbLight;
        float orbLightIntensity;

        void Awake()
        {
            if (monster) monster.gameObject.SetActive(false);
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.spatialBlend = 0f;
            music.volume = 0.4f;
        }

        void PlayMusic(AudioClip clip)
        {
            music.clip = clip;
            music.Play();
        }

        IEnumerator Start()
        {
            PlayMusic(happyMusic);
            CreateView();
            message.text = "Climb into the crib to sleep";
            SetMessageOpacity(1f);
            yield return new WaitForSecondsRealtime(6f);
            for (float elapsed = 0; elapsed < 1.2f && !completed; elapsed += Time.unscaledDeltaTime)
            {
                SetMessageOpacity(1f - elapsed / 1.2f);
                yield return null;
            }
            if (!completed) SetMessageOpacity(0f);
        }

        void Update()
        {
            ClearShakeOffset();
            if (readyForExit && !monsterRevealed && bedroomFloor && monster)
            {
                Bounds bedroom = bedroomFloor.bounds;
                bedroom.Expand(new Vector3(0.12f, 0f, 0.12f));
                Vector3 exitPosition = player.transform.position;
                if (exitPosition.x < bedroom.min.x || exitPosition.x > bedroom.max.x ||
                    exitPosition.z < bedroom.min.z || exitPosition.z > bedroom.max.z)
                    RevealMonster();
            }

            if (completed || !darkness || !player.Body.isGrounded) return;

            Bounds bed = mattress.bounds;
            Vector3 feet = player.transform.position;
            if (feet.x <= bed.min.x + 0.1f || feet.x >= bed.max.x - 0.1f ||
                feet.z <= bed.min.z + 0.08f || feet.z >= bed.max.z - 0.08f ||
                Mathf.Abs(feet.y - bed.max.y) > 0.09f)
                return;

            completed = true;
            StartCoroutine(SleepAndWake());
        }

        IEnumerator SleepAndWake()
        {
            music.Stop();
            player.enabled = false;
            SetMessageOpacity(0f);
            yield return Fade(0f, 1f, 1.2f);
            message.text = "Good night.";
            SetMessageOpacity(1f);
            yield return new WaitForSecondsRealtime(4f);
            if (darkAtmosphere) darkAtmosphere.SetActive(true);
            SetMessageOpacity(0f);

            PlayMusic(scaryMusic);
            yield return Fade(1f, 0f, 1.6f);
            yield return RevealUnderCrib();
            Destroy(darkness.transform.parent.gameObject);
        }

        IEnumerator RevealUnderCrib()
        {
            CreateUnderCribOrb();
            message.text = "What is that?";
            SetMessageOpacity(1f);

            shakeStarted = Time.unscaledTime;
            shaking = true;
            yield return new WaitForSecondsRealtime(4f);

            message.text = "RUN RUN RUN";
            readyForExit = true;
            player.enabled = true;
            yield return new WaitForSecondsRealtime(4f);
            for (float elapsed = 0f; elapsed < 0.7f; elapsed += Time.unscaledDeltaTime)
            {
                SetMessageOpacity(1f - elapsed / 0.7f);
                yield return null;
            }
        }

        void LateUpdate()
        {
            if (orbLight)
            {
                float time = Time.unscaledTime;
                float flicker = Mathf.PerlinNoise(time * 13f, 0.37f);
                orbLight.intensity = orbLightIntensity * Mathf.Lerp(0.35f, 1.4f, flicker);
            }

            if (!shaking) return;

            float elapsed = Time.unscaledTime - shakeStarted;
            float strength = Mathf.Lerp(0.012f, 0.004f, Mathf.Clamp01(elapsed / 0.65f));
            shakeOffset = new Vector3(Mathf.Sin(elapsed * 53f),
                Mathf.Sin(elapsed * 76f) * 0.5f, 0f) * strength;
            eye.transform.parent.localPosition += shakeOffset;
        }

        void ClearShakeOffset()
        {
            if (shakeOffset != Vector3.zero && eye && eye.transform.parent)
                eye.transform.parent.localPosition -= shakeOffset;
            shakeOffset = Vector3.zero;
        }

        void OnDisable() => ClearShakeOffset();

        void RevealMonster()
        {
            monsterRevealed = true;
            shaking = false;
            var agent = monster.GetComponent<NavMeshAgent>();
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            Bounds bed = mattress.bounds;
            var besideCrib = new Vector3(bed.max.x + agent.radius, bedroomFloor.bounds.max.y, bed.min.z - 0.4f);
            if (NavMesh.SamplePosition(besideCrib, out var hit, 1f, filter))
            {
                Vector3 towardExit = Vector3.ProjectOnPlane(player.transform.position - hit.position, Vector3.up);
                if (towardExit.sqrMagnitude > 0.001f)
                    monster.transform.SetPositionAndRotation(hit.position, Quaternion.LookRotation(towardExit));
                else
                    monster.transform.position = hit.position;
            }

            if (cribEffect) Destroy(cribEffect);
            monster.gameObject.SetActive(true);
        }

        void CreateUnderCribOrb()
        {
            if (!poisonOrbPrefab) return;

            Bounds bed = mattress.bounds;
            var position = new Vector3(bed.center.x, bed.min.y - 0.26f, bed.min.z - 0.03f);
            cribEffect = Instantiate(poisonOrbPrefab, position, Quaternion.identity);
            cribEffect.name = "Poison Orb Under Crib";
            cribEffect.transform.localScale *= 0.3f;
            orbLight = cribEffect.GetComponentInChildren<Light>();
            if (orbLight)
            {
                orbLight.range = 1.35f;
                orbLightIntensity = orbLight.intensity;
            }
        }

        void OnDestroy()
        {
            if (overlayMaterial) Destroy(overlayMaterial);
            if (cribEffect) Destroy(cribEffect);
        }

        IEnumerator Fade(float from, float to, float duration)
        {
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                darkness.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(from, to, elapsed / duration));
                yield return null;
            }
            darkness.color = new Color(0f, 0f, 0f, to);
        }

        void SetMessageOpacity(float opacity)
        {
            message.color = new Color(1f, 1f, 1f, Mathf.Clamp01(opacity));
        }

        void CreateView()
        {
            var view = new GameObject("Crib Intro View", typeof(RectTransform), typeof(Canvas));
            var canvas = view.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = eye;
            canvas.planeDistance = 1.5f;
            canvas.sortingOrder = 100;

            darkness = AddGraphic<Image>("Fade", view.transform);
            darkness.color = Color.clear;
            // Overscan the stereo eye frusta so no scene is exposed at the edges.
            darkness.rectTransform.anchorMin = -Vector2.one;
            darkness.rectTransform.anchorMax = Vector2.one * 2f;

            message = AddGraphic<Text>("Message", view.transform);
            message.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            message.alignment = TextAnchor.MiddleCenter;
            message.fontStyle = FontStyle.Bold;
            message.resizeTextForBestFit = true;
            message.resizeTextMinSize = 12;
            message.resizeTextMaxSize = Mathf.Max(32, Screen.height / 15);
            message.rectTransform.anchorMin = new Vector2(0.14f, 0.32f);
            message.rectTransform.anchorMax = new Vector2(0.86f, 0.60f);
            var outline = message.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;

            var shader = Resources.Load<Shader>("CribIntroOverlay");
            if (shader)
            {
                overlayMaterial = new Material(shader);
                darkness.material = overlayMaterial;
                message.material = overlayMaterial;
            }
        }

        static T AddGraphic<T>(string label, Transform parent) where T : Graphic
        {
            var graphic = new GameObject(label, typeof(RectTransform)).AddComponent<T>();
            graphic.transform.SetParent(parent, false);
            graphic.rectTransform.anchorMin = Vector2.zero;
            graphic.rectTransform.anchorMax = Vector2.one;
            graphic.rectTransform.offsetMin = graphic.rectTransform.offsetMax = Vector2.zero;
            graphic.raycastTarget = false;
            return graphic;
        }
    }
}
