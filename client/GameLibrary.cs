using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Ice;

public partial class Shell
{
    // Web games are links, not installable channels. Never pass these IDs to Library.Get or Catalog.
    private static readonly (string art, string title, string subtitle, string intro, string url)[] WebGames =
    {
        ("restaurant", "灯火小馆", "RestaurantSim  ·  模拟经营", "点亮雨巷的门灯，接下第一份鸡饭订单。",
         "https://icebearhound.github.io/RestaurantSim/"),
        ("card-cet6", "六级词牌", "CardCET-6  ·  词义分类", "把近义词放在同一张皇冠牌下，长按查词。",
         "https://icebearhound.github.io/CardCET-6/"),
        ("fog", "雾线之上", "Above the Fog  ·  平台跳跃", "从雾港起跳，收集星芒，登上云端信号塔。",
         "https://icebearhound.github.io/above-the-fog/")
    };

    private enum Filter { All, PC, Web }
    private Filter filter;
    private Action<string> openBrowser = url => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    private readonly List<CoverEffect> railEffects = new(), libraryEffects = new();
    private readonly List<UniformGrid> rows = new();
    private readonly Dictionary<Game, TextBlock> cardStatuses = new();
    private double lastCoverFrame = -1;
    private Button importButton;

    private void OpenWebGame(string url)
    {
        try { openBrowser(url); }
        catch (System.ComponentModel.Win32Exception) { Error("无法打开默认浏览器，请检查浏览器设置。\n" + url); }
    }

    private void OpenLibrary()
    {
        filter = Filter.All;
        SwitchTo(Section.Collection);
    }

    private string GameStatus(Game game)
    {
        if (Active != null && working == game.Id)
            return Active.Cancel ? "正在停止" : Active.Paused ? "已暂停" : Active.Phase;
        if (game.Clock.Running) return "游戏中";
        if (game.CheckingVersion) return "正在核对版本";
        if (game.VersionError != "") return "版本未核对";
        return game.Local == null ? "未安装" : game.Newer ? "有可用更新" : "已安装";
    }

    private void UpdateCards()
    {
        if (importButton != null) importButton.IsEnabled = Active == null;
        foreach (var pair in cardStatuses)
        {
            var game = pair.Key;
            pair.Value.Text = GameStatus(game) + "   ·   v" + game.Available.version;
        }
    }

    private void ClearCards()
    {
        rows.Clear();
        libraryEffects.Clear();
        cardStatuses.Clear();
        importButton = null;
    }

    private void DrawCovers(double t)
    {
        if (setupMode || galleryMode || (t > 0 && t - lastCoverFrame < .031)) return;
        lastCoverFrame = t;
        foreach (var effect in section == Section.Library ? railEffects : libraryEffects)
            effect.Frame(t);
    }

    private void ThumbnailEffect(Canvas host, string id, Border art)
    {
        var effect = Put(host, new CoverEffect(id, (ImageBrush)art.Background), Canvas.GetLeft(art),
            Canvas.GetTop(art), art.Width, art.Height);
        effect.Clip = new RectangleGeometry(new Rect(0, 0, art.Width, art.Height), 9, 9);
        effect.RenderTransformOrigin = art.RenderTransformOrigin;
        effect.RenderTransform = art.RenderTransform;
        (section == Section.Library ? railEffects : libraryEffects).Add(effect);
    }

