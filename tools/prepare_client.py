"""Recover a local editable project from the official Windows build without publishing its sources."""
import argparse
import hashlib
from pathlib import Path
import re
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]
BASE = "1.3.2"
VERSION = "1.3.4"
SETUP_SHA256 = "932342c537c888378c96220d7237adb7a691856b41c5d720b2e37c5cf6cbd811"


def replace(text, start, end, new):
    """Patch only a unique, known 1.3.2 anchor; keep the end marker."""
    if text.count(start) != 1:
        raise ValueError("Expected one match for " + start)
    i = text.index(start)
    j = text.index(end, i + len(start)) if end else i + len(start)
    return text[:i] + new + text[j:]


def desktop():
    """Wire the desktop components to the pinned host. Keep its installer and game actions intact."""
    return [
        # The old Library case owns the detailed home screen, not the new collection.
        ("\t\tLibrary,\n\t\tDownloads,", None, "\t\tLibrary,\n\t\tCollection,\n\t\tDownloads,"),
        ('{ "library", "M3,3', None, '''{ "home", "M2,11 L12,3 L22,11 M5,9 V21 H10 V14 H14 V21 H19 V9" },
        { "maximize", "M4,4 H20 V20 H4 Z" },
        { "restore", "M4,8 H16 V20 H4 Z M8,8 V4 H20 V16 H16" },
        { "pad", GameShape },
        { "person", "M5,21 V19 A7,5 0 0 1 19,19 V21 M16,7 A4,4 0 1 1 8,7 A4,4 0 1 1 16,7" },
        { "external", "M6,18 L19,5 M7,5 H19 V17" },
        { "library", "M3,3'''),
        ('Disk.Resource(id + ".png")', None, 'Disk.Resource(id.EndsWith(".jpg") ? id : id + ".png")'),
        ('bitmapImage.DecodePixelWidth = 540;', None, 'bitmapImage.DecodePixelWidth = 1080;'),
        ('\tprivate void Header()', '\tprivate void LibraryView()', ''),
        ('\t\t\tRectAt(p, 20.0, 651.0,', '\n\t\t}\n\t}\n\n\tprivate void RailWaves', ''),
        ('\t\tpages = Area(canvas, 0.0, 76.0, 1160.0, 640.0);', '\n\t\tbar = Area(canvas,',
         '''        stage = Area(canvas, 0, 76, W, 640);
        stage.Background = Gradient(false, "#101F2B", "#0B141E", "#0A111A");
        sky = Art(stage, "aurora-wide", 0, 0, W, 390);
        sky.Opacity = .24;
        sky.OpacityMask = Gradient(false, "#E6FFFFFF", "#30FFFFFF", "#00FFFFFF");
        pages = Area(stage, 0, 0, W, 640);
        stage.Visibility = Visibility.Collapsed;'''),
        ('\t\tInitLibrary();', None, '\t\tConfigureDesktop();\n\t\tInitLibrary();'),
        ('pages.Visibility = (flag2', None, 'stage.Visibility = (flag2'),
        ('\t\tpages.Children.Clear();', None, '\t\tClearCards();\n\t\tpages.Children.Clear();'),
        ('\t\tpages.Background = Gradient(', '\t\tcase Section.Downloads:',
         '\t\tLayoutPage();\n\t\tswitch (section)\n\t\t{\n\t\tcase Section.Collection:\n'
         '\t\t\tCollectionView();\n\t\t\tbreak;\n'),
        ('\t\t\t\tDragMove();', None, '''                if (where == bar && e.ClickCount == 2)
                    ToggleWindow();
                else if (base.WindowState != WindowState.Maximized)
                    DragMove();'''),
        ('e.Key <= Key.D4', None, 'e.Key <= Key.D5'),
        ('(Section)(e.Key - 35)', None, '(Section)(e.Key - Key.D1)'),
        ('49.0, Home, "library"', None, '49.0, OpenLibrary, "library"'),
        ('50.0, Home, "library"', None, '50.0, OpenLibrary, "library"'),
        ('47.0, Home, "library"', None, '47.0, OpenLibrary, "library"'),
        ('"返回游戏库", 982.0', None, '"返回首页", 982.0'),
        ('"返回游戏库 (Esc)"', None, '"返回首页 (Esc)"'),
        ('StackPanel row = Row(canvas3, 0.0, 0.0, 28.0);', '\t\tif (!flag2 && available.notes.Contains("开发预览版"))',
         'StackPanel row = GameTags(canvas3, 0, 0, PcTags[selectedId], Accent);\n'),
        ('查看监控、收集物资，和同伴一起熬过五天。', None, '查看监控、收集物资，独自或与同伴熬过五天。'),
        ('\t\t\tlibrary.last = (selectedId = id);', '\t\t\tDetail(animate: true);',
         '\t\t\tRememberGame(id);\n'),
        ('\t\tSelect(id);\n\t\tHome();', None, '''        if (selectedId != id) RememberGame(id);
        Home();
    }

    private void RememberGame(string id)
    {
        library.last = selectedId = id;
        library.Save();'''),
        # Keep one animation clock for the detail scene and all visible covers.
        ('\t\t\tsidebar.Children.Clear();', None, '\t\t\trailEffects.Clear();\n\t\t\tsidebar.Children.Clear();'),
        ('\t\tif (section == Section.Library)\n\t\t{\n\t\t\trailEffects.Clear();', None,
         '\t\tif (section == Section.Collection) UpdateCards();\n'
         '\t\tif (section == Section.Library)\n\t\t{\n\t\t\trailEffects.Clear();'),
        ('border.RenderTransform = zoom;', None, 'border.RenderTransform = zoom;\n\t\tThumbnailEffect(canvas, id, border);'),
        ('private static void Thumb(', None, 'private void Thumb('),
        ('Art(p, id + "-card", x, y, w, h, 9.0);', None,
         'ThumbnailEffect(p, id, Art(p, id + "-card", x, y, w, h, 9));'),
        ('\t\tstring text = ((game.Local == null) ? "未安装"', '\t\tStackPanel row = Row(card, 17.0,',
         '\t\tstring text = GameStatus(game);\n\t\tbool flag = working == id && Active != null;\n'),
        ('\t\t\tcamera.X = -6.0 * x;', None, '\t\t\tDrawCovers(time);\n'
         '\t\t\tif (!setupMode && section != Section.Library) return;\n\t\t\tcamera.X = -6.0 * x;'),
        ('(setupMode || section == Section.Library) && Motion', None,
         '(setupMode || section == Section.Library || libraryEffects.Count > 0) && Motion'),
        ('double width = screen.Width;\n\t\tdouble height = screen.Height;', None,
         'double width = back.Width;\n\t\tdouble height = galleryMode ? screen.Height : back.Height;'),
        # Keep dialogs, drop targets and notifications centered, and pin right-side controls.
        ('dropCue = Area(screen, 0.0, 0.0, 1160.0, 716.0', None, 'dropCue = Area(screen, (screen.Width - W) / 2, 0, W, screen.Height'),
        ('shade = Area(screen, 0.0, 0.0, 1160.0, 716.0', None, 'shade = Area(screen, 0, 0, screen.Width, screen.Height'),
        ('modal = Area(shade, Math.Round((1160.0 - (double)width) / 2.0), Math.Round((716.0 - (double)height)', None,
         'modal = Area(shade, Math.Round((screen.Width - width) / 2.0), Math.Round((screen.Height - height)'),
        ('(1112.0 - num) : ((1160.0 - num)', None, '(screen.Width - 48 - num) : ((screen.Width - num)'),
        ('cinema = Area(screen, 0.0, 0.0, 1160.0, 716.0', None, 'cinema = Area(screen, 0, 0, screen.Width, screen.Height'),
        ('\t\t\tAppear(cinema, 300, 110);', None,
         '\t\t\tforeach (FrameworkElement child in cinema.Children) Right(child, W - Canvas.GetLeft(child) - child.Width);\n'
         '\t\t\tAppear(cinema, 300, 110);'),
        ('Btn(content, "", 1072.0, 490.0', None, 'Right(Btn(content, "", 1072.0, 490.0'),
        ('"欣赏动态封面 (F11)");', None, '"欣赏动态封面 (F11)"), 48);'),
        ('Canvas canvas = Area(content, 274.0, 576.0, 838.0, 104.0);', '\t\tborder.Background = Gradient(true, Amber',
         '''Canvas canvas = shelf = Area(content, MainLeft, 576, MainWidth, 104);
        Border border = shelfSurface = RectAt(canvas, 0, 0, MainWidth, 104, "#BB14202B", 13, "#28B4D4ED");
        progressTrack = null;
        LayoutDetail();
'''),
        ('Btn(canvas, "更新说明", 682.0', None, 'Right(Btn(canvas, "更新说明", 682.0'),
        ('Notes, "arrow", "#14E5F8FF", "#F3F7F9", 14.0, null, gleam: false, trailing: true);', None,
         'Notes, "arrow", "#14E5F8FF", Paper, 14, null, trailing: true), 24);'),
        ('RectAt(p, 24.0, 49.0, 654.0, 6.0', None,
         'progressTrack = RectAt(p, 24, 49, ProgressWidth + screen.Width - W, 6'),
        ('ProgressTo(progressFill, num5 * 654.0', None, 'ProgressTo(progressFill, num5 * progressTrack.Width'),
        ('stopBtn = Icon(p, "stop", 764.0', '\n\t\tPulse();',
         '''stopBtn = Icon(p, "stop", 764, 32, Stop, "停止任务", "#242F3B", Paper);
        Right((Border)percentText.Parent, 160);
        Right((Border)etaText.Parent, 160);
        Right(pauseBtn, 89);
        Right(stopBtn, 34);''')
    ]


