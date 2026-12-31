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
    private static readonly (string art, string title, string english, string[] tags, string intro, string url)[] WebGames =
    {
        ("restaurant", "灯火小馆", "RestaurantSim", new[] { "模拟经营", "烹饪" }, "点亮雨巷的门灯，接下第一份鸡饭订单。",
         "https://icebearhound.github.io/RestaurantSim/"),
        ("card-cet6", "六级词牌", "CardCET-6", new[] { "词义分类", "卡牌接龙" }, "把近义词放在同一张皇冠牌下，长按查词。",
         "https://icebearhound.github.io/CardCET-6/"),
        ("fog", "雾线之上", "Above the Fog", new[] { "平台跳跃", "云海攀塔" }, "从雾港起跳，收集星芒，登上云端信号塔。",
         "https://icebearhound.github.io/above-the-fog/")
    };

    private static readonly Dictionary<string, string[]> PcTags = new()
    {
        ["ferry"] = new[] { "多人", "单人", "剧情探索", "心理惊悚" },
        ["floor"] = new[] { "多人", "单人", "生存探索", "团队协作" }
    };

    private static StackPanel GameTags(Canvas host, double x, double y, string[] tags, string accent)
    {
        var row = Row(host, x, y, 28);
        row.IsHitTestVisible = false;
        AutomationProperties.SetAutomationId(row, "GameTags");
        foreach (string label in tags)
        {
            string icon = label switch { "多人" => "people", "单人" => "person", _ => null };
            bool mode = icon != null;
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            if (mode) Along(content, Glyph(icon, accent, 16));
            RunText(content, label, mode ? 5 : 0, 13, mode ? accent : "#E5EEF6", bold: mode);
            Along(row, new Border
            {
                Child = content,
                Background = B(mode ? (accent == Gold ? "#EA322414" : "#EB0C2B2E") : "#CE152331"),
                BorderBrush = B(mode ? Alpha(accent, "85") : "#4BA8C2D6"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 0, 9, 0),
                Height = 27
            }, row.Children.Count == 0 ? 0 : 7);
        }
        return row;
    }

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
                                      PcTags[id], GameInk(id), () => ShowGame(id));
                var title = TitleArt(card, id, 22, large ? 308 : 70, large ? .83 : .57);
                Shadow(title, "#02070B", 11, .72, 2);
                var status = Row(card, 26, card.Height - 52, 24);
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
                                  game.tags, Mint, () => OpenWebGame(game.url));
            double top = card.Height - (webOnly ? 128 : 88);
            var title = Row(card, 21, top, 34);
            RunText(title, game.title, 0, 23, Paper, true);
            RunText(title, game.english, 11, 14, "#DAE4EF", face: Latin);
            Shadow(title, "#02070B", 6, .85, 1);
            if (webOnly) CenterText(card, game.intro, 22, top + 74, 302, 30, 14, "#E0EBF4");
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
                              string name, string[] tags, string accent, Action open)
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
            : Gradient(false, "#00051018", "#00051018", "#0B051018",
                       filter == Filter.Web ? "#47051018" : "#79051018", "#D8051018", "#F9051018"));
        Border lower = pc ? Wash(crop, 0, 0, 0, card.Height,
            Gradient(false, "#00051018", "#00051018", "#04051018", "#8B051018", "#E7051018")) : null;
        var frame = RectAt(card, 0, 0, 0, card.Height, "Transparent", 14, "#4AB4D3E8");
        GameTags(card, pc ? 25 : 22, card.Height - (pc || filter == Filter.Web ? 89 : 49), tags, accent);
        var hit = Btn(card, "", 0, 0, 0, card.Height, open, "", "Transparent");
        Panel.SetZIndex(hit, 1);
        AutomationProperties.SetName(hit, name);
        AutomationProperties.SetHelpText(hit, string.Join("、", tags));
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
