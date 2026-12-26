# Hyworks

Private workspace built on [Hywe.Core](https://www.nuget.org/packages/Hywe.Core).

## Build & Test

```powershell
dotnet test
```

To build against a sibling local `Hywe` checkout instead of the NuGet package:

```powershell
dotnet test -p:UseLocalHyweCore=true
```

## Example Usage

```fsharp
open Hywe.Core
open Hyworks.Core

let syntax = "L0(Q=VRCWEE/W=30/H=20)(1/20/Living)(1.1/10/Entry)(1.2/12/Kitchen)"
let sweep = HyweBridge.fromHyweSyntax syntax

for sqn, coxels in sweep do
    let summary =
        coxels
        |> Array.map (fun c -> sprintf "%s (%d hexels)" (Coxel.prpVlu c.Name) c.Hxls.Length)
        |> String.concat ", "
    printfn "%A: %s" sqn summary
```

Run the sample script after building:

```powershell
dotnet build
dotnet fsi examples/HyweSyntaxExample.fsx
```
