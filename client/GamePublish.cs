using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Cache;

namespace Ice;

// Use the same anonymous share and validation on retries. Never persist session URLs.
internal sealed partial class SduLink
{
    internal static string GamePublish => Fmt.Utf8.GetString(Disk.Resource("GamePublish.txt")).Trim();
    private string child;

    private static SduLink Published(string channel) => new SduLink
    {
        folder = true, share = GamePublish,
        child = channel switch
        {
            "launcher" => "Launcher",
            "floor" => "FloorProtocol",
            "ferry" => "NewYearFailed",
            "info" => "UpdateInfo",
            _ => throw new ArgumentException("未知发布目录")
        }
    };

    private Entry[] FilesInFolder(Session session)
    {
        Listing List(string id) => Read<Listing>("efast/v1/dir/list", session.referer, session.token,
            new { docid = id, by = "name", sort = "asc" }, 2097152);

        var listing = List(session.root.id);
        if (child != null)
        {
            var dir = listing?.dirs?.SingleOrDefault(d => d.name == child);
            Check(!string.IsNullOrEmpty(dir?.docid), "未找到云盘子目录 " + child);
            listing = List(dir.docid);
        }
        return listing?.files ?? throw new InvalidDataException("无法读取云盘目录。");
    }

    internal static SduLink Lookup(string channel, string version, Transfer t,
                                   Catalog.Asset official = null, Manifest game = null)
    {
        t.Check();
        t.Phase = "检查山大云盘";
        try
        {
            var match = Published(channel).SelectFolder(channel, version, official, game, t);
            if (match != null) return match;
        }
        catch (OperationCanceledException) { throw; }
        catch (WebException ex) { ex.Response?.Dispose(); }
        catch (Exception) { t.Check(); }
        // Preserve independently shared mirrors for installations predating GamePublish.
        return LegacyLookup(channel, version, t, official, game);
    }

    internal static string ReadUpdate()
    {
        var file = Published("info");
        file.ValidateShare();
        var session = file.OpenShare();
        var entry = session.files.SingleOrDefault(f => f.name == "UpdateInfo.json");
        Check(entry != null && entry.size > 0 && entry.size <= UpdateInfo.Limit &&
              !string.IsNullOrEmpty(entry.docid) && !string.IsNullOrEmpty(entry.rev),
              "未找到有效的 UpdateInfo.json。");

        file.initial = session;
        file.docid = entry.docid;
        file.revision = entry.rev;
        file.bytes = entry.size;
        file.name = entry.name;
        // Resolve validates the share, permission, origin and bucket path. Disallow redirects.
        var request = Catalog.Request(file.Resolve(), 10000);
        request.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
        using var response = (HttpWebResponse)request.GetResponse();
        Check(response.StatusCode == HttpStatusCode.OK &&
              (response.ContentLength < 0 || response.ContentLength == file.bytes), "云盘信息长度异常。");
        using var stream = response.GetResponseStream();
        var data = new byte[(int)file.bytes];
        for (int n = 0; n < data.Length;)
        {
            int count = stream.Read(data, n, data.Length - n);
            Check(count > 0, "云盘信息不完整。");
            n += count;
        }
        Check(stream.ReadByte() == -1, "云盘信息过长。");
        return Fmt.Utf8.GetString(data);
    }
}
