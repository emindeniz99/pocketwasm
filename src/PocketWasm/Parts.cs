namespace PocketWasm
{
    partial class Module
    {
        /// <summary>
        /// What this app can run, for whoever makes a file for it years later: the version of the package and a word for each part, such as "0.1.0 simd gc stacks-1 app". Send it with the request for a module.
        /// <c>tools/lower -for</c> reads it. A word never changes its meaning, and a word that somebody does not know is one to pass over.
        /// </summary>
        public static string Parts
        {
            get
            {
                return "0.1.0"
#if !WASM_NO_SIMD
                    + " simd"
#endif
#if !WASM_NO_RELAXED_SIMD
                    + " relaxed-simd"
#endif
#if !WASM_NO_EXCEPTIONS
                    + " exceptions"
#endif
#if !WASM_NO_TAIL_CALLS
                    + " tail-calls"
#endif
#if !WASM_NO_FUNCTION_REFERENCES
                    + " function-references"
#endif
#if !WASM_NO_GC
                    + " gc"
#endif
#if !WASM_NO_MEMORIES
                    + " memories"
#endif
#if WASM_ATOMICS
                    + " atomics"
#endif
#if WASM_SWITCHING
                    + " stack-switching"
#endif
#if WASM_PROPOSALS
                    + " compact-imports wide-arithmetic"
#endif
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
                    + " lower"
#endif
#if !WASM_NO_PAUSE
                    + " pause"
#endif
#if !WASM_NO_STACKS
                    + " stacks-1"
#endif
#if !WASM_NO_JOIN
                    + " join"
#endif
#if !WASM_NO_SERVICES
                    + " app"
#endif
#if !WASM_NO_SERVICES && !WASM_NO_FILES
                    + " files"
#endif
#if !WASM_NO_SERVICES && !WASM_NO_HTTP && !WASM_NO_PAUSE
                    + " http"
#endif
#if !WASM_NO_SERVICES && !WASM_NO_SOCKETS && !UNITY_WEBGL
                    + " sockets"
#endif
#if !WASM_NO_WASI
                    + " wasi_snapshot_preview1"
#endif
#if WASM_COMPONENTS
                    + " components"
#endif
#if WASM_SIGNATURES
                    + " signatures"
#endif
                ;
            }
        }
    }
}
