using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Alice.Avatar;
using Alice.Core;
using Alice.Platform;
using UnityEngine;

namespace Alice.Presentation
{
    /// <summary>창 전환을 20회 왕복하고 결과를 JSON으로 남긴 뒤 종료한다.</summary>
    public static class P0SelfTest
    {
        private const int RoundTrips = 20;
        private const float SettleSeconds = 0.4f;
        private const float TolerancePixels = 2f;

        [Serializable]
        private sealed class Report
        {
            public string os;
            public string gpu;
            public string graphicsApi;
            public string unity;
            public bool avatarLoaded;
            public string avatarStatus;
            public int roundTrips;
            public string transparency = "확인하지 않음";
            public int desktopFps;
            public int samples;
            public int seeThroughMatches;
            public int markerTopMatches;
            public int markerBottomMatches;
            public int clickableTop;
            public int clickableBottom;
            public bool passed;
            public List<string> failures = new List<string>();
        }

        public static IEnumerator Run(
            ModeSwitcher switcher, AgentSession session, UniWindowAdapter window, VrmAvatar avatar, string avatarStatus)
        {
            var report = new Report
            {
                os = SystemInfo.operatingSystem,
                gpu = SystemInfo.graphicsDeviceName,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                unity = Application.unityVersion,
                avatarLoaded = avatar != null,
                avatarStatus = avatarStatus,
            };

            yield return new WaitForSecondsRealtime(2f);
            var sessionId = session.Id;
            var size = window.Size;
            var position = window.Position;

            for (var i = 1; i <= RoundTrips; i++)
            {
                var result = switcher.SwitchTo(DisplayMode.Desktop);
                yield return new WaitForSecondsRealtime(SettleSeconds);
                if (!result.Succeeded) report.failures.Add($"{i}: 상주 전환 실패 - {result.Error}");
                else if (!window.IsTopmost) report.failures.Add($"{i}: 항상 위가 켜지지 않음");

                result = switcher.SwitchTo(DisplayMode.Conversation);
                yield return new WaitForSecondsRealtime(SettleSeconds);
                if (!result.Succeeded) report.failures.Add($"{i}: 대화 전환 실패 - {result.Error}");
                if (window.IsTopmost) report.failures.Add($"{i}: 항상 위가 꺼지지 않음");
                if (Vector2.Distance(window.Size, size) > TolerancePixels)
                    report.failures.Add($"{i}: 창 크기가 {size}에서 {window.Size}로 바뀜");
                if (Vector2.Distance(window.Position, position) > TolerancePixels)
                    report.failures.Add($"{i}: 창 위치가 {position}에서 {window.Position}로 바뀜");

                report.roundTrips = i;
            }

            // 중간에 예외가 나도 실패로 기록하고 끝까지 진행해야 결과 파일이 남는다.
            var check = CheckTransparency(switcher, window, report);
            while (true)
            {
                try
                {
                    if (!check.MoveNext()) break;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    report.failures.Add("투명 창 점검 중 예외: " + e.Message);
                    switcher.SwitchTo(DisplayMode.Conversation);
                    break;
                }

                yield return check.Current;
            }


            if (session.Id != sessionId) report.failures.Add("세션이 유지되지 않음");
            report.passed = report.failures.Count == 0;

            var path = Path.Combine(Application.persistentDataPath, "p0-selftest.json");
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
            Debug.Log($"P0 자가 점검 {(report.passed ? "통과" : "실패")}: {path}");
            Application.Quit(report.passed ? 0 : 1);
        }

        /// <summary>
        /// 상주 창 가장자리의 화면 색을 창을 치운 뒤의 색과 비교한다.
        /// 위쪽 절반을 자홍색 판으로 가린 상태도 재서 불투명한 곳의 표시, 위아래 방향, 클릭 통과를 함께 확인한다.
        /// </summary>
        private static IEnumerator CheckTransparency(ModeSwitcher switcher, UniWindowAdapter window, Report report)
        {
            var settle = new WaitForSecondsRealtime(1f);
            // 상주 모드에서는 카메라가 꺼져 있어 Camera.main으로 찾을 수 없다.
            var camera = Camera.main;
            switcher.SwitchTo(DisplayMode.Desktop);
            yield return settle;

            var probe = window.CreateDesktopProbe();
            if (probe != null)
            {
                var empty = probe.ReadColors();

                var marker = CreateMarker(camera);
                var frames = window.DesktopFrames;
                yield return settle;
                report.desktopFps = window.DesktopFrames - frames;
                var half = probe.Count / 2;
                var marked = probe.ReadColors();
                report.clickableTop = probe.CountClickable(0, half);
                report.clickableBottom = probe.CountClickable(half, half);
                UnityEngine.Object.Destroy(marker);

                var away = new Vector2(0f, -10000f);
                window.MoveBy(away);
                yield return settle;
                var behind = probe.ReadColors();
                window.MoveBy(-away);

                report.samples = probe.Count;
                report.seeThroughMatches = ScreenProbe.CountMatches(empty, behind, 0, probe.Count);
                report.markerTopMatches = ScreenProbe.CountMatches(marked, MarkerColor, 0, half);
                report.markerBottomMatches = ScreenProbe.CountMatches(marked, behind, half, half);

                // 아바타의 팔이 몇 곳을 가릴 수 있어 비치는 쪽은 전부 일치하기를 요구하지 않는다.
                var transparent = report.seeThroughMatches >= probe.Count * 0.6f;
                report.transparency = transparent ? "투명함" : "투명하지 않음";
                if (!transparent) report.failures.Add("상주 창 배경이 투명하지 않음");
                if (report.markerTopMatches < half) report.failures.Add("불투명한 곳이 제 색으로 보이지 않음");
                if (report.markerBottomMatches < half * 0.6f) report.failures.Add("상주 창의 위아래가 뒤집혔거나 아래쪽이 투명하지 않음");
                if (report.clickableTop < half) report.failures.Add("불투명한 곳이 클릭을 받지 않음");
                if (report.clickableBottom > half * 0.4f) report.failures.Add("투명한 곳의 클릭이 통과하지 않음");
            }

            switcher.SwitchTo(DisplayMode.Conversation);
        }

        private static readonly Color32 MarkerColor = new Color32(255, 0, 255, 255);

        /// <summary>카메라 바로 앞에 화면의 위쪽 절반을 덮는 판을 만든다.</summary>
        private static GameObject CreateMarker(Camera camera)
        {
            var halfHeight = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
            marker.transform.SetPositionAndRotation(
                camera.transform.TransformPoint(0f, halfHeight * 0.5f, 1f), camera.transform.rotation);
            marker.transform.localScale = new Vector3(halfHeight * 4f, halfHeight, 1f);
            marker.GetComponent<Renderer>().material = new Material(Shader.Find("UniGLTF/UniUnlit")) { color = MarkerColor };
            return marker;
        }
    }
}
