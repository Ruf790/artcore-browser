"""New Chromium without a hand on it (.github/workflows/engine.yml).

  check   compares the engine of the latest published release with the newest stable CefSharp on NuGet
  apply   in the current folder: pins that CefSharp and raises the version (3.3.0 -> 3.3.1)
  main    after the release is published: the same two values go to the current folder when they are newer there

Only the version numbers are touched, never the code.
"""
import json
import os
import re
import subprocess
import sys
import urllib.request

PROPS = "src/Browser/Directory.Build.props"
NUGET = "https://api.nuget.org/v3-flatcontainer/%s/index.json"
PACKAGES = ("cefsharp.wpf", "cefsharp.winforms")
PIN = re.compile(r"(?<=\n    <CefSharpVersion>)([^<]*)(?=</CefSharpVersion>)")
# file -> pattern of the version in it
VERSION_IN = {
    "src/Core/AppInfo.cs": r'(?<=Version = ")\d+(?:\.\d+)+(?=")',
    "setup.iss": r'(?<=#define AppVersion   ")\d+(?:\.\d+)+(?=")',
    "src/Browser/ArtCoreBrowser.csproj": r"(?<=<Version>)\d+(?:\.\d+)+(?=</Version>)",
}
FILE_VERSION = r"(?<=<FileVersion>)[\d.]+(?=</FileVersion>)"


def key(v):
    return tuple(int(x) for x in v.split("."))


def newest(versions):
    """The highest stable version; previews ("158.0.70-pre01") don't count."""
    stable = [v for v in versions if re.fullmatch(r"\d+(\.\d+)+", v)]
    if not stable:
        raise SystemExit("NuGet gave no stable CefSharp version")
    return max(stable, key=key)


def newest_in_all(lists):
    """The highest version that every package already has: they appear on NuGet one after another."""
    common = set(lists[0])
    for x in lists[1:]:
        common &= set(x)
    return newest(common)


def next_version(v):
    a = v.split(".")
    a[-1] = str(int(a[-1]) + 1)
    return ".".join(a)


def pinned(text):
    m = PIN.search(text)
    if not m:
        raise SystemExit("no CefSharpVersion in " + PROPS)
    return m.group(1)


def is_newer(candidate, current):
    return not re.fullmatch(r"\d+(\.\d+)+", current) or key(candidate) > key(current)


def read(path):
    with open(path, encoding="utf-8", newline="") as f:
        return f.read()


def replace(path, pattern, value):
    text, n = re.subn(pattern, lambda m: value, read(path))
    if n != 1:
        raise SystemExit("%s: expected one place for the version, found %d" % (path, n))
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(text)


def code_version():
    return re.search(VERSION_IN["src/Core/AppInfo.cs"], read("src/Core/AppInfo.cs")).group(0)


def set_engine(v):
    replace(PROPS, PIN, v)


def set_version(v):
    for path, pattern in VERSION_IN.items():
        replace(path, pattern, v)
    replace("src/Browser/ArtCoreBrowser.csproj", FILE_VERSION, ".".join((v.split(".") + ["0"] * 4)[:4]))


def nuget():
    lists = []
    for p in PACKAGES:
        with urllib.request.urlopen(NUGET % p, timeout=60) as r:
            lists.append(json.load(r)["versions"])
    return newest_in_all(lists)


def output(**values):
    for k, v in values.items():
        print("%s=%s" % (k, v))
    if os.environ.get("GITHUB_OUTPUT"):
        with open(os.environ["GITHUB_OUTPUT"], "a") as f:
            for k, v in values.items():
                f.write("%s=%s\n" % (k, v))


def main(argv):
    cmd = argv[0] if argv else ""
    if cmd == "check":                      # check <tag of the latest release>
        tag = argv[1]
        have = pinned(subprocess.run(["git", "show", "%s:%s" % (tag, PROPS)], check=True, capture_output=True, text=True).stdout)
        latest = nuget()
        output(engine=latest, have=have, version=next_version(tag.lstrip("vV")), update=str(is_newer(latest, have)).lower())
    elif cmd == "apply":                    # apply <engine> <version>
        set_engine(argv[1])
        set_version(argv[2])
    elif cmd == "main":                     # main <engine> <version>
        if is_newer(argv[1], pinned(read(PROPS))):
            set_engine(argv[1])
        if key(argv[2]) > key(code_version()):
            set_version(argv[2])
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main(sys.argv[1:])
