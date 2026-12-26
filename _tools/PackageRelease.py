"""Assemble a local release candidate. Run with Python 3 and UnityPy 1.25.4."""
import argparse
from hashlib import sha256
from pathlib import Path
import struct
import tempfile
from xml.etree import ElementTree
from zipfile import ZIP_DEFLATED, ZIP_STORED, ZipFile, ZipInfo

import UnityPy

ROOT = Path(__file__).resolve().parents[1]
BUILD = ROOT / "_build"
PLUGINS = ROOT / "Assets" / "Plugins"
THIRD = ROOT / "ThirdParty"
ALGLIB = "alglib408gpl_net2.dll"
SOURCE = THIRD / "ALGLIB" / "alglib-4.08.0.csharp.gpl.zip"
SOURCE_SHA = "4a010107f50044ba0ce58a6342bd381b358c4a8946122244da7bdd4b65d473f1"
HEADER = b"SimpleRockets2ModHeaderV001"


def require(ok, message):
    if not ok:
        raise ValueError(message)


def verify_mod(raw):
    require(raw.startswith(HEADER), "Unsupported SR2 mod format")
    (offset,) = struct.unpack_from("<Q", raw, len(HEADER))
    texts = {}
    for obj in UnityPy.load(raw[offset:]).objects:
        if obj.type.name != "TextAsset":
            continue
        asset = obj.read()
        name = asset.m_Name
        if not (name.endswith(".dll") or name == "ModManifest.xml"):
            continue
        require(name not in texts, f"Duplicate payload {name}")
        # SR2 adds a 132-byte prefix to each packaged text asset.
        texts[name] = asset.m_Script.encode("utf-8", "surrogateescape")[132:]

    manifest = ElementTree.fromstring(texts.pop("ModManifest.xml"))
    mod = manifest.find("Mod")
    require(mod.get("name") == "VZCode", "Wrong mod")
    for value in (mod.get("description", ""), mod.findtext("Steam/description", "")):
        require("没有沙箱" in value and "可信来源" in value and "本地文件" in value
                and "no sandbox" in value and "local files" in value,
                "Missing packaged C# warning")
    names = [Path(x.get("path")).stem for x in mod.findall("Assemblies/Assembly")]
    require(sorted(names) == sorted(texts), "Manifest and assembly payloads differ")
    code = texts.pop("VZCode.dll")
    require(code.startswith(b"MZ") and all(token in code for token in
            (b"DraftOwner", b"RegisterReadAlias", b"TryCheckSources", b"ShowEditorSettings", b"BuildTutorialPage",
             b"ChangeLanguage", b"ShowRuntimeErrors", b"RuntimeErrorPanel", b"TryLocate")),
            "Outdated VZCode.dll")
    require(not any(x in code for x in (b"ReleaseChecks", b"RuntimeChecks", b"RunScrollChecks", b"TestGame", b"SidebarTests")),
            "Test code included")
    for plugin in ("0Harmony.dll", "Mono.CSharp.dll", "VZCodeApi.dll",
                   f"ALGLIB/{ALGLIB}", "MathNet.Numerics/MathNet.Numerics.dll"):
        path = PLUGINS / plugin
        require(texts.pop(path.name) == path.read_bytes(), f"Wrong assembly {path.name}")
    require(not texts, f"Review additional dependencies {list(texts)}")
    print("Verified packaged warnings and assemblies for game", mod.get("buildGameVersion"))


def player_document(path):
    # The ZIP flattens Release/ and puts library notices under ThirdParty/.
    data = path.read_bytes()
    return (data.replace(b"](../LICENSE)", b"](LICENSE)")
            .replace(b"](../ThirdParty/", b"](ThirdParty/")
            .replace(b"](../Assets/Plugins/", b"]("))


def release_files(mod_path):
    mod = mod_path.read_bytes()
    verify_mod(mod)
    post = player_document(ROOT / "Release" / "发布帖.md")
    require("没有沙箱" in post.decode(), "Missing C# warning in release post")
    english = player_document(ROOT / "Release" / "README.en.md")
    require(b"no sandbox" in english, "Missing English C# warning")
    license_text = (ROOT / "LICENSE").read_bytes()
    require(b"Version 3, 29 June 2007" in license_text and b"END OF TERMS AND CONDITIONS" in license_text,
            "Missing GPLv3 license text")
    for guide in (post, english):
        require(b"GPL-3.0-or-later" in guide and b"](LICENSE)" in guide,
                "Missing VZCode license notice or link in player guide")
    files = {"VZCode.sr2-mod": mod, "LICENSE": license_text,
             "发布帖.md": post, "README.en.md": english,
             "找回草稿.html": (ROOT / "Release" / "找回草稿.html").read_bytes()}
    files["ThirdParty/README.md"] = player_document(THIRD / "README.md")
    for relative in ("Harmony/LICENSE.txt", "Mono.CSharp/COPYING",
                     "Mono.CSharp/LICENSE.txt", "Mono.CSharp/AUTHORS"):
        files["ThirdParty/" + relative] = (THIRD / relative).read_bytes()
    for library in ("ALGLIB", "MathNet.Numerics"):
        for filename in ("LICENSE.txt", "README.txt"):
            files[f"ThirdParty/{library}/{filename}"] = (PLUGINS / library / filename).read_bytes()

    source = SOURCE.read_bytes()
    require(sha256(source).hexdigest() == SOURCE_SHA, "Unexpected ALGLIB source archive")
    files["ThirdParty/ALGLIB/" + SOURCE.name] = source
    with ZipFile(SOURCE) as upstream:
        lib = "alglib-csharp/lib-csharp-core/"
        require(upstream.testzip() is None, "Corrupt ALGLIB archive")
        require(any(name.startswith(lib + "src/") and name.endswith(".cs") for name in upstream.namelist()),
                "Missing ALGLIB C# sources")
        require(upstream.read(lib + ALGLIB) == (PLUGINS / "ALGLIB" / ALGLIB).read_bytes(),
                "ALGLIB binary does not match upstream")
        for filename in ("gpl2.txt", "gpl3.txt"):
            files["ThirdParty/ALGLIB/" + filename] = upstream.read("alglib-csharp/" + filename)
    require(all(files.values()), "Empty release file")
    files["SHA256SUMS.txt"] = "".join(
        f"{sha256(data).hexdigest()}  {name}\n" for name, data in sorted(files.items())
    ).encode("utf-8")
    return files


def package(mod_path, output):
    files = release_files(mod_path)
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output.parent) as stage:
        path = Path(stage) / "candidate.zip"
        with ZipFile(path, "w") as bundle:
            for name, data in sorted(files.items()):
                info = ZipInfo(name)
                info.create_system = 0
                info.external_attr = 0x20
                compression = ZIP_STORED if name.endswith(".zip") else ZIP_DEFLATED
                bundle.writestr(info, data, compress_type=compression)
        with ZipFile(path) as bundle:
            require(sorted(bundle.namelist()) == sorted(files), "File list mismatch")
            for name, data in files.items():
                require(bundle.read(name) == data, f"Verification failed for {name}")
        path.replace(output)
    print(f"Verified {len(files)} entries, SHA256 {sha256(output.read_bytes()).hexdigest()}")
    print(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mod", type=Path, default=BUILD / "VZCode.sr2-mod")
    args = parser.parse_args()
    package(args.mod, BUILD / "VZCode-release.zip")
