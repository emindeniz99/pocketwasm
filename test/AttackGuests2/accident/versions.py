#!/usr/bin/env python3
"""versions.py FOLDER: the next versions of a game's classes, one folder each, from one text with one change. App.cs is the program for all."""
import pathlib, sys
BASE = '''using PocketWasm;

public enum Rank { Low, High }

[Guest]
public partial struct Offer
{
    public string Name;
    public int Price;
}

[Guest]
public partial class Hero
{
    public int Hp { get; set; } = 7;

    public int Heal(int by) => Hp += by;

    public int Hurt(int by) => Hp -= by;
}

[Guest("game")]
public partial class Game
{
    [GuestHidden]
    public Hero Ada = new Hero();

    [GuestHidden]
    public string Did = "";

    public Hero Find() => Ada;

    public void Sell(int price) => Did += "sell " + price + ";";

    public void Buy(int price) => Did += "buy " + price + ";";

    public int Cost(Offer offer) => offer.Price;

    public Offer Best() => new Offer { Name = "sword", Price = 30 };

    public Rank Level(Rank rank) => rank;
}
'''
SELL = '    public void Sell(int price) => Did += "sell " + price + ";";\n\n'
BUY = '    public void Buy(int price) => Did += "buy " + price + ";";\n\n'
# Name, and what changes: old and new text.
CHANGES = {
    "same": [],
    "gone": [(SELL, "")],
    "renamed": [("void Sell(", "void Trade(")],
    "order": [(SELL + BUY, BUY + SELL)],
    "added": [(SELL, '    public int Tax() => 1;\n\n' + SELL)],
    "type": [("void Sell(int price)", "void Sell(string price)")],
    "more-arguments": [("void Sell(int price)", "void Sell(int price, int count)")],
    "swapped-arguments": [("int Heal(int by)", "int Heal(string why, int by)")],
    "result": [("public Offer Best() => new Offer { Name = \"sword\", Price = 30 };", "public int Best() => 30;")],
    "hero-order": [('    public int Heal(int by) => Hp += by;\n\n    public int Hurt(int by) => Hp -= by;\n', '    public int Hurt(int by) => Hp -= by;\n\n    public int Heal(int by) => Hp += by;\n')],
    "hidden": [("    public void Sell", "    [GuestHidden]\n    public void Sell")],
    "field-order": [("    public string Name;\n    public int Price;\n", "    public int Price;\n    public string Name;\n")],
    "field-renamed": [("public int Price;", "public int Gold;"), ("offer.Price", "offer.Gold"), ("Price = 30", "Gold = 30")],
    "field-added": [("    public int Price;\n", "    public int Price;\n    public int Count;\n")],
    "enum-order": [("{ Low, High }", "{ High, Low }")],
    "enum-renamed": [("{ Low, High }", "{ Low, Top }")],
    "later": [("public Hero Find() => Ada;", "public System.Threading.Tasks.Task<Hero> Find() => System.Threading.Tasks.Task.FromResult(Ada);")],
}
out = pathlib.Path(sys.argv[1])
here = pathlib.Path(__file__).resolve().parent
for name, changes in CHANGES.items():
    text = BASE
    for old, new in changes:
        assert text.count(old) == 1, (name, old)
        text = text.replace(old, new)
    folder = out / name
    folder.mkdir(parents=True)
    (folder / "Game.cs").write_text(text)
    (folder / "App.cs").write_text((here / "versions" / "App.cs").read_text())
    core = here.parents[2]
    (folder / "app.csproj").write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization><NoWarn>$(NoWarn);GUEST002</NoWarn></PropertyGroup>
<ItemGroup><Reference Include="{sys.argv[2]}/PocketWasm.dll"/><Analyzer Include="{sys.argv[3]}"/></ItemGroup></Project>''')
print("\n".join(CHANGES))
