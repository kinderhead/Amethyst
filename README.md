<img src="./logo.svg" width="256">

![GitHub Actions Workflow Status](https://img.shields.io/github/actions/workflow/status/kinderhead/Amethyst/amethyst.yml) ![Latest Version](https://img.shields.io/github/v/release/kinderhead/Amethyst)

# Amethyst

*Yet another programming language targetting Minecraft datapacks? We have enough already.*

-- Someone (probably)

<hr>

There's been many different attempts at making a high-level programming language for Minecraft data packs over the years, but one flaw I've seen in all of them is that they let the limitations of commands dictate what's possible. All of that changed when Minecraft added macro functions, greatly increasing the flexibility of data packs. The goal of Amethyst is to leverage macro functions and other features to allow users to make data packs as easily as they would write any other program.

Supports data pack versions 88.0 (1.21.9) through 129.0 (26.4.1), theoretically works on Minecraft 1.20.5+ with some tweaks to the `pack.mcmeta` file. No, it will not be ported to 
earlier versions without macro functions.

## Usage

The latest releases are found [here](https://github.com/kinderhead/Amethyst/releases). Documentation is on the [website](https://www.amethyst.dev/docs/category/language-features/).

Nightly builds can be accessed through Github Actions or here:

| OS | Nightly Builds |
| -- | ------ |
| Windows | [x86-64](https://nightly.link/kinderhead/Amethyst/workflows/amethyst/master/amethyst-windows.zip) ([installer](https://nightly.link/kinderhead/Amethyst/workflows/amethyst/master/amethyst-windows-installer.zip)) <br/> [Arm](https://nightly.link/kinderhead/Amethyst/workflows/amethyst/master/amethyst-windows-arm.zip) ([installer](https://nightly.link/kinderhead/Amethyst/workflows/amethyst/master/amethyst-windows-arm-installer.zip))|
| Linux | [x86-64](https://nightly.link/kinderhead/Amethyst/workflows/amethyst/master/amethyst-linux.zip) ([.deb, .pkg.tar.zst](https://nightly.link/kinderhead/Amethyst/workflows/amethyst/master/amethyst-linux-pkgs.zip)) |

[//]: # (| Mac | [Apple Silicon]&#40;https://nightly.link/kinderhead/Amethyst/workflows/amethyst/master/amethyst-mac.zip&#41; |)

The MacOS version is temporarily unsupported due to the lack of availability for Mac runners on Github Actions.

Packages for the `apt` and `pacman` package managers are built and tested for each commit.

The latest VS Code extension build can be found [here](https://nightly.link/kinderhead/Amethyst/workflows/language_server/master/language-server-vscode-extension.zip) or through the official VS Code [Marketplace](https://marketplace.visualstudio.com/items?itemName=kinderhead.amethyst-language).

Examples:
```sh
amethyst compile examples/test.ame -o datapack.zip
amethyst compile tests/*.ame -o tests.zip
```

Simple program:

```cs
namespace example;

#load
void main() {
    print("Hello World");

    int x = 7;
    print("Value: ", x * 9);

    @/say $(x == 7)

    int[] array = [x];
    array.add(-9);
    print(array);

    if (@s[type="player"]) {
        print("Called by a player");
    }
}
```

Join the [Discord server](https://discord.gg/TTmZSHgSSq) for more.

## Planned Features

See the [1.0 release project](https://github.com/users/kinderhead/projects/3) for more details.

## Running the Unit Tests

The unit tests require the prior compilation of `lib.zip` for library testing purposes. This can be achieved by running the `Test Suite Lib` launch profile (`amethyst compile
tests/linking/lib.ame -o lib.zip`) before the main unit tests.

## Support the Project

Like what you see? Support me on [Ko-fi](https://ko-fi.com/kinderhead).
