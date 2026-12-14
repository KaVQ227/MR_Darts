using System;
using System.Collections.Generic;
using UnityEngine;

namespace DartsMR
{
    [RequireComponent(typeof(Rigidbody))]
    [DefaultExecutionOrder(200)]
    public sealed class DartBody : MonoBehaviour
    {
        private static readonly List<DartBody> activeDarts = new List<DartBody>();
        [SerializeField] private DartThrowSettings settings;
        [SerializeField] private MrHandInput left;
        [SerializeField] private MrHandInput right;
        private Rigidbody body;
        private MrHandInput holdingHand;
        private int heldPoseRevision;
        private Vector3 homePosition;
        private Quaternion homeRotation;
        private bool homeSet;
        private bool pendingRelease;
        private MrHandInput releasingHand;
        private Vector3 pendingVelocity;
        private Vector3 pendingAngularVelocity;
        private float flightStarted;
        private Vector3 tipOffset;
        private Collider tipCollider;
        private Vector3 gripLocalPosition;
        private Quaternion gripLocalRotation;
        private Vector3 previousTip;
        private Vector3 incidentVelocity;
        private Vector3 incidentNose;
        private bool resolved;
        private bool retired;
        public bool IsStuck { get; private set; }
        public Vector3 EntryPoint { get; private set; }
        public Vector2 LocalEntryPoint { get; private set; }
        public MrHandInput ThrowHand { get; private set; }
        public event Action<MrHandInput> Grabbed;
        public event Action<DartBody> GrabCancelled;
        public event Action<DartBody, bool> ImpactResolved;

        public bool IsHeld => holdingHand != null;
        public bool IsFlying { get; private set; }
        public float LastReleaseSpeed { get; private set; }
        public string LastStatus { get; private set; } = "Готов";
        public event Action<DartBody> Released;

        private void Awake() => body = GetComponent<Rigidbody>();

        private void OnEnable()
        {
            if (!activeDarts.Contains(this))
                activeDarts.Add(this);
        }

        public void Configure(MrHandInput leftHand, MrHandInput rightHand, DartThrowSettings throwSettings)
        {
            left = leftHand;
            right = rightHand;
            settings = throwSettings;
            body = GetComponent<Rigidbody>();
            if (settings == null)
                throw new ArgumentNullException(nameof(throwSettings));

            body.mass = settings.mass;
            body.centerOfMass = settings.centerOfMass;
            body.linearDamping = settings.linearDamping;
            body.angularDamping = settings.angularDamping;
            Transform tip = transform.Find("TipPoint");
            tipOffset = tip.localPosition;
            tipCollider = tip.GetComponent<SphereCollider>();
            body.maxAngularVelocity = settings.maximumAngularSpeed;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = body.isKinematic
                ? CollisionDetectionMode.ContinuousSpeculative
                : CollisionDetectionMode.ContinuousDynamic;
            body.useGravity = true;
        }

        public void SetHomePose(Vector3 position, Quaternion rotation)
        {
            homePosition = position;
            homeRotation = rotation;
            homeSet = true;
            ResetToHome();
        }

        public void ResetToHome()
        {
            if (body == null)
                body = GetComponent<Rigidbody>();
            if (holdingHand != null)
            {
                holdingHand.HeldDart = null;
                holdingHand.SuppressGrabUntilRelease();
                holdingHand = null;
            }
            pendingRelease = false;
            releasingHand = null;
            IsFlying = false;
            IsStuck = false;
            resolved = false;
            retired = false;
            EntryPoint = Vector3.zero;
            LocalEntryPoint = Vector2.zero;
            ThrowHand = null;
            SetVisible(true);
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.detectCollisions = true;
            if (homeSet)
            {
                body.position = homePosition;
                body.rotation = homeRotation;
                transform.SetPositionAndRotation(homePosition, homeRotation);
            }
            LastStatus = "На подставке";
        }

        private void Update()
        {
            if (settings == null || !homeSet)
                return;

            if (pendingRelease && Time.timeScale <= 0f)
            {
                CancelGrab();
                return;
            }

            if (holdingHand != null)
            {
                if (!holdingHand.Tracked || !holdingHand.InteractionEnabled ||
                    holdingHand.PoseRevision != heldPoseRevision || Time.timeScale <= 0)
                {
                    CancelGrab();
                    return;
                }
                FollowHand();
                MrHandInput other = holdingHand == left ? right : left;
                if (other != null && other.CanGrab && other.GripPressed && FindClosest(other, true) == this)
                {
                    Acquire(other);
                    return;
                }
                if (!holdingHand.GripHeld)
                    QueueRelease();
                return;
            }

            if (IsFlying)
            {
                CheckFlightLimits(Time.time);
                return;
            }

            if (pendingRelease || IsStuck || retired || Time.timeScale <= 0)
                return;
            if (left != null && left.CanGrab && FindClosest(left) == this)
                Acquire(left);
            else if (right != null && right.CanGrab && FindClosest(right) == this)
                Acquire(right);
        }

