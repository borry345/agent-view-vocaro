using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AgentView.App.Cards;
using AgentView.Core.Game;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>F5 recruit, F6 upgrade, F7 purchase: the shop window content.</summary>
public sealed class ShopContentTests
{
    private static void Sta(Action body)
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

    private static IEnumerable<FrameworkElement> Walk(DependencyObject root)
    {
        if (root is FrameworkElement element)
        {
            yield return element;
        }

        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is DependencyObject next)
            {
                foreach (FrameworkElement found in Walk(next))
                {
                    yield return found;
                }
            }
        }
    }

    private static Button? Find(ShopContent shop, string uid) => Walk(shop.Root).OfType<Button>().SingleOrDefault(b => b.Uid == uid);

    private static string Texts(ShopContent shop) =>
        string.Join("\n", Walk(shop.Root).OfType<TextBlock>().Select(t => t.Text));

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static ShopContent Shop(List<Command> sent, Func<Command, TxResult>? preview = null, bool furnitureTab = false, bool dormTab = true) =>
        new(Fx.Defaults with { Ui = Fx.Defaults.Ui with { ShopFurnitureTab = furnitureTab, ShopDormTab = dormTab } }, new UiText(Fx.Defaults.Strings), preview ?? (_ => new TxResult(true, null, 0)),
            c =>
            {
                sent.Add(c);
                return new TxResult(true, null, 0);
            },
            r => r.Ok ? "ok" : r.ReasonKey ?? string.Empty);

    private static BandModel Model(int roster, params string[] candidates) =>
        Fx.Model(Enumerable.Range(1, roster).Select(i => Fx.R("c" + i, i)).ToList(), candidates: candidates) with { Balance = 507 };

    [Fact]
    public void F05_PickRecruit_SelectCardThenConfirm_SendsThatCharacter() => Sta(() =>
    {
        var sent = new List<Command>();
        ShopContent shop = Shop(sent);
        shop.Update(Model(1, "kagamine_rin", "kagamine_len"));

        Assert.Contains("명단 1 / 2", Texts(shop));
        Assert.Contains("무료", Texts(shop));
        Click(Find(shop, "candidate:kagamine_len")!);
        Click(Find(shop, "confirm")!);

        Assert.Equal(new Command(CommandKinds.Recruit, TargetId: "kagamine_len"), Assert.Single(sent));
    });

    [Fact]
    public void F05_SixthMember_IsRandomWithoutPicking() => Sta(() =>
    {
        var sent = new List<Command>();
        ShopContent shop = Shop(sent);
        shop.Update(Model(5, "kagamine_rin") with { DormGrade = 3 });

        Assert.False(Find(shop, "candidate:kagamine_rin")!.IsEnabled);
        Assert.Contains("4,000", Texts(shop));
        Click(Find(shop, "confirm")!);

        Assert.Equal(new Command(CommandKinds.Recruit), Assert.Single(sent));
    });

    [Fact]
    public void F05_RosterAtCap_ShowsDormGuideInsteadOfCards() => Sta(() =>
    {
        ShopContent shop = Shop(new List<Command>());
        shop.Update(Model(2, "kagamine_rin"));

        Assert.Null(Find(shop, "candidate:kagamine_rin"));
        Assert.Null(Find(shop, "confirm"));
        Assert.Contains("1,500", Texts(shop));
        Click(Find(shop, "to_dorm")!);
        Assert.NotNull(Find(shop, "upgrade"));
    });

    [Fact]
    public void Without_the_dorm_there_is_no_tab_and_no_member_limit() => Sta(() =>
    {
        ShopContent shop = Shop(new List<Command>(), dormTab: false);
        shop.Update(Model(2, "kagamine_rin"));

        Assert.Null(Find(shop, "tab:" + ShopTab.Dorm));
        Assert.NotNull(Find(shop, "candidate:kagamine_rin"));
        Assert.Contains("명단 2명", Texts(shop));
        shop.Select(ShopTab.Dorm);
        Assert.Null(Find(shop, "upgrade"));
    });

    [Fact]
    public void F05_NoCandidates_ShowsReason() => Sta(() =>
    {
        ShopContent shop = Shop(new List<Command>());
        shop.Update(Model(1));

        Assert.Null(Find(shop, "confirm"));
        Assert.Contains(Fx.Defaults.Strings.Strings["recruit.no_candidates"], Texts(shop));
    });

    [Fact]
    public void F06_UpgradeShortOfFunds_ButtonDisabledWithShortage() => Sta(() =>
    {
        ShopContent shop = Shop(new List<Command>(), _ => new TxResult(false, "tx.insufficient_funds", 3000));
        shop.Update(Model(1, "kagamine_rin"));
        shop.Select(ShopTab.Dorm);

        Button upgrade = Find(shop, "upgrade")!;
        Assert.False(upgrade.IsEnabled);
        Assert.Equal("♪ 2,493 부족", upgrade.Content);
    });

    [Fact]
    public void F07_FurnitureAndSnacks_BuyEach_NoStorageTab() => Sta(() =>
    {
        var sent = new List<Command>();
        ShopContent shop = Shop(sent, furnitureTab: true);
        shop.Update(Model(1, "kagamine_rin"));
        FurnitureDef furniture = Fx.Defaults.Furniture.Furniture[0];
        ItemDef item = Fx.Defaults.Items.Items[0];

        shop.Select(ShopTab.Furniture);
        Click(Find(shop, "buy:" + furniture.Id)!);
        shop.Select(ShopTab.Snack);
        Click(Find(shop, "buy:" + item.Id)!);

        Assert.Equal(new[]
        {
            new Command(CommandKinds.BuyFurniture, TargetId: furniture.Id),
            new Command(CommandKinds.BuyItem, TargetId: item.Id, Quantity: 1),
        }, sent);
        Assert.Equal(4, Walk(shop.Root).Count(e => e.Uid.StartsWith("tab:", StringComparison.Ordinal)));
    });

    [Fact]
    public void Shop_hides_the_furniture_tab() => Sta(() =>
    {
        ShopContent shop = Shop(new List<Command>());
        shop.Update(Model(1, "kagamine_rin"));

        Assert.Null(Find(shop, "tab:Furniture"));
        shop.Select(ShopTab.Furniture);
        Assert.NotNull(Find(shop, "confirm"));
        Assert.Null(Find(shop, "buy:" + Fx.Defaults.Furniture.Furniture[0].Id));
    });

    [Fact]
    public void Portrait_FileUnderAssets_IsLoaded_MissingIsNull() => Sta(() =>
    {
        string root = Path.Combine(Path.GetTempPath(), "agentview-portrait-" + Guid.NewGuid().ToString("N"));
        string dir = Path.Combine(root, "assets", "characters", "hatsune_miku", "default");
        Directory.CreateDirectory(dir);
        try
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgra32, null, new byte[16], 8)));
            using (FileStream file = File.Create(Path.Combine(dir, "portrait.png")))
            {
                png.Save(file);
            }

            Assert.NotNull(PortraitImages.Real(root, "hatsune_miku", "default", false));
            Assert.Null(PortraitImages.Real(root, "kagamine_rin", "default", false));
            Assert.Null(PortraitImages.Real(root, null, "default", false));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    });
}
