# UNREP for Sea Power

Refuel ships alongside, move stores by helicopter and manage inventories from
the Supplies tab in Unit Status. The [Workshop item](https://steamcommunity.com/sharedfiles/filedetails/?id=3817593145)
and plugin ID are unchanged.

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
0.3.2 or newer before enabling UNREP on main. For the 261216b beta test,
use Controls & Settings 0.4.1 or newer. Run the two offline launcher checks
without Sea Power by compiling each layout separately.

```powershell
dotnet run --project tests/DecoyRounds -p:SplitRounds=false
dotnet run --project tests/DecoyRounds -p:SplitRounds=true
```

The [VERTREP rope code](src/UNREP/Rigging/Vertrep) includes its
[original license](src/UNREP/Rigging/Vertrep/LICENSE). See the
[handoff](docs/unrep/handoff.md) for attribution and the outstanding license
clarification before distributing a new build.
