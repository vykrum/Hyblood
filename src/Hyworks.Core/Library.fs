namespace Hyworks.Core

open Hywe.Core

/// <summary>
/// Adapter entry points for consuming <c>Hywe.Core</c> layouts.
/// </summary>
module HyweBridge =
    /// <summary>
    /// Generates a minimal single-level layout cluster set for a given sequence operator and seed.
    /// </summary>
    let generateSampleRooms (sqn: Hexel.Sqn) (count: int) (label: string) =
        let seed = Hexel.Hxl.AV(0, 0, 0) |> Hexel.hxlVld sqn
        Coxel.coxel sqn 0 [| (seed, Coxel.Refid "1.0", Coxel.Count count, Coxel.Label label) |] [||]
