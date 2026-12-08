using UnityEngine;

namespace EscapeKitchen.World
{
    /// <summary>
    /// Makes a sleeping parent breathe: the chest under the covers slowly rises and falls.
    /// Put it on the parent's root; drag the parts under the covers into <see cref="chest"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SleepingParent : MonoBehaviour
    {
        [Tooltip("The parts under the covers that rise and fall (body, shoulders).")]
        [SerializeField] Transform[] chest = new Transform[0];
        [Tooltip("Seconds per breath.")]
        [SerializeField, Min(0.5f)] float breathSeconds = 4.2f;
        [Tooltip("How much the chest swells, as a fraction of its height.")]
        [SerializeField, Range(0f, 0.2f)] float swell = 0.06f;
        [Tooltip("Start part-way through a breath so the two parents don't breathe in sync.")]
        [SerializeField, Range(0f, 1f)] float phase = 0f;

        Vector3[] _baseScales;

        void Awake()
        {
            _baseScales = new Vector3[chest.Length];
            for (int i = 0; i < chest.Length; i++)
                if (chest[i]) _baseScales[i] = chest[i].localScale;
        }

        void Update()
        {
            float k = 0.5f - 0.5f * Mathf.Cos((Time.time / breathSeconds + phase) * Mathf.PI * 2f);
            for (int i = 0; i < chest.Length; i++)
            {
                if (!chest[i]) continue;
                Vector3 s = _baseScales[i];
                // The parts lie on their side, so their thickness is local Z.
                chest[i].localScale = new Vector3(s.x, s.y, s.z * (1f + swell * k));
            }
        }
    }
}
