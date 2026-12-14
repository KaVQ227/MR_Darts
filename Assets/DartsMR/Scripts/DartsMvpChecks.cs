#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace DartsMR
{
    public static class DartsMvpChecks
    {
        public static string Run()
        {
            var board = AssetDatabase.LoadAssetAtPath<DartboardDimensions>("Assets/DartsMR/Settings/BoardDimensions.asset");
            Require(board.IsValid, "Board dimensions");
            int[] numbers = { 20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5 };
            const float edgeStep = 0.00002f;
            for (int i = 0; i < numbers.Length; i++)
            {
                int next = numbers[(i + 1) % numbers.Length];
                float angle = i * 18f;
                VerifyScore(board, At(0.06f, angle), numbers[i]);
                VerifyScore(board, At(board.TripleOuterRadius - board.RingWidth * 0.5f, angle), numbers[i] * 3);
                VerifyScore(board, At(board.DoubleOuterRadius - board.RingWidth * 0.5f, angle), numbers[i] * 2);
                VerifyScore(board, At(0.06f, angle + 8.99f), numbers[i]);
                VerifyScore(board, At(0.06f, angle + 9f), next);
                VerifyScore(board, At(0.06f, angle + 9.01f), next);
            }
            VerifyScore(board, At(board.InnerBullRadius, 0), 50);
            VerifyScore(board, At(board.InnerBullRadius - edgeStep, 0), 50);
            VerifyScore(board, At(board.InnerBullRadius + edgeStep, 0), 25);
            VerifyScore(board, At(board.OuterBullRadius, 0), 25);
            VerifyScore(board, At(board.OuterBullRadius - edgeStep, 0), 25);
            VerifyScore(board, At(board.OuterBullRadius + edgeStep, 0), 20);
            CheckBand(board, board.TripleOuterRadius - board.RingWidth, 20, 60, 60);
            CheckBand(board, board.TripleOuterRadius, 60, 60, 20);
            CheckBand(board, board.DoubleOuterRadius - board.RingWidth, 20, 40, 40);
            CheckBand(board, board.DoubleOuterRadius, 40, 40, 0);
            VerifyScore(board, At(board.BoardRadius, 0), 0);
            var fixture = new GameObject("Rotated board check");
            try
            {
                fixture.transform.SetPositionAndRotation(new Vector3(3, 1.7f, -2), Quaternion.Euler(12, 169, -10));
                Vector3 world = fixture.transform.TransformPoint(At(0.104f, 90f));
                VerifyScore(board, fixture.transform.InverseTransformPoint(world), 18);
            }
            finally { UnityEngine.Object.DestroyImmediate(fixture); }

            var match = new RoundMatch(3);
            Require(!match.BeginThrow(0), "Cannot throw before calibration");
            match.Start();
            PlayRound(match, 0, 0, 0);
            Require(match.Current == RoundMatch.Stage.BetweenRounds && match.NextRound() && match.Previous == 0, "Zero baseline");
            PlayRound(match, 0, 0, 1);
            Require(match.NextRound() && match.Previous == 1, "Improvement 0 to 1");
            PlayRound(match, 2, 0, 0);
            Require(match.NextRound() && match.Previous == 2 && match.Round == 4, "Consecutive improvements");
            PlayRound(match, 1, 1, 0);
            Require(match.Current == RoundMatch.Stage.Finished && match.Best == 2 && !match.NextRound(), "Tie ends match");
            match.Start();
            Require(match.Round == 1 && match.Remaining == 3 && match.Best == 2 && match.Previous == null, "Replay retains session best");
            PlayRound(match, 20, 0, 0);
            Require(match.NextRound(), "Second baseline");
            PlayRound(match, 1, 1, 1);
            Require(match.Current == RoundMatch.Stage.Finished && match.Best == 20, "Decline ends match");
            match.ReturnToSetup();
            Require(!match.BeginThrow(0) && !match.ResolveThrow(0, 50), "Late event after recalibration");
            var parallel = new RoundMatch(2);
            parallel.Start();
            Require(parallel.BeginThrow(1) && parallel.BeginThrow(0) && parallel.Remaining == 0, "Concurrent darts");
            Require(parallel.ResolveThrow(0, 20) && parallel.Current == RoundMatch.Stage.Playing, "Wait for outstanding dart");
            Require(parallel.ResolveThrow(1, 25) && parallel.Total == 45 && parallel.Current == RoundMatch.Stage.BetweenRounds, "Out-of-order completion");
            return "PASS: 20 sectors, double/triple, all sector edges, ring edges, both bulls, outside, rotated board; zero baseline, improvements, tie, decline, three misses, duplicate/out-of-order events, replay, recalibration and configurable throw count";
        }

        public static string RunScene(DartsApp app)
        {
            Require(Application.isPlaying && app != null && app.statusText != null, "Start the MVP scene with the test rig");
            var calibration = app.calibration;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var match = (RoundMatch)typeof(DartsApp).GetField("match", flags).GetValue(app);

            void Point(Vector3 point)
            {
                calibration.TickPointer(point - Vector3.forward * calibration.PointerDistance, Quaternion.identity, 0f);
                calibration.PlacePoint();
            }
            void Menu(DartsMenuAction action) => typeof(DartsApp).GetMethod("Activate", flags).Invoke(app, new object[] { action });
            void MenuKey()
            {
                var pressed = typeof(MrHandInput).GetProperty(nameof(MrHandInput.MenuPressed));
                pressed.SetValue(app.left, true);
                try { typeof(DartsApp).GetMethod("Update", flags).Invoke(app, null); }
                finally { pressed.SetValue(app.left, false); }
            }
            void CheckModal(string action)
            {
                var visible = app.GetComponentsInChildren<DartsMenuButton>();
                Require(visible.Length == 2 && visible[0].label.text == action &&
                        visible[1].label.text == "Выйти из игры", "Wrong modal menu actions");
                Require(!app.statusText.gameObject.activeSelf && Time.timeScale == 0f, "Modal menu pauses and hides HUD");
                CheckMenuRays();
            }
            CheckModal("Начать игру");
            MenuKey();
            CheckModal("Начать игру");
            Menu(DartsMenuAction.StartOrResume);
            Require(Time.timeScale == 1f && app.statusText.gameObject.activeSelf, "Start action opens calibration");
            Point(new Vector3(-0.5f, 1.6f, 2f));
            var calibrationStep = calibration.Stage;
            MenuKey();
            CheckModal("Продолжить игру");
            Menu(DartsMenuAction.StartOrResume);
            Require(Time.timeScale == 1f && calibration.Stage == calibrationStep, "Continue preserves calibration");
            Point(new Vector3(0.5f, 1.6f, 2f));
            calibration.Confirm();
            calibration.PlaceVirtualStand(new Vector3(0.2f, 0.8f, 0.6f), Quaternion.identity);
            calibration.Confirm();
            var darts = app.GetComponentsInChildren<DartBody>();
            Require(darts.Length == 3 && match.Current == RoundMatch.Stage.Playing, "Calibration starts the match");
            darts[0].CancelGrab();
            Require(match.Remaining == 3, "Cancelled grip does not use a dart");
            CheckMenuRays();
            Menu(DartsMenuAction.Settings);
            CheckMenuRays();
            Require(Time.timeScale == 0f && app.statusText.text.Contains("НАСТРОЙКИ"), "Settings pause physics");
            Menu(DartsMenuAction.CycleAdjustment);
            Require(app.statusText.text.Contains("Сглаживание"), "Settings page switches");
            Menu(DartsMenuAction.Settings);
            Require(Time.timeScale == 1f, "Settings resume physics");
            MenuKey();
            CheckModal("Продолжить игру");
            MenuKey();
            Require(Time.timeScale == 1f && match.Round == 1 && match.Remaining == 3, "Menu key resumes match");
            foreach (var dart in darts)
            {
                dart.BeginFlight(Vector3.zero, Vector3.zero);
                dart.CheckFlightLimits(float.MaxValue);
            }
            Require(match.Current == RoundMatch.Stage.BetweenRounds && match.Total == 0, "Three timed-out darts set the baseline");
            typeof(DartsApp).GetField("nextRoundAt", flags).SetValue(app, Time.time - 1f);
            typeof(DartsApp).GetMethod("Update", flags).Invoke(app, null);
            Require(match.Round == 2 && match.Remaining == 3 && match.Previous == 0, "Automatic next round");
            foreach (var dart in darts)
            {
                dart.BeginFlight(Vector3.zero, Vector3.zero);
                dart.CheckFlightLimits(float.MaxValue);
            }
            Require(match.Current == RoundMatch.Stage.Finished && app.statusText.text.Contains("ИТОГ ИГРЫ"), "Match result after tie");
            Menu(DartsMenuAction.Replay);
            Require(match.Round == 1 && match.Remaining == 3, "Replay button");
            Menu(DartsMenuAction.Recalibrate);
            Require(match.Current == RoundMatch.Stage.Setup && !darts[0].gameObject.activeSelf, "Recalibration clears the table");
            void CheckMenuRays()
            {
                MethodInfo hitTest = typeof(DartsApp).GetMethod("TryGetMenuButton", flags);
                foreach (DartsMenuButton button in app.GetComponentsInChildren<DartsMenuButton>())
                {
                    Vector3 center = button.transform.position;
                    foreach (float handOffset in new[] { -0.3f, 0.3f })
                    {
                        Vector3 origin = center - button.transform.forward + button.transform.right * handOffset;
                        var ray = new Ray(origin, (center - origin).normalized);
                        object[] args = { ray, null, Vector3.zero };
                        Require((bool)hitTest.Invoke(app, args) && (DartsMenuButton)args[1] == button,
                            "Menu picks the same button from either side");
                    }
                }
            }

            return "PASS: two-action startup and pause menus, left Menu input, resume preserves calibration and round, menu rays from both sides, settings, dart timeout, results, replay and recalibration";
        }

        private static void PlayRound(RoundMatch match, params int[] scores)
        {
            int remaining = scores.Length;
            for (int i = 0; i < scores.Length; i++)
            {
                Require(!match.ResolveThrow(i, 50), "Impact before release");
                Require(match.BeginThrow(i) && match.Remaining == --remaining, "One consumed on release");
                Require(!match.BeginThrow(i), "Duplicate release");
                Require(match.ResolveThrow(i, scores[i]), "Record resolved throw");
                Require(!match.ResolveThrow(i, 50), "Duplicate impact");
            }
        }

        private static void CheckBand(DartboardDimensions board, float radius, int below, int exact, int above)
        {
            VerifyScore(board, At(radius - 0.00002f, 0), below);
            VerifyScore(board, At(radius, 0), exact);
            VerifyScore(board, At(radius + 0.00002f, 0), above);
        }

        private static Vector2 At(float radius, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector2(-Mathf.Sin(radians), Mathf.Cos(radians)) * radius;
        }

        private static void VerifyScore(DartboardDimensions board, Vector2 hit, int expected)
        {
            int actual = DartboardScore.FromLocalTip(hit, board).Points;
            Require(actual == expected, $"Point {hit:F7}: expected {expected}, got {actual}");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
#endif
