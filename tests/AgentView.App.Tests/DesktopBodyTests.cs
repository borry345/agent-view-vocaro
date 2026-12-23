using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using AgentView.App.Desktop;
using AgentView.TestKit;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>TA23-6: the body is a rig when its folder loads, otherwise one picture; the caller does not care which.</summary>
public sealed class DesktopBodyTests
{
    internal static void Sta(Action body)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                body();
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    private static string Assets => Path.Combine(Fx.RepoRoot(), "assets");

    private static ActorBody Load(string assets, string? charId, bool gray = false) =>
        ActorBody.Load(assets, charId, "default", gray, Fx.Defaults.Desktop);

    [Fact]
    public void A_character_without_art_uses_the_base_body() => Sta(() =>
    {
        var body = Assert.IsType<PictureBody>(Load(Assets, "kagamine_rin"));
        Assert.True(body.HasPicture);
    });

    [Theory]
    [InlineData("cheer", 0)]
    [InlineData("clap_stand", 1)]
    public void Repeating_starts_a_motion_that_ends_over_and_leaves_a_loop_alone(string motion, double at) => Sta(() =>
    {
        var body = (RigBody)Load(Assets, "hatsune_miku");
        body.Play(motion);
        body.Advance(1, false);
        body.Repeat();
        Assert.Equal(at, body.MotionTime, 3);
    });

    [Theory]
    [InlineData("hatsune_miku")]
    [InlineData("kasane_teto")]
    [InlineData("adachi_rei")]
    public void The_head_drop_follows_the_posture_of_the_motion(string id) => Sta(() =>
    {
        var body = (RigBody)Load(Assets, id);
        double h = Fx.Defaults.Desktop.DisplayHeight;
        foreach (string motion in new[] { "stand", "cheer", "cheer_jump", "clap_stand", "sing", "hum_stand" })
        {
            body.Play(motion);
            body.Advance(0.03, false);
            Assert.True(Math.Abs(body.HeadDrop) <= 0.03 * h, $"{motion} {body.HeadDrop}");
        }

        // A seated head is lower than the seat alone brings it.
        foreach (string motion in new[] { "clap_sit", "hum_sit" })
        {
            body.Play(motion);
            body.Advance(0.03, false);
            Assert.True(body.HeadDrop >= body.Sunk + (0.03 * h) && body.HeadDrop <= 0.3 * h, $"{motion} {body.HeadDrop}");
        }
    });

    [Fact]
    public void Sitting_and_lying_motions_are_lowered_onto_the_surface() => Sta(() =>
    {
        var body = (RigBody)Load(Assets, "hatsune_miku");
        double h = Fx.Defaults.Desktop.DisplayHeight;

        body.Play("sit");
        Assert.Equal(0.11 * h, body.Sunk, 3);
        body.Play("sleep");
        Assert.Equal(0.06 * h, body.Sunk, 3);
        body.Play("walk");
        Assert.Equal(0, body.Sunk);
    });

    [Fact]
    public void Characters_do_not_blink_and_breathe_in_step() => Sta(() =>
    {
        var one = (RigBody)Load(Assets, "hatsune_miku");
        var other = (RigBody)Load(Assets, "hatsune_miku");

        Assert.NotEqual(one.Clock, other.Clock);
    });

    [Theory]
    [InlineData("splat_to_stand", 1.0)]
    [InlineData("splat_to_sob", 0.9)]
    public void Getting_up_from_a_splat_rises_over_its_time(string up, double sec) => Sta(() =>
    {
        var body = (RigBody)Load(Assets, "hatsune_miku");
        double lying = 0.09 * Fx.Defaults.Desktop.DisplayHeight;

        body.Play("splat");
        Assert.Equal(lying, body.Sunk, 3);
        body.Play(up);
        Assert.Equal(lying, body.Sunk, 3);
        body.Advance(sec / 2, faceLeft: false);
        Assert.Equal(lying / 2, body.Sunk, 3);
        body.Advance(sec / 2, faceLeft: false);
        Assert.Equal(0, body.Sunk, 3);
    });