        private static DartBody FindClosest(MrHandInput hand, bool allowTransfer = false)
        {
            DartBody closest = null;
            float bestDistance = float.PositiveInfinity;
            foreach (DartBody dart in activeDarts)
            {
                if (dart == null || !dart.homeSet || dart.settings == null ||
                    (dart.IsHeld && !allowTransfer) || dart.IsFlying || dart.IsStuck || dart.retired || dart.pendingRelease)
                    continue;
                Vector3 local = dart.transform.InverseTransformPoint(hand.PoseTransform.position);
                Vector3 nearest = dart.tipOffset * Mathf.Clamp(Vector3.Dot(local, dart.tipOffset) /
                    dart.tipOffset.sqrMagnitude, -1f, 1f);
                float distance = Vector3.Distance(local, nearest);
                if (distance < dart.settings.grabRadius && distance < bestDistance)
                {
                    closest = dart;
                    bestDistance = distance;
                }
            }
            return closest;
        }

        private void Acquire(MrHandInput hand)
        {
            Transform handPose = hand.PoseTransform;
            gripLocalPosition = handPose.InverseTransformPoint(body.position);
            gripLocalRotation = Quaternion.Inverse(handPose.rotation) * body.rotation;
            if (holdingHand != null)
            {
                holdingHand.HeldDart = null;
                holdingHand.SuppressGrabUntilRelease();
            }
            holdingHand = hand;
            hand.HeldDart = this;
            heldPoseRevision = hand.PoseRevision;
            body.isKinematic = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.detectCollisions = false;
            FollowHand();
            LastStatus = hand.IsLeft ? "В левой руке" : "В правой руке";
            Grabbed?.Invoke(hand);
        }

        internal void CancelGrab()
        {
            ResetToHome();
            LastStatus = "Дротик возвращён. Бросок не засчитан.";
            GrabCancelled?.Invoke(this);
        }

        private void FollowHand()
        {
            Transform handPose = holdingHand.PoseTransform;
            Quaternion rotation = handPose.rotation * gripLocalRotation;
            Vector3 position = handPose.TransformPoint(gripLocalPosition);
            body.position = position;
            body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
        }

        private void QueueRelease()
        {
            MrHandInput hand = holdingHand;
            bool valid = hand.TryEstimateRelease(settings.velocityWindow, out Vector3 controllerVelocity,
                out Vector3 angularVelocity);
            Vector3 offset = body.worldCenterOfMass - hand.PoseTransform.position;
            Vector3 velocity = ThrowPoseHistory.CenterOfMassVelocity(controllerVelocity, angularVelocity, offset);
            if (!valid || !ThrowPoseHistory.IsFinite(velocity) ||
                velocity.magnitude > settings.maximumReleaseSpeed ||
                angularVelocity.magnitude > settings.maximumAngularSpeed)
            {
                CancelGrab();
                return;
            }

            hand.HeldDart = null;
            holdingHand = null;
            pendingVelocity = velocity;
            pendingAngularVelocity = angularVelocity;
            releasingHand = hand;
            pendingRelease = true;
        }

        private void FixedUpdate()
        {
            if (IsFlying && !resolved)
                SampleFlight(Time.fixedDeltaTime);
            if (!pendingRelease)
                return;

            if (releasingHand == null || !releasingHand.Tracked || !releasingHand.InteractionEnabled ||
                releasingHand.PoseRevision != heldPoseRevision)
            {
                CancelGrab();
                return;
            }

            pendingRelease = false;
            ThrowHand = releasingHand;
            releasingHand = null;
            BeginFlight(pendingVelocity, pendingAngularVelocity);
        }

        internal void BeginFlight(Vector3 velocity, Vector3 spin)
        {
            if (IsFlying || IsStuck || retired) return;
            body.isKinematic = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.detectCollisions = true;
            body.linearVelocity = velocity;
            Vector3 longitudinalSpin = Vector3.Project(spin, body.rotation * Vector3.forward);
            body.angularVelocity = longitudinalSpin + (spin - longitudinalSpin) * settings.releaseTumbleRetention;
            previousTip = body.position + body.rotation * tipOffset;
            IsFlying = true;
            incidentVelocity = body.GetPointVelocity(previousTip);
            incidentNose = body.rotation * Vector3.forward;
            flightStarted = Time.time;
            LastReleaseSpeed = velocity.magnitude;
            LastStatus = $"Бросок {LastReleaseSpeed:F2} м/с";
            Released?.Invoke(this);
            Debug.Log($"[DartsMR] {name}: {LastStatus}, angular speed {spin.magnitude:F2} rad/s");
        }

