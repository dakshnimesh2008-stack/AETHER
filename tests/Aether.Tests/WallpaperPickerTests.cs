using System;
using System.Collections.Generic;
using System.Linq;
using Aether.Services;
using Xunit;

public class WallpaperPickerTests
{
    static readonly string[] Vids = { @"C:\v\a.mp4", @"C:\v\b.mp4", @"C:\v\c.mp4", @"C:\v\d.mp4" };

    [Fact] public void Empty_returns_null() => Assert.Null(WallpaperPicker.Pick(Array.Empty<string>(), new List<string>(), null, true, 3));

    [Fact] public void Single_video_is_always_returned() =>
        Assert.Equal(@"C:\v\a.mp4", WallpaperPicker.Pick(new[] { @"C:\v\a.mp4" }, new List<string>(), @"C:\v\a.mp4", true, 3));

    [Fact] public void Sequential_wraps_around()
    {
        Assert.Equal(@"C:\v\a.mp4", WallpaperPicker.Pick(Vids, new List<string>(), null, false, 0));
        Assert.Equal(@"C:\v\b.mp4", WallpaperPicker.Pick(Vids, new List<string>(), @"C:\v\a.mp4", false, 0));
        Assert.Equal(@"C:\v\a.mp4", WallpaperPicker.Pick(Vids, new List<string>(), @"C:\v\d.mp4", false, 0));
    }

    [Fact] public void Sequential_with_deleted_last_starts_over() =>
        Assert.Equal(@"C:\v\a.mp4", WallpaperPicker.Pick(Vids, new List<string>(), @"C:\v\gone.mp4", false, 0));

    [Fact] public void Random_never_repeats_last_or_recent()
    {
        var recent = new List<string> { @"C:\v\a.mp4", @"C:\v\b.mp4" };
        for (int i = 0; i < 200; i++)
        {
            var p = WallpaperPicker.Pick(Vids, recent, @"C:\v\a.mp4", true, 2, new Random(i))!;
            Assert.DoesNotContain(p, recent);
        }
    }

    [Fact] public void Random_avoid_larger_than_pool_still_picks_something_other_than_last()
    {
        for (int i = 0; i < 100; i++)
        {
            var p = WallpaperPicker.Pick(Vids, Vids.ToList(), @"C:\v\a.mp4", true, 50, new Random(i));
            Assert.NotNull(p); Assert.NotEqual(@"C:\v\a.mp4", p);
        }
    }

    [Fact] public void Paths_are_compared_case_insensitively() =>
        Assert.Equal(@"C:\v\b.mp4", WallpaperPicker.Pick(Vids, new List<string>(), @"C:\V\A.MP4", false, 0));
}
