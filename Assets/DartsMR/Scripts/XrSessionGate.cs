using Meta.XR;
using UnityEngine;
using UnityEngine.XR.OpenXR;

namespace DartsMR
{
    // Keep OVRManager inactive until OpenXR owns a valid session. Failed Link
    // session creation otherwise causes OVR input to query a null native handle.
    [DefaultExecutionOrder(-1000)]
    public sealed class XrSessionGate : MonoBehaviour
    {
        public GameObject content;
        public string Status { get; private set; } = "Ожидание OpenXR-сессии";
        private bool activated;
        private bool logged;

        private void Update()
        {
            var settings = OpenXRSettings.Instance;
            var feature = settings != null ? settings.GetFeature<MetaXRFeature>() : null;
            bool validSession = feature != null && (ulong)feature.Session != 0;
            if (!validSession && !logged && Time.unscaledTime > 5f)
            {
                Debug.LogWarning("[DartsMR XR] Нет действующей OpenXR-сессии. Проверьте Quest Link и Player.log.");
                logged = true;
            }
            if (validSession == activated) return;
            activated = validSession;
            if (content != null) content.SetActive(validSession);
            Status = validSession ? "OpenXR-сессия создана" : "OpenXR-сессия потеряна. Перезапустите приложение после подключения Air Link.";
            Debug.Log("[DartsMR XR] " + Status);
        }

        private void OnGUI()
        {
            if (activated) return;
            GUI.Box(new Rect(20, 20, 660, 125), "Darts MR / Windows");
            GUI.Label(new Rect(40, 50, 620, 70), Status + "\nОткройте Air Link в шлеме, затем перезапустите Play или EXE.\nDeveloper Runtime Features и Passthrough over Link должны быть включены.");
        }
    }
}
