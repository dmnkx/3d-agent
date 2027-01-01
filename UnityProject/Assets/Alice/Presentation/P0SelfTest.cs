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

            if (session.Id != sessionId) report.failures.Add("세션이 유지되지 않음");
            report.passed = report.failures.Count == 0;

            var path = Path.Combine(Application.persistentDataPath, "p0-selftest.json");
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
            Debug.Log($"P0 자가 점검 {(report.passed ? "통과" : "실패")}: {path}");
            Application.Quit(report.passed ? 0 : 1);
        }
    }
}
