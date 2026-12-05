using UnityEngine;
using UnityEngine.Rendering;

namespace EscapeKitchen.World
{
    /// <summary>
    /// Makes the house dark when the game runs: no sun, near-black ambient light, no sky
    /// reflections, a night sky in the windows and black fog that swallows distant light.
    /// The baby sees by its <see cref="Player.Headlight"/>. Only applies in play mode, so the
    /// scene stays lit while editing.
    /// </summary>
    [DisallowMultipleComponent]
    public class DarkAtmosphere : MonoBehaviour
    {
        [Tooltip("Light that reaches everything. Keep it a hair above black: pure black in a headset is disorienting.")]
        [SerializeField] Color ambient = new Color(0.008f, 0.009f, 0.014f);
        [Tooltip("Shine of the sky reflected in glossy surfaces (0 = none).")]
        [SerializeField, Range(0f, 1f)] float reflectionIntensity = 0f;
        [Tooltip("Sky seen through the windows. Empty = keep the scene's sky.")]
        [SerializeField] Material nightSky;
        [Tooltip("Directional lights (the sun) are scaled by this. 0 = turned off.")]
        [SerializeField, Range(0f, 1f)] float sunScale = 0f;

        [Header("Fog")]
        [SerializeField] bool fog = true;
        [SerializeField] Color fogColor = Color.black;
        [Tooltip("Higher = the headlight reaches less far before things fade to black.")]
        [SerializeField] float fogDensity = 0.12f;

        void Awake()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            RenderSettings.reflectionIntensity = reflectionIntensity;
            if (nightSky != null) RenderSettings.skybox = nightSky;

            RenderSettings.fog = fog;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;

            foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (light.type != LightType.Directional) continue;
                light.intensity *= sunScale;
                if (sunScale <= 0f) light.enabled = false;
            }

            DynamicGI.UpdateEnvironment();
        }
    }
}
