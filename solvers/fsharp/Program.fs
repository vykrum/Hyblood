open System
open Hyworks.Solver.FSharp

[<EntryPoint>]
let main argv =
    let mutable patchIn : string option = None
    let mutable patchOut : string option = None
    let mutable strategy = "greedy"
    let mutable seed = 42
    let mutable quiet = false
    let mutable i = 0
    while i < argv.Length do
        if argv.[i] = "--patch-in" && i + 1 < argv.Length then
            patchIn <- Some argv.[i + 1]
            i <- i + 2
        elif argv.[i] = "--patch-out" && i + 1 < argv.Length then
            patchOut <- Some argv.[i + 1]
            i <- i + 2
        elif argv.[i] = "--strategy" && i + 1 < argv.Length then
            strategy <- argv.[i + 1]
            i <- i + 2
        elif argv.[i] = "--seed" && i + 1 < argv.Length then
            match Int32.TryParse(argv.[i + 1]) with
            | true, v -> seed <- v
            | _ -> ()
            i <- i + 2
        elif argv.[i] = "--quiet" then
            quiet <- true
            i <- i + 1
        else
            i <- i + 1

    match patchIn, patchOut with
    | Some inFile, Some outFile ->
        PatchHandoff.runFilesWithStrategy strategy seed inFile outFile quiet
    | Some inFile, None ->
        PatchHandoff.runFilesWithStrategy strategy seed inFile (inFile.Replace(".json", ".response.json")) quiet
    | None, _ ->
        eprintfn "Hyworks.Solver.FSharp — PatchHandoff v1.0 solver CLI"
        eprintfn "Usage:"
        eprintfn "  dotnet run --project solvers/fsharp/Hyworks.Solver.FSharp.fsproj -- --patch-in <request.json> [--patch-out <response.json>] [--strategy greedy|sa] [--seed 42] [--quiet]"
        1
