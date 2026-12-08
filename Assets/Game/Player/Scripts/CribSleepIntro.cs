using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.AI;
using EscapeKitchen.Monster;
using EscapeKitchen.Stealth;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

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
        RawImage captionPanel;
        Texture2D captionPanelTexture;
        readonly TextGenerator panelTextGenerator = new TextGenerator();
        string measuredCaption;
        Vector2 measuredCaptionArea;
        Coroutine cribPrompt;
        Text message;
        bool completed;
        bool tutorialFinished;
        bool leftPinchArmed;
        bool rightPinchArmed;
        [SerializeField] GameObject poisonOrbPrefab;
        GameObject cribEffect;
        Light hidingBoxLight;
        Transform hidingBoxMarker;
        Material hidingBoxMarkerMaterial;
        Texture2D hidingBoxMarkerTexture;
        Light orbLight;
        float orbLightIntensity;

        void Awake()
        {
            if (darkAtmosphere) darkAtmosphere.SetActive(false);
            if (monster) monster.gameObject.SetActive(false);
            player.MovementLocked = true;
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
            message.text = "START\nPinch to begin";
            SetMessageOpacity(1f);
            yield return new WaitUntil(() => StartPressed(captionPanel.rectTransform));

            player.MovementLocked = false;

            yield return ShowTutorialCard("To crawl, grab the floor with a fist. Pull your hand toward you to move forward. Open your hand between strokes.");
            ShowHidingBoxLight();
            yield return ShowTutorialCard("Hide in open boxes to escape monster's sight.");
            ClearHidingBoxLight();
            yield return ShowTutorialCard("Grab toys on the floor to throw at the monster and stun it.");

            tutorialFinished = true;
            cribPrompt = StartCoroutine(ShowMessage(
                "Climb into the crib to sleep. Grab with two hands pull them down to lift yourself up.", 5f));
        }

        IEnumerator ShowTutorialCard(string text)
        {
            message.text = text + "\n\n(Pinch to continue)";
            SetMessageOpacity(1f);
            yield return new WaitUntil(ConfirmPressed);
        }

        bool StartPressed(RectTransform button)
        {
            if (ConfirmPressed()) return true;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame &&
                RectTransformUtility.RectangleContainsScreenPoint(button, mouse.position.ReadValue(), eye);
#else
            return false;
#endif
        }

        bool ConfirmPressed()
        {
            bool leftPressed = PinchPressed(player.LeftHand, ref leftPinchArmed);
            bool rightPressed = PinchPressed(player.RightHand, ref rightPinchArmed);
#if ENABLE_INPUT_SYSTEM
            return leftPressed || rightPressed || Keyboard.current?.enterKey.wasPressedThisFrame == true;
#else
            return leftPressed || rightPressed;
#endif
        }

        void ShowHidingBoxLight()
        {
            foreach (var spot in HidingSpot.All)
            {
                var box = spot.transform.parent;
                if (!box || !box.name.StartsWith("Hide Box", System.StringComparison.OrdinalIgnoreCase))
                    continue;

                var room = box.parent;
                while (room && room.name != "Room1_StartBedroom") room = room.parent;
                if (!room) continue;

                hidingBoxLight = new GameObject("Hiding Box Tutorial Light").AddComponent<Light>();
                hidingBoxLight.transform.SetParent(box, false);
                hidingBoxLight.transform.position = spot.LookTarget;
                hidingBoxLight.type = LightType.Point;
                hidingBoxLight.color = new Color(0.12f, 0.55f, 1f);
                hidingBoxLight.range = 1.6f;
                hidingBoxLight.intensity = 4f;
                CreateHidingBoxMarker(spot);
                return;
            }
        }

        void CreateHidingBoxMarker(HidingSpot spot)
        {
            var shader = Shader.Find("CrawlAway/Poison Orb Particles");
            if (!shader) return;

            // An unlit, alpha-blended marker keeps its contrast even in broad daylight.
            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var offset = new Vector2((x + 0.5f) / size - 0.5f, (y + 0.5f) / size - 0.5f);
                float alpha = 1f - Mathf.SmoothStep(0f, 1f, (offset.magnitude - 0.16f) / 0.34f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }

            hidingBoxMarkerTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            hidingBoxMarkerTexture.wrapMode = TextureWrapMode.Clamp;
            hidingBoxMarkerTexture.SetPixels32(pixels);
            hidingBoxMarkerTexture.Apply(false, true);
            hidingBoxMarkerMaterial = new Material(shader);
            hidingBoxMarkerMaterial.SetTexture("_MainTex", hidingBoxMarkerTexture);
            hidingBoxMarkerMaterial.SetColor("_Tint", new Color(0.04f, 0.45f, 1f));
            hidingBoxMarkerMaterial.SetFloat("_DestinationBlend",
                (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);

            var marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
            marker.name = "Blue Hiding Box Marker";
            if (marker.TryGetComponent<Collider>(out var collider)) collider.enabled = false;
            hidingBoxMarker = marker.transform;
            hidingBoxMarker.SetParent(hidingBoxLight.transform);
            hidingBoxMarker.position = new Vector3(spot.LookTarget.x, spot.Zone.bounds.max.y + 0.30f, spot.LookTarget.z);
            hidingBoxMarker.localScale = Vector3.one;
            // The box prefab is scaled, so set the marker size in world units.
            Vector3 scale = hidingBoxMarker.lossyScale;
            hidingBoxMarker.localScale = new Vector3(0.64f / scale.x, 0.64f / scale.y, 1f / scale.z);
            marker.GetComponent<MeshRenderer>().sharedMaterial = hidingBoxMarkerMaterial;
        }

        void ClearHidingBoxLight()
        {
            if (!hidingBoxLight) return;
            hidingBoxLight.gameObject.SetActive(false);
            Destroy(hidingBoxLight.gameObject);
            Destroy(hidingBoxMarkerMaterial);
            Destroy(hidingBoxMarkerTexture);
            hidingBoxMarker = null;
            hidingBoxLight = null;
        }

        static bool PinchPressed(PlayerHand hand, ref bool armed)
        {
            if (!hand || !hand.IsTracked)
            {
                armed = false;
                return false;
            }

            if (hand.PinchStrength <= 0.4f) armed = true;
            if (!armed || hand.PinchStrength < 0.85f) return false;
            armed = false;
            return true;
        }

        IEnumerator ShowMessage(string text, float seconds)
        {
            message.text = text;
            SetMessageOpacity(1f);
            yield return new WaitForSecondsRealtime(seconds);
            const float fadeDuration = 0.7f;
            for (float elapsed = 0f; elapsed < fadeDuration; elapsed += Time.unscaledDeltaTime)
            {
                SetMessageOpacity(1f - elapsed / fadeDuration);
                yield return null;
            }
            SetMessageOpacity(0f);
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

            if (!tutorialFinished || completed || !darkness || !player.Body.isGrounded) return;

            Bounds bed = mattress.bounds;
            Vector3 feet = player.transform.position;
            if (feet.x <= bed.min.x + 0.1f || feet.x >= bed.max.x - 0.1f ||
                feet.z <= bed.min.z + 0.08f || feet.z >= bed.max.z - 0.08f ||
                Mathf.Abs(feet.y - bed.max.y) > 0.09f)
                return;

            completed = true;
            if (cribPrompt != null) StopCoroutine(cribPrompt);
            StartCoroutine(SleepAndWake());
        }

        IEnumerator SleepAndWake()
        {
            music.Stop();
            player.enabled = false;
            SetMessageOpacity(0f);
            yield return Fade(0f, 1f, 1.2f);
            message.text = "Good night...";
            SetMessageOpacity(1f);
            yield return new WaitForSecondsRealtime(4f);
            if (darkAtmosphere) darkAtmosphere.SetActive(true);
            SetMessageOpacity(0f);

            PlayMusic(scaryMusic);
            yield return Fade(1f, 0f, 1.6f);
            yield return RevealUnderCrib();
            yield return ShowMessage("WAAAH THERE'S A MONSTER BEHIND ME. FIND THE STAIRS.", 7f);
            Destroy(darkness.transform.parent.gameObject);
        }

        IEnumerator RevealUnderCrib()
        {
            CreateUnderCribOrb();
            message.text = "What is that???";
            SetMessageOpacity(1f);

            shakeStarted = Time.unscaledTime;
            shaking = true;
            yield return new WaitForSecondsRealtime(4f);

            message.text = "I need to find Mommy. She's upstairs.";
            readyForExit = true;
            player.enabled = true;
            yield return new WaitForSecondsRealtime(2.5f);
            yield return ShowMessage("Clap your hands to turn your light on or off.", 3f);
            yield return new WaitUntil(() => monsterRevealed);
        }

        void LateUpdate()
        {
            FitPanelToCaption();
            if (hidingBoxMarker && eye)
                hidingBoxMarker.rotation = Quaternion.LookRotation(eye.transform.forward, eye.transform.up);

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

        void OnDisable()
        {
            ClearShakeOffset();
            ClearHidingBoxLight();
            if (player) player.MovementLocked = false;
        }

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
            if (monster.TryGetComponent<MonsterChase>(out var chase))
                chase.SetStunEffectPrefab(poisonOrbPrefab);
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
            if (captionPanelTexture) Destroy(captionPanelTexture);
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
            float alpha = Mathf.Clamp01(opacity);
            message.color = new Color(1f, 1f, 1f, alpha);
            captionPanel.color = new Color(0.025f, 0.035f, 0.05f, alpha * 0.76f);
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

            captionPanel = AddGraphic<RawImage>("Caption Panel", view.transform);
            captionPanel.rectTransform.anchorMin = captionPanel.rectTransform.anchorMax = new Vector2(0.5f, 0.46f);
            captionPanelTexture = CreatePanelTexture();
            captionPanel.texture = captionPanelTexture;

            message = AddGraphic<Text>("Message", view.transform);
            message.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            message.alignment = TextAnchor.MiddleCenter;
            message.fontStyle = FontStyle.Bold;
            message.resizeTextForBestFit = true;
            message.resizeTextMinSize = 12;
            message.resizeTextMaxSize = Mathf.Max(22, Screen.height / 22);
            message.horizontalOverflow = HorizontalWrapMode.Wrap;
            message.rectTransform.anchorMin = new Vector2(0.34f, 0.32f);
            message.rectTransform.anchorMax = new Vector2(0.66f, 0.60f);
            var outline = message.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;

            var shader = Resources.Load<Shader>("CribIntroOverlay");
            if (shader)
            {
                overlayMaterial = new Material(shader);
                darkness.material = overlayMaterial;
                captionPanel.material = overlayMaterial;
                message.material = overlayMaterial;
            }
        }

        void FitPanelToCaption()
        {
            if (!message || !captionPanel) return;
            Vector2 area = message.rectTransform.rect.size;
            if (area.x <= 0f || area.y <= 0f || (measuredCaption == message.text && measuredCaptionArea == area))
                return;

            var settings = message.GetGenerationSettings(area);
            if (!panelTextGenerator.Populate(message.text, settings)) return;
            measuredCaption = message.text;
            measuredCaptionArea = area;

            var vertices = panelTextGenerator.verts;
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i + 3 < vertices.Count; i += 4)
            {
                if (vertices[i].position == vertices[i + 2].position) continue;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector2 point = (Vector2)vertices[i + corner].position / message.pixelsPerUnit;
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
            }
            if (float.IsPositiveInfinity(min.x)) return;

            Vector2 textSize = max - min;
            Vector2 padding = Vector2.Max(Vector2.one * 8f, textSize * 0.14f);
            captionPanel.rectTransform.anchoredPosition = (min + max) * 0.5f;
            captionPanel.rectTransform.sizeDelta = textSize + padding * 2f;
        }

        static Texture2D CreatePanelTexture()
        {
            const int size = 128;
            const float radius = 0.15f;
            const float feather = 0.10f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var point = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                var corner = new Vector2(
                    Mathf.Max(Mathf.Abs(point.x - 0.5f) - (0.5f - radius), 0f),
                    Mathf.Max(Mathf.Abs(point.y - 0.5f) - (0.5f - radius), 0f));
                float opacity = Mathf.SmoothStep(0f, 1f, (radius - corner.magnitude) / feather);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * opacity));
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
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
