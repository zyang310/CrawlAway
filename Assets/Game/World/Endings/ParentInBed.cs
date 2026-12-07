using UnityEngine;

namespace EscapeKitchen.World
{
    /// <summary>
    /// Poses one of the Hodaart humanoid characters lying in the parents' bed, and lets
    /// <see cref="DoorEnding"/> wake them up: open the eyes, smile, sit up and reach for the baby.
    /// The character's own Animators are turned off; its bones keep the pose saved in the scene.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ParentInBed : MonoBehaviour
    {
        [Tooltip("The character's body Animator (used only to find its bones).")]
        [SerializeField] Animator body;
        [Tooltip("The character's \"Head Parts\" object (eyes, eyelids, mouths).")]
        [SerializeField] Transform headParts;
        [Tooltip("This is Mom: DoorEnding wakes this one up.")]
        public bool isMom;
        [Tooltip("This parent's half of the duvet. Mom's folds down toward her lap when she sits up.")]
        [SerializeField] Transform covers;
        [Tooltip("How far the duvet's top edge folds back when this parent sits up, in metres.")]
        [SerializeField, Min(0f)] float foldBack = 0.32f;
        [SerializeField, Min(0.5f)] float breathSeconds = 4.2f;
        [Tooltip("How far the chest rocks with each breath, in degrees.")]
        [SerializeField, Range(0f, 5f)] float breathDegrees = 1.5f;
        [SerializeField, Range(0f, 1f)] float breathPhase;

        // Eyelid angles from the pack's Base and Blink animations.
        const float UpperOpen = 60f, UpperClosed = 110f, LowerOpen = -30f, LowerClosed = -72f;
        const int SleepMouth = 8, SmileMouth = 9;

        Transform _spine, _chest, _neck, _head, _upL, _loL, _handL, _upR, _loR, _handR;
        Transform _lidUL, _lidUR, _lidLL, _lidLR;
        Quaternion _spineRest, _chestRestLocal, _headRestLocal, _upLRest, _loLRest, _upRRest, _loRRest;
        Vector3 _coversScale, _coversPos, _faceLocal = Vector3.forward;
        bool _awake;

        public Transform Spine => _spine;
        public Transform Chest => _chest ? _chest : _spine;
        public Transform Head => _head;

        void Awake()
        {
            if (!body) body = GetComponentInChildren<Animator>();
            foreach (var a in GetComponentsInChildren<Animator>(true)) a.enabled = false;
            if (!headParts && body)
                foreach (var t in body.GetComponentsInChildren<Transform>(true))
                    if (t.name.EndsWith("Head Parts")) { headParts = t; break; }

            _spine = Bone(HumanBodyBones.Spine);
            _chest = Bone(HumanBodyBones.Chest);
            _neck = Bone(HumanBodyBones.Neck);
            _head = Bone(HumanBodyBones.Head);
            _upL = Bone(HumanBodyBones.LeftUpperArm); _loL = Bone(HumanBodyBones.LeftLowerArm); _handL = Bone(HumanBodyBones.LeftHand);
            _upR = Bone(HumanBodyBones.RightUpperArm); _loR = Bone(HumanBodyBones.RightLowerArm); _handR = Bone(HumanBodyBones.RightHand);
            if (_spine) _spineRest = _spine.rotation;
            if (_chest) _chestRestLocal = _chest.localRotation;
            if (_head) _headRestLocal = _head.localRotation;
            if (_upL) { _upLRest = _upL.localRotation; _loLRest = _loL.localRotation; }
            if (_upR) { _upRRest = _upR.localRotation; _loRRest = _loR.localRotation; }
            if (headParts)
            {
                _lidUL = headParts.Find("L Upper Eyelid"); _lidUR = headParts.Find("R Upper Eyelid");
                _lidLL = headParts.Find("L Lower Eyelid"); _lidLR = headParts.Find("R Lower Eyelid");
            }
            var eyeL = headParts ? headParts.Find("L Eye") : null;
            var eyeR = headParts ? headParts.Find("R Eye") : null;
            if (_head && eyeL && eyeR) // which way the face points, in the head bone's own axes
                _faceLocal = _head.InverseTransformDirection((eyeL.position + eyeR.position) * 0.5f - _head.position).normalized;
            if (covers) { _coversScale = covers.localScale; _coversPos = covers.localPosition; }
            SetEyes(0f);
            SetMouth(SleepMouth);
        }

        Transform Bone(HumanBodyBones b) => body && body.isHuman ? body.GetBoneTransform(b) : null;

        // Slow breathing: the chest gently rises and falls while asleep.
        void LateUpdate()
        {
            if (_awake || !_chest) return;
            float k = 0.5f - 0.5f * Mathf.Cos((Time.time / breathSeconds + breathPhase) * Mathf.PI * 2f);
            _chest.localRotation = _chestRestLocal;
            _chest.rotation = Quaternion.AngleAxis(breathDegrees * k, Vector3.right) * _chest.rotation;
        }

        /// <summary>0 = asleep (closed), 1 = wide awake.</summary>
        public void SetEyes(float open)
        {
            float up = Mathf.Lerp(UpperClosed, UpperOpen, open), lo = Mathf.Lerp(LowerClosed, LowerOpen, open);
            if (_lidUL) _lidUL.localEulerAngles = new Vector3(up, -10f, 0f);
            if (_lidUR) _lidUR.localEulerAngles = new Vector3(up, 10f, 0f);
            if (_lidLL) _lidLL.localEulerAngles = new Vector3(lo, -10f, 0f);
            if (_lidLR) _lidLR.localEulerAngles = new Vector3(lo, 10f, 0f);
        }

        public void Smile() => SetMouth(SmileMouth);

        void SetMouth(int n)
        {
            var mouths = headParts ? headParts.Find("Mouth") : null;
            if (!mouths) return;
            foreach (Transform m in mouths) m.gameObject.SetActive(m.name == $"Mouth {n:00}");
        }

        /// <summary>Called when this parent starts waking: breathing under the covers stops.</summary>
        public void WakeUp()
        {
            _awake = true;
            if (_chest) _chest.localRotation = _chestRestLocal;
        }

        /// <summary>Folds this parent's half of the duvet back from the chest. 0 = tucked in, 1 = folded to the lap.</summary>
        public void FoldCovers(float k)
        {
            if (!covers) return;
            float back = foldBack * k; // the duvet is a box: shorten it from the pillow end
            float depth = Mathf.Max(0.05f, _coversScale.z - back / covers.parent.lossyScale.z);
            covers.localScale = new Vector3(_coversScale.x, _coversScale.y, depth);
            covers.localPosition = _coversPos + covers.parent.InverseTransformVector(Vector3.forward * back * 0.5f);
        }

        /// <summary>Turns the upper body (spine and up) by a world rotation, hinged at the spine.</summary>
        public void SetUpperBody(Quaternion turn)
        {
            if (_spine) _spine.rotation = turn * _spineRest;
        }

        /// <summary>Turns the head part of the way toward a point.</summary>
        public void LookAt(Vector3 target, float weight)
        {
            if (!_head) return;
            _head.localRotation = _headRestLocal;
            Vector3 face = _head.TransformDirection(_faceLocal), to = target - _head.position;
            if (to.sqrMagnitude < 1e-6f) return;
            _head.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(face, to), weight) * _head.rotation;
        }

