#!/usr/bin/env python3
"""marks.py FOLDER: puts stopwatches and switches into the copies of DemoGame.cs and UnityGame.cs that a test project has. It fails when a line is not there any more."""
import sys

folder = sys.argv[1]
changes = {
    "DemoGame.cs": [
        ("            Try(ReadBag);\n", '            First.At("wait for Start");\n            Try(ReadBag);\n            First.At("files and the bag");\n'),
        ("Try(() => Begin(module.Module, about.text));", 'Try(() => { Module m = module.Module; First.At("module, read"); Begin(m, about.text); });'),
        ("Try(() => Begin(wasm, JsonUtility.FromJson<About>(json)));", 'Try(() => { About a = JsonUtility.FromJson<About>(json); First.At("NAME.json"); Begin(wasm, a); });'),
        ("                script = new JzScript(\n", '                First.At("EventHost");\n                script = new JzScript(\n'),
        ("                script.Log = ", '                First.At("JzScript, made");\n                script.Prepare();\n                First.At("JzScript, all code ready");\n                script.Log = '),
        ('                script.Call("start", what.Start());\n', '                First.At("host.Begin");\n                script.Call("start", what.Start());\n                First.At("start() of the script");\n'),
        ("        void OnGUI()\n        {\n", '        void OnGUI()\n        {\n            if (First.NoWindows)\n                return;\n            long from = System.Diagnostics.Stopwatch.GetTimestamp();\n            DrawAll();\n            First.At("OnGUI, " + Event.current.type, from);\n        }\n\n        void DrawAll()\n        {\n'),
    ],
    "UnityGame.cs": [
        ('            var clip = Resources.Load<AudioClip>("events/" + name);\n', '            if (First.NoSounds)\n                return;\n            var clip = Resources.Load<AudioClip>("events/" + name);\n'),
        ('            var effect = Resources.Load<GameObject>("events/" + name);\n', '            if (First.NoSounds)\n                return;\n            var effect = Resources.Load<GameObject>("events/" + name);\n'),
        ("            if (Pictures.ContainsKey(name))\n            {\n                users[name]++;\n                answer(true);", "            if (First.NoPictures)\n            {\n                answer(false);\n                return;\n            }\n            if (Pictures.ContainsKey(name))\n            {\n                users[name]++;\n                answer(true);"),
    ],
}
for name, all in changes.items():
    text = open(f"{folder}/{name}", encoding="utf-8").read()
    for old, new in all:
        assert text.count(old) == 1, (name, old, text.count(old))
        text = text.replace(old, new)
    open(f"{folder}/{name}", "w", encoding="utf-8").write(text)
