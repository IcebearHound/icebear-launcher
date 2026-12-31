"""Build the single signed GamePublish/UpdateInfo/UpdateInfo.json from published releases."""
import base64
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor

ROOT = Path(__file__).resolve().parents[1]
LAUNCHER = "IcebearHound/icebear-launcher"
FLOOR = "IcebearHound/FloorProtocol"
OUTPUT = ROOT / "out" / "UpdateInfo.json"
LIMIT = 32 * 1024 * 1024


def require(ok, message):
    if not ok:
        raise ValueError(message)


def github(path, raw=False):
    media = "application/octet-stream" if raw else "application/vnd.github+json"
    data = subprocess.check_output(["gh", "api", path, "-H", "Accept: " + media], timeout=90)
    return data if raw else json.loads(data)


def latest(rows, channel):
    def eligible(r):
        return (r["published_at"] and not r["draft"] and (channel == "floor" or not r["prerelease"])
                and re.fullmatch(channel + r"-[0-9]{1,8}(?:\.[0-9]{1,8}){1,3}", r["tag_name"]))

    return max(filter(eligible, rows), key=lambda r: tuple(map(int, r["tag_name"].split("-")[1].split("."))))


def fetch(channel, release):
    repo = FLOOR if channel == "floor" else LAUNCHER
    tag = release["tag_name"]
    version = tag.split("-")[1]
    directory = f"https://github.com/{repo}/releases/download/{tag}/"
    assets = {a["name"]: a for a in release["assets"]}
    require(len(assets) == len(release["assets"]), "Duplicate asset in " + tag)

    def checked(name, limit):
        a = assets[name]
        require(a["state"] == "uploaded" and 0 < a["size"] <= limit
                and a["browser_download_url"] == directory + name
                and re.fullmatch(r"sha256:[0-9a-f]{64}", a.get("digest") or ""),
                "Incomplete release asset: " + name)
        return {key: a[key] for key in ("name", "size", "state", "digest", "browser_download_url")}

    def download(name):
        a = checked(name, LIMIT)
        asset_id = int(assets[name]["id"])
        data = github(f"repos/{repo}/releases/assets/{asset_id}", raw=True)
        require(len(data) == a["size"] and "sha256:" + hashlib.sha256(data).hexdigest() == a["digest"],
                "Release metadata verification failed: " + name)
        return data

    index = dict(tag_name=tag, draft=False, prerelease=release["prerelease"])
    if channel == "launcher":
        require(version.count(".") == 2, "Unexpected launcher version")
        setup = checked(f"IcebearSetup-{version}-x64.exe", 268435456)
        index["assets"] = [setup]
        require(json.loads(download("icebear-update.json")) == index, "Installer differs from public update feed")
        return index

    name = channel + ".json"
    raw = download(name)
    manifest = json.loads(raw)
    parts = manifest["parts"]
    require(manifest["schema"] == 1 and manifest["game"] == channel and manifest["version"] == version
            and manifest["files"] and 1 <= len(parts) <= 2048 and len(assets) == 1 + len(parts),
            "Invalid manifest for " + tag)
    index.update(schema=1, repository=repo, assets=[checked(name, LIMIT)])
    for i, part in enumerate(parts):
        a = checked(f"part-{i:04d}.ibp", 268435456)
        require(part["name"] == a["name"] and part["size"] == a["size"]
                and a["digest"] == "sha256:" + part["hash"], "Part mismatch: " + a["name"])
        index["assets"].append(a)
    return dict(index=index, manifest=base64.b64encode(raw).decode("ascii"))


def compact(obj):
    return json.dumps(obj, ensure_ascii=False, separators=(",", ":"))


def export():
    # Match the launcher's numeric channel selection, not GitHub's chronological order.
    with ThreadPoolExecutor(max_workers=3) as pool:
        shared, floor = pool.map(github, [f"repos/{repo}/releases?per_page=50" for repo in (LAUNCHER, FLOOR)])
        releases = {c: latest(floor if c == "floor" else shared, c) for c in ("launcher", "floor", "ferry")}
        channels = dict(zip(releases, pool.map(fetch, releases, releases.values())))
    payload = compact(dict(schema=1, **channels))
    OUTPUT.parent.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUTPUT.parent) as temp:
        path = Path(temp) / "payload"
        path.write_bytes(payload.encode("utf-8"))
        signature = subprocess.check_output([
            "powershell.exe", "-NoProfile", "-NonInteractive", "-File", str(ROOT / "tools/Sign-Update.ps1"),
            "-InputFile", str(path)
        ], timeout=30).decode("ascii").strip()
        require(len(base64.b64decode(signature, validate=True)) == 384, "Invalid publisher signature")
        data = compact(dict(payload=payload, signature=signature)).encode("utf-8")
        require(len(data) <= LIMIT, "UpdateInfo.json exceeds the client limit")
        path.write_bytes(data)
        path.replace(OUTPUT)
    print(" / ".join(r["tag_name"] for r in releases.values()))
    print(f"{OUTPUT} ({len(data):,} bytes)")


if __name__ == "__main__":
    try:
        export()
    except (KeyError, ValueError, TypeError, OSError, subprocess.SubprocessError) as exc:
        sys.exit(f"UpdateInfo not replaced: {exc}")
