using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace Ice;

internal static class InfoChecks
{
    private static void Require(bool ok, string reason)
    {
        if (!ok) throw new Exception(reason);
    }

    private static void CheckInfo(string input)
    {
        var doc = UpdateInfo.Verify(input);
        var floor = doc.Game("floor");
        var ferry = doc.Game("ferry");
        var launcher = Catalog.Number(doc.launcher);
        var floorIndex = Catalog.ParseGameIndex("floor", Fmt.Json(doc.floor.index));
        var ferryIndex = Catalog.ParseGameIndex("ferry", Fmt.Json(doc.ferry.index));
        int cloud = 0, requests = 0;
        Catalog.Release[] List(string repo)
        {
            Interlocked.Increment(ref requests);
            return repo == Catalog.Repo ? new[] { doc.launcher, ferryIndex } : new[] { floorIndex };
        }
        var primary = new VersionSources(() => { Interlocked.Increment(ref cloud); return input; },
            List, _ => throw new Exception("unexpected index"), () => throw new Exception("unexpected launcher"));
        var a = Task.Run(() => primary.Game("floor", Catalog.Regular("floor")));
        var b = Task.Run(() => primary.Game("ferry", Catalog.Regular("ferry")));
        var c = Task.Run(() => primary.Launcher("1.3.1"));
        Task.WaitAll(a, b, c);
        Require(cloud == 1 && requests == 0 && primary.Sdu.Read().state == SourceLight.State.Ready
                && primary.GitHub.Read().state == SourceLight.State.Idle, "primary network order");
        Require(primary.Sdu.Read().text.Contains("启动器  v" + launcher)
                && primary.Sdu.Read().text.Contains("跨年失败  v" + ferry.version), "missing source details");
        Require(Catalog.SameManifest(a.Result, floor) && Catalog.SameManifest(b.Result, ferry)
                && Catalog.Number(c.Result) == launcher, "wrong primary channel");
        Require(Catalog.SameManifest(Catalog.Regular("ferry"), ferry), "not persisted");
        Console.WriteLine("SDU once, GitHub zero: " + launcher + " / " + floor.version + " / " + ferry.version);

        var tampered = input.Replace("launcher-" + launcher, "launcher-99.9.9");
        var backup = new VersionSources(() => tampered, List, null, null);
        backup.Game("ferry", ferry);
        backup.Game("floor", floor);
        Require(Catalog.Number(backup.Launcher("1.3.1")) == launcher && requests == 2,
                "tamper or repository fallback");
        Require(backup.Sdu.Read().state == SourceLight.State.Failed &&
                backup.GitHub.Read().state == SourceLight.State.Ready, "failed SDU status");
        var offline = new VersionSources(() => throw new IOException("missing"), _ => throw new IOException("403"),
            id => id == "floor" ? floorIndex : ferryIndex, () => doc.launcher);
        Require(Catalog.Number(offline.Launcher(launcher)) == launcher, "launcher static fallback");
        Require(Catalog.SameManifest(offline.Game("floor", floor), floor), "game static fallback");

        var mixed = new VersionSources(() => input, List, _ => null, () => throw new IOException("offline"));
        var newer = Catalog.From("ferry", Fmt.Json(ferry));
        newer.version = "99999999.1";
        try { mixed.Game("ferry", newer); throw new Exception("game rollback"); }
        catch (IOException) { }
        try { mixed.Launcher("99999999.1.1"); throw new Exception("launcher rollback"); }
        catch (IOException) { }
        Require(Catalog.SameManifest(mixed.Game("floor", floor), floor) && requests == 3,
                "bad channel affected other channels");
        Require(mixed.Sdu.Read().state == SourceLight.State.Partial &&
                mixed.GitHub.Read().state == SourceLight.State.Failed, "partial fallback status");
        Require(Catalog.SameManifest(Catalog.Regular("ferry"), ferry), "cache mutated on failure");
        Console.WriteLine("Signature rejection, GitHub fallback, channel isolation and rollback checks passed.");
    }

    private static void ReadShare(string expected)
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        string actual = SduLink.ReadUpdate();
        var doc = UpdateInfo.Verify(actual);
        Require(actual == expected, "published information differs from local file");
        Console.WriteLine("Verified GamePublish/UpdateInfo/UpdateInfo.json: " +
            Catalog.Number(doc.launcher) + " / " + doc.Game("floor").version + " / " + doc.Game("ferry").version);
    }

    public static int Main(string[] args)
    {
        Disk.Home = args[1];
        var input = File.ReadAllText(args[0]);
        try
        {
            switch (args[2])
            {
                case "cloud": ReadShare(input); break;
                case "installer":
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                    var release = UpdateInfo.Verify(input).launcher;
                    var asset = Catalog.Launcher(release);
                    var transfer = new Transfer();
                    var setup = SduLink.Lookup("launcher", Catalog.Number(release), transfer, asset);
                    Require(setup != null && setup.share == SduLink.GamePublish && setup.Matches(asset),
                            "installer not found under GamePublish/Launcher");
                    Require(setup.Fetch(transfer, Path.Combine(Disk.Home, "setup.download")), "installer mismatch");
                    Console.WriteLine("Verified GamePublish/Launcher/" + asset.name);
                    break;
                case "package":
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                    var game = UpdateInfo.Verify(input).Game("ferry");
                    var link = SduLink.Lookup("ferry", game.version, new Transfer(), null, game);
                    Require(link != null && link.share == SduLink.GamePublish,
                            "package not found under GamePublish");
                    Require(new Uri(link.Resolve()).Host == "icloud.sdu.edu.cn", "wrong download origin");
                    Console.WriteLine("Resolved GamePublish/NewYearFailed/" + link.name);
                    break;
                default: CheckInfo(input); break;
            }
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e is WebException web ? web.Status.ToString() : e.GetType().Name + ": " + e.Message);
            return 1;
        }
    }
}
