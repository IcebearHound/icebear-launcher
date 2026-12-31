using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;

namespace Ice;

public partial class Shell
{
    private SourceLight sdu = new(), github = new();
    private Action paintSources;

    private void WatchSources(VersionSources sources)
    {
        sdu = sources.Sdu;
        github = sources.GitHub;
        void Redraw() => Dispatcher.BeginInvoke(new Action(() => paintSources?.Invoke()));
        sdu.Changed += Redraw;
        github.Changed += Redraw;
        paintSources?.Invoke();
    }

    private void SourceLights(Canvas parent)
    {
        Action Lamp(string name, double left, Func<SourceLight> source)
        {
            var row = Row(parent, left, 0, parent.Height);
            row.Background = Brushes.Transparent;
            var dot = Along(row, new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4) });
            RunText(row, name, 10, 13, "#D0DCE8");
            var status = RunText(row, "", 12, 13, "#A1B4C8");
            return () =>
            {
                var (state, details) = source().Read();
                var (text, color) = state switch
                {
                    SourceLight.State.Checking => ("检查中", "#87C8FF"),
                    SourceLight.State.Ready => ("已连接", "#66F3D5"),
                    SourceLight.State.Partial => ("部分可用", "#FFCE80"),
                    SourceLight.State.Failed => ("不可用", "#FF9788"),
                    _ => ("待命", "#9CAEBF")
                };
                dot.Background = status.Foreground = B(color);
                dot.Effect = null;
                if (state == SourceLight.State.Ready) Shadow(dot, color, 8, 0.65);
                status.Text = text;
                var hint = name + " · " + text + "\n" + details;
                row.ToolTip = hint;
                AutomationProperties.SetName(row, hint);
            };
        }
        RectAt(parent, 182, 15, 1, 14, "#3C5262");
        paintSources = Lamp("山大云盘", 28, () => sdu) + Lamp("GitHub", 208, () => github);
        paintSources();
    }

    private async Task CheckGame(Game game, VersionSources sources)
    {
        var before = game.Available;
        game.VersionError = "";
        try
        {
            game.Adopt(await Task.Run(() => sources.Game(game.Id, before)));
        }
        catch (Exception error)
        {
            game.VersionError = VersionFailure(error);
            game.Adopt(Catalog.Regular(game.Id));
        }
        finally
        {
            game.CheckingVersion = false;
        }
        if (section == Section.Downloads || (section == Section.Library && game == Selected && before != game.Available))
            Detail();
        else
            LibraryView();
        completePlan?.Invoke(game);
    }

    private async Task<string> CheckLauncher(VersionSources sources)
    {
        try
        {
            var known = update == null ? App.Ver : Catalog.Number(update);
            var release = await Task.Run(() => sources.Launcher(known));
            update = new Version(Catalog.Number(release)) > new Version(App.Ver) ? release : null;
            return "";
        }
        catch (Exception error)
        {
            return "启动器 · " + VersionFailure(error);
        }
    }
}
