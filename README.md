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
