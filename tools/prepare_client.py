"""Recover a local editable project from the official Windows build without publishing its sources."""
import argparse
import hashlib
from pathlib import Path
import re
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]
BASE = "1.3.2"
VERSION = "1.3.3"
SETUP_SHA256 = "932342c537c888378c96220d7237adb7a691856b41c5d720b2e37c5cf6cbd811"


def replace(text, start, end, new):
    """Patch only a unique, known 1.3.2 anchor; keep the end marker."""
    if text.count(start) != 1:
        raise ValueError("Expected one match for " + start)
    i = text.index(start)
    j = text.index(end, i + len(start)) if end else i + len(start)
    return text[:i] + new + text[j:]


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
        ('StackPanel row = Row(p, 20.0, 652.0, 64.0);', '\n\t\t\tCenterText(p, "v1.3.2"', 'SourceLights(p);'),
        ('此清单尚未通过 GitHub 核对', None, '此清单尚未通过官方版本信息核对'),
        ('启动器更新始终优先用山大云盘，失败后改用 GitHub。', None,
         '启动器和游戏先从山大云盘查版本，失败后改用 GitHub。')
    ])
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
