using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;

namespace Ice;

public partial class Shell
{
    private const double DesktopHeight = H + 44;
    private Canvas stage, footer, shelf;
    private Border sky, headerRule, footerRule, shelfSurface, progressTrack;

    private static T Right<T>(T element, double gap) where T : FrameworkElement
    {
        element.ClearValue(Canvas.LeftProperty);
        Canvas.SetRight(element, gap);
        return element;
    }

    private void ConfigureDesktop()
    {
        ResizeMode = ResizeMode.CanResize;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0, GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0), ResizeBorderThickness = new Thickness(6),
            UseAeroCaptionButtons = false
        });
        var work = SystemParameters.WorkArea;
        MinWidth = Math.Min(960, work.Width - 28);
        MinHeight = Math.Min(580, work.Height - 24);
        double height = Math.Min(1010, Math.Min((work.Width - 28) / 1.7, work.Height - 24));
        Height = Math.Round(Math.Max(MinHeight, Math.Min(height, Math.Max(DesktopHeight, work.Height * .87))));
        Width = Math.Round(Math.Min(work.Width - 28, Height * 1.7));
        screen.Height = canvas.Height = DesktopHeight;
        Right(back, 0);
        back.RenderTransformOrigin = new Point(1, .5);
        footer = Area(canvas, 0, H, W, DesktopHeight - H);
        footer.Background = Gradient(true, "#10212D", "#0B1520", "#0F1A26");
        footerRule = RectAt(footer, 0, 0, W, 1, "#344958");
        SourceLights(footer);
        Right((Border)CenterText(footer, "v" + App.Ver, 0, 0, 140, footer.Height, 14,
            "#B4C7D8", false, Latin, TextAlignment.Right).Parent, 30);
        var view = (Viewbox)Content;
        var host = new Grid { Background = B(Base) };
        Content = host;
        host.Children.Add(view);
        host.SizeChanged += (_, e) => ResizeDesktop(e.NewSize);
        StateChanged += (_, _) => Header();
        ResizeDesktop(new Size(Width, Height));
    }

    // Keep the established 1160-unit information layout. Wider windows give the art, library
    // and progress strip the extra space; a resize never rereads the disk or rebuilds a tab.
    private void ResizeDesktop(Size size)
    {
        if (size.Height <= 0 || size.Width <= 0) return;
        double width = Math.Max(W, Math.Round(size.Width / size.Height * DesktopHeight));
        if (width == screen.Width) return;
        screen.Width = canvas.Width = bar.Width = footer.Width = stage.Width = sky.Width = width;
        footerRule.Width = width;
        if (headerRule != null) headerRule.Width = width;
        if (shade != null)
        {
            shade.Width = width;
            Canvas.SetLeft(modal, Math.Round((width - modal.Width) / 2));
        }
        if (toast != null) Canvas.SetLeft(toast, section == Section.Library
            ? width - 48 - toast.Width : (width - toast.Width) / 2);
        if (dropCue != null) Canvas.SetLeft(dropCue, (width - W) / 2);
        if (cinema != null) cinema.Width = width;
        double scale = Math.Min(1.2, width / W);
        back.RenderTransform = new ScaleTransform(scale, scale);
        LayoutPage();
        LayoutDetail();
    }

    private void LayoutPage()
    {
        bool full = section == Section.Collection;
        pages.Width = full ? screen.Width : W;
        Canvas.SetLeft(pages, (screen.Width - pages.Width) / 2);
        foreach (var row in rows) row.Width = pages.Width - 78;
    }

    private void LayoutDetail()
    {
        content.Width = screen.Width;
        if (shelf == null) return;
        shelf.Width = shelfSurface.Width = MainWidth + screen.Width - W;
        if (progressTrack != null) progressTrack.Width = ProgressWidth + screen.Width - W;
    }

    private void ToggleWindow()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void Header()
    {
        bar.Children.Clear();
        bar.Background = section == Section.Library ? Gradient(false, "#CB080E15", "#92080E15") : Brushes.Transparent;
        Logo(bar);
        headerRule = Wash(bar, 0, 75, bar.Width, 1, Gradient(true, "#24DBF5FF", "#18DBF5FF", "#09DBF5FF"));
        NavItem(Section.Library, "首页", "home", 231, 90);
        NavItem(Section.Collection, "游戏库", "library", 323, 102);
        NavItem(Section.Downloads, "下载管理", "download", 427, 119);
        NavItem(Section.Statistics, "游玩统计", "stats", 548, 119);
        NavItem(Section.Storage, "存储", "drive", 669, 90);
        if (Active != null) RectAt(bar, 537, 21, 7, 7, Accent, 4);
        if (update != null && working != "launcher")
        {
            string version = Catalog.Number(update);
            string caption = version.Length <= 9 ? "更新 v" + version : "更新启动器";
            Right(Btn(bar, caption, 0, 18, 144, 40, OfferUpgrade, "download", Alpha(Mint, "1E"),
                Mint, 14, "更新启动器至 v" + version), 253).BorderBrush = B(Alpha(Mint, "4B"));
        }
        var tools = Right(Area(bar, 0, 0, 240, bar.Height), 0);
        Icon(tools, "refresh", 0, 18, () => Refresh(manual: true), "检查所有更新", "Transparent", "#CBD7E2");
        Icon(tools, "gear", 43, 18, Settings, "启动器设置", "Transparent", "#CBD7E2");
        RectAt(tools, 91, 28, 1, 20, "#44C1D7DF");
        Icon(tools, "minus", 100, 18, () => WindowState = WindowState.Minimized, "最小化", "Transparent", "#D5DFE6");
        bool full = WindowState == WindowState.Maximized;
        Icon(tools, full ? "restore" : "maximize", 143, 18, ToggleWindow, full ? "还原" : "最大化", "Transparent", "#D5DFE6");
        Icon(tools, "close", 186, 18, Close, "关闭", "Transparent", "#D5DFE6");
    }
}
