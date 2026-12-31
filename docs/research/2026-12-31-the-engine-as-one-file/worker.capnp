using Workerd = import "/workerd/workerd.capnp";
const config :Workerd.Config = ( services = [ (name = "main", worker = .w) ], sockets = [ (name = "http", address = "127.0.0.1:8798", http = (), service = "main") ] );
const w :Workerd.Worker = ( modules = [ (name = "worker.mjs", esModule = embed "worker.mjs"), (name = "pocketwasm.mjs", esModule = embed "pocketwasm.mjs"), (name = "engine.wasm", wasm = embed "engine.wasm") ], compatibilityDate = "2026-11-01" );