def integrate(folder):
    def edit(name, changes):
        file = folder / "Ice" / (name + ".cs")
        text = file.read_text(encoding="utf-8-sig")
        for change in changes:
            text = replace(text, *change)
        file.write_text(text, encoding="utf-8")

    edit("SduLink", [
        ("sealed class SduLink", None, "sealed partial class SduLink"),
        ("private sealed class Listing\n\t{", None,
         "private sealed class Listing\n\t{\n\t\tpublic Entry[] dirs { get; set; }"),
        ("share = share,", None, "share = share,\n\t\t\t\t\tchild = this.child,"),
        ("internal static SduLink Lookup(", None, "private static SduLink LegacyLookup("),
        ("Listing listing = Read<Listing>", "\n\t\t}\n\t\treturn session2;",
         "session2.files = FilesInFolder(session2);")
    ])
    edit("Shell", [
        ("public class Shell :", None, "public partial class Shell :"),
        ("\t\tpublic string Fallback", "\t\tpublic bool Newer", ""),
        ("\tprivate async Task CheckGame(", "\tpublic async void Refresh(", ""),
        ("\t\tTask<Catalog.Release[]> shared =", "\t\tchecking = true;",
         "\t\tawait RefreshChannels(manual, new VersionSources());\n\t}\n\n"
         "\tprivate async Task RefreshChannels(bool manual, VersionSources sources)\n\t{\n"),
        ('Games["ferry"], shared, index', None, 'Games["ferry"], sources'),
        ('Games["floor"], floor, index', None, 'Games["floor"], sources'),
        ('CheckLauncher(shared, launcher)', None, 'CheckLauncher(sources)'),
        ('\tprivate bool online;', None, ''),
        ('\t\tonline = launcherError', '\n\t\tList<string> messages', ''),
        ('\t\tchecking = true;', None, '\t\tWatchSources(sources);\n\t\tchecking = true;'),
        ('\n\t\t\telse if (item.Fallback', '\n\t\t}\n\t\tif (launcherError', ''),
        ('此清单尚未通过 GitHub 核对', None, '此清单尚未通过官方版本信息核对'),
        ('启动器更新始终优先用山大云盘，失败后改用 GitHub。', None,
         '启动器和游戏先从山大云盘查版本，失败后改用 GitHub。')
    ] + desktop())
    for file in [folder / "Ice" / (name + ".cs") for name in ("App", "Shell", "Catalog")] + [
        folder / "Properties/AssemblyInfo.cs"
    ]:
        text = file.read_text(encoding="utf-8-sig").replace(BASE, VERSION)
        file.write_text(text, encoding="utf-8")
    project = folder / f"IcebearSetup-{BASE}-x64.csproj"
    text = project.read_text(encoding="utf-8-sig").replace(BASE, VERSION).replace("net40", "net48")
    text = replace(text, "<UseWPF>True</UseWPF>", None,
                   "<UseWPF>true</UseWPF>\n    <UseWindowsForms>true</UseWindowsForms>")
    text = replace(text, "</Project>", None, """  <ItemGroup>
    <Compile Include="../client/*.cs" Link="Ice/%(Filename)%(Extension)" />
    <EmbeddedResource Include="../client/publisher.xml" LogicalName="publisher.xml" />
    <EmbeddedResource Include="../client/covers/restaurant.jpg" LogicalName="restaurant.jpg" />
    <EmbeddedResource Include="../client/covers/card-cet6.jpg" LogicalName="card-cet6.jpg" />
    <EmbeddedResource Include="../client/covers/fog.jpg" LogicalName="fog.jpg" />
    <EmbeddedResource Include="../GamePublish.txt" LogicalName="GamePublish.txt" />
  </ItemGroup>
</Project>""")
    project.write_text(text, encoding="utf-8")
    project.rename(folder / "IcebearLauncher.csproj")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("installer", type=Path)
    parser.add_argument("ilspycmd", type=Path, help="Path to ilspycmd.dll 9.1.0.7988")
    args = parser.parse_args()
    local = ROOT / "local"
    if local.exists():
        raise SystemExit("Local project already exists. Keep local edits; restore to an empty checkout.")
    link = ROOT / "GamePublish.txt"
    if not link.exists() or not re.fullmatch(r"https://icloud\.sdu\.edu\.cn/link/[0-9a-fA-F]{34}",
                                            link.read_text(encoding="utf-8").strip()):
        raise SystemExit("Save the anonymous GamePublish folder link in GamePublish.txt (UTF-8, no BOM).")
    if hashlib.sha256(args.installer.read_bytes()).hexdigest() != SETUP_SHA256:
        raise SystemExit("Expected the official launcher-1.3.2 Windows x64 installer.")
    tool = ["dotnet", str(args.ilspycmd), "--disable-updatecheck"]
    if "9.1.0.7988" not in subprocess.check_output(tool + ["--version"], text=True):
        raise SystemExit("Use ilspycmd 9.1.0.7988.")
    with tempfile.TemporaryDirectory(dir=ROOT / "out" if (ROOT / "out").exists() else ROOT) as work:
        recovered = Path(work) / "local"
        subprocess.run(tool + ["-p", "-o", str(recovered), str(args.installer.resolve())], check=True)
        integrate(recovered)
        recovered.rename(local)
    print(local / "IcebearLauncher.csproj")


if __name__ == "__main__":
    main()
