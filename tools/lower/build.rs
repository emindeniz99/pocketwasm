fn main() {
    println!("cargo:rerun-if-changed=src/runtime.wat");
    std::fs::write(std::path::Path::new(&std::env::var("OUT_DIR").unwrap()).join("runtime.wasm"), wat::parse_file("src/runtime.wat").unwrap()).unwrap();
}