        internal void CheckFlightLimits(float now)
        {
            if (IsFlying && (now - flightStarted >= settings.returnAfterSeconds ||
                body.position.y < homePosition.y - settings.maximumFall ||
                Vector3.Distance(body.position, homePosition) > settings.maximumFlightRange))
                Retire();
        }

        internal void SampleFlight(float step)
        {
            if (!IsFlying || resolved) return;
            Vector3 tip = body.position + body.rotation * tipOffset;
            Vector3 travel = tip - previousTip;
            float distance = travel.magnitude;
            // Check the completed step, including rotation. Only the first solid
            // surface on the tip path can receive the dart.
            if (distance > 0.00001f && gameObject.scene.GetPhysicsScene().Raycast(
                previousTip, travel / distance, out RaycastHit hit, distance,
                Physics.DefaultRaycastLayers & ~(1 << 5), QueryTriggerInteraction.Ignore) &&
                hit.rigidbody != body && TryStick(hit.collider, hit.point, hit.normal))
                return;
            previousTip = tip;
            incidentNose = body.rotation * Vector3.forward;
            StabilizeFlight(step);
            incidentVelocity = body.GetPointVelocity(tip);
        }

        private void StabilizeFlight(float step)
        {
            Vector3 velocity = body.linearVelocity;
            float speed = velocity.magnitude;
            float authority = Mathf.InverseLerp(0.65f, 2.4f, speed);
            if (authority <= 0f) return;

            // Correct the nose toward the flight direction while leaving roll free.
            Vector3 direction = velocity / speed;
            Vector3 axis = Vector3.Cross(incidentNose, direction);
            float sine = axis.magnitude;
            float cosine = Vector3.Dot(incidentNose, direction);
            float angle = Mathf.Atan2(sine, cosine);
            if (sine > 0.0001f) axis /= sine;
            else if (cosine < 0f) axis = body.rotation * Vector3.up;
            Vector3 roll = Vector3.Project(body.angularVelocity, incidentNose);
            float rate = settings.flightAlignmentRate * Mathf.Min(1f, angle);
            Vector3 desiredAngularVelocity = roll + axis * rate;
            float response = 1f - Mathf.Exp(-settings.flightAngularResponse * authority * step);
            body.angularVelocity = Vector3.Lerp(body.angularVelocity, desiredAngularVelocity, response);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsFlying || resolved) return;
            Vector3 tip = body.position + body.rotation * tipOffset;
            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                // PhysX may report a swept sphere contact offset from the face.
                // Project the actual nose at the solved pose onto the face.
                if (contact.thisCollider == tipCollider && TryStick(contact.otherCollider, tip, contact.normal))
                    return;
            }
            Resolve(false);
        }

        private bool TryStick(Collider surface, Vector3 point, Vector3 normal)
        {
            var face = surface.GetComponent<DartboardFace>();
            if (resolved || face == null || !face.TryGetEntryPoint(point, normal, incidentNose, incidentVelocity,
                settings, out Vector3 entry))
                return false;
            EntryPoint = entry;
            LocalEntryPoint = face.transform.InverseTransformPoint(entry);
            Vector3 position = EntryPoint + incidentNose * settings.embeddedDepth - body.rotation * tipOffset;
            Freeze();
            body.position = position;
            transform.position = position;
            IsStuck = true;
            Resolve(true);
            return true;
        }

        private void Freeze()
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.isKinematic = true;
            body.detectCollisions = false;
            IsFlying = false;
        }

        private void Resolve(bool stuck)
        {
            if (resolved) return;
            resolved = true;
            LastStatus = stuck ? "В мишени" : "Промах";
            ImpactResolved?.Invoke(this, stuck);
        }

        private void Retire()
        {
            Freeze();
            retired = true;
            SetVisible(false);
            Resolve(false);
        }

        private void SetVisible(bool visible)
        {
            Transform visual = transform.Find("Visual");
            if (visual != null) visual.gameObject.SetActive(visible);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && (IsHeld || pendingRelease))
                CancelGrab();
        }

        private void OnDisable()
        {
            ResetToHome();
            activeDarts.Remove(this);
        }
    }
}
