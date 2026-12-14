using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DartsMR
{
    [DefaultExecutionOrder(150)]
    public sealed class DartsApp : MonoBehaviour
    {
        public OVRCameraRig rig;
        public MrHandInput left;
        public MrHandInput right;
        public GreyboxRoom room;
        public RoomCalibration calibration;
        public DartBody dartPrefab;
        public DartThrowSettings throwSettings;
        public TextMesh statusText;
        public Renderer leftMarker;
        public Renderer rightMarker;
        public LineRenderer leftRay;
        public LineRenderer rightRay;
        [SerializeField, Range(1, 6)] private int dartsPerRound = 3;

        private enum Adjustment { Position, HeightYaw, Board, StandSize }
        private enum Tuning { GrabRadius, Smoothing, Volume, Vibration, Board }
        private enum Screen { Start, Playing, Pause }
        private const float RoundPreviewSeconds = 1.6f;
        private readonly List<DartBody> darts = new List<DartBody>();
        private readonly List<DartsMenuButton> buttons = new List<DartsMenuButton>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private Transform panel;
        private Transform panelBackground;
        private TextMesh menuTitle;
        private MrHandInput activeHand;
        private OVRDisplay subscribedDisplay;
        private Adjustment adjustment;
        private Tuning tuning;
        private DartThrowSettings activeSettings;
        private DartsFeedback feedback;
        private RoundMatch match;
        private DartboardScore lastHit;
        private float lastSpeed;
        private float nextRoundAt;
        private bool settingsOpen;
        private Screen screen;
        private bool floorPick;
        private bool panelPlaced;
        private float floorDistance = 1.2f;
        private string notice = string.Empty;
        private float nextStatusTime;
        private bool menuActionUsed;
        private bool initialized;

        private void Start()
        {
            if (rig == null || left == null || right == null || room == null || calibration == null ||
                dartPrefab == null || throwSettings == null)
            {
                Debug.LogError("[DartsMR] DartsApp requires rig, hands, room, calibration, dart prefab and throw settings.", this);
                enabled = false;
                return;
            }
            dartsPerRound = Mathf.Clamp(dartsPerRound, 1, 6);
            match = new RoundMatch(dartsPerRound);
            room.ConfigureDartCount(dartsPerRound);
            activeSettings = Instantiate(throwSettings);
            feedback = gameObject.AddComponent<DartsFeedback>();
            calibration.Configure(rig.centerEyeAnchor, room);
            calibration.TableConfirmed += OnTableConfirmed;
            calibration.CalibrationReset += OnCalibrationReset;
            left.SetInteractionEnabled(false);
            right.SetInteractionEnabled(false);
            activeHand = right;
            BuildPanel();
            leftMarker = EnsureMarker(leftMarker, "Left controller marker", new Color(0.15f, 0.7f, 1f));
            rightMarker = EnsureMarker(rightMarker, "Right controller marker", new Color(1f, 0.65f, 0.15f));
            leftRay = EnsureRay(leftRay, "Left ray", new Color(0.15f, 0.7f, 1f));
            rightRay = EnsureRay(rightRay, "Right ray", new Color(1f, 0.65f, 0.15f));
            initialized = true;
            SetScreen(Screen.Start);
        }

        private void OnEnable()
        {
            if (!initialized)
                return;
            SetScreen(Screen.Start);
        }

        private void OnDisable()
        {
            if (!initialized)
                return;

            Time.timeScale = 1f;
            screen = Screen.Start;
            settingsOpen = false;
            floorPick = false;
            panelPlaced = false;
            if (subscribedDisplay != null)
                subscribedDisplay.RecenteredPose -= OnRecenter;
            subscribedDisplay = null;
            if (left != null) left.SetInteractionEnabled(false);
            if (right != null) right.SetInteractionEnabled(false);
            if (calibration != null && room != null)
                calibration.ResetCalibration();
            notice = "Сессия XR прервалась. Повторите разметку.";
        }

        private void Update()
        {
            if (subscribedDisplay == null && OVRManager.display != null)
            {
                subscribedDisplay = OVRManager.display;
                subscribedDisplay.RecenteredPose += OnRecenter;
            }
            menuActionUsed = false;
            if (left.MenuPressed || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                TogglePauseMenu();

            if (screen == Screen.Playing && !settingsOpen && match.Current == RoundMatch.Stage.BetweenRounds &&
                Time.time >= nextRoundAt)
            {
                match.NextRound();
                ResetDarts();
            }

            if (!panelPlaced && OVRManager.isHmdPresent && (left.Tracked || right.Tracked))
            {
                PositionPanel();
                panelPlaced = true;
            }
            if (panel != null && rig.centerEyeAnchor != null)
                panel.rotation = Quaternion.LookRotation(panel.position - rig.centerEyeAnchor.position, Vector3.up);

            foreach (DartsMenuButton button in buttons)
                button.SetHighlighted(false);
            bool leftUsedMenu = TickHandVisualAndMenu(left, leftMarker, leftRay);
            bool rightUsedMenu = TickHandVisualAndMenu(right, rightMarker, rightRay);
            if (screen != Screen.Playing || menuActionUsed)
                calibration.SetPointerVisible(false);
            else if (settingsOpen && !floorPick)
            {
                calibration.SetPointerVisible(false);
                TickTuning(Time.unscaledDeltaTime);
            }
            else
            {
                if (left.TriggerPressed && !leftUsedMenu) activeHand = left;
                if (right.TriggerPressed && !rightUsedMenu) activeHand = right;
                if (!activeHand.Tracked)
                    activeHand = right.Tracked ? right : left;
                TickCalibration(leftUsedMenu, rightUsedMenu);
            }
            UpdateGrab();
            if (Time.unscaledTime >= nextStatusTime)
            {
                nextStatusTime = Time.unscaledTime + 0.1f;
                WriteStatus();
            }
        }

        private bool CanAdjustBoard => !calibration.IsReady ||
            (match.Current == RoundMatch.Stage.Playing && match.Remaining == dartsPerRound);

        private void TickTuning(float dt)
        {
            Vector2 stick = Vector2.ClampMagnitude(left.Thumbstick + right.Thumbstick, 1f);
            if (stick.sqrMagnitude < 0.06f) return;
            switch (tuning)
            {
                case Tuning.GrabRadius:
                    activeSettings.grabRadius = Mathf.Clamp(activeSettings.grabRadius + stick.y * 0.08f * dt, 0.03f, 0.15f);
                    break;
                case Tuning.Smoothing:
                    activeSettings.velocityWindow = Mathf.Clamp(activeSettings.velocityWindow + stick.y * 0.07f * dt, 0.015f, 0.12f);
                    break;
                case Tuning.Volume:
                    activeSettings.soundVolume = Mathf.Clamp01(activeSettings.soundVolume + stick.y * 0.65f * dt);
                    break;
                case Tuning.Vibration:
                    activeSettings.hapticStrength = Mathf.Clamp01(activeSettings.hapticStrength + stick.y * 0.65f * dt);
                    break;
                case Tuning.Board:
                    if (CanAdjustBoard)
                        calibration.AdjustBoard(stick.x * 0.2f * dt, stick.y * 0.2f * dt);
                    break;
            }
        }

        private void TickCalibration(bool leftUsedMenu, bool rightUsedMenu)
        {
            if (!activeHand.Tracked)
            {
                calibration.SetPointerVisible(false);
                return;
            }
            bool usedMenu = activeHand == left ? leftUsedMenu : rightUsedMenu;
            Vector2 distanceStick = activeHand.Thumbstick;
            float dt = Time.unscaledDeltaTime;
            bool trigger = activeHand.TriggerPressed && !usedMenu;
            Transform pose = activeHand.PoseTransform;
            if (floorPick)
            {
                floorDistance = Mathf.Clamp(floorDistance + distanceStick.y * dt, 0.2f, 6f);
                calibration.SetPointerVisible(false);
                if (trigger)
                {
                    calibration.SetFloorHeight((pose.position + pose.forward * floorDistance).y);
                    floorPick = false;
                    notice = "Высота пола обновлена.";
                }
                return;
            }

            calibration.SetPointerVisible(!calibration.IsReady && !usedMenu);
            calibration.TickPointer(pose.position, pose.rotation,
                calibration.PreviewValid ? 0f : distanceStick.y * dt);
            bool anyConfirm = left.PrimaryPressed || right.PrimaryPressed;
            bool anyUndo = left.SecondaryPressed || right.SecondaryPressed;
            if (anyUndo)
                calibration.Undo();
            else if (anyConfirm && calibration.Stage == CalibrationStage.TableFirst)
                calibration.PlaceVirtualStand(calibration.PointerPosition, rig.centerEyeAnchor.rotation);
            else if (anyConfirm)
                calibration.Confirm();
            else if (trigger)
                calibration.PlacePoint();

            if (calibration.PreviewValid)
                TickAdjustment(dt);
        }

        private void TickAdjustment(float dt)
        {
            // Both sticks drive the same editing mode, so either hand can edit.
            Vector2 stick = left.Thumbstick + right.Thumbstick;
            stick = Vector2.ClampMagnitude(stick, 1f);
            if (stick.sqrMagnitude < 0.01f)
                return;
            Vector3 forward = Vector3.ProjectOnPlane(rig.centerEyeAnchor.forward, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            switch (adjustment)
            {
                case Adjustment.Position:
                    calibration.AdjustPlacement((side * stick.x + forward * stick.y) * (0.25f * dt), 0f);
                    break;
                case Adjustment.HeightYaw:
                    calibration.AdjustPlacement(Vector3.up * (stick.y * 0.2f * dt), stick.x * 35f * dt);
                    break;
                case Adjustment.Board:
                    calibration.AdjustBoard(stick.x * 0.2f * dt, stick.y * 0.2f * dt);
                    break;
                case Adjustment.StandSize:
                    calibration.AdjustTableSize(stick.x * 0.25f * dt, stick.y * 0.25f * dt);
                    break;
            }
        }

        private bool TickHandVisualAndMenu(MrHandInput hand, Renderer marker, LineRenderer line)
        {
            marker.enabled = hand.Tracked;
            line.enabled = hand.Tracked;
            if (!hand.Tracked)
                return false;
            Transform pose = hand.PoseTransform;
            marker.transform.SetPositionAndRotation(pose.position, pose.rotation);
            marker.transform.localScale = Vector3.one * (hand.GripHeld ? 0.045f : 0.03f);
            Ray ray = new Ray(pose.position, pose.forward);
            Vector3 end = ray.GetPoint(screen == Screen.Playing && floorPick ? floorDistance : 1.5f);
            bool hitsMenu = TryGetMenuButton(ray, out DartsMenuButton button, out Vector3 pointerHit);
            if (hitsMenu)
            {
                end = pointerHit;
                button.SetHighlighted(true);
                if (hand.TriggerPressed && !menuActionUsed)
                {
                    menuActionUsed = true;
                    Activate(button.action);
                }
            }
            line.SetPosition(0, pose.position);
            line.SetPosition(1, end);
            return hitsMenu;
        }

        private bool TryGetMenuButton(Ray ray, out DartsMenuButton target, out Vector3 point)
        {
            target = null;
            point = default;
            Vector3 localOrigin = panel.InverseTransformPoint(ray.origin);
            Vector3 localDirection = panel.InverseTransformVector(ray.direction);
            if (localDirection.z <= 0.0001f) return false;
            float distance = (-0.0075f - localOrigin.z) / localDirection.z;
            if (distance < 0f || distance > 6f) return false;
            Vector3 hit = localOrigin + localDirection * distance;
            foreach (DartsMenuButton button in buttons)
            {
                if (!button.gameObject.activeSelf) continue;
                Vector3 offset = hit - button.transform.localPosition;
                Vector3 size = button.transform.localScale;
                if (Mathf.Abs(offset.x) > size.x * 0.5f || Mathf.Abs(offset.y) > size.y * 0.5f) continue;
                target = button;
                point = ray.GetPoint(distance);
                return true;
            }
            return false;
        }

        private void Activate(DartsMenuAction action)
        {
            if (screen != Screen.Playing)
            {
                if (action == DartsMenuAction.StartOrResume)
                    SetScreen(Screen.Playing);
                else if (action == DartsMenuAction.Quit)
                    Application.Quit();
                return;
            }

            switch (action)
            {
                case DartsMenuAction.Replay:
                    if (match.Current == RoundMatch.Stage.Finished)
                        StartMatch();
                    break;
                case DartsMenuAction.Recalibrate:
                    calibration.ResetCalibration();
                    settingsOpen = false;
                    notice = string.Empty;
                    break;
                case DartsMenuAction.SetFloor:
                    if (CanAdjustBoard) floorPick = !floorPick;
                    notice = string.Empty;
                    break;
                case DartsMenuAction.CycleAdjustment:
                    if (settingsOpen) tuning = (Tuning)(((int)tuning + 1) % 5);
                    else adjustment = (Adjustment)(((int)adjustment + 1) % 4);
                    break;
                case DartsMenuAction.Settings:
                    settingsOpen = !settingsOpen;
                    floorPick = false;
                    break;
            }
            SyncPauseState();
            WriteStatus();
        }

        private void TogglePauseMenu()
        {
            if (screen == Screen.Start) return;
            menuActionUsed = true;
            SetScreen(screen == Screen.Pause ? Screen.Playing : Screen.Pause);
        }

        private void SetScreen(Screen next)
        {
            screen = next;
            calibration.SetPointerVisible(false);
            SyncPauseState();
            PositionPanel();
            WriteStatus();
        }

        private void SyncPauseState()
        {
            Time.timeScale = screen == Screen.Playing && !settingsOpen ? 1f : 0f;
            UpdateGrab();
        }

        private void UpdateGrab()
        {
            bool allowGrab = screen == Screen.Playing && !settingsOpen && !floorPick &&
                match.Current == RoundMatch.Stage.Playing;
            left.SetInteractionEnabled(allowGrab);
            right.SetInteractionEnabled(allowGrab);
        }

        private void OnTableConfirmed()
        {
            Transform[] spawns = room.DartSpawnPoses;
            while (darts.Count < spawns.Length)
            {
                DartBody dart = Instantiate(dartPrefab, transform);
                dart.name = "Dart " + (darts.Count + 1);
                dart.Configure(left, right, activeSettings);
                dart.Grabbed += OnGrabbed;
                dart.GrabCancelled += OnGrabCancelled;
                dart.Released += OnDartReleased;
                dart.ImpactResolved += OnDartImpact;
                darts.Add(dart);
            }
            for (int i = 0; i < darts.Count; i++)
            {
                darts[i].gameObject.SetActive(i < spawns.Length);
                if (i < spawns.Length)
                    darts[i].SetHomePose(spawns[i].position, spawns[i].rotation);
            }
            if (match.Current == RoundMatch.Stage.Setup)
                StartMatch();
        }

        private void StartMatch()
        {
            match.Start();
            ResetDarts();
            lastHit = default;
            lastSpeed = 0f;
            notice = string.Empty;
        }

        private void OnGrabbed(MrHandInput hand)
        {
            notice = string.Empty;
            feedback.Play(DartsFeedback.Cue.Grab, activeSettings, hand);
        }

        private void OnGrabCancelled(DartBody dart) => notice = dart.LastStatus;

        private void OnDartReleased(DartBody dart)
        {
            if (match.BeginThrow(darts.IndexOf(dart)))
                lastSpeed = dart.LastReleaseSpeed;
        }

        private void OnDartImpact(DartBody dart, bool stuck)
        {
            DartboardScore hit = stuck
                ? DartboardScore.FromLocalTip(dart.LocalEntryPoint, room.Dimensions)
                : DartboardScore.Miss;
            if (!match.ResolveThrow(darts.IndexOf(dart), hit.Points)) return;
            lastHit = hit;
            feedback.Play(hit.Points > 0 ? DartsFeedback.Cue.Hit : DartsFeedback.Cue.Miss,
                activeSettings, hit.Points > 0 ? dart.ThrowHand : null);
            if (match.Current == RoundMatch.Stage.BetweenRounds)
            {
                nextRoundAt = Time.time + RoundPreviewSeconds;
                feedback.Play(DartsFeedback.Cue.NextRound, activeSettings);
            }
            else if (match.Current == RoundMatch.Stage.Finished)
                feedback.Play(DartsFeedback.Cue.Finished, activeSettings);
            WriteStatus();
        }

        private void ResetDarts()
        {
            foreach (DartBody dart in darts)
                if (dart != null) dart.ResetToHome();
        }

        private void OnCalibrationReset()
        {
            match.ReturnToSetup();
            lastHit = default;
            floorPick = false;
            if (left != null) left.SetInteractionEnabled(false);
            if (right != null) right.SetInteractionEnabled(false);
            ResetDarts();
            foreach (DartBody dart in darts)
                if (dart != null) dart.gameObject.SetActive(false);
        }

        private void OnRecenter()
        {
            calibration.ResetCalibration();
            PositionPanel();
            notice = "Центр пространства изменился. Повторите разметку.";
        }

        private void PositionPanel()
        {
            if (panel == null || rig == null || rig.centerEyeAnchor == null)
                return;
            Transform head = rig.centerEyeAnchor;
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            Vector3 rightDirection = Vector3.Cross(Vector3.up, forward);
            float sideOffset = screen == Screen.Playing ? 0.85f : 0f;
            panel.position = head.position + forward * 1.2f - rightDirection * sideOffset + Vector3.down * 0.03f;
            panel.rotation = Quaternion.LookRotation(panel.position - head.position, Vector3.up);
        }

        private void WriteStatus()
        {
            if (statusText == null)
                return;
            bool showMenu = screen != Screen.Playing;
            menuTitle.gameObject.SetActive(showMenu);
            statusText.gameObject.SetActive(!showMenu);
            panelBackground.localPosition = new Vector3(0f, showMenu ? 0f : -0.085f, 0.015f);
            panelBackground.localScale = new Vector3(showMenu ? 0.76f : 1.04f, showMenu ? 0.45f : 0.83f, 0.01f);
            if (showMenu)
            {
                WriteMainMenu();
                return;
            }
            var text = new StringBuilder();
            text.AppendLine(settingsOpen ? "НАСТРОЙКИ" :
                match.Current == RoundMatch.Stage.Finished ? "ИТОГ ИГРЫ" : "MR ДАРТС");
            if (floorPick)
                text.AppendLine("Наведите луч на пол. Стик меняет\nдистанцию, курок сохраняет высоту.");
            else if (settingsOpen)
                WriteTuning(text);
            else if (!calibration.IsReady)
            {
                AppendWrapped(text, calibration.Status);
                text.AppendLine($"Дистанция {calibration.PointerDistance:F2} м   Пол {calibration.FloorHeight:F2} м");
                if (calibration.PreviewValid)
                    text.AppendLine("Стики меняют " + AdjustmentLabel() + ".");
            }
            else
            {
                string previous = match.Previous.HasValue ? match.Previous.Value.ToString() : "базовый раунд";
                text.AppendLine($"Раунд {match.Round}   Дротики {match.Remaining}/{dartsPerRound}");
                text.AppendLine($"Очки {match.Total}   Предыдущий · {previous}");
                text.AppendLine($"Лучший результат сессии · {match.Best}");
                if (match.Results.Count > 0) text.AppendLine("Броски · " + string.Join(" / ", match.Results));
                if (lastHit.Label != null) text.AppendLine($"Последний · {lastHit.Label}  +{lastHit.Points}");
                if (match.Current == RoundMatch.Stage.BetweenRounds) text.AppendLine("Следующий раунд...");
                else if (match.Current == RoundMatch.Stage.Finished) text.AppendLine("Нужно превзойти предыдущий результат.");
                else if (lastSpeed > 0f) text.AppendLine($"Скорость броска · {lastSpeed:F1} м/с");
                else text.AppendLine("Grip держит дротик. Отпустите для броска.");
            }
            if (!left.Tracked || !right.Tracked)
                text.AppendLine(!left.Tracked && !right.Tracked ? "Контроллеры вне трекинга" :
                    left.Tracked ? "Правая рука вне трекинга" : "Левая рука вне трекинга");
            if (!string.IsNullOrEmpty(notice)) AppendWrapped(text, notice);
            statusText.text = text.ToString();
            int visibleButtons = 0;
            foreach (DartsMenuButton button in buttons)
            {
                if (button.action == DartsMenuAction.StartOrResume || button.action == DartsMenuAction.Quit)
                {
                    button.SetVisible(false);
                    continue;
                }
                bool visible = true;
                if (button.action == DartsMenuAction.CycleAdjustment)
                {
                    button.label.text = settingsOpen ? "Следующая" : "Правка";
                    visible = settingsOpen || calibration.PreviewValid;
                }
                else if (button.action == DartsMenuAction.Replay)
                    visible = !settingsOpen && match.Current == RoundMatch.Stage.Finished;
                else if (button.action == DartsMenuAction.SetFloor)
                    visible = CanAdjustBoard && (settingsOpen || !calibration.IsReady);
                else if (button.action == DartsMenuAction.Settings)
                    button.label.text = settingsOpen ? "Готово" : "Настройки";
                button.SetVisible(visible);
                if (!visible) continue;
                var buttonPosition = new Vector3((visibleButtons % 3 - 1) * 0.32f, -0.25f - (visibleButtons / 3) * 0.085f, 0f);
                PlaceButton(button, buttonPosition, new Vector3(0.3f, 0.075f, 0.015f));
                visibleButtons++;
            }
        }

        private void WriteMainMenu()
        {
            menuTitle.text = screen == Screen.Start ? "MR ДАРТС" : "ПАУЗА";
            foreach (DartsMenuButton button in buttons)
            {
                bool primary = button.action == DartsMenuAction.StartOrResume;
                bool visible = primary || button.action == DartsMenuAction.Quit;
                button.SetVisible(visible);
                if (!visible) continue;
                if (primary)
                    button.label.text = screen == Screen.Start ? "Начать игру" : "Продолжить игру";
                PlaceButton(button, new Vector3(0f, primary ? -0.021f : -0.135f, 0f),
                    new Vector3(0.62f, 0.086f, 0.015f));
            }
        }

        private static void PlaceButton(DartsMenuButton button, Vector3 position, Vector3 size)
        {
            button.transform.localPosition = position;
            button.transform.localScale = size;
            button.label.transform.localPosition = position + Vector3.back * 0.013f;
        }

        private void WriteTuning(StringBuilder text)
        {
            switch (tuning)
            {
                case Tuning.GrabRadius:
                    text.AppendLine($"Дальность хвата · {activeSettings.grabRadius * 100f:F0} см");
                    break;
                case Tuning.Smoothing:
                    text.AppendLine($"Сглаживание · {activeSettings.velocityWindow * 1000f:F0} мс");
                    break;
                case Tuning.Volume:
                    text.AppendLine($"Звук · {activeSettings.soundVolume:P0}");
                    break;
                case Tuning.Vibration:
                    text.AppendLine($"Вибрация · {activeSettings.hapticStrength:P0}");
                    break;
                case Tuning.Board:
                    text.AppendLine(CanAdjustBoard ? "Мишень · смещение по стене и высота" :
                        "Мишень можно двигать до броска.");
                    break;
            }
            text.AppendLine("Стик меняет значение.");
        }

        private static void AppendWrapped(StringBuilder text, string value)
        {
            int width = 0;
            foreach (string word in value.Split(' '))
            {
                if (width > 0 && width + word.Length > 40)
                {
                    text.AppendLine();
                    width = 0;
                }
                if (width > 0) text.Append(' ');
                text.Append(word);
                width += word.Length + 1;
            }
            text.AppendLine();
        }

        private string AdjustmentLabel()
        {
            switch (adjustment)
            {
                case Adjustment.HeightYaw: return "высоту и поворот";
                case Adjustment.Board: return "положение мишени";
                case Adjustment.StandSize: return "размер столика";
                default: return "положение";
            }
        }

        private void BuildPanel()
        {
            if (statusText == null)
            {
                panel = new GameObject("World controls").transform;
                panel.SetParent(transform, false);
                statusText = MakeText("Status", panel, new Vector3(-0.48f, 0.30f, -0.013f), string.Empty, 0.0068f);
                statusText.anchor = TextAnchor.UpperLeft;
                statusText.alignment = TextAlignment.Left;
                statusText.fontSize = 48;
            }
            else panel = statusText.transform.parent != null ? statusText.transform.parent : statusText.transform;

            var backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backing.name = "Panel background";
            backing.transform.SetParent(panel, false);
            panelBackground = backing.transform;
            backing.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.025f, 0.04f, 0.055f));
            Destroy(backing.GetComponent<Collider>());

            menuTitle = MakeText("Menu title", panel, new Vector3(0f, 0.125f, -0.013f), string.Empty, 0.012f);
            menuTitle.fontStyle = FontStyle.Bold;
            MakeButton(DartsMenuAction.StartOrResume, "Начать игру");
            MakeButton(DartsMenuAction.Replay, "Сыграть ещё");
            MakeButton(DartsMenuAction.Settings, "Настройки");
            MakeButton(DartsMenuAction.Recalibrate, "Разметить заново");
            MakeButton(DartsMenuAction.SetFloor, "Указать пол");
            MakeButton(DartsMenuAction.CycleAdjustment, "Правка");
            MakeButton(DartsMenuAction.Quit, "Выйти из игры");
        }

        private void MakeButton(DartsMenuAction action, string label)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = label;
            obj.layer = 5;
            obj.transform.SetParent(panel, false);
            obj.transform.localScale = new Vector3(0.3f, 0.075f, 0.015f);
            obj.GetComponent<Collider>().enabled = false;
            var button = obj.AddComponent<DartsMenuButton>();
            button.action = action;
            button.surface = obj.GetComponent<Renderer>();
            bool modal = action == DartsMenuAction.StartOrResume || action == DartsMenuAction.Quit;
            if (action == DartsMenuAction.StartOrResume)
            {
                button.normalColor = new Color(0.04f, 0.33f, 0.38f);
                button.hoverColor = new Color(0.09f, 0.55f, 0.59f);
            }
            button.surface.sharedMaterial = MakeMaterial(button.normalColor);
            button.label = MakeText(label + " label", panel, Vector3.back * 0.013f, label, modal ? 0.0085f : 0.0055f);
            buttons.Add(button);
        }

        private static TextMesh MakeText(string name, Transform parent, Vector3 position, string value, float size)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            var text = obj.AddComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.GetComponent<Renderer>().sharedMaterial = text.font.material;
            text.text = value;
            text.characterSize = size;
            text.fontSize = 48;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = Color.white;
            return text;
        }

        private Renderer EnsureMarker(Renderer existing, string name, Color color)
        {
            if (existing != null) return existing;
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = name;
            marker.transform.SetParent(transform, false);
            Destroy(marker.GetComponent<Collider>());
            var renderer = marker.GetComponent<Renderer>();
            renderer.sharedMaterial = MakeMaterial(color);
            return renderer;
        }

        private LineRenderer EnsureRay(LineRenderer existing, string name, Color color)
        {
            if (existing != null) return existing;
            var obj = new GameObject(name);
            obj.transform.SetParent(transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.sharedMaterial = MakeMaterial(color);
            line.widthMultiplier = 0.002f;
            line.positionCount = 2;
            line.useWorldSpace = true;
            return line;
        }

        private Material MakeMaterial(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = color };
            ownedMaterials.Add(material);
            return material;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (subscribedDisplay != null) subscribedDisplay.RecenteredPose -= OnRecenter;
            if (calibration != null)
            {
                calibration.TableConfirmed -= OnTableConfirmed;
                calibration.CalibrationReset -= OnCalibrationReset;
            }
            foreach (Material material in ownedMaterials) if (material != null) Destroy(material);
            if (activeSettings != null) Destroy(activeSettings);
        }
    }
}
