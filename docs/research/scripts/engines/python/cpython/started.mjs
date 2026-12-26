// The start of cpython.wasm with the modules that scripts of a game use, for tools/started: node start.mjs cpython.wasm -o started.wasm --with THIS. There are no files: 8 is WASI's "no such file is open".
export const imports = () => ({ wasi_snapshot_preview1: Object.fromEntries(['fd_filestat_get', 'fd_read', 'path_open', 'path_filestat_get', 'fd_readdir', 'fd_tell'].map((name) => [name, () => 8])) })
export function begin(instance) {
  const r = instance.exports.start(1)
  if (r) throw Error('CPython does not start: ' + r)
}