    private void CollectionView()
    {
        RectAt(pages, 48, 30, 4, 30, Mint, 2);
        CenterText(pages, "游戏库", 68, 17, 112, 52, 29, Paper, true);
        Canvas filters = Pane(pages, 195, 22, 289, 43, "#B808131E");
        void Choice(Filter value, string name, int count, int x, int width)
        {
            bool active = filter == value;
            var button = Btn(filters, name + "  " + count, x, 4, width, 35, () =>
            {
                if (value == filter) return;
                filter = value;
                RenderSection();
            }, "", active ? "#243F49" : "Transparent", active ? Mint : Hint, 14);
            AutomationProperties.SetName(button, name);
            if (active) AutomationProperties.SetItemStatus(button, "当前筛选");
        }
        Choice(Filter.All, "全部", Games.Count + WebGames.Length, 4, 80);
        Choice(Filter.PC, "PC 游戏", Games.Count, 86, 102);
        Choice(Filter.Web, "小游戏", WebGames.Length, 190, 95);

        if (filter != Filter.Web)
        {
            importButton = Right(Btn(pages, "导入游戏包", 0, 23, 147, 42, Import, "box",
                "#182C39", "#CDE7EF", 14, "选择本地游戏包，或直接拖入窗口"), 48);
            bool large = filter == Filter.PC;
            var pc = CardRow(87, large ? 518 : 239, Games.Count);
            foreach (string id in new[] { "ferry", "floor" })
            {
                var game = Games[id];
                var card = PosterCard(pc, id, id + "-card", true, game.Short + " · 查看详情",
                                      GameInk(id), () => ShowGame(id));
                var title = TitleArt(card, id, 22, large ? 298 : 80, large ? .83 : .57);
                Shadow(title, "#02070B", 11, .72, 2);
                double y = card.Height - 87;
                var type = Row(card, 25, y, 24);
                Along(type, Glyph("monitor", GameInk(id), 17));
                RunText(type, id == "ferry" ? "剧情探索  ·  心理惊悚" : "生存探索  ·  多人合作", 8, 14, Paper, true);
                var status = Row(card, 26, y + 32, 24);
                Along(status, new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3),
                    Background = B(game.Local == null ? "#BDC9D7" : GameInk(id)) });
                var label = RunText(status, "", 8, 13, "#D0DDE7");
                label.MaxWidth = 298;
                label.TextTrimming = TextTrimming.CharacterEllipsis;
                cardStatuses.Add(game, label);
                ActionLabel(card, "查看详情", "arrow", GameInk(id));
            }
            UpdateCards();
        }

        if (filter == Filter.PC) return;
        bool webOnly = filter == Filter.Web;
        var heading = Row(pages, 48, webOnly ? 79 : 340, 44);
        Along(heading, Glyph("pad", Mint, 23));
        RunText(heading, "小游戏", 10, 20, Paper, true);
        Rule(heading, 16, 15);
        RunText(heading, "在浏览器中直接玩", 15, 14, Hint);
        var web = CardRow(webOnly ? 136 : 393, webOnly ? 469 : 212, WebGames.Length);
        foreach (var game in WebGames)
        {
            var card = PosterCard(web, game.art, game.art + ".jpg", false, game.title + " · 在浏览器中试玩",
                                  Mint, () => OpenWebGame(game.url));
            double top = card.Height - (webOnly ? 125 : 81);
            CenterText(card, game.title, 21, top, 202, 34, 23, Paper, true);
            CenterText(card, game.subtitle, 22, top + 36, 208, 24, 13, "#DAE4EF");
            if (webOnly) CenterText(card, game.intro, 22, top + 72, 302, 30, 14, "#E0EBF4");
            ActionLabel(card, "试玩", "external", Mint, top: true);
        }
    }

    private UniformGrid CardRow(double y, double height, int columns)
    {
        var row = Put(pages, new UniformGrid { Rows = 1, Columns = columns }, 39, y, pages.Width - 78, height);
        rows.Add(row);
        return row;
    }

    private static void ActionLabel(Canvas card, string text, string icon, string color, bool top = false)
    {
        double w = text.Length > 2 ? 114 : 86;
        var badge = Right(Area(card, 0, top ? 16 : card.Height - 59, w, 37), top ? 16 : 20);
        RectAt(badge, 0, 0, w, 37, "#D2142531", 9, "#50C7E0F1");
        CenterText(badge, text, 14, 0, w - 36, 37, 14, Paper, true);
        Mark(badge, icon, w - 31, 10, 17, color);
    }

    // A single keyboard target spans each poster. Layout scales the image, not the lettering or buttons.
    private Canvas PosterCard(UniformGrid row, string id, string image, bool pc,
                              string name, string accent, Action open)
    {
        var card = new Canvas { Height = row.Height, Margin = new Thickness(9, 0, 9, 0) };
        row.Children.Add(card);
        var crop = Area(card, 0, 0, 0, card.Height);
        var art = Art(crop, image, 0, 0, 0, card.Height);
        var source = (ImageBrush)art.Background;
        if (pc || id == "fog" || id == "restaurant") source.AlignmentY = AlignmentY.Top;
        if (filter == Filter.Web && id == "fog") source.AlignmentX = AlignmentX.Right;
        var fx = Put(crop, new CoverEffect(id, source), 0, 0, 0, card.Height);
        libraryEffects.Add(fx);
        var zoom = new ScaleTransform();
        art.RenderTransform = fx.RenderTransform = zoom;
        art.RenderTransformOrigin = fx.RenderTransformOrigin = new Point(.5, .5);
        var shade = Wash(crop, 0, 0, 0, card.Height, pc
            ? Gradient(true, "#A8051018", "#72051018", "#08051018", "#00051018")
            : Gradient(false, "#00051018", "#00051018", "#0B051018", "#39051018", "#C7051018", "#F9051018"));
        Border lower = pc ? Wash(crop, 0, 0, 0, card.Height,
            Gradient(false, "#00051018", "#00051018", "#04051018", "#8B051018", "#E7051018")) : null;
        var frame = RectAt(card, 0, 0, 0, card.Height, "Transparent", 14, "#4AB4D3E8");
        var hit = Btn(card, "", 0, 0, 0, card.Height, open, "", "Transparent");
        Panel.SetZIndex(hit, 1);
        AutomationProperties.SetName(hit, name);
        void Hover(bool over)
        {
            frame.BorderBrush = B(over ? accent : "#4AB4D3E8");
            Ease(zoom, ScaleTransform.ScaleXProperty, zoom.ScaleX, over ? 1.045 : 1, 320);
            Ease(zoom, ScaleTransform.ScaleYProperty, zoom.ScaleY, over ? 1.045 : 1, 320);
        }
        hit.MouseEnter += (_, _) => Hover(true);
        hit.MouseLeave += (_, _) => Hover(false);
        card.SizeChanged += (_, e) =>
        {
            double w = e.NewSize.Width;
            hit.Width = frame.Width = crop.Width = art.Width = fx.Width = shade.Width = w;
            if (lower != null) lower.Width = w;
            crop.Clip = new RectangleGeometry(new Rect(0, 0, w, card.Height), 14, 14);
        };
        return card;
    }
}
