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
            public int msaaSamples;
            public string transparency = "확인하지 않음";
            public float backbufferAlpha = -1f;
            public int samples;
            public int seeThroughMatches;
            public int opaqueMatches;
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

            yield return CheckTransparency(switcher, window, report);

            if (session.Id != sessionId) report.failures.Add("세션이 유지되지 않음");
            report.passed = report.failures.Count == 0;

            var path = Path.Combine(Application.persistentDataPath, "p0-selftest.json");
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
            Debug.Log($"P0 자가 점검 {(report.passed ? "통과" : "실패")}: {path}");
            Application.Quit(report.passed ? 0 : 1);
        }

        /// <summary>
        /// 상주 창 가장자리의 화면 색을 창을 치운 뒤의 색과 비교한다.
        /// 일부러 불투명하게 칠한 상태도 재서, 이 검사가 불투명한 창을 구별하는지 함께 확인한다.
        /// </summary>
        private static IEnumerator CheckTransparency(ModeSwitcher switcher, UniWindowAdapter window, Report report)
        {
            var settle = new WaitForSecondsRealtime(1f);
            var camera = Camera.main;
            switcher.SwitchTo(DisplayMode.Desktop);
            yield return settle;

            report.msaaSamples = Screen.msaaSamples;
            yield return new WaitForEndOfFrame();
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            pixel.ReadPixels(new Rect(Screen.width - 4, 4, 1, 1), 0, 0);
            report.backbufferAlpha = pixel.GetPixel(0, 0).a;
            UnityEngine.Object.Destroy(pixel);

            var probe = ScreenProbe.Create();
            if (probe != null)
            {
                var seeThrough = probe.Read();

                var background = camera.backgroundColor;
                camera.backgroundColor = Color.magenta;
                yield return settle;
                var opaque = probe.Read();
                camera.backgroundColor = background;

                var away = new Vector2(0f, -10000f);
                window.MoveBy(away);
                yield return settle;
                var behind = probe.Read();
                window.MoveBy(-away);

                report.samples = probe.Count;
                report.seeThroughMatches = ScreenProbe.CountMatches(seeThrough, behind);
                report.opaqueMatches = ScreenProbe.CountMatches(opaque, behind);

                // 아바타의 팔이 몇 곳을 가릴 수 있어 전부 일치하기를 요구하지 않는다.
                var enough = probe.Count * 0.6f;
                if (report.opaqueMatches >= enough) report.transparency = "판단할 수 없음";
                else report.transparency = report.seeThroughMatches >= enough ? "투명함" : "투명하지 않음";
                if (report.transparency != "투명함") report.failures.Add("상주 창 배경: " + report.transparency);
            }

            switcher.SwitchTo(DisplayMode.Conversation);
        }
    }
}
