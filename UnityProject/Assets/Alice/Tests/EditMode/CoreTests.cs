using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace Alice.Core.Tests
{
    public class ModeSwitcherTests
    {
        private sealed class FakeWindow : IWindowAdapter
        {
            public readonly List<DisplayMode> Applied = new List<DisplayMode>();
            public DisplayMode? FailOn;

            public void Apply(DisplayMode mode)
            {
                Applied.Add(mode);
                if (mode == FailOn) throw new InvalidOperationException("window failed");
            }
        }

        [Test]
        public void TwentyRoundTripsKeepSessionAndState()
        {
            var session = new AgentSession();
            var id = session.Id;
            session.SetState(AgentState.Speaking);
            var switcher = new ModeSwitcher(session, new FakeWindow());

            for (var i = 0; i < 20; i++)
            {
                Assert.IsTrue(switcher.Toggle().Succeeded);
                Assert.AreEqual(DisplayMode.Desktop, session.Mode);
                Assert.IsTrue(switcher.Toggle().Succeeded);
                Assert.AreEqual(DisplayMode.Conversation, session.Mode);
            }

            Assert.AreEqual(id, session.Id);
            Assert.AreEqual(AgentState.Speaking, session.State);
        }

        [Test]
        public void FailedSwitchRestoresPreviousWindowAndRaisesNoEvent()
        {
            var session = new AgentSession();
            var window = new FakeWindow { FailOn = DisplayMode.Desktop };
            var raised = 0;
            session.ModeChanged += _ => raised++;

            var result = new ModeSwitcher(session, window).SwitchTo(DisplayMode.Desktop);

            Assert.IsFalse(result.Succeeded);
            StringAssert.Contains("window failed", result.Error);
            Assert.AreEqual(DisplayMode.Conversation, session.Mode);
            CollectionAssert.AreEqual(new[] { DisplayMode.Desktop, DisplayMode.Conversation }, window.Applied);
            Assert.AreEqual(0, raised);
        }

        [Test]
        public void SwitchingToCurrentModeDoesNotTouchWindow()
        {
            var window = new FakeWindow();
            Assert.IsTrue(new ModeSwitcher(new AgentSession(), window).SwitchTo(DisplayMode.Conversation).Succeeded);
            Assert.IsEmpty(window.Applied);
        }
    }

    public class TimerTests
    {
        [Test]
        public void BlinkStaysInRangeClosesFullyAndReopens()
        {
            var timer = new BlinkTimer(1);
            var closed = 0;
            var wasClosed = false;
            for (var i = 0; i < 60 * 60; i++)
            {
                var weight = timer.Tick(1f / 60f);
                Assert.That(weight, Is.InRange(0f, 1f));
                var isClosed = weight >= 1f;
                if (isClosed && !wasClosed) closed++;
                wasClosed = isClosed;
            }

            Assert.That(closed, Is.InRange(9, 30));
        }

        [Test]
        public void HoldTriggerFiresOncePerHold()
        {
            var trigger = new HoldTrigger(0.5f);
            Assert.IsFalse(trigger.Tick(true, 0.4f));
            Assert.IsTrue(trigger.Tick(true, 0.2f));
            Assert.IsFalse(trigger.Tick(true, 1f));
            Assert.IsFalse(trigger.Tick(false, 0.1f));
            Assert.IsTrue(trigger.Tick(true, 0.6f));
        }
    }

    public class LayeredPixelsTests
    {
        [Test]
        public void FlipsRowsSwapsChannelsAndKeepsOpaqueColors()
        {
            var source = new byte[] { 10, 20, 30, 255, 200, 100, 50, 255 };
            var result = new byte[8];

            LayeredPixels.Convert(source, result, 1, 2);

            CollectionAssert.AreEqual(new byte[] { 50, 100, 200, 255, 30, 20, 10, 255 }, result);
        }

        [Test]
        public void PremultipliedColorNeverExceedsAlpha()
        {
            var result = new byte[4];
            for (var alpha = 0; alpha < 256; alpha++)
            {
                LayeredPixels.Convert(new byte[] { 255, 128, 0, (byte)alpha }, result, 1, 1);
                Assert.AreEqual(alpha, result[3]);
                Assert.LessOrEqual(result[2], alpha);
                Assert.LessOrEqual(result[1], alpha);
            }
        }

        [Test]
        public void HalfCoveredWhiteEdgeStaysWhite()
        {
            // 선형 0.5를 sRGB로 저장하면 188이다. 흰색 윤곽이면 결과가 알파와 거의 같아야 한다.
            var result = new byte[4];
            LayeredPixels.Convert(new byte[] { 188, 188, 188, 128 }, result, 1, 1);
            Assert.That(result[0], Is.InRange(125, 128));
        }
    }

    public class VrmFileInspectorTests
    {
        private string _directory;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_directory, true);
        }

        [Test]
        public void AcceptsGlbHeader()
        {
            Assert.AreEqual(VrmFileProblem.None, VrmFileInspector.Inspect(WriteGlb("ok.vrm", 12)));
        }

        [Test]
        public void RejectsBadFiles()
        {
            Assert.AreEqual(VrmFileProblem.NotFound, VrmFileInspector.Inspect(null));
            Assert.AreEqual(VrmFileProblem.NotFound, VrmFileInspector.Inspect(Path.Combine(_directory, "none.vrm")));
            Assert.AreEqual(VrmFileProblem.UnsupportedExtension, VrmFileInspector.Inspect(WriteGlb("a.warudo", 12)));
            Assert.AreEqual(VrmFileProblem.Truncated, VrmFileInspector.Inspect(WriteGlb("cut.vrm", 9999)));
            Assert.AreEqual(VrmFileProblem.TooLarge, VrmFileInspector.Inspect(WriteGlb("big.vrm", 12), 5));

            var text = Path.Combine(_directory, "text.vrm");
            File.WriteAllText(text, "this is not a vrm file");
            Assert.AreEqual(VrmFileProblem.NotGlb, VrmFileInspector.Inspect(text));
            File.WriteAllText(text, "x");
            Assert.AreEqual(VrmFileProblem.NotGlb, VrmFileInspector.Inspect(text));
        }

        private string WriteGlb(string name, uint declaredLength)
        {
            var path = Path.Combine(_directory, name);
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(0x46546C67u);
                writer.Write(2u);
                writer.Write(declaredLength);
            }

            return path;
        }
    }
}
