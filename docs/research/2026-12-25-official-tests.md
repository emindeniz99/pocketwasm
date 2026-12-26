# The official tests, file by file

Made on 2026-12-25 with `TICKS="WASM_SIMD WASM_EXCEPTIONS WASM_TAIL_CALLS" test/Spec/run.sh 2.0 -table`, and the same with 3.0, on .NET 10. As programs of Unity's il2cpp for x64 and, in qemu, ARM64 the sums are the same.
The tests come from github.com/WebAssembly/spec: 2.0 is commit fffc6e12, 3.0 is commit 7296ef2a of the main branch. [What the numbers mean for the core](2026-12-25-first-version.md#correct).

- **Passed:** commands that did what the standard says, each call, trap, refused module and failed link.
- **Other words:** the module was refused, as it has to be, with another message than the reference interpreter has. For 3.0 that is often a module that this core refuses because it does not know the proposal, so it says little.
- **Known:** fails, and `test/Spec/known.txt` says why it may. **Failed:** none.
- **Left out:** the command needs something that the core does not have.
  - *about the text format:* whether a text is well formed. The core reads only the binary format, and wasm-tools, which turns the tests into it, would be what is tested.
  - *memory64, multi-memory, relaxed-simd, gc, function-references:* proposals that are in 3.0 and not in this core. When one module of a file needs one, all calls of that module are left out: `br_table` of 3.0 loses 162 that way, which pass in 2.0.

## Version 2.0

148 files, 97 of them complete: 52862 passed, 39 refused with other words, 0 failed, 14 failed for a known reason, 1091 left out.

| File | Passed | Other words | Known | Left out |
|---|---:|---:|---:|---|
| address | 259 | 0 | 0 | 1 about the text format |
| align | 116 | 0 | 0 | 46 about the text format |
| binary-leb128 | 83 | 8 | 0 | |
| binary | 110 | 18 | 8 | |
| block | 208 | 0 | 0 | 15 about the text format |
| br | 97 | 0 | 0 | |
| br_if | 118 | 0 | 0 | |
| br_table | 174 | 0 | 0 | |
| bulk | 117 | 0 | 0 | |
| call | 91 | 0 | 0 | |
| call_indirect | 161 | 0 | 0 | 11 about the text format |
| comments | 8 | 0 | 0 | |
| const | 702 | 0 | 0 | 76 about the text format |
| conversions | 619 | 0 | 0 | |
| custom | 9 | 2 | 0 | |
| data | 59 | 0 | 2 | |
| elem | 96 | 0 | 2 | |
| endianness | 69 | 0 | 0 | |
| exports | 87 | 9 | 0 | |
| f32 | 2512 | 0 | 0 | 2 about the text format |
| f32_bitwise | 364 | 0 | 0 | |
| f32_cmp | 2407 | 0 | 0 | |
| f64 | 2512 | 0 | 0 | 2 about the text format |
| f64_bitwise | 364 | 0 | 0 | |
| f64_cmp | 2407 | 0 | 0 | |
| fac | 8 | 0 | 0 | |
| float_exprs | 927 | 0 | 0 | |
| float_literals | 101 | 0 | 0 | 78 about the text format |
| float_memory | 90 | 0 | 0 | |
| float_misc | 471 | 0 | 0 | |
| forward | 5 | 0 | 0 | |
| func | 149 | 0 | 0 | 23 about the text format |
| func_ptrs | 36 | 0 | 0 | |
| global | 103 | 2 | 2 | 3 about the text format |
| i32 | 458 | 0 | 0 | 2 about the text format |
| i64 | 414 | 0 | 0 | 2 about the text format |
| if | 217 | 0 | 0 | 24 about the text format |
| imports | 162 | 0 | 0 | 16 about the text format |
| inline-module | 1 | 0 | 0 | |
| int_exprs | 108 | 0 | 0 | |
| int_literals | 31 | 0 | 0 | 20 about the text format |
| labels | 29 | 0 | 0 | |
| left-to-right | 96 | 0 | 0 | |
| linking | 132 | 0 | 0 | |
| load | 84 | 0 | 0 | 13 about the text format |
| local_get | 36 | 0 | 0 | |
| local_set | 53 | 0 | 0 | |
| local_tee | 97 | 0 | 0 | |
| loop | 105 | 0 | 0 | 15 about the text format |
| memory | 82 | 0 | 0 | 6 about the text format |
| memory_copy | 4450 | 0 | 0 | |
| memory_fill | 100 | 0 | 0 | |
| memory_grow | 104 | 0 | 0 | |
| memory_init | 240 | 0 | 0 | |
| memory_redundancy | 8 | 0 | 0 | |
| memory_size | 42 | 0 | 0 | |
| memory_trap | 182 | 0 | 0 | |
| names | 486 | 0 | 0 | |
| nop | 88 | 0 | 0 | |
| obsolete-keywords | 0 | 0 | 0 | 11 about the text format |
| ref_func | 17 | 0 | 0 | |
| ref_is_null | 16 | 0 | 0 | |
| ref_null | 3 | 0 | 0 | |
| return | 84 | 0 | 0 | |
| select | 148 | 0 | 0 | |
| simd_simd_address | 45 | 0 | 0 | 4 about the text format |
| simd_simd_align | 66 | 0 | 0 | 34 about the text format |
| simd_simd_bit_shift | 237 | 0 | 0 | 15 about the text format |
| simd_simd_bitwise | 169 | 0 | 0 | |
| simd_simd_boolean | 273 | 0 | 0 | 4 about the text format |
| simd_simd_const | 577 | 0 | 0 | 180 about the text format |
| simd_simd_conversions | 252 | 0 | 0 | 30 about the text format |
| simd_simd_f32x4 | 782 | 0 | 0 | 8 about the text format |
| simd_simd_f32x4_arith | 1822 | 0 | 0 | |
| simd_simd_f32x4_cmp | 2601 | 0 | 0 | 6 about the text format |
| simd_simd_f32x4_pmin_pmax | 3879 | 0 | 0 | 8 about the text format |
| simd_simd_f32x4_rounding | 185 | 0 | 0 | 16 about the text format |
| simd_simd_f64x2 | 803 | 0 | 0 | |
| simd_simd_f64x2_arith | 1825 | 0 | 0 | |
| simd_simd_f64x2_cmp | 2679 | 0 | 0 | 6 about the text format |
| simd_simd_f64x2_pmin_pmax | 3879 | 0 | 0 | 8 about the text format |
| simd_simd_f64x2_rounding | 185 | 0 | 0 | 16 about the text format |
| simd_simd_i16x8_arith | 194 | 0 | 0 | |
| simd_simd_i16x8_arith2 | 170 | 0 | 0 | 2 about the text format |
| simd_simd_i16x8_cmp | 465 | 0 | 0 | |
| simd_simd_i16x8_extadd_pairwise_i8x16 | 21 | 0 | 0 | |
| simd_simd_i16x8_extmul_i8x16 | 117 | 0 | 0 | |
| simd_simd_i16x8_q15mulr_sat_s | 30 | 0 | 0 | |
| simd_simd_i16x8_sat_arith | 218 | 0 | 0 | 4 about the text format |
| simd_simd_i32x4_arith | 194 | 0 | 0 | |
| simd_simd_i32x4_arith2 | 137 | 0 | 0 | 12 about the text format |
| simd_simd_i32x4_cmp | 465 | 0 | 0 | 10 about the text format |
| simd_simd_i32x4_dot_i16x8 | 32 | 0 | 0 | |
| simd_simd_i32x4_extadd_pairwise_i16x8 | 21 | 0 | 0 | |
| simd_simd_i32x4_extmul_i16x8 | 117 | 0 | 0 | |
| simd_simd_i32x4_trunc_sat_f32x4 | 107 | 0 | 0 | |
| simd_simd_i32x4_trunc_sat_f64x2 | 107 | 0 | 0 | |
| simd_simd_i64x2_arith | 200 | 0 | 0 | |
| simd_simd_i64x2_arith2 | 25 | 0 | 0 | |
| simd_simd_i64x2_cmp | 113 | 0 | 0 | |
| simd_simd_i64x2_extmul_i32x4 | 117 | 0 | 0 | |
| simd_simd_i8x16_arith | 131 | 0 | 0 | |
| simd_simd_i8x16_arith2 | 205 | 0 | 0 | 6 about the text format |
| simd_simd_i8x16_cmp | 445 | 0 | 0 | |
| simd_simd_i8x16_sat_arith | 202 | 0 | 0 | 12 about the text format |
| simd_simd_int_to_int_extend | 253 | 0 | 0 | |
| simd_simd_lane | 369 | 0 | 0 | 106 about the text format |
| simd_simd_linking | 3 | 0 | 0 | |
| simd_simd_load | 36 | 0 | 0 | 3 about the text format |
| simd_simd_load16_lane | 36 | 0 | 0 | |
| simd_simd_load32_lane | 24 | 0 | 0 | |
| simd_simd_load64_lane | 16 | 0 | 0 | |
| simd_simd_load8_lane | 52 | 0 | 0 | |
| simd_simd_load_extend | 98 | 0 | 0 | 6 about the text format |
| simd_simd_load_splat | 122 | 0 | 0 | 4 about the text format |
| simd_simd_load_zero | 33 | 0 | 0 | 6 about the text format |
| simd_simd_select | 7 | 0 | 0 | |
| simd_simd_splat | 184 | 0 | 0 | 1 about the text format |
| simd_simd_store | 25 | 0 | 0 | 3 about the text format |
| simd_simd_store16_lane | 36 | 0 | 0 | |
| simd_simd_store32_lane | 24 | 0 | 0 | |
| simd_simd_store64_lane | 16 | 0 | 0 | |
| simd_simd_store8_lane | 52 | 0 | 0 | |
| skip-stack-guard-page | 11 | 0 | 0 | |
| stack | 7 | 0 | 0 | |
| start | 19 | 0 | 0 | 1 about the text format |
| store | 61 | 0 | 0 | 7 about the text format |
| switch | 28 | 0 | 0 | |
| table-sub | 2 | 0 | 0 | |
| table | 13 | 0 | 0 | 6 about the text format |
| table_copy | 1728 | 0 | 0 | |
| table_fill | 45 | 0 | 0 | |
| table_get | 16 | 0 | 0 | |
| table_grow | 58 | 0 | 0 | |
| table_init | 780 | 0 | 0 | |
| table_set | 26 | 0 | 0 | |
| table_size | 39 | 0 | 0 | |
| token | 35 | 0 | 0 | 23 about the text format |
| traps | 36 | 0 | 0 | |
| type | 1 | 0 | 0 | 2 about the text format |
| unreachable | 64 | 0 | 0 | |
| unreached-invalid | 118 | 0 | 0 | |
| unreached-valid | 7 | 0 | 0 | |
| unwind | 50 | 0 | 0 | |
| utf8-custom-section-id | 176 | 0 | 0 | |
| utf8-import-field | 176 | 0 | 0 | |
| utf8-import-module | 176 | 0 | 0 | |
| utf8-invalid-encoding | 0 | 0 | 0 | 176 about the text format |

## Version 3.0

260 files, 87 of them complete: 59397 passed, 638 refused with other words, 0 failed, 6 failed for a known reason, 5494 left out.

| File | Passed | Other words | Known | Left out |
|---|---:|---:|---:|---|
| address | 259 | 1 | 0 | |
| align | 113 | 6 | 0 | 46 about the text format |
| annotations | 10 | 0 | 0 | 65 about the text format |
| binary-leb128 | 79 | 12 | 0 | |
| binary | 119 | 10 | 0 | |
| block | 208 | 0 | 0 | 15 about the text format |
| br | 97 | 0 | 0 | 1 about the text format |
| br_if | 118 | 1 | 0 | |
| br_on_non_null | 0 | 1 | 0 | 11 function-references |
| br_on_null | 0 | 1 | 0 | 9 function-references |
| br_table | 24 | 0 | 0 | 2 about the text format, 162 function-references |
| bulk-memory_bulk | 117 | 0 | 0 | |
| bulk-memory_memory_copy | 4450 | 0 | 0 | |
| bulk-memory_memory_fill | 100 | 0 | 0 | |
| bulk-memory_memory_init | 250 | 0 | 0 | |
| bulk-memory_table-sub | 2 | 0 | 0 | 1 function-references |
| bulk-memory_table_copy | 1728 | 0 | 0 | |
| bulk-memory_table_fill | 45 | 0 | 0 | |
| bulk-memory_table_init | 790 | 0 | 0 | 2 gc |
| call | 92 | 0 | 0 | 2 about the text format |
| call_indirect | 161 | 1 | 0 | 11 about the text format |
| call_ref | 0 | 4 | 0 | 31 function-references |
| comments | 12 | 0 | 0 | 5 about the text format |
| const | 702 | 0 | 0 | 76 about the text format |
| conversions | 619 | 0 | 0 | |
| custom | 9 | 2 | 0 | |
| data | 66 | 0 | 0 | 1 about the text format, 2 gc |
| elem | 134 | 4 | 0 | 5 about the text format, 16 function-references, 2 gc |
| endianness | 69 | 0 | 0 | |
| exceptions_cast | 0 | 0 | 0 | 5 gc |
| exceptions_tag | 5 | 4 | 0 | 6 gc |
| exceptions_throw | 13 | 0 | 0 | |
| exceptions_throw_ref | 22 | 0 | 0 | |
| exceptions_try_table | 63 | 2 | 0 | 2 about the text format, 6 function-references |
| exports | 88 | 9 | 0 | 1 about the text format |
| f32 | 2512 | 0 | 0 | 2 about the text format |
| f32_bitwise | 364 | 0 | 0 | |
| f32_cmp | 2407 | 0 | 0 | |
| f64 | 2512 | 0 | 0 | 2 about the text format |
| f64_bitwise | 364 | 0 | 0 | |
| f64_cmp | 2407 | 0 | 0 | |
| fac | 8 | 0 | 0 | |
| float_exprs | 927 | 0 | 0 | |
| float_literals | 101 | 0 | 0 | 78 about the text format |
| float_memory | 90 | 0 | 0 | |
| float_misc | 471 | 0 | 0 | |
| forward | 5 | 0 | 0 | |
| func | 151 | 1 | 0 | 35 about the text format |
| func_ptrs | 36 | 0 | 0 | |
| gc_array | 0 | 6 | 0 | 1 about the text format, 48 gc |
| gc_array_copy | 0 | 4 | 0 | 40 gc |
| gc_array_fill | 0 | 3 | 0 | 27 gc |
| gc_array_init_data | 0 | 2 | 0 | 46 gc |
| gc_array_init_elem | 0 | 3 | 0 | 33 gc |
| gc_array_new_data | 0 | 0 | 0 | 30 gc |
| gc_array_new_elem | 0 | 0 | 0 | 24 gc |
| gc_binary-gc | 0 | 1 | 0 | |
| gc_br_on_cast | 0 | 6 | 0 | 9 gc, 27 gc, function-references |
| gc_br_on_cast_fail | 0 | 6 | 0 | 9 gc, 27 gc, function-references |
| gc_extern | 0 | 4 | 0 | 18 gc, 1 gc, function-references |
| gc_i31 | 2 | 0 | 0 | 67 gc, 4 gc, function-references |
| gc_ref_cast | 0 | 4 | 0 | 9 gc, 43 gc, function-references |
| gc_ref_eq | 0 | 6 | 0 | 83 gc |
| gc_ref_test | 0 | 3 | 0 | 3 gc, 71 gc, function-references |
| gc_struct | 0 | 4 | 0 | 2 about the text format, 25 gc |
| gc_type-subtyping | 0 | 50 | 0 | 74 gc, 12 gc, function-references |
| global | 112 | 1 | 0 | 3 about the text format, 2 gc, 6 gc, function-references |
| i32 | 458 | 0 | 0 | 2 about the text format |
| i64 | 414 | 0 | 0 | 2 about the text format |
| id | 1 | 0 | 0 | 6 about the text format |
| if | 217 | 0 | 0 | 28 about the text format |
| imports | 202 | 0 | 0 | 19 about the text format |
| inline-module | 1 | 0 | 0 | |
| instance | 0 | 0 | 0 | 8 function-references, 15 multi-memory |
| int_exprs | 108 | 0 | 0 | |
| int_literals | 31 | 0 | 0 | 20 about the text format |
| labels | 29 | 0 | 0 | |
| left-to-right | 96 | 0 | 0 | |
| linking | 122 | 41 | 0 | 11 function-references |
| load | 84 | 0 | 0 | 13 about the text format |
| local_get | 36 | 0 | 0 | |
| local_init | 0 | 4 | 0 | 6 function-references |
| local_set | 53 | 0 | 0 | |
| local_tee | 97 | 1 | 0 | |
| loop | 106 | 0 | 0 | 15 about the text format |
| memory | 81 | 6 | 0 | 3 about the text format |
| memory64_address64 | 0 | 0 | 0 | 242 memory64 |
| memory64_align64 | 0 | 37 | 0 | 46 about the text format, 74 memory64 |
| memory64_binary_leb128_64 | 0 | 1 | 0 | 1 memory64 |
| memory64_bulk64 | 0 | 0 | 0 | 70 memory64 |
| memory64_call_indirect64 | 0 | 0 | 0 | 2 memory64 |
| memory64_endianness64 | 0 | 0 | 0 | 69 memory64 |
| memory64_float_memory64 | 0 | 0 | 0 | 90 memory64 |
| memory64_load64 | 0 | 47 | 0 | 13 about the text format, 38 memory64 |
| memory64_memory64-imports | 8 | 30 | 0 | 40 memory64 |
| memory64_memory64 | 9 | 5 | 0 | 55 memory64 |
| memory64_memory_copy64 | 3864 | 63 | 0 | 523 memory64 |
| memory64_memory_copy_mixed | 0 | 6 | 0 | 37 memory64, multi-memory |
| memory64_memory_fill64 | 1 | 63 | 0 | 36 memory64 |
| memory64_memory_grow64 | 0 | 0 | 0 | 54 memory64 |
| memory64_memory_init64 | 2 | 65 | 0 | 183 memory64 |
| memory64_memory_redundancy64 | 0 | 0 | 0 | 8 memory64 |
| memory64_memory_trap64 | 0 | 0 | 0 | 172 memory64 |
| memory64_table64 | 0 | 2 | 0 | 12 memory64 |
| memory64_table_copy64 | 1684 | 0 | 0 | 44 memory64 |
| memory64_table_copy_mixed | 0 | 3 | 0 | 1 memory64 |
| memory64_table_fill64 | 9 | 0 | 0 | 71 memory64 |
| memory64_table_get64 | 0 | 0 | 0 | 11 memory64 |
| memory64_table_grow64 | 0 | 0 | 0 | 27 memory64 |
| memory64_table_init64 | 790 | 0 | 0 | 2 gc, memory64, 96 memory64 |
| memory64_table_set64 | 0 | 0 | 0 | 19 memory64 |
| memory64_table_size64 | 0 | 0 | 0 | 37 memory64 |
| memory_grow | 109 | 0 | 0 | |
| memory_redundancy | 8 | 0 | 0 | |
| memory_size | 42 | 0 | 0 | |
| memory_trap | 182 | 0 | 0 | |
| multi-memory_address0 | 0 | 0 | 0 | 92 multi-memory |
| multi-memory_address1 | 0 | 0 | 0 | 127 multi-memory |
| multi-memory_align0 | 0 | 0 | 0 | 5 multi-memory |
| multi-memory_binary0 | 2 | 0 | 0 | 5 multi-memory |
| multi-memory_data0 | 5 | 0 | 0 | 2 multi-memory |
| multi-memory_data1 | 1 | 13 | 0 | |
| multi-memory_data_drop0 | 0 | 0 | 0 | 11 multi-memory |
| multi-memory_exports0 | 4 | 0 | 0 | 4 multi-memory |
| multi-memory_float_exprs0 | 0 | 0 | 0 | 14 multi-memory |
| multi-memory_float_exprs1 | 0 | 0 | 0 | 3 multi-memory |
| multi-memory_float_memory0 | 0 | 0 | 0 | 30 multi-memory |
| multi-memory_imports0 | 0 | 6 | 0 | 2 multi-memory |
| multi-memory_imports1 | 0 | 0 | 0 | 5 multi-memory |
| multi-memory_imports2 | 9 | 2 | 0 | 9 multi-memory |
| multi-memory_imports3 | 0 | 8 | 0 | 2 multi-memory |
| multi-memory_imports4 | 0 | 0 | 0 | 16 multi-memory |
| multi-memory_linking0 | 3 | 2 | 1 | |
| multi-memory_linking1 | 0 | 2 | 0 | 12 multi-memory |
| multi-memory_linking2 | 0 | 0 | 0 | 11 multi-memory |
| multi-memory_linking3 | 6 | 2 | 0 | 6 multi-memory |
| multi-memory_load0 | 0 | 0 | 0 | 3 multi-memory |
| multi-memory_load1 | 2 | 0 | 5 | 11 multi-memory |
| multi-memory_load2 | 0 | 0 | 0 | 38 multi-memory |
| multi-memory_memory-multi | 0 | 0 | 0 | 6 multi-memory |
| multi-memory_memory_copy0 | 0 | 0 | 0 | 29 multi-memory |
| multi-memory_memory_copy1 | 0 | 0 | 0 | 14 multi-memory |
| multi-memory_memory_fill0 | 0 | 0 | 0 | 16 multi-memory |
| multi-memory_memory_grow | 0 | 0 | 0 | 51 multi-memory |
| multi-memory_memory_init0 | 0 | 0 | 0 | 13 multi-memory |
| multi-memory_memory_size0 | 0 | 0 | 0 | 8 multi-memory |
| multi-memory_memory_size1 | 0 | 0 | 0 | 15 multi-memory |
| multi-memory_memory_size2 | 0 | 0 | 0 | 21 multi-memory |
| multi-memory_memory_size3 | 0 | 2 | 0 | |
| multi-memory_memory_size_import | 0 | 0 | 0 | 7 multi-memory |
| multi-memory_memory_trap0 | 0 | 0 | 0 | 14 multi-memory |
| multi-memory_memory_trap1 | 0 | 0 | 0 | 168 multi-memory |
| multi-memory_start0 | 0 | 0 | 0 | 9 multi-memory |
| multi-memory_store0 | 0 | 0 | 0 | 5 multi-memory |
| multi-memory_store1 | 8 | 0 | 0 | 5 multi-memory |
| multi-memory_store2 | 2 | 0 | 0 | 23 multi-memory |
| multi-memory_traps0 | 0 | 0 | 0 | 15 multi-memory |
| names | 490 | 0 | 0 | |
| nop | 88 | 0 | 0 | |
| obsolete-keywords | 0 | 0 | 0 | 11 about the text format |
| ref | 0 | 12 | 0 | 1 function-references |
| ref_as_non_null | 0 | 1 | 0 | 6 function-references |
| ref_func | 18 | 0 | 0 | |
| ref_is_null | 2 | 0 | 0 | 20 function-references |
| ref_null | 0 | 0 | 0 | 34 gc |
| relaxed-simd_i16x8_relaxed_q15mulr_s | 0 | 0 | 0 | 3 relaxed-simd |
| relaxed-simd_i32x4_relaxed_trunc | 0 | 0 | 0 | 1 relaxed-simd |
| relaxed-simd_i8x16_relaxed_swizzle | 0 | 0 | 0 | 6 relaxed-simd |
| relaxed-simd_relaxed_dot_product | 0 | 0 | 0 | 12 relaxed-simd |
| relaxed-simd_relaxed_laneselect | 0 | 0 | 0 | 12 relaxed-simd |
| relaxed-simd_relaxed_madd_nmadd | 0 | 0 | 0 | 20 relaxed-simd |
| relaxed-simd_relaxed_min_max | 0 | 0 | 0 | 25 relaxed-simd |
| return | 84 | 0 | 0 | |
| return_call | 15 | 1 | 0 | 37 function-references |
| return_call_indirect | 20 | 2 | 0 | 11 about the text format, 51 function-references |
| return_call_ref | 0 | 13 | 0 | 40 function-references |
| select | 156 | 1 | 0 | |
| simd_simd_address | 45 | 2 | 0 | 2 about the text format |
| simd_simd_align | 66 | 0 | 0 | 34 about the text format |
| simd_simd_bit_shift | 237 | 0 | 0 | 15 about the text format |
| simd_simd_bitwise | 169 | 0 | 0 | |
| simd_simd_boolean | 273 | 0 | 0 | 4 about the text format |
| simd_simd_const | 577 | 0 | 0 | 181 about the text format |
| simd_simd_conversions | 252 | 0 | 0 | 30 about the text format |
| simd_simd_f32x4 | 782 | 0 | 0 | 8 about the text format |
| simd_simd_f32x4_arith | 1822 | 0 | 0 | |
| simd_simd_f32x4_cmp | 2601 | 0 | 0 | 6 about the text format |
| simd_simd_f32x4_pmin_pmax | 3879 | 0 | 0 | 8 about the text format |
| simd_simd_f32x4_rounding | 185 | 0 | 0 | 16 about the text format |
| simd_simd_f64x2 | 803 | 0 | 0 | |
| simd_simd_f64x2_arith | 1825 | 0 | 0 | |
| simd_simd_f64x2_cmp | 2679 | 0 | 0 | 6 about the text format |
| simd_simd_f64x2_pmin_pmax | 3879 | 0 | 0 | 8 about the text format |
| simd_simd_f64x2_rounding | 185 | 0 | 0 | 16 about the text format |
| simd_simd_i16x8_arith | 194 | 0 | 0 | |
| simd_simd_i16x8_arith2 | 170 | 0 | 0 | 2 about the text format |
| simd_simd_i16x8_cmp | 465 | 0 | 0 | |
| simd_simd_i16x8_extadd_pairwise_i8x16 | 21 | 0 | 0 | |
| simd_simd_i16x8_extmul_i8x16 | 117 | 0 | 0 | |
| simd_simd_i16x8_q15mulr_sat_s | 30 | 0 | 0 | |
| simd_simd_i16x8_sat_arith | 218 | 0 | 0 | 4 about the text format |
| simd_simd_i32x4_arith | 194 | 0 | 0 | |
| simd_simd_i32x4_arith2 | 137 | 0 | 0 | 12 about the text format |
| simd_simd_i32x4_cmp | 465 | 0 | 0 | 10 about the text format |
| simd_simd_i32x4_dot_i16x8 | 32 | 0 | 0 | |
| simd_simd_i32x4_extadd_pairwise_i16x8 | 21 | 0 | 0 | |
| simd_simd_i32x4_extmul_i16x8 | 117 | 0 | 0 | |
| simd_simd_i32x4_trunc_sat_f32x4 | 107 | 0 | 0 | |
| simd_simd_i32x4_trunc_sat_f64x2 | 107 | 0 | 0 | |
| simd_simd_i64x2_arith | 200 | 0 | 0 | |
| simd_simd_i64x2_arith2 | 25 | 0 | 0 | |
| simd_simd_i64x2_cmp | 113 | 0 | 0 | |
| simd_simd_i64x2_extmul_i32x4 | 117 | 0 | 0 | |
| simd_simd_i8x16_arith | 131 | 0 | 0 | |
| simd_simd_i8x16_arith2 | 205 | 0 | 0 | 6 about the text format |
| simd_simd_i8x16_cmp | 445 | 0 | 0 | |
| simd_simd_i8x16_sat_arith | 202 | 0 | 0 | 12 about the text format |
| simd_simd_int_to_int_extend | 253 | 0 | 0 | |
| simd_simd_lane | 369 | 0 | 0 | 106 about the text format |
| simd_simd_linking | 3 | 0 | 0 | |
| simd_simd_load | 36 | 0 | 0 | 3 about the text format |
| simd_simd_load16_lane | 36 | 0 | 0 | |
| simd_simd_load32_lane | 24 | 0 | 0 | |
| simd_simd_load64_lane | 16 | 0 | 0 | |
| simd_simd_load8_lane | 52 | 0 | 0 | |
| simd_simd_load_extend | 98 | 0 | 0 | 6 about the text format |
| simd_simd_load_splat | 122 | 0 | 0 | 4 about the text format |
| simd_simd_load_zero | 33 | 0 | 0 | 6 about the text format |
| simd_simd_memory-multi | 0 | 0 | 0 | 1 multi-memory |
| simd_simd_select | 7 | 0 | 0 | |
| simd_simd_splat | 184 | 0 | 0 | 1 about the text format |
| simd_simd_store | 25 | 0 | 0 | 3 about the text format |
| simd_simd_store16_lane | 36 | 0 | 0 | 2 about the text format |
| simd_simd_store32_lane | 24 | 0 | 0 | 2 about the text format |
| simd_simd_store64_lane | 16 | 0 | 0 | 2 about the text format |
| simd_simd_store8_lane | 52 | 0 | 0 | 2 about the text format |
| skip-stack-guard-page | 11 | 0 | 0 | |
| stack | 7 | 0 | 0 | |
| start | 19 | 0 | 0 | 1 about the text format |
| store | 61 | 0 | 0 | 7 about the text format |
| switch | 28 | 0 | 0 | |
| table | 18 | 13 | 0 | 3 about the text format, 12 function-references |
| table_get | 16 | 0 | 0 | |
| table_grow | 61 | 0 | 0 | |
| table_set | 26 | 0 | 0 | |
| table_size | 39 | 0 | 0 | |
| token | 35 | 0 | 0 | 27 about the text format |
| traps | 36 | 0 | 0 | |
| type-canon | 0 | 0 | 0 | 2 gc |
| type-equivalence | 2 | 1 | 0 | 10 function-references, 19 gc |
| type-rec | 0 | 12 | 0 | 15 gc |
| type | 1 | 0 | 0 | 2 about the text format |
| unreachable | 64 | 0 | 0 | |
| unreached-invalid | 119 | 7 | 0 | |
| unreached-valid | 3 | 0 | 0 | 11 function-references |
| unwind | 50 | 0 | 0 | |
| utf8-custom-section-id | 176 | 0 | 0 | |
| utf8-import-field | 176 | 0 | 0 | |
| utf8-import-module | 176 | 0 | 0 | |
| utf8-invalid-encoding | 3 | 0 | 0 | 183 about the text format |
