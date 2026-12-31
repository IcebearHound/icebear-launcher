using System;
using System.Threading.Tasks;

namespace Ice;

public partial class Shell
{
    private string sourceStatus = "本地游戏库";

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
        if (section == Section.Downloads || (game == Selected && before != game.Available))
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