    [Theory]
    [InlineData("stand", "sulk")]
    [InlineData("work_floor", "sulk")]
    [InlineData("no_such_motion", "sulk")]
    [InlineData("sleep", null)]
    [InlineData("hum_sit", null)]
    [InlineData("question", null)]
    public void A_face_is_put_on_only_over_motions_without_their_own(string motion, string? shown) => Sta(() =>
    {
        var body = (RigBody)Load(Assets, "hatsune_miku");
        body.Play(motion);
        body.Face("sulk");
        Assert.Equal(shown, body.FaceShown);
        body.Advance(0.1, faceLeft: false);

        body.Play("stand");
        body.Face(null);
        Assert.Null(body.FaceShown);

        // A rig without that expression keeps its own.
        body.Face("no_such_face");
        Assert.Null(body.FaceShown);
    });

    [Fact]
    public void Foot_is_the_root_pivot_and_hair_has_room()
    {
        ActorLayout l = ActorLayout.For(1024, 1024, 512, 864, 150, 0.35);

        Assert.Equal(l.Art.X + 75, l.FootX, 3);
        Assert.Equal(l.Art.Y + 126.5625, l.FootY, 3);
        Assert.True(l.Art.X >= 150 * 0.35 && l.Art.Y >= 150 * 0.35);
        Assert.Equal((150 + (2 * 52.5), 150 + (2 * 52.5)), (l.Width, l.Height));
    }

    [Theory]
    [InlineData("hatsune_miku")]
    [InlineData("kasane_teto")]
    [InlineData("adachi_rei")]
    public void Shipped_characters_are_rigs_with_a_head_inside_the_art(string id) => Sta(() =>
    {
        ActorBody body = Load(Assets, id);

        Assert.IsType<RigBody>(body);
        Assert.InRange(body.HeadTop, 0, body.Layout.FootY - 60);
        body.Play("walk");
        body.Advance(0.1, faceLeft: true);
        body.Play("no_such_motion");
        body.Advance(0.1, faceLeft: false);
    });

    [Fact]
    public void Broken_rig_falls_back_to_the_picture()
    {
        using var temp = new TempDirectory();
        string skin = Path.Combine(temp.Path, "characters", "x", "default");
        Directory.CreateDirectory(Path.Combine(skin, "rig"));
        File.WriteAllText(Path.Combine(skin, "rig", "character.json"), "{");
        File.Copy(Path.Combine(Assets, "characters", "hatsune_miku", "default", "portrait.png"), Path.Combine(skin, "portrait.png"));

        Sta(() => Assert.True(Assert.IsType<PictureBody>(Load(temp.Path, "x")).HasPicture));
    }

    [Fact]
    public void Nothing_or_a_broken_picture_gives_the_placeholder()
    {
        using var temp = new TempDirectory();
        string skin = Path.Combine(temp.Path, "characters", "y", "default");
        Directory.CreateDirectory(skin);
        File.WriteAllText(Path.Combine(skin, "body.png"), "not a png");

        Sta(() =>
        {
            Assert.False(Assert.IsType<PictureBody>(Load(temp.Path, "y")).HasPicture);
            Assert.False(Assert.IsType<PictureBody>(Load(temp.Path, null, gray: true)).HasPicture);
        });
    }

    [Fact]
    public void Picture_motions_move_only_when_they_should()
    {
        Assert.Equal((0d, 0d), PictureMotion.At("stand", 0.3));
        Assert.True(PictureMotion.At("walk", 0.2).OffsetY < 0);
        Assert.NotEqual(0, PictureMotion.At("carried", 0.2).AngleDeg);
        Assert.NotEqual(0, PictureMotion.At("fall", 0.2).AngleDeg);
        Assert.NotEqual(0, PictureMotion.At("question", 0.1).AngleDeg);
    }
}