        /// <summary>Puts the arms back the way they lie under the covers.</summary>
        public void RestArms()
        {
            if (_upL) { _upL.localRotation = _upLRest; _loL.localRotation = _loLRest; }
            if (_upR) { _upR.localRotation = _upRRest; _loR.localRotation = _loRRest; }
        }

        /// <summary>Moves each hand toward its target. reach 0 = resting arms, 1 = hands on the targets.</summary>
        public void Reach(Vector3 leftHand, Vector3 rightHand, float reach)
        {
            RestArms();
            if (!_upL || !_upR) return;
            Vector3 outL = (_upL.position - _upR.position).normalized; // elbows bend down and out to the sides
            SolveArm(_upL, _loL, _handL, Vector3.Lerp(_handL.position, leftHand, reach), Vector3.down + outL * 0.8f);
            SolveArm(_upR, _loR, _handR, Vector3.Lerp(_handR.position, rightHand, reach), Vector3.down - outL * 0.8f);
        }

        static void SolveArm(Transform up, Transform lo, Transform hand, Vector3 target, Vector3 bendHint)
        {
            float a = Vector3.Distance(up.position, lo.position), b = Vector3.Distance(lo.position, hand.position);
            Vector3 toTarget = target - up.position;
            float d = Mathf.Clamp(toTarget.magnitude, 0.01f, a + b - 0.001f);
            Vector3 dir = toTarget.normalized;
            float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            Vector3 axis = Vector3.Cross(dir, bendHint);
            if (axis.sqrMagnitude < 1e-6f) axis = Vector3.Cross(dir, Vector3.up);
            Vector3 elbow = up.position + Quaternion.AngleAxis(Mathf.Acos(cosA) * Mathf.Rad2Deg, axis.normalized) * dir * a;
            up.rotation = Quaternion.FromToRotation(lo.position - up.position, elbow - up.position) * up.rotation;
            lo.rotation = Quaternion.FromToRotation(hand.position - lo.position, up.position + dir * d - lo.position) * lo.rotation;
        }
    }
}
