using System.Collections;
using EscapeKitchen.Monster;
using EscapeKitchen.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EscapeKitchen.World
{
    /// <summary>
    /// The end of the game behind one of the two upstairs bedroom doors. The zone is a box around
    /// this object (see the gizmo); the ending starts once the baby's body crawls into it.
    /// <list type="bullet">
    /// <item><b>Found Parents</b> (the right door): the monster vanishes, the scary music stops, happy
    /// music fades in and the room warms up a little. "You found Mom and Dad!" pops up and floats in the
    /// baby's view with the house still visible behind it, while little cheers drift up and fade.
    /// Clap (or wait) to play again.</item>
    /// <item><b>Wrong Room</b>: a long, silent beat in the dark room; then the monster, hiding behind the bed,
    /// rises and rushes the baby: Michelle's jumpscare. The view turns see-through red with "Wrong room!".
    /// Clap (or wait) to play again.</item>
    /// </list>
    /// Only one ending can happen per play.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DoorEnding : MonoBehaviour
    {
        public enum Outcome { FoundParents, WrongRoom }

        [SerializeField] Outcome outcome = Outcome.FoundParents;
        [Tooltip("Size of the zone, centred on this object, in metres. Keep its door-side edge a little inside the doorway.")]
        [SerializeField] Vector3 zoneSize = new Vector3(5f, 1.5f, 4.5f);

        [Header("References (empty = found automatically)")]
        [SerializeField] CrawlLocomotion player;
        [SerializeField] Camera eye;
        [SerializeField] MonsterChase monster;

        [Header("Found Parents")]
        [SerializeField] AudioClip happyMusic;
        [SerializeField, Range(0f, 1f)] float musicVolume = 0.5f;
        [SerializeField] string message = "You found Mom and Dad!";
        [SerializeField] string subMessage = "Clap to play again";
        [Tooltip("Little words that drift up around the message.")]
        [SerializeField] string[] cheers = { "Yay!", "Hooray!", "Safe!", "Home!", "You did it!", "Hugs!", "Woohoo!" };
        [Tooltip("Toy pictures that float up with the cheers (duck, teddy, ball, blocks).")]
        [SerializeField] Texture2D[] toyPictures = new Texture2D[0];
        [Tooltip("How often a toy floats up instead of a word (0 = never, 1 = always).")]
        [SerializeField, Range(0f, 1f)] float toyChance = 0.5f;
        [SerializeField] Color textColor = new Color(1f, 0.96f, 0.82f, 1f);
        [Tooltip("A see-through warm tint over the view. Alpha 0 = none, 1 = solid.")]
        [SerializeField] Color tint = new Color(1f, 0.95f, 0.85f, 0.04f);
        [Tooltip("Gently lift the darkness so the room shows behind the words.")]
        [SerializeField] bool warmUpRoom = true;
        [SerializeField] Color roomAmbient = new Color(0.3f, 0.3f, 0.32f, 1f);
        [SerializeField, Min(0.1f)] float fadeSeconds = 2.5f;
        [Header("Found Parents: what they say")]
        [Tooltip("The baby's cry when it reaches the parents' room. It wakes Mom up.")]
        [SerializeField, TextArea] string babyLine = "Waaaaaaaaaa!\nMom, there's a monster under my bed chasing me!";
        [Tooltip("What Mom says once she's holding the baby, before the celebration.")]
        [SerializeField, TextArea] string momLine = "Shhh... there's no monster.";
        [Tooltip("Optional crying sound for the baby's line.")]
        [SerializeField] AudioClip babyCry;
        [Tooltip("Optional voice/shush sound for Mom's line.")]
        [SerializeField] AudioClip momVoice;
        [SerializeField] Color babyLineColor = new Color(0.86f, 0.93f, 1f, 1f);
        [SerializeField] Color momLineColor = new Color(1f, 0.9f, 0.86f, 1f);
        [SerializeField, Min(0.5f)] float babyLineSeconds = 2.8f;
        [SerializeField, Min(0.5f)] float momLineSeconds = 2.8f;

        [Header("Found Parents: Mom picks up the baby")]
        [Tooltip("Mom wakes up, sits up and lifts the baby before the words appear.")]
        [SerializeField] bool momPicksUpBaby = true;
        [Tooltip("Mom in the bed. Empty = the ParentInBed marked \"Is Mom\".")]
        [SerializeField] ParentInBed mom;
        [SerializeField, Min(0.1f)] float sitUpSeconds = 1.6f;
        [Tooltip("How far Mom sits up from lying on her pillow, in degrees.")]
        [SerializeField, Range(30f, 85f)] float sitUpAngle = 55f;
        [Tooltip("How far Mom turns to her right (toward the door side of the bed) to take the baby, in degrees. She always takes the baby on this side.")]
        [SerializeField, Range(0f, 80f)] float turnToBaby = 55f;
        [Tooltip("Seconds to lift the baby. Keep it slow and smooth: moving someone's view in VR can be uncomfortable.")]
        [SerializeField, Min(0.5f)] float liftSeconds = 2.4f;
        [Tooltip("Restart by itself after this many seconds on the end screen.")]
        [SerializeField, Min(3f)] float restartAfterSeconds = 20f;

        [Header("Wrong Room")]
        [Tooltip("Silence in the dark room before the monster appears, in seconds.")]
        [SerializeField, Min(0f)] float scareDelay = 2.5f;
        [Tooltip("Where the monster hides, out of sight (behind the bed). Empty = it just appears in the baby's face.")]
        [SerializeField] Transform lurkSpot;
        [Tooltip("Seconds for the monster to rise from its hiding place and rush the baby.")]
        [SerializeField, Min(0.1f)] float rushSeconds = 1.1f;
        [Tooltip("How high it leaps while rushing, in metres. It also always climbs over furniture in its path.")]
        [SerializeField, Min(0f)] float leapHeight = 0.8f;
        [SerializeField] string wrongMessage = "Wrong room!";
        [SerializeField] string wrongSubMessage = "Clap to play again";
        [Tooltip("See-through red over the view after the jumpscare.")]
        [SerializeField] Color wrongTint = new Color(0.75f, 0.02f, 0.02f, 0.38f);
        [SerializeField] Color wrongTextColor = new Color(1f, 0.88f, 0.85f, 1f);

        [Header("Testing")]
        [Tooltip("In the Editor: G plays the Found Parents ending, B plays the Wrong Room ending.")]
        [SerializeField] bool keyboardInEditor = true;

        static bool s_ended;
        bool _clapped;

        // Mom-holds-the-baby state, kept while the celebration plays.
        Transform _momPivot;
        Quaternion _momPose;
        bool _holding;
        Vector3 _babyEyeLocal;
        float _babyYawOffset;
        // Where the baby's eyes end up: in front of Mom's chest, a little below her face.
        const float HoldForward = 0.55f, HoldUp = 0.24f;

        void Awake()
        {
            s_ended = false;
            if (!player) player = FindAnyObjectByType<CrawlLocomotion>(FindObjectsInactive.Include);
            if (!eye) eye = Camera.main;
            if (!monster) monster = FindAnyObjectByType<MonsterChase>(FindObjectsInactive.Include);
        }

        void Update()
        {
            if (s_ended) return;

            if (Application.isEditor && keyboardInEditor && Keyboard.current != null)
            {
                if (outcome == Outcome.FoundParents && Keyboard.current.gKey.wasPressedThisFrame) { Begin(); return; }
                if (outcome == Outcome.WrongRoom && Keyboard.current.bKey.wasPressedThisFrame) { Begin(); return; }
            }

            if (player && player.isActiveAndEnabled && Contains(player.transform.position + Vector3.up * 0.1f))
                Begin();
        }

        bool Contains(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            Vector3 h = zoneSize * 0.5f;
            return Mathf.Abs(p.x) <= h.x && Mathf.Abs(p.y) <= h.y && Mathf.Abs(p.z) <= h.z;
        }

        void Begin()
        {
            if (s_ended) return;
            s_ended = true;
            Debug.Log($"{name}: {outcome} ending.", this);
            StartCoroutine(outcome == Outcome.FoundParents ? FoundParents() : WrongRoom());
        }

        IEnumerator WrongRoom()
        {
            if (player) player.enabled = false;

            // Send the monster to its hiding place, crouched out of sight, and keep it still.
            NavMeshAgent agent = null;
            Vector3 hidden = Vector3.zero, risen = Vector3.zero;
            if (monster && lurkSpot)
            {
                if (!monster.gameObject.activeInHierarchy) monster.gameObject.SetActive(true);
                monster.enabled = false; // stops its chase (and its scream / red chase view)
                if (monster.TryGetComponent<MonsterPatrol>(out var patrol)) patrol.enabled = false;
                if (monster.TryGetComponent(out agent)) agent.enabled = false;
                foreach (var a in monster.GetComponentsInChildren<AudioSource>()) a.Stop();
                risen = lurkSpot.position;
                hidden = risen + Vector3.down * 1.7f;
                monster.transform.position = hidden;
                Vector3 look = Vector3.ProjectOnPlane(player.transform.position - risen, Vector3.up);
                if (look.sqrMagnitude > 0.01f) monster.transform.rotation = Quaternion.LookRotation(look);
            }

            yield return new WaitForSecondsRealtime(scareDelay);

            // It rises from behind the bed and rushes the baby, climbing over whatever is in the way.
            if (monster && lurkSpot)
            {
                Vector3 toBaby = Vector3.ProjectOnPlane(player.transform.position - risen, Vector3.up);
                // stop short of the baby; the jumpscare takes it from there
                Vector3 target = risen + toBaby - toBaby.normalized * Mathf.Min(0.9f, toBaby.magnitude * 0.5f);
                float rise = rushSeconds * 0.4f;
                for (float t = 0f; t < rushSeconds; t += Time.unscaledDeltaTime)
                {
                    float up = Mathf.SmoothStep(0f, 1f, t / rise);
                    float rush = Mathf.Clamp01((t - rise) / (rushSeconds - rise));
                    float along = rush * rush * (3f - 2f * rush);
                    Vector3 p = Vector3.Lerp(risen, target, along);
                    float y = Mathf.Lerp(hidden.y, risen.y, up);
                    if (rush > 0f)
                        y = Mathf.Max(y, SurfaceUnder(p, risen.y) + Mathf.Sin(rush * Mathf.PI) * leapHeight);
                    monster.transform.position = new Vector3(p.x, y, p.z);
                    yield return null;
                }
            }

            if (monster)
            {
                monster.enabled = true;
                monster.CatchPlayer(restartScene: false);
                yield return new WaitForSecondsRealtime(1.25f);
            }

            // See-through red, "Wrong room!", clap to play again.
            BuildScreen(out _, out var glow, out var title, out var hint, wrongMessage, wrongSubMessage, new Color(0.25f, 0f, 0f, 0.7f));
            var titleRect = title.rectTransform;
            Vector2 home = titleRect.anchoredPosition;
            var clap = player ? player.GetComponent<ClapDetector>() : null;
            if (clap) clap.onClap.AddListener(OnClap);
            float start = Time.unscaledTime;
            while (true)
            {
                float t = Time.unscaledTime - start;
                float fade = Mathf.SmoothStep(0f, 1f, t / 0.6f);
                glow.color = new Color(wrongTint.r, wrongTint.g, wrongTint.b, wrongTint.a * fade);

                float pop = Mathf.Clamp01((t - 0.2f) / 0.35f);
                titleRect.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, Mathf.SmoothStep(0f, 1f, pop));
                float shake = Mathf.Max(0f, 1f - t / 1.2f) * 14f;
                titleRect.anchoredPosition = home + new Vector2(Mathf.Sin(t * 61f) * shake, Mathf.Sin(t * 47f) * shake * 0.5f);
                title.color = new Color(wrongTextColor.r, wrongTextColor.g, wrongTextColor.b, pop);
                if (t > 2f) hint.color = new Color(wrongTextColor.r, wrongTextColor.g, wrongTextColor.b, Mathf.Clamp01(t - 2f) * (0.55f + 0.2f * Mathf.Sin(t * 3f)));

                bool done = t > 2f && (_clapped || t > restartAfterSeconds
                    || (Application.isEditor && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame));
                if (done) break;
                yield return null;
            }
            if (clap) clap.onClap.RemoveListener(OnClap);
            SceneManager.LoadScene(gameObject.scene.path);
        }

        IEnumerator FoundParents()
        {
            if (player) player.enabled = false;
            if (monster) monster.gameObject.SetActive(false);
            StopOtherMusic();

            var music = gameObject.AddComponent<AudioSource>();
            music.clip = happyMusic;
            music.loop = true;
            music.spatialBlend = 0f;
            music.volume = 0f;
            if (happyMusic) music.Play();
            StartCoroutine(FadeMusicIn(music));

            if (momPicksUpBaby) yield return MomPicksUpBaby();

            BuildScreen(out var root, out var glow, out var title, out var hint, message, subMessage, new Color(0.3f, 0.15f, 0.05f, 0.6f));
            title.rectTransform.localScale = Vector3.zero;
            var font = title.font;
            var overlay = title.material;
            var pictureShader = Resources.Load<Shader>("EndingOverlayPicture");
            var pictureOverlay = pictureShader ? new Material(pictureShader) : null;

            Color ambientFrom = RenderSettings.ambientLight;
            float fogFrom = RenderSettings.fogDensity;
            var titleRect = title.rectTransform;
            Vector2 titleHome = titleRect.anchoredPosition;

            float start = Time.unscaledTime, nextCheer = start + 0.4f;
            var clap = player ? player.GetComponent<ClapDetector>() : null;
            if (clap) clap.onClap.AddListener(OnClap);

            while (true)
            {
                float t = Time.unscaledTime - start;
                float fade = Mathf.SmoothStep(0f, 1f, t / fadeSeconds);

                glow.color = new Color(tint.r, tint.g, tint.b, tint.a * fade);
                if (_holding) RockBaby(Time.unscaledTime);
                if (warmUpRoom)
                {
                    RenderSettings.ambientLight = Color.Lerp(ambientFrom, roomAmbient, fade);
                    RenderSettings.fogDensity = Mathf.Lerp(fogFrom, 0.02f, fade);
                }

                // The message pops in with a little bounce after half a second, then floats.
                float pop = Mathf.Clamp01((t - 0.5f) / 0.6f);
                float u = pop - 1f; // ease-out-back: overshoots a little, then settles
                float scale = pop <= 0f ? 0f : 1f + 2.70158f * u * u * u + 1.70158f * u * u;
                titleRect.localScale = Vector3.one * Mathf.Max(0f, scale);
                titleRect.anchoredPosition = titleHome + new Vector2(0f, Mathf.Sin(t * 1.6f) * 12f);
                titleRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.1f) * 2f);
                title.color = new Color(textColor.r, textColor.g, textColor.b, pop);

                if (t > 3f) hint.color = new Color(textColor.r, textColor.g, textColor.b, Mathf.Clamp01((t - 3f) / 1f) * (0.55f + 0.2f * Mathf.Sin(t * 3f)));

                if (Time.unscaledTime >= nextCheer)
                {
                    nextCheer = Time.unscaledTime + Random.Range(0.35f, 0.7f);
                    bool toy = toyPictures.Length > 0 && (cheers.Length == 0 || Random.value < toyChance);
                    if (toy) StartCoroutine(FloatingToy(root.transform, pictureOverlay));
                    else if (cheers.Length > 0) StartCoroutine(Cheer(root.transform, font, overlay));
                }

                bool done = t > 2.5f && (_clapped || t > restartAfterSeconds
                    || (Application.isEditor && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame));
                if (done) break;
                yield return null;
            }

            if (clap) clap.onClap.RemoveListener(OnClap);
            SceneManager.LoadScene(gameObject.scene.path);
        }

        IEnumerator Cheer(Transform parent, Font font, Material overlay)
        {
            string word = cheers[Random.Range(0, cheers.Length)];
            // Keep clear of the middle band where the main message sits.
            float x = Random.value < 0.5f ? Random.Range(0.08f, 0.32f) : Random.Range(0.68f, 0.92f);
            float y = Random.Range(0.5f, 0.7f);
            var text = MakeText(parent, "Cheer", word, font, Random.Range(36, 56), new Vector2(x - 0.1f, y), new Vector2(x + 0.1f, y + 0.08f));
            if (overlay) text.material = overlay;
            var shadow = text.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0.3f, 0.15f, 0.05f, 0.5f);
            shadow.effectDistance = new Vector2(2f, -2f);
            var rect = text.rectTransform;
            float drift = Random.Range(220f, 340f), sway = Random.Range(-40f, 40f), spin = Random.Range(-12f, 12f);
            const float life = 2.6f;
            for (float t = 0f; t < life; t += Time.unscaledDeltaTime)
            {
                float k = t / life;
                rect.anchoredPosition = new Vector2(Mathf.Sin(k * Mathf.PI * 2f) * sway * 0.3f + sway * k, drift * k);
                rect.localRotation = Quaternion.Euler(0f, 0f, spin * k);
                float a = k < 0.2f ? k / 0.2f : 1f - Mathf.InverseLerp(0.55f, 1f, k);
                text.color = new Color(textColor.r, textColor.g, textColor.b, a * 0.9f);
                yield return null;
            }
            Destroy(text.gameObject);
        }

        IEnumerator FloatingToy(Transform parent, Material overlay)
        {
            var picture = toyPictures[Random.Range(0, toyPictures.Length)];
            if (!picture) yield break;
            float x = Random.value < 0.5f ? Random.Range(0.06f, 0.3f) : Random.Range(0.7f, 0.94f);
            float y = Random.Range(0.46f, 0.66f);
            var image = new GameObject("Toy", typeof(RectTransform)).AddComponent<RawImage>();
            image.transform.SetParent(parent, false);
            image.texture = picture;
            if (overlay) image.material = overlay;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(x, y);
            float size = Random.Range(260f, 380f);
            rect.sizeDelta = new Vector2(size, size);
            float drift = Random.Range(300f, 440f), sway = Random.Range(-60f, 60f);
            float spin = Random.Range(-35f, 35f), wobble = Random.Range(8f, 16f);
            const float life = 3.2f;
            for (float t = 0f; t < life; t += Time.unscaledDeltaTime)
            {
                float k = t / life;
                rect.anchoredPosition = new Vector2(Mathf.Sin(k * Mathf.PI * 2f) * sway * 0.3f + sway * k, drift * k);
                rect.localRotation = Quaternion.Euler(0f, 0f, spin * k + Mathf.Sin(t * 5f) * wobble);
                float pop = Mathf.Clamp01(k / 0.15f);
                rect.localScale = Vector3.one * (pop < 1f ? Mathf.SmoothStep(0.3f, 1.08f, pop) : 1f);
                float a = k < 0.15f ? k / 0.15f : 1f - Mathf.InverseLerp(0.6f, 1f, k);
                image.color = new Color(1f, 1f, 1f, a);
                yield return null;
            }
            Destroy(image.gameObject);
        }

        IEnumerator FadeMusicIn(AudioSource music)
        {
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 2f)
            {
                music.volume = Mathf.SmoothStep(0f, musicVolume, t);
                yield return null;
            }
            music.volume = musicVolume;
        }

        // Mom wakes, sits up, turns to the baby and lifts it to her chest.
        IEnumerator MomPicksUpBaby()
        {
            if (!mom)
                foreach (var p in FindObjectsByType<ParentInBed>(FindObjectsInactive.Exclude))
                    if (p.isMom) { mom = p; break; }
            if (!mom || !mom.Spine || !player || !eye) yield break;

            // The room lights come up and the baby's headlight goes off (it would glare on Mom's face).
            var headlight = player.GetComponentInChildren<EscapeKitchen.Player.Headlight>();
            if (headlight) headlight.SetOn(false);
            Color ambientFrom = RenderSettings.ambientLight;
            float fogFrom = RenderSettings.fogDensity;
            StartCoroutine(Lerp(1.5f, k =>
            {
                if (!warmUpRoom) return;
                RenderSettings.ambientLight = Color.Lerp(ambientFrom, roomAmbient, k);
                RenderSettings.fogDensity = Mathf.Lerp(fogFrom, 0.02f, k);
            }));

            // Her upper body hinges at the spine; the pivot carries that turn (identity = lying down).
            // The baby bursts into tears; that's what wakes Mom.
            if (!string.IsNullOrEmpty(babyLine))
                yield return Say(babyLine, babyLineColor, babyLineSeconds, babyCry, crying: true, null);

            mom.WakeUp();
            _momPivot = new GameObject("Mom Upper Body (sitting up)").transform;
            _momPivot.SetParent(mom.transform.parent, true);
            _momPivot.SetPositionAndRotation(mom.Spine.position, Quaternion.identity);

            yield return new WaitForSecondsRealtime(0.5f);

            // A little stir and a blink, then she sits up, opens her eyes and smiles.
            yield return Lerp(0.6f, k =>
            {
                _momPivot.rotation = Quaternion.AngleAxis(Mathf.Sin(k * Mathf.PI * 2f) * 4f, Vector3.forward);
                mom.SetEyes(Mathf.Sin(k * Mathf.PI) * 0.35f);
                PoseMom(eye.transform.position, k * 0.3f);
            });
            bool smiled = false;
            yield return Lerp(sitUpSeconds, k =>
            {
                float e = Mathf.SmoothStep(0f, 1f, k);
                _momPivot.rotation = Quaternion.AngleAxis(sitUpAngle * e, Vector3.right);
                mom.FoldCovers(e);
                mom.SetEyes(Mathf.InverseLerp(0.2f, 0.6f, k));
                if (!smiled && k > 0.6f) { smiled = true; mom.Smile(); }
                PoseMom(eye.transform.position, 0.3f + 0.5f * e);
            });

            // She turns to her right, toward the door side of the bed, where the baby comes in.
            float yaw = turnToBaby;
            Quaternion sitting = Quaternion.AngleAxis(sitUpAngle, Vector3.right);
            yield return Lerp(0.8f, k =>
            {
                _momPivot.rotation = Quaternion.AngleAxis(Mathf.SmoothStep(0f, yaw, k), Vector3.up) * sitting;
                PoseMom(eye.transform.position, 0.8f + 0.2f * k);
            });
            _momPose = _momPivot.rotation;

            // Arms reach out, then she lifts the baby up to her chest.
            var rig = player.transform;
            var controller = rig.GetComponent<CharacterController>();
            if (controller) controller.enabled = false;

            Vector3 front = Vector3.ProjectOnPlane(_momPivot.forward, Vector3.up).normalized;
            Vector3 startEye = eye.transform.position;
            Vector3 endEye = mom.Chest.position + front * HoldForward + Vector3.up * HoldUp;
            Vector3 peak = Vector3.Lerp(startEye, endEye, 0.5f) + Vector3.up * 0.25f;
            Quaternion startRot = rig.rotation;
            Vector3 faceMom = Vector3.ProjectOnPlane(mom.Head.position - endEye, Vector3.up);
            Quaternion endRot = Quaternion.LookRotation(faceMom.sqrMagnitude > 0.001f ? faceMom : rig.forward, Vector3.up);

            // reach
            yield return Lerp(0.7f, k => PoseMom(startEye, 1f, startEye + Vector3.down * 0.15f, Mathf.SmoothStep(0f, 1f, k)));
            // lift
            yield return Lerp(liftSeconds, k =>
            {
                float e = k * k * (3f - 2f * k);
                Vector3 a = Vector3.Lerp(startEye, peak, e), b = Vector3.Lerp(peak, endEye, e);
                Vector3 eyeTarget = Vector3.Lerp(a, b, e);
                rig.rotation = Quaternion.Slerp(startRot, endRot, e);
                rig.position += eyeTarget - eye.transform.position;
                PoseMom(eyeTarget, 1f, eyeTarget + Vector3.down * 0.15f, 1f);
            });

            _babyEyeLocal = _momPivot.InverseTransformPoint(eye.transform.position);
            _babyYawOffset = rig.eulerAngles.y - _momPivot.eulerAngles.y;
            _holding = true;
            yield return new WaitForSecondsRealtime(0.3f);

            // She rocks the baby and calms it down before the celebration.
            if (!string.IsNullOrEmpty(momLine))
                yield return Say("Mom: " + momLine, momLineColor, momLineSeconds, momVoice, crying: false, () => RockBaby(Time.unscaledTime));
        }

        // A spoken line, shown as a caption in the baby's view. Crying lines shake a little.
        IEnumerator Say(string line, Color color, float seconds, AudioClip clip, bool crying, System.Action eachFrame)
        {
            var root = new GameObject("Dialogue", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = eye;
            canvas.planeDistance = 0.6f;
            canvas.sortingOrder = 101;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var text = MakeText(root.transform, "Line", "", font, 50, new Vector2(0.05f, 0.66f), new Vector2(0.95f, 0.9f));
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.lineSpacing = 1.1f;
            // First line big (the cry), the rest normal size.
            int br = line.IndexOf('\n');
            text.text = br > 0 ? "<size=86><b>" + line.Substring(0, br) + "</b></size>\n" + line.Substring(br + 1) : line;
            if (br < 0) text.fontSize = 68; // a single short line (Mom's) reads bigger
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.65f);
            outline.effectDistance = new Vector2(3f, -3f);
            var shader = Resources.Load<Shader>("CribIntroOverlay");
            if (shader) text.material = new Material(shader);

            AudioSource voice = null;
            if (clip)
            {
                voice = root.AddComponent<AudioSource>();
                voice.spatialBlend = 0f;
                voice.PlayOneShot(clip);
            }

            var rect = text.rectTransform;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float a = Mathf.Min(Mathf.Clamp01(t / 0.25f), Mathf.Clamp01((seconds - t) / 0.35f));
                text.color = new Color(color.r, color.g, color.b, a);
                rect.anchoredPosition = crying
                    ? new Vector2(Mathf.Sin(t * 43f) * 5f, Mathf.Sin(t * 31f) * 3f)
                    : new Vector2(0f, Mathf.Sin(t * 2f) * 4f);
                eachFrame?.Invoke();
                yield return null;
            }
            Destroy(root);
        }

        // Applies Mom's upper-body turn, her gaze and (optionally) her hands on the baby.
        void PoseMom(Vector3 lookAt, float lookWeight, Vector3 babyBody = default, float reach = 0f)
        {
            mom.SetUpperBody(_momPivot.rotation);
            mom.LookAt(lookAt, lookWeight * 0.7f);
            if (reach <= 0f) { mom.RestArms(); return; }
            Vector3 side = Vector3.ProjectOnPlane(_momPivot.right, Vector3.up).normalized * 0.11f;
            mom.Reach(babyBody - side, babyBody + side, reach);
        }

        // Gentle rocking while Mom holds the baby.
        void RockBaby(float time)
        {
            if (!_momPivot || !mom) return;
            _momPivot.rotation = Quaternion.AngleAxis(Mathf.Sin(time * 1.4f) * 5f, Vector3.up) * _momPose;
            var rig = player.transform;
            rig.rotation = Quaternion.Euler(0f, _momPivot.eulerAngles.y + _babyYawOffset, 0f);
            Vector3 eyeTarget = _momPivot.TransformPoint(_babyEyeLocal);
            rig.position += eyeTarget - eye.transform.position;
            PoseMom(eyeTarget, 1f, eyeTarget + Vector3.down * 0.15f, 1f);
        }

        static IEnumerator Lerp(float seconds, System.Action<float> step)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                step(t / seconds);
                yield return null;
            }
            step(1f);
        }

        // Top of whatever the monster would be standing on at this spot (the floor, or the bed it climbs over).
        float SurfaceUnder(Vector3 at, float floorY)
        {
            float top = floorY;
            foreach (var hit in Physics.RaycastAll(new Vector3(at.x, floorY + 2.5f, at.z), Vector3.down, 3f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (monster && hit.collider.transform.IsChildOf(monster.transform)) continue;
                if (player && hit.collider.transform.IsChildOf(player.transform)) continue;
                if (hit.point.y < floorY + 1.4f) top = Mathf.Max(top, hit.point.y);
            }
            return top;
        }

        void OnClap() => _clapped = true;

        static void StopOtherMusic()
        {
            foreach (var source in FindObjectsByType<AudioSource>())
                if (source.isPlaying && source.clip && source.clip.name.Contains("Music"))
                    source.Stop();
        }

        void BuildScreen(out GameObject root, out RawImage glow, out Text title, out Text hint, string titleText, string hintText, Color outlineColor)
        {
            root = new GameObject("Ending Screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = eye;
            canvas.planeDistance = 0.6f;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            glow = new GameObject("Tint", typeof(RectTransform)).AddComponent<RawImage>();
            glow.transform.SetParent(root.transform, false);
            Stretch(glow.rectTransform, new Vector2(-0.2f, -0.2f), new Vector2(1.2f, 1.2f));
            glow.color = new Color(tint.r, tint.g, tint.b, 0f);
            glow.raycastTarget = false;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            title = MakeText(root.transform, "Title", titleText, font, 92,
                new Vector2(0.05f, 0.53f), new Vector2(0.95f, 0.67f));
            title.fontStyle = FontStyle.Bold;
            hint = MakeText(root.transform, "Hint", hintText, font, 38,
                new Vector2(0.1f, 0.46f), new Vector2(0.9f, 0.53f));
            foreach (var t in new[] { title, hint })
            {
                var outline = t.gameObject.AddComponent<Outline>();
                outline.effectColor = outlineColor;
                outline.effectDistance = new Vector2(3f, -3f);
            }

            // Draw on top of everything: the baby's eyes are close to the floor and walls, which would
            // otherwise cut through the words. Same overlay shader as the crib intro.
            var shader = Resources.Load<Shader>("CribIntroOverlay");
            if (shader)
            {
                var overlay = new Material(shader);
                glow.material = overlay;
                title.material = overlay;
                hint.material = overlay;
            }
        }

        static Text MakeText(Transform parent, string name, string text, Font font, int size, Vector2 min, Vector2 max)
        {
            var t = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            t.transform.SetParent(parent, false);
            Stretch(t.rectTransform, min, max);
            t.text = text;
            t.font = font;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.color = new Color(0.25f, 0.18f, 0.1f, 0f);
            t.raycastTarget = false;
            return t;
        }

        static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = outcome == Outcome.FoundParents ? new Color(0.3f, 1f, 0.4f, 0.25f) : new Color(1f, 0.2f, 0.2f, 0.25f);
            Gizmos.DrawCube(Vector3.zero, zoneSize);
            Gizmos.color = outcome == Outcome.FoundParents ? new Color(0.3f, 1f, 0.4f, 0.9f) : new Color(1f, 0.2f, 0.2f, 0.9f);
            Gizmos.DrawWireCube(Vector3.zero, zoneSize);
        }
    }
}
