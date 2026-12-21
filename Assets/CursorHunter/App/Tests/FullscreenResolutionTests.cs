using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using DisplaySettings = CursorHunter.App.GameSettingsStore.DisplaySettings;

namespace CursorHunter.App.Tests
{
    public sealed class FullscreenResolutionTests
    {
        [TestCase(1920, 1080, 1920, 1080)]
        [TestCase(3840, 2160, 3840, 2160)]
        [TestCase(2560, 1080, 1920, 1080)]
        [TestCase(3440, 1440, 2560, 1440)]
        [TestCase(5120, 1440, 2560, 1440)]
        [TestCase(1920, 1200, 1920, 1080)]
        [TestCase(1600, 1200, 1600, 900)]
        [TestCase(1280, 1024, 1280, 720)]
        [TestCase(1366, 768, 1360, 765)]
        [TestCase(1080, 1920, 1072, 603)]
        public void NativeAndLegacyFullscreenUseLargestExactImage(int width, int height, int expectedW, int expectedH)
        {
            var monitor = new Vector2Int(width, height);
            var expected = new Vector2Int(expectedW, expectedH);
            var settings = new DisplaySettings(width, height, true).ForWindowsMonitor(monitor);
            Assert.That(settings.Fullscreen, Is.True);
            Assert.That(settings.Size, Is.EqualTo(expected));
            Assert.That(ResolutionPicker.FullscreenSize(monitor), Is.EqualTo(expected));
            Assert.That(settings.ForWindowsMonitor(monitor).Size, Is.EqualTo(expected));
        }

        [Test]
        public void SavedChoiceSurvivesWhenItFitsAndClampsOnSmallerDisplays()
        {
            var choice = new DisplaySettings(1920, 1080, true);
            Assert.That(choice.ForWindowsMonitor(new Vector2Int(5120, 1440)).Size, Is.EqualTo(choice.Size));
            Assert.That(choice.ForWindowsMonitor(new Vector2Int(1280, 1024)).Size, Is.EqualTo(new Vector2Int(1280, 720)));
        }

        [Test]
        public void FullscreenListKeepsOnlyFittingExactSizesAndRecommendsLargest()
        {
            var sizes = new List<Vector2Int>();
            var current = new Vector2Int(1600, 900);
            Resolution Mode(int w, int h) => new Resolution { width = w, height = h };
            ResolutionPicker.CollectSizes(sizes, new[]
            {
                Mode(3440, 1440), Mode(1920, 1200), Mode(3840, 2160), Mode(1366, 768),
                Mode(1920, 1080), Mode(1920, 1080), Mode(2048, 1152)
            }, new Vector2Int(3440, 1440), current, true);

            Assert.That(sizes.Take(2), Is.EqualTo(new[] { new Vector2Int(2560, 1440), current }));
            Assert.That(sizes, Does.Contain(new Vector2Int(2048, 1152)));
            Assert.That(sizes, Does.Contain(new Vector2Int(1280, 720)));
            Assert.That(sizes.Distinct().Count(), Is.EqualTo(sizes.Count));
            Assert.That(sizes.All(s => s.x * 9 == s.y * 16 && s.y <= 1440), Is.True);
        }

        [Test]
        public void SmallMonitorAlwaysHasASelectableFullscreenSize()
        {
            var sizes = new List<Vector2Int>();
            ResolutionPicker.CollectSizes(sizes, System.Array.Empty<Resolution>(),
                new Vector2Int(1024, 768), new Vector2Int(3440, 1440), true);
            Assert.That(sizes, Is.EqualTo(new[] { new Vector2Int(1024, 576) }));
        }

        [Test]
        public void WindowedKeepsResizedWindowAndNativeUltrawideOption()
        {
            var monitor = new Vector2Int(3440, 1440);
            var window = new DisplaySettings(1437, 948, false).ForWindowsMonitor(monitor);
            Assert.That(window.Fullscreen, Is.False);
            Assert.That(window.Size, Is.EqualTo(new Vector2Int(1437, 948)));
            var sizes = new List<Vector2Int>();
            ResolutionPicker.CollectSizes(sizes, System.Array.Empty<Resolution>(), monitor, window.Size);
            Assert.That(sizes.Take(2), Is.EqualTo(new[] { monitor, window.Size }));
            Assert.That(sizes, Does.Contain(new Vector2Int(1920, 1200)));
        }
    }
}
