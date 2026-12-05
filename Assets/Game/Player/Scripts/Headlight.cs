using UnityEngine;
using UnityEngine.Events;

namespace EscapeKitchen.Player
{
    /// <summary>
    /// The baby's headlight: a spot light on the forehead that a clap switches on, and the next
    /// clap switches off again. Fades briefly instead of popping.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public class Headlight : MonoBehaviour
    {
        [Tooltip("Claps from here toggle the light. Leave empty to drive it from your own code (Toggle / SetOn).")]
        [SerializeField] ClapDetector clapDetector;
        [Tooltip("Off = the game starts in the dark.")]
        [SerializeField] bool startOn = false;
        [Tooltip("Light intensity when fully on.")]
        [SerializeField] float intensity = 1.5f;
        [Tooltip("Seconds to fade on or off.")]
        [SerializeField] float fadeTime = 0.08f;

        public UnityEvent<bool> onToggled = new UnityEvent<bool>();

        public bool IsOn { get; private set; }

        Light _light;
        float _level; // 0 = dark, 1 = full

        void Awake()
        {
            _light = GetComponent<Light>();
            IsOn = startOn;
            _level = startOn ? 1f : 0f;
            Apply();
        }

        void OnEnable()
        {
            if (clapDetector != null) clapDetector.onClap.AddListener(Toggle);
        }

        void OnDisable()
        {
            if (clapDetector != null) clapDetector.onClap.RemoveListener(Toggle);
        }

        public void Toggle() => SetOn(!IsOn);

        public void SetOn(bool on)
        {
            if (IsOn == on) return;
            IsOn = on;
            onToggled.Invoke(on);
        }

        void Update()
        {
            float target = IsOn ? 1f : 0f;
            if (Mathf.Approximately(_level, target)) return;
            _level = fadeTime > 0f ? Mathf.MoveTowards(_level, target, Time.deltaTime / fadeTime) : target;
            Apply();
        }

        void Apply()
        {
            _light.intensity = intensity * _level;
            _light.enabled = _level > 0f;
        }
    }
}
