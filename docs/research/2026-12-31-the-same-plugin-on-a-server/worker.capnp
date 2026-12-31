using Workerd = import "/workerd/workerd.capnp";
const config :Workerd.Config = ( services = [ (name = "main", worker = .w) ], sockets = [ (name = "http", address = "127.0.0.1:8799", http = (), service = "main") ] );
const w :Workerd.Worker = ( modules = [ (name = "worker.mjs", esModule = embed "worker.mjs"), (name = "p.wasm", wasm = embed "p.wasm") ], compatibilityDate = "2026-11-01", bindings = [ (name = "LOADER", workerLoader = (id = "x")) ] );
