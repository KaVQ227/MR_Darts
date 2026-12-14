using UnityEngine;
using UnityEngine.XR.Management;

namespace DartsMR
{
    public sealed class MrProbe : MonoBehaviour
    {
        public OVRCameraRig rig;
        public Renderer leftMarker;
        public Renderer rightMarker;
        public TextMesh statusText;
        public bool placeInFrontOfHead = true;
        public Transform referenceTarget;
        public string LatestStatus { get; private set; }

        private float nextSample;
        private bool positioned;
        private string lastLogged;

        private void Update()
        {
            var initialized = XRGeneralSettings.Instance != null
                && XRGeneralSettings.Instance.Manager != null
                && XRGeneralSettings.Instance.Manager.activeLoader != null;
            if (!initialized) return;
            if (placeInFrontOfHead && !positioned && OVRManager.isHmdPresent && rig != null)
            {
                Vector3 forward = Vector3.ProjectOnPlane(rig.centerEyeAnchor.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude > 0.5f)
                {
                    if (referenceTarget != null)
                    {
                        referenceTarget.position = rig.centerEyeAnchor.position + forward * 1.5f;
                        referenceTarget.rotation = Quaternion.LookRotation(forward, Vector3.up);
                    }
                    positioned = true;
                }
            }
            UpdateMarker(leftMarker, OVRInput.Controller.LTouch, Color.cyan);
            UpdateMarker(rightMarker, OVRInput.Controller.RTouch, Color.yellow);
            if (Time.unscaledTime < nextSample) return;
            nextSample = Time.unscaledTime + 0.5f;
            LatestStatus = "MR / " + (Application.isEditor ? "EDITOR" : "WINDOWS EXE")
                + "\nHeadset: " + OVRManager.isHmdPresent
                + "   Focus: " + OVRManager.hasInputFocus
                + "\nPassthrough supported: " + OVRManager.IsInsightPassthroughSupported()
                + "   initialized: " + OVRManager.IsInsightPassthroughInitialized()
                + "\nL: " + Tracked(OVRInput.Controller.LTouch)
                + "   R: " + Tracked(OVRInput.Controller.RTouch)
                + "\nGrip: color change / Trigger: marker scale";
            if (statusText != null) statusText.text = LatestStatus;
            if (LatestStatus != lastLogged)
            {
                Debug.Log("[MR Probe] " + LatestStatus.Replace("\n", " | "));
                lastLogged = LatestStatus;
            }
        }

        private static bool Tracked(OVRInput.Controller hand)
        {
            return OVRInput.IsControllerConnected(hand)
                && OVRInput.GetControllerPositionTracked(hand)
                && OVRInput.GetControllerOrientationTracked(hand);
        }

        private static void UpdateMarker(Renderer marker, OVRInput.Controller hand, Color color)
        {
            if (marker == null) return;
            bool tracked = Tracked(hand);
            marker.enabled = tracked;
            if (!tracked) return;
            marker.material.color = OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, hand) > 0.5f ? Color.green : color;
            marker.transform.localScale = Vector3.one * (OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, hand) > 0.5f ? 0.06f : 0.04f);
        }
    }
}