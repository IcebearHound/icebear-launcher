using System;
using System.IO;
using System.Net;
using System.Threading;

namespace Ice;

// One refresh owns one signed document and, only if needed, one GitHub query per repository.
internal sealed class VersionSources
{
    private readonly Lazy<UpdateInfo> cloud;
    private readonly Lazy<Catalog.Release[]> shared, floor;
    private readonly Func<string, Catalog.Release> index;
    private readonly Func<Catalog.Release> setup;
    private int usedCloud, usedGithub;

    internal VersionSources() : this(SduLink.ReadUpdate, Catalog.List, Catalog.StaticGame, Catalog.LauncherManifest) { }

    internal VersionSources(Func<string> load, Func<string, Catalog.Release[]> list,
                            Func<string, Catalog.Release> index, Func<Catalog.Release> setup)
    {
        cloud = new Lazy<UpdateInfo>(() => UpdateInfo.Verify(load()));
        shared = new Lazy<Catalog.Release[]>(() => list(Catalog.Repo));
        floor = new Lazy<Catalog.Release[]>(() => list(Catalog.Floor));
        this.index = index;
        this.setup = setup;
    }

    internal string Status => usedCloud != 0 ? (usedGithub != 0 ? "云盘 + GitHub" : "已连接山大云盘") :
                              usedGithub != 0 ? "已连接 GitHub" : "本地游戏库";

    private static void Close(Exception e)
    {
        if (e is WebException web) web.Response?.Dispose();
    }

    private T PreferCloud<T>(Func<UpdateInfo, T> primary, Func<T> github, Func<T> alternate)
    {
        try
        {
            T value = primary(cloud.Value);
            Interlocked.Exchange(ref usedCloud, 1);
            return value;
        }
        catch (Exception e) { Close(e); }
        T result;
        try { result = github(); }
        catch (Exception e)
        {
            Close(e);
            try { result = alternate(); }
            catch (Exception last)
            {
                Close(last);
                throw new IOException("云盘与 GitHub 均未能核对版本", last);
            }
        }
        Interlocked.Exchange(ref usedGithub, 1);
        return result;
    }

    internal Catalog.Release Launcher(string current)
    {
        Catalog.Release Check(Catalog.Release r)
        {
            Catalog.Launcher(r);
            if (new Version(Catalog.Number(r)) < new Version(current))
                throw new InvalidDataException("启动器版本信息过旧。");
            return r;
        }
        return PreferCloud(info => Check(info.launcher),
            () => Check(Catalog.Latest(shared.Value, "launcher")), () => Check(setup()));
    }

    internal Manifest Game(string id, Manifest available)
    {
        var regular = Catalog.Regular(id);
        var known = new Version(available.version) > new Version(regular.version) ? available : regular;

        Manifest FromCloud(UpdateInfo info)
        {
            var offered = info.Game(id);
            int order = new Version(offered.version).CompareTo(new Version(known.version));
            if (order < 0 || (order == 0 && !Catalog.SameManifest(offered, known)))
                throw new InvalidDataException("云盘清单过旧或同版内容不符。");
            var latest = Catalog.Regular(id);
            if (new Version(offered.version) < new Version(latest.version))
                throw new InvalidDataException("已有更新的本地清单。");
            if (offered.version == latest.version)
            {
                if (!Catalog.SameManifest(offered, latest))
                    throw new InvalidDataException("同版清单不同。");
                return latest;
            }
            Disk.Atomic(Disk.At(id + "-latest.json"), Fmt.Json(offered));
            return offered;
        }

        Manifest FromGitHub(Catalog.Release release)
        {
            if (release == null || new Version(Catalog.Number(release)) < new Version(known.version))
                throw new InvalidDataException("GitHub 缺少当前游戏版本。");
            if (Catalog.Number(release) == regular.version)
            {
                Catalog.Find(release, id, id + ".json");
                Catalog.CheckParts(release, regular);
                return regular;
            }
            return Catalog.Online(release, id, regular);
        }

        return PreferCloud(FromCloud,
            () => FromGitHub(Catalog.Latest((id == "floor" ? floor : shared).Value, id)),
            () => FromGitHub(index(id)));
    }
}
