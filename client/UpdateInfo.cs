using System;
using System.IO;
using System.Security.Cryptography;

namespace Ice;

internal sealed class UpdateInfo
{
    internal const int Limit = 32 * 1024 * 1024;

    private sealed class Envelope
    {
        public string payload { get; set; }
        public string signature { get; set; }
    }

    public sealed class GameData
    {
        public object index { get; set; }
        public string manifest { get; set; }
    }

    public int schema { get; set; }
    public Catalog.Release launcher { get; set; }
    public GameData floor { get; set; }
    public GameData ferry { get; set; }

    internal static UpdateInfo Verify(string json)
    {
        if (string.IsNullOrEmpty(json) || json.Length > Limit)
            throw new InvalidDataException("云盘版本信息大小异常。");
        var envelope = Fmt.Parse<Envelope>(json);
        using var rsa = new RSACryptoServiceProvider();
        rsa.FromXmlString(Fmt.Utf8.GetString(Disk.Resource("publisher.xml")));
        if (envelope?.payload == null || envelope.signature?.Length != 512 ||
            !rsa.VerifyData(Fmt.Utf8.GetBytes(envelope.payload), "SHA256",
                            Convert.FromBase64String(envelope.signature)))
            throw new InvalidDataException("云盘版本签名不匹配。");
        var info = Fmt.Parse<UpdateInfo>(envelope.payload);
        if (info?.schema != 1) throw new InvalidDataException("云盘版本格式不兼容。");
        return info;
    }

    internal Manifest Game(string id)
    {
        var data = id == "floor" ? floor : id == "ferry" ? ferry : null;
        if (data?.index == null || data.manifest == null)
            throw new InvalidDataException("云盘缺少游戏信息。");
        var release = Catalog.ParseGameIndex(id, Fmt.Json(data.index));
        var asset = Catalog.Find(release, id, id + ".json");
        byte[] bytes = Convert.FromBase64String(data.manifest);
        if (asset.size != bytes.Length || asset.digest != "sha256:" + Fmt.Sha(bytes))
            throw new InvalidDataException("云盘游戏清单校验失败。");
        var game = Catalog.From(id, Fmt.Utf8.GetString(bytes));
        Catalog.CheckParts(release, game);
        return game;
    }
}
