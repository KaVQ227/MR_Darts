using UnityEngine;

namespace DartsMR
{
    [DefaultExecutionOrder(100)]
    public sealed class MrHandInput : MonoBehaviour
    {
        [SerializeField] private OVRCameraRig rig;
        [SerializeField] private bool isLeft;
        [SerializeField] private bool interactionEnabled = true;
        private readonly ThrowPoseHistory history = new ThrowPoseHistory();
        private OVRDisplay subscribedDisplay;
        private Pose previousPose;
        private Pose previousTrackingSpace;
        private double previousTime;
        private bool previousTracked;
        private bool triggerHeld;
        private bool suppressGrab;

        public bool IsLeft => isLeft;
        public OVRInput.Controller Controller => isLeft ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        public Transform PoseTransform => rig == null ? null : (isLeft ? rig.leftControllerAnchor : rig.rightControllerAnchor);
        public bool Tracked { get; private set; }
        public bool GripHeld { get; private set; }
        public bool GripPressed { get; private set; }
        public bool GripReleased { get; private set; }
        public bool TriggerPressed { get; private set; }
        public Vector2 Thumbstick { get; private set; }
        public bool PrimaryPressed { get; private set; }
        public bool SecondaryPressed { get; private set; }
        public bool MenuPressed { get; private set; }
        public int PoseRevision { get; private set; }
        public DartBody HeldDart { get; internal set; }
        public bool InteractionEnabled => interactionEnabled;
        public bool CanGrab => interactionEnabled && Tracked && GripHeld && !suppressGrab && HeldDart == null;

        public void Configure(OVRCameraRig cameraRig, bool leftHand)
        {
            rig = cameraRig;
            isLeft = leftHand;
            InvalidatePose();
        }

        public void SetInteractionEnabled(bool enabledForPlay)
        {
            if (interactionEnabled == enabledForPlay)
                return;
            interactionEnabled = enabledForPlay;
            InvalidatePose();
            if (!enabledForPlay && HeldDart != null)
                HeldDart.CancelGrab();
        }

        public void SuppressGrabUntilRelease() => suppressGrab = true;

        public bool TryEstimateRelease(float window, out Vector3 velocity, out Vector3 angularVelocity)
        {
            return history.TryEstimate(Time.unscaledTimeAsDouble, window, out velocity, out angularVelocity);
        }

        private void Update()
        {
            if (subscribedDisplay == null && OVRManager.display != null)
            {
                subscribedDisplay = OVRManager.display;
                subscribedDisplay.RecenteredPose += InvalidatePose;
            }

            bool wasGripHeld = GripHeld;
            Tracked = PoseTransform != null && OVRManager.isHmdPresent && OVRManager.hasInputFocus &&
                      OVRInput.IsControllerConnected(Controller) &&
                      OVRInput.GetControllerPositionTracked(Controller) &&
                      OVRInput.GetControllerOrientationTracked(Controller);

            float grip = Tracked ? OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, Controller) : 0;
            GripHeld = grip >= (wasGripHeld ? 0.45f : 0.65f);
            GripPressed = GripHeld && !wasGripHeld;
            GripReleased = !GripHeld && wasGripHeld;
            float trigger = Tracked ? OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, Controller) : 0;
            bool newTrigger = trigger >= (triggerHeld ? 0.45f : 0.65f);
            TriggerPressed = newTrigger && !triggerHeld;
            triggerHeld = newTrigger;
            Thumbstick = Tracked ? OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, Controller) : Vector2.zero;
            PrimaryPressed = Tracked && OVRInput.GetDown(OVRInput.Button.One, Controller);
            SecondaryPressed = Tracked && OVRInput.GetDown(OVRInput.Button.Two, Controller);
            MenuPressed = Tracked && isLeft && OVRInput.GetDown(OVRInput.Button.Start, Controller);
            if (Tracked && !GripHeld)
                suppressGrab = false;

            if (!Tracked)
            {
                if (previousTracked)
                    InvalidatePose();
                previousTracked = false;
                return;
            }

            double now = Time.unscaledTimeAsDouble;
            Pose pose = new Pose(PoseTransform.position, PoseTransform.rotation);
            Pose trackingSpace = new Pose(rig.trackingSpace.position, rig.trackingSpace.rotation);
            if (previousTracked)
            {
                double dt = now - previousTime;
                bool discontinuity = dt <= 0 || dt > 0.15 ||
                    Vector3.Distance(pose.position, previousPose.position) > 0.4f ||
                    Quaternion.Angle(pose.rotation, previousPose.rotation) > 120f ||
                    Vector3.Distance(trackingSpace.position, previousTrackingSpace.position) > 0.005f ||
                    Quaternion.Angle(trackingSpace.rotation, previousTrackingSpace.rotation) > 0.5f;
                if (discontinuity)
                    InvalidatePose();
            }
            history.Add(now, pose.position, pose.rotation);
            previousPose = pose;
            previousTrackingSpace = trackingSpace;
            previousTime = now;
            previousTracked = true;
        }

        private void InvalidatePose()
        {
            history.Clear();
            previousTracked = false;
            PoseRevision++;
            suppressGrab = true;
        }

        private void OnDisable()
        {
            if (subscribedDisplay != null)
                subscribedDisplay.RecenteredPose -= InvalidatePose;
            subscribedDisplay = null;
            Tracked = false;
            InvalidatePose();
            if (HeldDart != null)
                HeldDart.ResetToHome();
        }
    }
}
