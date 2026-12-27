# Write a component

A shop as a plugin, in Rust, C, JavaScript and C#, from an empty folder to a call in the game.

**Do you need a component?** Not for a plugin in Rust, C, C++ or Go that only your game runs: [a class with `[Guest]`](guests.md) gives a plain module almost the same types, with fewer tools. Write a component when

- the plugin is in **C#, or in JavaScript or Python as a file of its own**: their compilers make nothing else;
- **other programs** run it too, or other people write it for more than your game;
- C# has to call functions that it **does not know** when the game is built;
- one plugin has **parts in several languages**.

## The tools

`WASM` is your clone of this repository, as `export WASM=~/csharp-wasm-core`. Publishing needs Node 18, and the game in this page the SDK of .NET 10. For the plugin you need the line of its language:

| | Install | Linux | Windows | Mac |
|---|---|---|---|---|
| Rust | `rustup target add wasm32-unknown-unknown`, and [wasm-tools](https://github.com/bytecodealliance/wasm-tools/releases) | ran | should run | should run |
| C | [wasi-sdk](https://github.com/WebAssembly/wasi-sdk/releases) and [wit-bindgen](https://github.com/bytecodealliance/wit-bindgen/releases) | ran | should run | should run |
| JavaScript | Node 22 | ran | should run | should run |
| C# | the SDK of .NET 10 | ran on x64 | x64, should run | no: [its compiler](https://github.com/bytecodealliance/componentize-dotnet) has no package for a Mac. Take a container with Linux |

"Should run" means that the tool offers files for that system and nobody here has tried it. The commands are for a shell such as bash; on Windows take Git Bash or WSL.

## The interface

It says what the game gives and what the plugin gives, and is the same for every language:

```wit wit/shop.wit
package game:shop@1.0.0;

interface host {
    log: func(text: string);
    price: func(item: string) -> option<u32>;
}

interface shop {
    record offer { name: string, price: u32, tags: list<string> }
    variant answer { sold(u32), refused(string) }
    offers: func(level: u32) -> list<offer>;
    buy: func(name: string, gold: u32) -> answer;
}

world plugin {
    import host;
    export shop;
}
```

## Rust

The crate [wit-bindgen](https://github.com/bytecodealliance/wit-bindgen) makes Rust types of the interface. Without the `crate-type` no `.wasm` comes out.

```sh run
cargo new --lib shop
cargo add --manifest-path shop/Cargo.toml wit-bindgen@0.58.0
printf '\n[lib]\ncrate-type = ["cdylib"]\n' >> shop/Cargo.toml
printf '\n[profile.release]\nopt-level = "s"\nlto = true\nstrip = true\npanic = "abort"\n' >> shop/Cargo.toml
```

```rust shop/src/lib.rs
wit_bindgen::generate!({ path: "../wit", world: "plugin" });
use exports::game::shop::shop::{Answer, Guest, Offer};
use game::shop::host;

struct Plugin;
export!(Plugin);

impl Guest for Plugin {
    fn offers(level: u32) -> Vec<Offer> {
        vec![Offer { name: "sword".to_string(), price: 20 + level, tags: vec!["sharp".to_string()] }]
    }
    fn buy(name: String, gold: u32) -> Answer {
        match host::price(&name) {
            None => Answer::Refused(format!("no {name} here")),
            Some(price) if price > gold => Answer::Refused("too little gold".to_string()),
            Some(price) => Answer::Sold(gold - price),
        }
    }
}
```

```sh run
cargo build --release --target wasm32-unknown-unknown --manifest-path shop/Cargo.toml
wasm-tools component new shop/target/wasm32-unknown-unknown/release/shop.wasm -o shop.component.wasm
```

With this target the plugin needs only what your game gives it. `--target wasm32-wasip2` makes a component in one step, but Rust's library then asks for WASI, which `publish.mjs` puts in.

## C

`WASI_SDK` is the folder of wasi-sdk. The last command makes a component in one step.

```c c/shop.c
#include "plugin.h"
#include <stdlib.h>

void exports_game_shop_shop_offers(uint32_t level, exports_game_shop_shop_list_offer_t *ret) {
    ret->len = 1;
    ret->ptr = calloc(1, sizeof *ret->ptr);
    ret->ptr->price = 20 + level;
    plugin_string_dup(&ret->ptr->name, "sword");
    ret->ptr->tags.len = 1;
    ret->ptr->tags.ptr = malloc(sizeof(plugin_string_t));
    plugin_string_dup(ret->ptr->tags.ptr, "sharp");
}

void exports_game_shop_shop_buy(plugin_string_t *name, uint32_t gold, exports_game_shop_shop_answer_t *ret) {
    uint32_t price;
    if (game_shop_host_price(name, &price) && price <= gold) {
        ret->tag = EXPORTS_GAME_SHOP_SHOP_ANSWER_SOLD;
        ret->val.sold = gold - price;
    } else {
        ret->tag = EXPORTS_GAME_SHOP_SHOP_ANSWER_REFUSED;
        plugin_string_dup(&ret->val.refused, "not here, or too little gold");
    }
    plugin_string_free(name);
}
```

```sh run big
wit-bindgen c wit --out-dir c
$WASI_SDK/bin/clang --target=wasm32-wasip2 -mexec-model=reactor -Os -I c c/shop.c c/plugin.c c/plugin_component_type.o -o c.component.wasm
```

## JavaScript

```js js/shop.js
import { price } from "game:shop/host@1.0.0";

export const shop = {
  offers(level) {
    return [{ name: "sword", price: 20 + level, tags: ["sharp"] }];
  },
  buy(name, gold) {
    const its = price(name);
    if (its === undefined) return { tag: "refused", val: `no ${name} here` };
    return its > gold ? { tag: "refused", val: "too little gold" } : { tag: "sold", val: gold - its };
  },
};
```

```sh run big
npm install --prefix js @bytecodealliance/jco@1.44.0 @bytecodealliance/componentize-js@0.25.1
js/node_modules/.bin/jco componentize js/shop.js --wit wit -n plugin --disable all -o js.component.wasm
```

The package that is called only `jco` is another one. A whole JavaScript engine is in the file, 3.8 MB zipped. [Scripts](scripts.md) share one engine of 308 KB, so take those for your own game.

## C#

The compiler is a preview and comes from a feed of Microsoft's for experiments. In `shop.csproj` the last package is for Linux on x64: on Windows write `win-x64` in its name.

```xml cs/nuget.config
<configuration>
  <packageSources>
    <clear />
    <add key="nuget" value="https://api.nuget.org/v3/index.json" />
    <add key="experimental" value="https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet-experimental/nuget/v3/index.json" />
  </packageSources>
</configuration>
```

```xml cs/shop.csproj
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Library</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <RuntimeIdentifier>wasi-wasm</RuntimeIdentifier>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <PublishTrimmed>true</PublishTrimmed>
    <SelfContained>true</SelfContained>
    <InvariantGlobalization>true</InvariantGlobalization>
    <OptimizationPreference>Size</OptimizationPreference>
    <MSBuildEnableWorkloadResolver>false</MSBuildEnableWorkloadResolver>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="BytecodeAlliance.Componentize.DotNet.Wasm.SDK" Version="0.8.0-preview00011" />
    <PackageReference Include="runtime.linux-x64.Microsoft.DotNet.ILCompiler.LLVM" Version="10.0.0-rc.1.26306.1" />
    <Wit Include="../wit/shop.wit" World="plugin" />
  </ItemGroup>
</Project>
```

```csharp cs/Shop.cs
using PluginWorld.wit.Imports.game.shop.v1_0_0;

namespace PluginWorld.wit.Exports.game.shop.v1_0_0;

public class ShopExportsImpl : IShopExports
{
    public static List<IShopExports.Offer> Offers(uint level) =>
        [new IShopExports.Offer("sword", 20 + level, ["sharp"])];

    public static IShopExports.Answer Buy(string name, uint gold) =>
        IHostImports.Price(name) switch
        {
            null => IShopExports.Answer.Refused($"no {name} here"),
            uint price when price > gold => IShopExports.Answer.Refused("too little gold"),
            uint price => IShopExports.Answer.Sold(gold - price),
        };
}
```

```sh run big
dotnet build cs -c Release
cp cs/bin/Release/net10.0/wasi-wasm/publish/shop.wasm cs.component.wasm
```

The names of the namespaces come from the interface, and the class has to be called `ShopExportsImpl`.

## Publish it

```sh run
node $WASM/plugins/components/publish.mjs shop 1 shop.component.wasm shop-1.wasm
```

The game gets an ordinary module. [Publish a component](publish-component.md) has the rest: a key, the signature, and what a phone keeps.

## Call it in the game

A whole game for .NET. In Unity the two files go below `Assets` in the same way.

```sh run
dotnet new console -o shop-game
dotnet add shop-game reference $WASM/src/WasmCore/WasmCore.csproj
cp $WASM/plugins/components/host/ConvertedComponent.cs $WASM/plugins/components/host/ComponentTasks.cs shop-game
cp $WASM/plugins/files/files.wasm .
```

```csharp shop-game/Program.cs
using WasmCore;
using WasmCore.Converted;

var prices = new Dictionary<string, uint> { ["sword"] = 23 };
var game = new ComponentImports()
    .Add("game:shop/host@1.0.0", "log", c => { Console.WriteLine((string)c[0]); return null; })
    .Add("game:shop/host@1.0.0", "price", c => prices.TryGetValue((string)c[0], out uint price) ? (object)price : null);
// Time, random numbers, output and files for components come from the C# of Services and this module.
var services = new Services { Files = new Module(File.ReadAllBytes("files.wasm")) };
var shop = new ComponentInstance(new ComponentModule(File.ReadAllBytes(args[0])), game, services);

foreach (object[] offer in (object[])shop.Call("game:shop/shop@1.0.0#offers", 3u))
    Console.WriteLine($"{offer[0]} costs {offer[1]}");
var answer = (Case)shop.Call("game:shop/shop@1.0.0#buy", "sword", 30u);
Console.WriteLine($"{answer.Name} {answer.Value}");
```

```sh run
dotnet run --project shop-game shop-1.wasm
```

```text
sword costs 23
sold 7
```

The other three say the same:

```sh run big
for one in c js cs; do
  node $WASM/plugins/components/publish.mjs shop 1 $one.component.wasm $one.wasm
  dotnet run --project shop-game $one.wasm
done
```

[Components](components.md#call-it-from-c) says which type of C# each type of the interface is.

## What it weighs

KB, zipped, of this shop:

| | The component | Published | Published with `-known` | A plain module of the same source |
|---|---:|---:|---:|---:|
| Rust | 8 | 19 | 7 | 7 |
| C | 22 | 17 | 5 | 5 |
| C# | 722 | 298 | 289 | there is none |
| JavaScript | 3,791 | 3,800 | 3,788 | there is none |

| In the app, once | KB, zipped |
|---|---:|
| `ConvertedComponent.cs`, for any function | 20 |
| `-known` with [a class with `[Guest]`](guests.md), and the same class for a plain module | 16, and about 1 for each class |

**So for Rust and C a component is one step more and no gain** for a game that has its own plugins. Published with `-known` it becomes the module that you get without it. For C# it is the only way, and 298 KB for the first plugin is its price: each further one brings .NET's library again.

Sizes were measured on 2026-12-27 with the versions in this page. How long such plugins take to start: [what the tools make today](ready-components.md#what-the-tools-make-today).

## The same plugin without a component

For Rust, leave out `wasm-tools component new`. For C, compile for `wasm32-wasip1` instead of `wasm32-wasip2`. The file is a plain module with the same functions, and a class with [`[GuestExports("game:shop/shop@1.0.0")]`](compiled-plugins.md#call-what-a-plugin-offers) calls them. It has no `variant`: let `buy` give a `result<u32, string>` in the place of `answer`. Better still, let the game write the interface: mark a class with `[Guest]`, and the `.wit` file comes out of your C#.
