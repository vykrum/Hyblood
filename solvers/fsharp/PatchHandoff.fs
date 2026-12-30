namespace Hyworks.Solver.FSharp

open System
open System.Collections.Generic
open System.IO
open System.Text.Json

module PatchHandoff =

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

    let offsetsFor (orientation: string) : (int * int)[] =
        if not (String.IsNullOrWhiteSpace(orientation)) && orientation.Trim().ToUpperInvariant().StartsWith("H") then
            [| (0, 2); (-2, 1); (-2, -1); (0, -2); (2, -1); (2, 1) |] // HRCCNN (flat-top)
        else
            [| (2, 0); (1, 2); (-1, 2); (-2, 0); (-1, -2); (1, -2) |] // VRCCEE (pointy-top)

    let evaluate (offsets: (int * int)[]) (req: PatchRequest) (assigns: int[]) : PatchMetrics =
        let owner = Dictionary<int * int, int>()
        let roomSets = Dictionary<int, HashSet<int * int>>()
        for r in req.rooms do
            roomSets.[r.id] <- HashSet<int * int>()

        for i = 0 to req.cells.Length - 1 do
            let c = req.cells.[i]
            let rid = assigns.[i]
            owner.[(c.x, c.y)] <- rid
            if not (roomSets.ContainsKey(rid)) then roomSets.[rid] <- HashSet<int * int>()
            roomSets.[rid].Add((c.x, c.y)) |> ignore

        if not (isNull req.frozenBorder) then
            for b in req.frozenBorder do
                owner.[(b.x, b.y)] <- b.roomId
                if not (roomSets.ContainsKey(b.roomId)) then roomSets.[b.roomId] <- HashSet<int * int>()
                roomSets.[b.roomId].Add((b.x, b.y)) |> ignore

        // Internal boundary edges between different rooms across the patch + border
        let mutable boundary = 0
        for kv in owner do
            let (cx, cy), rid = kv.Key, kv.Value
            for dx, dy in offsets do
                let mutable nRid = -1
                if owner.TryGetValue((cx + dx, cy + dy), &nRid) && nRid > rid then
                    boundary <- boundary + 1

        // Protruding 1-neighbor tails (same-room degree <= 1 for rooms with >= 3 cells)
        let mutable tails = 0
        for i = 0 to req.cells.Length - 1 do
            let c = req.cells.[i]
            let rid = assigns.[i]
            let rSet = roomSets.[rid]
            if rSet.Count >= 3 then
                let mutable sameDeg = 0
                for dx, dy in offsets do
                    let mutable nRid = -1
                    if owner.TryGetValue((c.x + dx, c.y + dy), &nRid) && nRid = rid then
                        sameDeg <- sameDeg + 1
                if sameDeg <= 1 then tails <- tails + 1

        // Required parent-child / neighbor links
        let links = if isNull req.requiredLinks then [||] else req.requiredLinks
        let mutable linksMet = 0
        for pair in links do
            if pair.Length >= 2 then
                let a, b = pair.[0], pair.[1]
                let mutable hit = false
                if roomSets.ContainsKey(a) && roomSets.ContainsKey(b) then
                    for cx, cy in roomSets.[a] do
                        if not hit then
                            for dx, dy in offsets do
                                if not hit && roomSets.[b].Contains((cx + dx, cy + dy)) then
                                    hit <- true
                if hit then linksMet <- linksMet + 1

        // Internal connectivity per room (including frozen border cells)
        let mutable allConn = true
        for r in req.rooms do
            let rSet = roomSets.[r.id]
            if rSet.Count > 1 then
                let start = Seq.head rSet
                let vis = HashSet<int * int>()
                let q = Queue<int * int>()
                vis.Add(start) |> ignore
                q.Enqueue(start)
                while q.Count > 0 do
                    let cx, cy = q.Dequeue()
                    for dx, dy in offsets do
                        let nb = (cx + dx, cy + dy)
                        if rSet.Contains(nb) && vis.Add(nb) then
                            q.Enqueue(nb)
                if vis.Count <> rSet.Count then
                    allConn <- false

        { internalBoundaryEdges = boundary
          tailCells = tails
          linksMet = linksMet
          linksTotal = links.Length
          allConnected = allConn }

    let private isStrictlyBetter (candidate: PatchMetrics) (baseline: PatchMetrics) =
        candidate.internalBoundaryEdges < baseline.internalBoundaryEdges
        || (candidate.internalBoundaryEdges = baseline.internalBoundaryEdges && candidate.tailCells < baseline.tailCells)

    let optimizePatchWithStrategy (strategy: string) (seed: int) (req: PatchRequest) : PatchResponse =
        let normalized = if String.IsNullOrWhiteSpace(strategy) then "greedy" else strategy.Trim().ToLowerInvariant()
        let offsets = offsetsFor req.orientation
        let initial = req.cells |> Array.map (fun c -> c.roomId)
        let before = evaluate offsets req initial
        let best = Array.copy initial
        let mutable bestMetrics = before

        if normalized = "sa" then
            let mutableCells =
                [| for i = 0 to req.cells.Length - 1 do
                       if not req.cells.[i].frozen then yield i |]
            if mutableCells.Length >= 2 then
                let rng = Random(seed)
                let current = Array.copy initial
                let mutable currentMetrics = before
                let energy (m: PatchMetrics) =
                    let connPenalty = if m.allConnected then 0.0 else 50.0
                    let linkPenalty = float (max 0 (before.linksMet - m.linksMet)) * 40.0
                    float m.internalBoundaryEdges + 2.0 * float m.tailCells + connPenalty + linkPenalty

                let mutable curE = energy currentMetrics
                let steps = 2500
                let tStart = 4.0
                let tEnd = 0.05
                for step = 0 to steps - 1 do
                    let aIdx = mutableCells.[rng.Next(mutableCells.Length)]
                    let bIdx = mutableCells.[rng.Next(mutableCells.Length)]
                    if aIdx <> bIdx && current.[aIdx] <> current.[bIdx] then
                        let tmp = current.[aIdx]
                        current.[aIdx] <- current.[bIdx]
                        current.[bIdx] <- tmp
                        let m = evaluate offsets req current
                        let candE = energy m
                        let delta = candE - curE
                        let t = tStart * Math.Pow(tEnd / tStart, float step / float steps)
                        let acceptMove = delta <= 0.0 || rng.NextDouble() < Math.Exp(-delta / t)
                        if acceptMove then
                            currentMetrics <- m
                            curE <- candE
                            let valid = m.allConnected && m.linksMet >= before.linksMet
                            if valid && (not bestMetrics.allConnected || isStrictlyBetter m bestMetrics) then
                                Array.blit current 0 best 0 current.Length
                                bestMetrics <- m
                        else
                            current.[bIdx] <- current.[aIdx]
                            current.[aIdx] <- tmp
        else
            let mutable improved = true
            let mutable pass = 0
            while improved && pass < 24 do
                improved <- false
                pass <- pass + 1
                for i = 0 to req.cells.Length - 1 do
                    if not req.cells.[i].frozen then
                        for j = i + 1 to req.cells.Length - 1 do
                            if not req.cells.[j].frozen && best.[i] <> best.[j] then
                                // Area-preserving pairwise swap between active cells i and j
                                let tmp = best.[i]
                                best.[i] <- best.[j]
                                best.[j] <- tmp
                                let m = evaluate offsets req best
                                let valid = m.allConnected && m.linksMet >= before.linksMet
                                if valid && isStrictlyBetter m bestMetrics then
                                    bestMetrics <- m
                                    improved <- true
                                else
                                    // Rollback
                                    best.[j] <- best.[i]
                                    best.[i] <- tmp

        let accepted =
            bestMetrics.allConnected
            && bestMetrics.linksMet >= before.linksMet
            && (isStrictlyBetter bestMetrics before || (not before.allConnected && bestMetrics.allConnected))

        let finalCells =
            if accepted then
                Array.init req.cells.Length (fun i -> { req.cells.[i] with roomId = best.[i] })
            else
                req.cells

        let finalMetrics = if accepted then bestMetrics else before
        let engineName =
            if normalized = "sa" then
                $"Hyworks.Solver.FSharp (PatchHandoff v1.0 simulated annealing, seed={seed})"
            else
                "Hyworks.Solver.FSharp (PatchHandoff v1.0 exact-area frontier swap)"
        let reason =
            if accepted then
                $"Accepted: internal boundary edges {before.internalBoundaryEdges} -> {finalMetrics.internalBoundaryEdges}, tails {before.tailCells} -> {finalMetrics.tailCells}, connected {before.allConnected} -> {finalMetrics.allConnected} ({finalMetrics.linksMet}/{finalMetrics.linksTotal} links preserved)."
            else
                "Rejected: no feasible area-preserving move improved boundary edges, tail count, or connectivity while preserving required links."

        { schemaVersion = SchemaVersion
          patchId = req.patchId
          engine = engineName
          orientation = req.orientation
          accepted = accepted
          reason = reason
          metricsBefore = before
          metricsAfter = finalMetrics
          cells = finalCells }

    let optimizePatch (req: PatchRequest) : PatchResponse =
        optimizePatchWithStrategy "greedy" 42 req

    let validateContract (req: PatchRequest) (resp: PatchResponse) : string list =
        let errors = ResizeArray<string>()
        if resp.schemaVersion <> SchemaVersion then
            errors.Add($"Expected schemaVersion '{SchemaVersion}', got '{resp.schemaVersion}'.")
        if resp.patchId <> req.patchId then
            errors.Add($"Expected patchId '{req.patchId}', got '{resp.patchId}'.")
        if resp.cells.Length <> req.cells.Length then
            errors.Add($"Expected {req.cells.Length} cells, got {resp.cells.Length}.")
        else
            for i = 0 to req.cells.Length - 1 do
                let src = req.cells.[i]
                let dst = resp.cells.[i]
                if src.x <> dst.x || src.y <> dst.y then
                    errors.Add($"Cell {i} coordinates changed from ({src.x},{src.y}) to ({dst.x},{dst.y}).")
                if src.frozen && src.roomId <> dst.roomId then
                    errors.Add($"Frozen cell {i} at ({src.x},{src.y}) changed roomId {src.roomId} -> {dst.roomId}.")
            let countByRoom (cells: PatchCell[]) =
                cells |> Array.countBy (fun c -> c.roomId) |> dict
            let beforeCounts = countByRoom req.cells
            let afterCounts = countByRoom resp.cells
            for r in req.rooms do
                let b = if beforeCounts.ContainsKey(r.id) then beforeCounts.[r.id] else 0
                let a = if afterCounts.ContainsKey(r.id) then afterCounts.[r.id] else 0
                if a <> b then
                    errors.Add($"Room {r.id} cell count changed {b} -> {a}.")
        if resp.accepted && not resp.metricsAfter.allConnected then
            errors.Add("Accepted response is not fully connected.")
        if resp.accepted && resp.metricsAfter.linksMet < resp.metricsBefore.linksMet then
            errors.Add("Accepted response regressed required links.")
        if resp.accepted && not (isStrictlyBetter resp.metricsAfter resp.metricsBefore)
           && not (not resp.metricsBefore.allConnected && resp.metricsAfter.allConnected) then
            errors.Add("Accepted response did not strictly improve boundary edges, tail count, or connectivity.")
        List.ofSeq errors

    let jsonOptions =
        JsonSerializerOptions(PropertyNameCaseInsensitive = true, WriteIndented = true)

    let runFilesWithStrategy (strategy: string) (seed: int) (inPath: string) (outPath: string) (quiet: bool) : int =
        let req = JsonSerializer.Deserialize<PatchRequest>(File.ReadAllText(inPath), jsonOptions)
        let resp = optimizePatchWithStrategy strategy seed req
        let errors = validateContract req resp
        if not errors.IsEmpty then
            for e in errors do
                eprintfn "Contract violation: %s" e
            2
        else
            let outDir = Path.GetDirectoryName(outPath)
            if not (String.IsNullOrEmpty(outDir)) then
                Directory.CreateDirectory(outDir) |> ignore
            File.WriteAllText(outPath, JsonSerializer.Serialize(resp, jsonOptions))
            if not quiet then
                printfn "%s [%s]: accepted=%b" resp.engine resp.patchId resp.accepted
                printfn "  Before: boundary=%d tails=%d links=%d/%d connected=%b"
                    resp.metricsBefore.internalBoundaryEdges resp.metricsBefore.tailCells resp.metricsBefore.linksMet resp.metricsBefore.linksTotal resp.metricsBefore.allConnected
                printfn "  After:  boundary=%d tails=%d links=%d/%d connected=%b"
                    resp.metricsAfter.internalBoundaryEdges resp.metricsAfter.tailCells resp.metricsAfter.linksMet resp.metricsAfter.linksTotal resp.metricsAfter.allConnected
                printfn "  Reason: %s" resp.reason
                printfn "  Wrote:  %s" outPath
            0

    let runFiles (inPath: string) (outPath: string) (quiet: bool) : int =
        runFilesWithStrategy "greedy" 42 inPath outPath quiet
