This folder contains winmd files we use for testing. Some come from external sources, and some are small authored fixtures kept in source form in this repository.

Metadata | Source
--|--
ServiceFabric.winmd | [youyuanwu/fabric-metadata](https://github.com/youyuanwu/fabric-metadata/raw/a1bcca6ad6f6a772c9e5ff4bdba80ae5e5f24cfc/.windows/winmd/ServiceFabric.winmd)
CustomIInspectable.winmd | Generated using WinMDGenerator toolchain. Project in the subdirectory [CustomIInspectable](../../CustomIInspectable) with build instructions in [readme.md](../../CustomIInspectable/readme.md).

Authored checked-in `.winmd` fixtures are generated from their corresponding same-basename `.il` source files in this directory. Regeneration commands are documented in those source files.
