"""meta.py PACKAGE NAME [ZIP]: writes a .meta file for everything in a Unity package, as Unity would, takes the links out of its pages that point into this repository, and
packs it as a zip with one folder, NAME, if ZIP is there.

The GUID of a file is made from the name of the package and the path in it, so it is the same each time and in every copy: Unity finds a script on a component by it.
Moving or renaming a file that games refer to breaks them.
"""
import hashlib
import os
import re
import sys
import zipfile

package, name, target = (sys.argv + [""])[1:4]
END = "  userData:\n  assetBundleName:\n  assetBundleVariant:\n"
SCRIPTED = "ScriptedImporter:\n  internalIDToNameTable: []\n  externalObjects: {}\n  serializedVersion: 2\n" + END + "  script: {fileID: 11500000, guid: %s, type: 3}\n"

# For no platform, with the label RoslynAnalyzer: Unity gives it to the compiler only, for WasmCore and each assembly that refers to it.
ANALYZER = """labels:
- RoslynAnalyzer
PluginImporter:
  externalObjects: {}
  serializedVersion: 2
  iconMap: {}
  executionOrder: {}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 1
  platformData:
  - first:
      : Any
    second:
      enabled: 0
      settings:
        Exclude Editor: 1
        Exclude Linux64: 1
        Exclude OSXUniversal: 1
        Exclude Win: 1
        Exclude Win64: 1
  - first:
      Any:
    second:
      enabled: 0
      settings: {}
  - first:
      Editor: Editor
    second:
      enabled: 0
      settings:
        DefaultValueInitialized: true
"""


def guid(kind, path):
    return hashlib.sha1(("%s:%s:%s" % (kind, name, path)).encode(), usedforsecurity=False).hexdigest()[:32]


def importer(path):
    end = os.path.splitext(path)[1]
    if end == ".cs":
        return "MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n" + END
    if end == ".asmdef":
        return "AssemblyDefinitionImporter:\n  externalObjects: {}\n" + END
    if end == ".dll":
        return ANALYZER + END
    if end == ".wasm":
        return SCRIPTED % guid("file", "Editor/WasmImporter.cs")
    if end == ".shader":
        return "ShaderImporter:\n  externalObjects: {}\n  defaultTextures: []\n  nonModifiableTextures: []\n  preprocessorOverride: 0\n" + END
    if end == ".jslib":
        return ("PluginImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  iconMap: {}\n  executionOrder: {}\n  defineConstraints: []\n  isPreloaded: 0\n  isOverridable: 0\n  isExplicitlyReferenced: 0\n  validateReferences: 1\n  platformData:\n"
                "  - first:\n      Any:\n    second:\n      enabled: 0\n      settings: {}\n  - first:\n      Editor: Editor\n    second:\n      enabled: 0\n      settings:\n        DefaultValueInitialized: true\n"
                "  - first:\n      WebGL: WebGL\n    second:\n      enabled: 1\n      settings: {}\n" + END)
    if end == ".txt":
        return "TextScriptImporter:\n  externalObjects: {}\n" + END
    return "DefaultImporter:\n  externalObjects: {}\n" + END


def write(path, kind, text):
    with open(os.path.join(package, path) + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write("fileFormatVersion: 2\nguid: %s\n%s" % (guid(kind, path), text))


for folder, folders, files in os.walk(package):
    here = os.path.relpath(folder, package).replace(os.sep, "/")
    path = lambda one: one if here == "." else here + "/" + one
    for one in folders:
        if not one.endswith("~"):  # Unity does not import such a folder, and warns about a .meta file of it
            write(path(one), "dir", "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n" + END)
    for one in files:
        if not one.endswith(".meta"):
            write(path(one), "file", importer(path(one)))

pages = [one for one in os.listdir(package) if one.endswith(".md")]
for page in pages:
    with open(os.path.join(package, page), encoding="utf-8") as f:
        text = f.read()
    with open(os.path.join(package, page), "w", encoding="utf-8", newline="\n") as f:
        # A link from one page of the package to another stays.
        f.write(re.sub(r"\[([^\]]*)\]\((?!https?:|#)([^)#]*)[^)]*\)", lambda m: m[0] if m[2] in pages else m[1], text))

if target:
    paths = [os.path.relpath(os.path.join(folder, one), package).replace(os.sep, "/") for folder, _, files in os.walk(package) for one in files]
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED) as z:
        for path in sorted(paths):
            entry = zipfile.ZipInfo(name + "/" + path, (2026, 1, 1, 0, 0, 0))  # the same files give the same zip
            entry.compress_type, entry.external_attr = zipfile.ZIP_DEFLATED, 0o644 << 16
            with open(os.path.join(package, path), "rb") as f:
                z.writestr(entry, f.read())
    print(target, os.path.getsize(target), "bytes")
