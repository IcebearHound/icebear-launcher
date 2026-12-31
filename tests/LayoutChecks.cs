using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ice;

internal static class LayoutChecks
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            Disk.Home = args[1];
            App.Folder = Path.Combine(Disk.Home, "App");
            File.WriteAllText(Disk.At("library.json"), "{\"reduceMotion\":true,\"followLauncher\":true}");
            Directory.CreateDirectory("out/layout");
            var app = new Application();
            new Shell(false).CheckLayout(File.ReadAllText(args[0]));
            app.Shutdown();
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}

public partial class Shell
{
    internal void CheckLayout(string input)
    {
        void Expect(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }
        var view = (FrameworkElement)Content;
        void Layout(int w, int h)
        {
            var size = new Size(w, h);
            // Detached visuals don't get automatic follow-up layout passes after SizeChanged.
            for (int i = 0; i < 3; i++)
            {
                view.Measure(size);
                view.Arrange(new Rect(size));
                view.UpdateLayout();
            }
            Expect(Math.Abs(footer.ActualWidth - screen.Width) < 1 && footer.Visibility == Visibility.Visible,
                   $"footer {footer.ActualWidth} != {screen.Width} at {w}x{h}");
            Expect(screen.Width >= W && screen.Width >= DesktopHeight * w / h - 1, "desktop width");
        }
        void Save(string name, int w = 1440, int h = 810)
        {
            Layout(w,h);
            var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(view);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create("out/layout/" + name + ".png");
            png.Save(file);
        }
        IEnumerable<Button> Buttons(Panel host)
        {
            foreach (UIElement child in host.Children)
            {
                if (child is Button b) yield return b;
                else if (child is Panel panel)
                    foreach (var button in Buttons(panel)) yield return button;
            }
        }
        void Click(Panel host, string label)
        {
            var button = Buttons(host).Single(b => AutomationProperties.GetName(b) == label);
            Expect(button.IsEnabled, label + " disabled");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(modal == null, label + " failed");
        }
        void CheckTags(Panel host, string expected)
        {
            IEnumerable<FrameworkElement> Descendants(DependencyObject item)
            {
                foreach (var child in LogicalTreeHelper.GetChildren(item).OfType<FrameworkElement>())
                {
                    yield return child;
                    foreach (var part in Descendants(child)) yield return part;
                }
            }
            var row = Descendants(host).OfType<StackPanel>()
                .Single(p => AutomationProperties.GetAutomationId(p) == "GameTags");
            var tags = Descendants(row).OfType<TextBlock>().Select(t => t.Text)
                .Where(t => t != "开发预览版");
            Expect(string.Join("、", tags) == expected, "Wrong tags: " + expected);
            var parent = (Canvas)row.Parent;
            Expect(Canvas.GetLeft(row) + row.ActualWidth <= parent.ActualWidth, "Tags clipped: " + expected);
            if (host != content)
            {
                var button = host.Children.OfType<Button>().Single();
                Expect(AutomationProperties.GetHelpText(button) == expected, "Missing tag description");
            }
        }
        const string ferryTags = "多人、单人、剧情探索、心理惊悚";
        const string floorTags = "多人、单人、生存探索、团队协作";
        void CheckPosters()
        {
            var expected = new Dictionary<string,string>
            {
                ["跨年失败"] = ferryTags, ["本层须知"] = floorTags,
                ["灯火小馆"] = "模拟经营、烹饪", ["六级词牌"] = "词义分类、卡牌接龙", ["雾线之上"] = "平台跳跃、云海攀塔"
            };
            foreach (Canvas card in rows.SelectMany(r => r.Children.Cast<Canvas>()))
            {
                string title = AutomationProperties.GetName(card.Children.OfType<Button>().Single()).Split(' ')[0];
                CheckTags(card, expected[title]);
            }
        }
        void MotionCheck(List<CoverEffect> effects, int expected)
        {
            Expect(effects.Count == expected, "incorrect cover count");
            RenderTargetBitmap Capture(double time)
            {
                DrawScene(time, 0, 0);
                view.UpdateLayout();
                var frame = new RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight,
                                                   96, 96, PixelFormats.Pbgra32);
                frame.Render(view);
                return frame;
            }
            byte[] Pixels(RenderTargetBitmap frame, CoverEffect effect)
            {
                var bounds = effect.TransformToAncestor(view).TransformBounds(new Rect(effect.RenderSize));
                var box = new Int32Rect((int)bounds.X, (int)bounds.Y, (int)bounds.Width, (int)bounds.Height);
                var data = new byte[box.Width * box.Height * 4];
                frame.CopyPixels(box, data, box.Width * 4, 0);
                return data;
            }
            var start = Capture(0);
            var next = Capture(1.32);
            for (int i = 0; i < expected; i++)
            {
                var before = Pixels(start, effects[i]);
                var after = Pixels(next, effects[i]);
                int changes = 0;
                for (int j = 0; j < after.Length; j += 4)
                    if (Math.Abs(before[j + 2] - after[j + 2]) > 4) changes++;
                Expect(changes > 50, $"static cover {section} {i}: {changes}");
            }
        }
        // Use the published file as a local fixture; don't open a browser, install, or start games.
        var info = UpdateInfo.Verify(input);
        var sources = new VersionSources(() => input, _ => throw new Exception("network"), null, null);
        foreach (var game in Games.Values) game.Adopt(sources.Game(game.Id, game.Available));
        sources.Launcher(Catalog.Number(info.launcher));
        WatchSources(sources);
        Detail();
        Save("home");
        CheckTags(content, ferryTags);
        MotionCheck(railEffects, 2);
        Click(bar, "游戏库");
        Save("library-small", 960, 630);
        CheckPosters();
        Save("library", 1600, 900);
        CheckPosters();
        foreach (var row in rows)
        {
            foreach (Canvas card in row.Children)
            {
                var hit = VisualTreeHelper.HitTest(card, new Point(card.ActualWidth / 2, card.ActualHeight / 2));
                var node = hit?.VisualHit;
                while (node != null && node is not Button) node = VisualTreeHelper.GetParent(node);
                Expect(node != null, "poster click intercepted");
            }
        }
        MotionCheck(libraryEffects, 5);
        Expect(!frames.IsEnabled && cardStatuses.Count == 2, "reduced motion or PC cards");
        var opened = new List<string>();
        openBrowser = opened.Add;
        Click(pages, "小游戏");
        Save("web");
        CheckPosters();
        Expect(libraryEffects.Count == 3, "web filter");
        foreach (var game in WebGames) Click(pages, game.title + " · 在浏览器中试玩");
        Expect(opened.SequenceEqual(new[] { "https://icebearhound.github.io/RestaurantSim/",
            "https://icebearhound.github.io/CardCET-6/", "https://icebearhound.github.io/above-the-fog/" })
            && Games.Count == 2 && selectedId == "ferry", "web destinations or install model");
        Click(pages, "PC 游戏");
        Save("pc");
        CheckPosters();
        Expect(libraryEffects.Count == 2, "PC filter");
        Click(pages, "本层须知 · 查看详情");
        Save("floor");
        CheckTags(content, floorTags);
        Expect(section == Section.Library && selectedId == "floor" && libraryEffects.Count == 0, "detail navigation");
        Gallery(true);
        Save("gallery");
        Gallery(false);
        Click(bar, "下载管理");
        Save("downloads");
        MotionCheck(libraryEffects, 2);
        Click(pages, "返回游戏库");
        Expect(section == Section.Collection && libraryEffects.Count == 5, "return to collection");
        Click(bar, "游玩统计");
        Save("stats");
        Click(bar, "存储");
        Save("storage");
        Click(bar, "首页");
        Click(bar, "游戏库");
        Click(pages, "跨年失败 · 查看详情");
        Expect(selectedId == "ferry" && section == Section.Library, "ferry navigation");
        working = selectedId;
        Active = new Transfer { Total = 5000, Done = 1500, Phase = "下载中" };
        Detail();
        Layout(1920,1080);
        Pulse();
        Expect(Math.Abs(progressFill.Width - progressTrack.Width * .3) < .01, "resized progress");
        Click(bar, "游戏库");
        Active.Paused = true;
        Pulse();
        Expect(!importButton.IsEnabled && cardStatuses[Selected].Text.StartsWith("已暂停"), "transfer state");
        Active = null;
        working = "";
        Settings();
        Layout(1160,760);
        Expect(modal != null && Math.Abs(Canvas.GetLeft(modal) * 2 + modal.Width - screen.Width) <= 1,
               "resize with settings open");
        HideModal();
        Click(bar, "最大化");
        Expect(WindowState == WindowState.Maximized, "maximize");
        ToggleWindow();
        Expect(WindowState == WindowState.Normal, "restore");
        Console.WriteLine("WPF: 5 tabs, both filters, game tags, 5 animated covers + 2 sidebar effects, 3 browser targets and 2 game details passed.");
    }
}
