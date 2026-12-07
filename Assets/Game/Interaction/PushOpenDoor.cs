using EscapeKitchen.Player;
using UnityEngine;

namespace EscapeKitchen.Interaction
{
    [DisallowMultipleComponent]
    public sealed class PushOpenDoor : MonoBehaviour
    {
        [SerializeField] BoxCollider panel;
        [SerializeField] DoorScript.Door originalDoor;
        Quaternion target;
        bool opened;

        void Awake()
        {
            originalDoor.enabled = false;
            var body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var sensor = gameObject.AddComponent<BoxCollider>();
            sensor.center = panel.center;
            // Extend past the solid face on both sides so contact can be detected.
            float depth = 0.08f / Mathf.Max(Mathf.Abs(transform.lossyScale.z), 0.001f);
            sensor.size = panel.size + Vector3.forward * depth;
            sensor.isTrigger = true;
        }

        void OnTriggerEnter(Collider other) => TryOpen(other);
        void OnTriggerStay(Collider other) => TryOpen(other);

        void TryOpen(Collider other)
        {
            if (!HandPusher.IsHandCollider(other)) return;

            // Use the player's side even if the reaching hand has crossed the panel.
            var player = HandPusher.GetProbePlayer(other);
            OpenAwayFrom(player ? player.transform.position : other.bounds.center);
        }

        public void OpenAwayFrom(Vector3 contactPosition)
        {
            if (opened) return;

            Vector3 panelCenter = transform.TransformPoint(panel.center);
            Vector3 hingeToPanel = transform.TransformVector(Vector3.right * panel.center.x);
            Vector3 positiveSwing = Vector3.Cross(transform.up, hingeToPanel);
            float towardContact = Vector3.Dot(positiveSwing, contactPosition - panelCenter);
            if (Mathf.Abs(towardContact) < 0.001f) return;

            float direction = towardContact > 0f ? -1f : 1f;
            // Rotating below a non-uniformly scaled frame stretches the panel.
            // Keep its closed world pose and dimensions before starting the swing.
            transform.SetParent(null, worldPositionStays: true);
            target = transform.rotation * Quaternion.Euler(0f, direction * 90f, 0f);
            opened = true;

            if (originalDoor.openDoor && TryGetComponent(out AudioSource source))
                source.PlayOneShot(originalDoor.openDoor);
        }

        void FixedUpdate()
        {
            if (!opened) return;
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, target, 240f * Time.fixedDeltaTime);
        }
    }
}
