namespace Hyworks.Core

open System
open System.Collections.Generic
open System.IO
open System.Text.Json
open Hywe.Core

/// <summary>
/// Zero-coupling <c>PatchHandoff</c> v1.0 JSON exporter and Step 3 gatekeeper for <c>Hywe.Core</c> layouts.
/// </summary>
module PatchExporter =

    [<Literal>]
    let SchemaVersion = "1.0"

    type RoomSpec = {
        id: int
        label: string
        targetCells: int
    }

    type PatchCell = {
        x: int
        y: int
        roomId: int
        frozen: bool
    }

    type BorderCell = {
        x: int
        y: int
        roomId: int
    }

    type PatchRequest = {
        schemaVersion: string
        patchId: string
        orientation: string
        level: int
        rooms: RoomSpec[]
        requiredLinks: int[][]
        cells: PatchCell[]
        frozenBorder: BorderCell[]
    }

    type PatchMetrics = {
        internalBoundaryEdges: int
        tailCells: int
        linksMet: int
        linksTotal: int
        allConnected: bool
    }

    type PatchResponse = {
        schemaVersion: string
        patchId: string
        engine: string
        orientation: string
        accepted: bool
        reason: string
        metricsBefore: PatchMetrics
        metricsAfter: PatchMetrics
        cells: PatchCell[]
    }

    let jsonOptions =
        JsonSerializerOptions(PropertyNameCaseInsensitive = true, WriteIndented = true)

    let orientationOf (sqn: Hexel.Sqn) : string =
        match sqn with
        | Hexel.Vertical -> "VR"
        | Hexel.Horizontal -> "HR"

    let private neighborOffsets (orientation: string) : (int * int)[] =
        if not (String.IsNullOrWhiteSpace(orientation)) && orientation.Trim().ToUpperInvariant().StartsWith("H") then
            [| (0, 2); (-2, 1); (-2, -1); (0, -2); (2, -1); (2, 1) |]
        else
            [| (2, 0); (1, 2); (-1, 2); (-2, 0); (-1, -2); (1, -2) |]

    let private buildOwnerMap (rooms: Coxel.Cxl[]) =
        let owner = Dictionary<int * int, int>()
        for rid = 0 to rooms.Length - 1 do
            let c = rooms.[rid]
            for h in c.Hxls do
                let x, y, _ = Hexel.hxlCrd h
                owner.[(x, y)] <- rid
        owner

    /// <summary>
    /// Exports a <c>PatchRequest</c> v1.0 for the specified active window coordinates in a <c>Hywe.Core</c> layout.
    /// </summary>
    let exportPatch
        (patchId: string)
        (level: int)
        (sqn: Hexel.Sqn)
        (rooms: Coxel.Cxl[])
        (windowCoords: Set<int * int>)
        : PatchRequest =
        let orientation = orientationOf sqn
        let offsets = neighborOffsets orientation
        let owner = buildOwnerMap rooms

        let activeCells =
            owner
            |> Seq.filter (fun kv -> windowCoords.Contains(kv.Key))
            |> Seq.sortBy (fun kv -> snd kv.Key, fst kv.Key)
            |> Seq.map (fun kv ->
                let x, y = kv.Key
                { x = x; y = y; roomId = kv.Value; frozen = false })
            |> Seq.toArray

        let activeRoomIds =
            activeCells
            |> Array.map (fun c -> c.roomId)
            |> Array.distinct
            |> Array.sort

        let activeRoomSet = HashSet<int>(activeRoomIds)
        let activeCoordSet = HashSet<int * int>(activeCells |> Array.map (fun c -> c.x, c.y))

        let borderSet = HashSet<int * int>()
        for c in activeCells do
            for dx, dy in offsets do
                let nb = (c.x + dx, c.y + dy)
                if not (activeCoordSet.Contains(nb)) && owner.ContainsKey(nb) then
                    borderSet.Add(nb) |> ignore

        let frozenBorder =
            borderSet
            |> Seq.sortBy (fun (x, y) -> y, x)
            |> Seq.map (fun (x, y) -> { x = x; y = y; roomId = owner.[(x, y)] })
            |> Seq.toArray

        let counts =
            activeCells
            |> Array.countBy (fun c -> c.roomId)
            |> dict

        let roomSpecs =
            activeRoomIds
            |> Array.map (fun rid ->
                { id = rid
                  label = Coxel.prpVlu rooms.[rid].Name
                  targetCells = counts.[rid] })

        // Collect all physically adjacent pairs among active rooms inside cells + frozenBorder
        let linkSet = HashSet<int * int>()
        let scopeOwner = Dictionary<int * int, int>()
        for c in activeCells do
            scopeOwner.[(c.x, c.y)] <- c.roomId
        for b in frozenBorder do
            scopeOwner.[(b.x, b.y)] <- b.roomId

        for kv in scopeOwner do
            let (cx, cy), rid = kv.Key, kv.Value
            if activeRoomSet.Contains(rid) then
                for dx, dy in offsets do
                    let mutable nRid = -1
                    if scopeOwner.TryGetValue((cx + dx, cy + dy), &nRid)
                       && nRid <> rid
                       && activeRoomSet.Contains(nRid) then
                        let a, b = if rid < nRid then rid, nRid else nRid, rid
                        linkSet.Add((a, b)) |> ignore

        let requiredLinks =
            linkSet
            |> Seq.sort
            |> Seq.map (fun (a, b) -> [| a; b |])
            |> Seq.toArray

        { schemaVersion = SchemaVersion
          patchId = patchId
          orientation = orientation
          level = level
          rooms = roomSpecs
          requiredLinks = requiredLinks
          cells = activeCells
          frozenBorder = frozenBorder }

    /// <summary>
    /// Automatically selects a seam window of up to <paramref name="maxWindowCells"/> hexels centered on the
    /// cell with the highest cross-room boundary degree and exports a <c>PatchRequest</c> v1.0.
    /// </summary>
    let exportSeamPatch
        (patchId: string)
        (level: int)
        (sqn: Hexel.Sqn)
        (rooms: Coxel.Cxl[])
        (maxWindowCells: int)
        : PatchRequest =
        let orientation = orientationOf sqn
        let offsets = neighborOffsets orientation
        let owner = buildOwnerMap rooms

        let scoreCell (x, y) rid =
            let mutable cross = 0
            for dx, dy in offsets do
                let mutable nRid = -1
                if owner.TryGetValue((x + dx, y + dy), &nRid) && nRid <> rid then
                    cross <- cross + 1
            cross

        let seed =
            owner
            |> Seq.sortByDescending (fun kv -> scoreCell kv.Key kv.Value, -(abs (fst kv.Key) + abs (snd kv.Key)))
            |> Seq.map (fun kv -> kv.Key)
            |> Seq.head

        let window = HashSet<int * int>()
        let q = Queue<int * int>()
        window.Add(seed) |> ignore
        q.Enqueue(seed)

        while q.Count > 0 && window.Count < maxWindowCells do
            let cx, cy = q.Dequeue()
            for dx, dy in offsets do
                if window.Count < maxWindowCells then
                    let nb = (cx + dx, cy + dy)
                    if owner.ContainsKey(nb) && window.Add(nb) then
                        q.Enqueue(nb)

        exportPatch patchId level sqn rooms (Set.ofSeq window)

    /// <summary>
    /// Serializes a <c>PatchRequest</c> to a JSON file, creating parent directories if needed.
    /// </summary>
    let writePatchRequest (outPath: string) (req: PatchRequest) : unit =
        let outDir = Path.GetDirectoryName(outPath)
        if not (String.IsNullOrEmpty(outDir)) then
            Directory.CreateDirectory(outDir) |> ignore
        File.WriteAllText(outPath, JsonSerializer.Serialize(req, jsonOptions))

    /// <summary>
    /// Step 3 deterministic gatekeeper: validates a <c>PatchResponse</c> against its <c>PatchRequest</c>
    /// and applies cell reassignments only when <c>accepted = true</c> and all invariants hold.
    /// </summary>
    let applyPatchResponse
        (req: PatchRequest)
        (resp: PatchResponse)
        (rooms: Coxel.Cxl[])
        : Result<Coxel.Cxl[], string> =
        if resp.schemaVersion <> SchemaVersion then
            Error $"Expected schemaVersion '{SchemaVersion}', got '{resp.schemaVersion}'."
        elif resp.patchId <> req.patchId then
            Error $"Expected patchId '{req.patchId}', got '{resp.patchId}'."
        elif resp.cells.Length <> req.cells.Length then
            Error $"Expected {req.cells.Length} cells, got {resp.cells.Length}."
        elif not resp.accepted then
            Ok rooms
        else
            let areaBefore = req.cells |> Array.countBy (fun c -> c.roomId) |> dict
            let areaAfter = resp.cells |> Array.countBy (fun c -> c.roomId) |> dict
            let mismatch =
                req.cells
                |> Array.mapi (fun i src ->
                    let dst = resp.cells.[i]
                    if src.x <> dst.x || src.y <> dst.y then
                        Some $"Cell {i} coordinates changed."
                    elif src.frozen && src.roomId <> dst.roomId then
                        Some $"Frozen cell {i} changed roomId."
                    else
                        None)
                |> Array.tryPick id

            match mismatch with
            | Some err -> Error err
            | None ->
                let areaMismatch =
                    req.rooms
                    |> Array.tryFind (fun r ->
                        let b = if areaBefore.ContainsKey(r.id) then areaBefore.[r.id] else 0
                        let a = if areaAfter.ContainsKey(r.id) then areaAfter.[r.id] else 0
                        a <> b)

                match areaMismatch with
                | Some r -> Error $"Room {r.id} area changed."
                | None ->
                    let patchMap = Dictionary<int * int, int>()
                    for c in resp.cells do
                        patchMap.[(c.x, c.y)] <- c.roomId

                    let buckets = Array.init rooms.Length (fun _ -> ResizeArray<Hexel.Hxl>())
                    for rid = 0 to rooms.Length - 1 do
                        for h in rooms.[rid].Hxls do
                            let x, y, _ = Hexel.hxlCrd h
                            let mutable newRid = rid
                            if not (patchMap.TryGetValue((x, y), &newRid)) then
                                newRid <- rid
                            buckets.[newRid].Add(h)

                    let updated =
                        Array.init rooms.Length (fun rid ->
                            { rooms.[rid] with Hxls = buckets.[rid].ToArray() })
                    Ok updated
