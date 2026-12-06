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
            if (opened || !HandPusher.IsHandCollider(other)) return;

            float side = transform.InverseTransformPoint(other.bounds.center).z - panel.center.z;
            if (Mathf.Abs(side) < 0.001f) return;

            // The panel extends along local X. Swing away from the contacting hand.
            float direction = Mathf.Sign(panel.center.x * side);
            target = transform.localRotation * Quaternion.Euler(0f, direction * 90f, 0f);
            opened = true;

            if (originalDoor.openDoor && TryGetComponent(out AudioSource source))
                source.PlayOneShot(originalDoor.openDoor);
        }

        void FixedUpdate()
        {
            if (!opened) return;
            transform.localRotation = Quaternion.RotateTowards(
                transform.localRotation, target, 240f * Time.fixedDeltaTime);
        }
    }
}
