# UNREP for Sea Power

Refuel ships alongside, move stores by helicopter and manage inventories from
the Supplies tab in Unit Status. Choose one Workshop item for your game build.

- [UNREP for main](https://steamcommunity.com/sharedfiles/filedetails/?id=3817593145)
  requires separate Controls & Settings.
- [UNREP Beta](https://steamcommunity.com/sharedfiles/filedetails/?id=3864104394)
  for 0.9.3-261216b bundles Controls 0.4.1. Install Keel, then disable the
  regular UNREP and standalone Controls items before enabling UNREP Beta.
  Both editions share the same plugin ID.

- [Player and mod-author guide](docs/unrep/README.md)
- [Fittings and vessel coverage](docs/unrep/vessel-survey.md)
- [Example missions](docs/unrep/scenarios)
- [Change notes](docs/unrep/changelog.md)
- [Development notes](docs/unrep/handoff.md) and [source history](docs/history.md)

## Build

Use the .NET 10 SDK or a compatible newer SDK, the .NET 10 runtime for the
bindings generator and a Sea Power installation with Harmony and Anchor Chain.
Run these commands in PowerShell from a fresh checkout.

~~~powershell
git submodule update --init --recursive
dotnet build UNREP.slnx -c Release -p:DeployToGame=false
~~~

The output is src/UNREP/bin/Release/UNREP.dll. Override the SeaPowerDir and
AnchorChainDll MSBuild properties for a non-default installation. On Windows,
omitting DeployToGame=false deploys to the local game. Close Sea Power first.
Enable [Controls & Settings](https://steamcommunity.com/sharedfiles/filedetails/?id=3839698527)
0.3.2 or newer before enabling UNREP on main. Run the offline checks
without Sea Power by compiling each layout separately.

```powershell
dotnet run --project tests/Compatibility
dotnet run --project tests/DecoyRounds -p:SplitRounds=false
dotnet run --project tests/DecoyRounds -p:SplitRounds=true
```

## Beta Workshop package

Pass the output of the parent repository's dual build to the packaging
script. Generate the thumbnail with `scripts/create-mod-icons.ps1` if needed.
The script checks both game hashes against the selected beta and copies the
Workshop identity from `workshop/beta/_info.ini`. Preview the update before
uploading to the existing beta item.

~~~powershell
./scripts/package-beta.ps1 -Packages $packages -Destination $newFolder -Thumbnail $thumbnail
seapower-cli workshop-update --mod-dir $newFolder
~~~

The [VERTREP rope code](src/UNREP/Rigging/Vertrep) includes its
[original license](src/UNREP/Rigging/Vertrep/LICENSE). See the
[handoff](docs/unrep/handoff.md) for attribution and the outstanding license
clarification before distributing a new build.
