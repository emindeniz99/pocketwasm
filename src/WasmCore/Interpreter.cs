using System;

namespace WasmCore
{
	// Runs register code. The registers of a function start at fp: its parameters, its variables, its operands.
	public sealed partial class Store
	{
		Compiler compiler;

		internal void Spend(long steps) { if ((Fuel -= steps) < 0) Fail.Limit("out of fuel"); }

		// The type and the table of an indirect call in one number.
		internal int Target(FuncType type, Table table)
		{
			if (type.Id >= 1 << 20 || table.Address >= 1 << 11) Fail.Limit("too many types or tables");
			return table.Address << 20 | type.Id;
		}

		Function Indirect(int target, long at)
		{
			int[] items = tables[target >> 20].Items;
			if ((uint)at >= (uint)items.Length) Fail.Trap("undefined element");
			Function f = Functions[items[(int)at]];
			if (f == null) { Fail.Trap("uninitialized element"); return null; }
			if (f.TypeId != (target & 0xFFFFF)) Fail.Trap("indirect call type mismatch");
			return f;
		}

		void Compile(Function f) { (compiler ?? (compiler = new Compiler(this))).Compile(f); }

		static int Element(long at, int[] items)
		{
			if ((uint)at >= (uint)items.Length) Fail.Trap("out of bounds table access");
			return (int)at;
		}

		// The operations on whole ranges. Their operands start at register at.
		void Range(int op, int x, int at, int y, Instance home)
		{
			long[] s = Stack;
			long to = (uint)s[at], from = (uint)s[at + 1], size = op == Op.TableGrow ? from : (uint)s[at + 2];
			const string memory = "out of bounds memory access", table = "out of bounds table access";
			int[] words = home.Main.Words;
			long bytes = words.Length * 4L;
			switch (op)
			{
				case Op.MemoryInit:
					Within(from, size, home.DataLengths[x], memory); Within(to, size, bytes, memory); Spend(size >> 4);
					Buffer.BlockCopy(home.Module.Bytes, home.Module.Data[x].Start + (int)from, words, (int)to, (int)size);
					break;
				case Op.MemoryCopy:
					Within(from, size, bytes, memory); Within(to, size, bytes, memory); Spend(size >> 4);
					Buffer.BlockCopy(words, (int)from, words, (int)to, (int)size);
					break;
				case Op.MemoryFill:
					Within(to, size, bytes, memory); Spend(size >> 4);
					home.Main.Bytes.Slice((int)to, (int)size).Fill((byte)from);
					break;
				case Op.TableGrow:
					// More never fits.
					if (size < 1 << 28) Spend(size + home.Tables[x].Length >> 2);
					s[at] = home.Tables[x].Grow(size, (int)to);
					break;
				case Op.TableFill:
					{
						int[] target = home.Tables[x].Items;
						size = (uint)s[at + 2];
						Within(to, size, target.Length, table); Spend(size >> 2);
						for (int i = 0; i < (int)size; i++) target[(int)to + i] = (int)from;
					}
					break;
				default:
					{
						int[] items = op == Op.TableInit ? home.Elements[x] : home.Tables[y].Items, target = home.Tables[op == Op.TableInit ? y : x].Items;
						Within(from, size, items.Length, table); Within(to, size, target.Length, table); Spend(size >> 2);
						Array.Copy(items, (int)from, target, (int)to, (int)size);
					}
					break;
			}
		}

		// Growing copies everything, and costs so.
		long Grow(Memory memory, uint pages)
		{
			if (memory.Pages + (long)pages > Math.Min(memory.Max, 32767)) return -1;
			if (pages > 0) Spend(memory.Pages + (long)pages << 10);
			return memory.Grow(pages);
		}

#if WASM_TAIL_CALLS
		void MoveArguments(int count, int from, int to)
		{
			Array.Copy(Stack, from, Stack, to, count);
#if WASM_SIMD
			if (high != null) Array.Copy(high, from, high, to, count);
#endif
		}
#endif

		void Run(Function to, int at)
		{
			int bottom = depth, pc, fp;
			long[] s = Stack, globals = Globals;
			Function f;
			Ins[] c;
			int[] m;

		Enter:
			f = to; fp = at; pc = 0;
			if (f.Code == null) Compile(f);
			c = f.Code;
			if (fp + f.Frame > s.Length) Fail.Limit("call stack exhausted");
			if ((Fuel -= f.Cost) < 0) Spend(0);
			for (int k = f.Type.Params.Length; k < f.Locals; k++) s[fp + k] = 0;
#if WASM_SIMD
			if (f.Wide) Array.Clear(High(), fp + f.Type.Params.Length, f.Locals - f.Type.Params.Length);
#endif
			m = f.Home.Main.Words;

			for (; ; )
			{
				ref Ins i = ref c[pc++];
				switch (i.Op)
				{
					case Op.Unreachable: Fail.Trap("unreachable"); break;
					case Op.Nop: break;
					case Op.Loop: if ((Fuel -= i.A) < 0) Spend(0); break;
					case Op.Br: pc = i.D; break;
					case Op.BrIf: if ((int)s[fp + i.A] != 0) pc = i.D; break;
					case Op.BrIfNot: if ((int)s[fp + i.A] == 0) pc = i.D; break;
					case Op.BrTable: { uint k = (uint)s[fp + i.A]; pc = c[pc + (int)(k < (uint)i.B ? k : (uint)i.B)].D; } break;
					case Op.Return:
						s[fp] = s[fp + i.A];
						if (depth == bottom) return;
						depth--;
						goto Resume;
					Resume:
						{
							ref Frame r = ref frames[depth];
							f = Functions[r.Function]; pc = r.Pc; fp = r.Fp;
							c = f.Code; m = f.Home.Main.Words;
						}
						break;
					case Op.CallIndirect: to = Indirect(i.D, s[fp + i.B]); goto Call;
					case Op.Call:
						to = Functions[i.D];
					Call:
						at = fp + i.A;
						if (to.Host != null)
						{
							CallHost(to, at, f.Home);
							// It may have called a module that made its memory grow, or made another instance.
							globals = Globals; m = f.Home.Main.Words;
							break;
						}
						{
							if (depth == frames.Length - 1) Fail.Limit("call stack exhausted");
							ref Frame r = ref frames[depth++];
							r.Function = f.Address; r.Pc = pc; r.Fp = fp;
						}
						goto Enter;
#if WASM_TAIL_CALLS
					case Op.ReturnCallIndirect: to = Indirect(i.D, s[fp + i.B]); goto TailCall;
					case Op.ReturnCall:
						to = Functions[i.D];
					TailCall:
						MoveArguments(to.Type.Params.Length, fp + i.A, fp);
						at = fp;
						if (to.Host == null) goto Enter;
						CallHost(to, at, f.Home);
						globals = Globals;
						if (depth == bottom) return;
						depth--;
						goto Resume;
#endif
#if WASM_EXCEPTIONS
					case Op.Throw: case Op.ThrowRef:
						{
							ref Frame r = ref frames[depth];
							r.Function = f.Address; r.Pc = pc; r.Fp = fp;
							Unwind(i.Op == Op.Throw ? Throw(i.D, fp + i.A) : Again((int)s[fp + i.A]), bottom);
						}
						goto Resume;
#endif
					case Op.Select: s[fp + i.D] = (int)s[fp + c[pc].A] != 0 ? s[fp + i.A] : s[fp + i.B]; pc++; break;
					case Op.Copy: s[fp + i.D] = s[fp + i.A]; break;
					case Op.CopyRange: Array.Copy(s, fp + i.A, s, fp + i.D, i.B); break;
					case Op.Const: s[fp + i.D] = (long)i.B << 32 | (uint)i.A; break;
					case Op.GlobalGet: s[fp + i.D] = globals[i.A]; break;
					case Op.GlobalSet: globals[i.D] = s[fp + i.A]; break;
					case Op.TableGet: { int[] items = tables[i.B].Items; s[fp + i.D] = items[Element(s[fp + i.A], items)]; } break;
					case Op.TableSet: { int[] items = tables[i.D].Items; items[Element(s[fp + i.A], items)] = (int)s[fp + i.B]; } break;

					// Memory: the check of the array is the check of the standard, because e is less than 2^33 and a word has 4 bytes.
					case 0x28: case 0x2A: case 0x34: { long e = (uint)s[fp + i.A] + (long)(uint)i.B; s[fp + i.D] = (e & 3) == 0 ? m[(int)(e >> 2)] : Numerics.Load(m, e); } break;
					case 0x35: { long e = (uint)s[fp + i.A] + (long)(uint)i.B; s[fp + i.D] = (uint)((e & 3) == 0 ? m[(int)(e >> 2)] : Numerics.Load(m, e)); } break;
					case 0x29: case 0x2B:
						{
							long e = (uint)s[fp + i.A] + (long)(uint)i.B;
							if ((e & 3) != 0) { s[fp + i.D] = Numerics.LoadLong(m, e); break; }
							int k = (int)(e >> 2);
							s[fp + i.D] = (uint)m[k] | (long)m[k + 1] << 32;
						}
						break;
					case 0x2C: case 0x30: { long e = (uint)s[fp + i.A] + (long)(uint)i.B; s[fp + i.D] = (sbyte)(m[(int)(e >> 2)] >> ((int)e << 3)); } break;
					case 0x2D: case 0x31: { long e = (uint)s[fp + i.A] + (long)(uint)i.B; s[fp + i.D] = (byte)(m[(int)(e >> 2)] >> ((int)e << 3)); } break;
					case 0x2E: case 0x32: { long e = (uint)s[fp + i.A] + (long)(uint)i.B; s[fp + i.D] = (short)((e & 3) == 3 ? Numerics.LoadShort(m, e) : m[(int)(e >> 2)] >> ((int)e << 3)); } break;
					case 0x2F: case 0x33: { long e = (uint)s[fp + i.A] + (long)(uint)i.B; s[fp + i.D] = (ushort)((e & 3) == 3 ? Numerics.LoadShort(m, e) : m[(int)(e >> 2)] >> ((int)e << 3)); } break;
					case 0x36: case 0x38: case 0x3E: { long e = (uint)s[fp + i.A] + (long)(uint)i.D; int x = (int)s[fp + i.B]; if ((e & 3) == 0) m[(int)(e >> 2)] = x; else Numerics.Store(m, e, x); } break;
					case 0x37: case 0x39:
						{
							long e = (uint)s[fp + i.A] + (long)(uint)i.D, x = s[fp + i.B];
							if ((e & 3) != 0) { Numerics.StoreLong(m, e, x); break; }
							int k = (int)(e >> 2);
							m[k + 1] = (int)(x >> 32); m[k] = (int)x;
						}
						break;
					case 0x3A: case 0x3C: { long e = (uint)s[fp + i.A] + (long)(uint)i.D; int k = (int)e << 3 & 31; ref int w = ref m[(int)(e >> 2)]; w = w & ~(0xFF << k) | ((int)s[fp + i.B] & 0xFF) << k; } break;
					case 0x3B: case 0x3D:
						{
							long e = (uint)s[fp + i.A] + (long)(uint)i.D;
							int k = (int)e << 3 & 31, x = (int)s[fp + i.B];
							if (k == 24) { Numerics.StoreShort(m, e, x); break; }
							ref int w = ref m[(int)(e >> 2)];
							w = w & ~(0xFFFF << k) | (x & 0xFFFF) << k;
						}
						break;
					case Op.MemorySize: s[fp + i.D] = m.Length >> 14; break;
					case Op.MemoryGrow: s[fp + i.D] = Grow(f.Home.Main, (uint)s[fp + i.A]); m = f.Home.Main.Words; break;

					case 0x45: s[fp + i.D] = (int)s[fp + i.A] == 0 ? 1 : 0; break;
					case 0x46: s[fp + i.D] = (int)s[fp + i.A] == (int)s[fp + i.B] ? 1 : 0; break;
					case 0x47: s[fp + i.D] = (int)s[fp + i.A] != (int)s[fp + i.B] ? 1 : 0; break;
					case 0x48: s[fp + i.D] = (int)s[fp + i.A] < (int)s[fp + i.B] ? 1 : 0; break;
					case 0x49: s[fp + i.D] = (uint)s[fp + i.A] < (uint)s[fp + i.B] ? 1 : 0; break;
					case 0x4A: s[fp + i.D] = (int)s[fp + i.A] > (int)s[fp + i.B] ? 1 : 0; break;
					case 0x4B: s[fp + i.D] = (uint)s[fp + i.A] > (uint)s[fp + i.B] ? 1 : 0; break;
					case 0x4C: s[fp + i.D] = (int)s[fp + i.A] <= (int)s[fp + i.B] ? 1 : 0; break;
					case 0x4D: s[fp + i.D] = (uint)s[fp + i.A] <= (uint)s[fp + i.B] ? 1 : 0; break;
					case 0x4E: s[fp + i.D] = (int)s[fp + i.A] >= (int)s[fp + i.B] ? 1 : 0; break;
					case 0x4F: s[fp + i.D] = (uint)s[fp + i.A] >= (uint)s[fp + i.B] ? 1 : 0; break;
					case 0x50: s[fp + i.D] = s[fp + i.A] == 0 ? 1 : 0; break;
					case 0x51: s[fp + i.D] = s[fp + i.A] == s[fp + i.B] ? 1 : 0; break;
					case 0x52: s[fp + i.D] = s[fp + i.A] != s[fp + i.B] ? 1 : 0; break;
					case 0x53: s[fp + i.D] = s[fp + i.A] < s[fp + i.B] ? 1 : 0; break;
					case 0x54: s[fp + i.D] = (ulong)s[fp + i.A] < (ulong)s[fp + i.B] ? 1 : 0; break;
					case 0x55: s[fp + i.D] = s[fp + i.A] > s[fp + i.B] ? 1 : 0; break;
					case 0x56: s[fp + i.D] = (ulong)s[fp + i.A] > (ulong)s[fp + i.B] ? 1 : 0; break;
					case 0x57: s[fp + i.D] = s[fp + i.A] <= s[fp + i.B] ? 1 : 0; break;
					case 0x58: s[fp + i.D] = (ulong)s[fp + i.A] <= (ulong)s[fp + i.B] ? 1 : 0; break;
					case 0x59: s[fp + i.D] = s[fp + i.A] >= s[fp + i.B] ? 1 : 0; break;
					case 0x5A: s[fp + i.D] = (ulong)s[fp + i.A] >= (ulong)s[fp + i.B] ? 1 : 0; break;
					case 0x5B: s[fp + i.D] = Bits.Float(s[fp + i.A]) == Bits.Float(s[fp + i.B]) ? 1 : 0; break;
					case 0x5C: s[fp + i.D] = Bits.Float(s[fp + i.A]) != Bits.Float(s[fp + i.B]) ? 1 : 0; break;
					case 0x5D: s[fp + i.D] = Bits.Float(s[fp + i.A]) < Bits.Float(s[fp + i.B]) ? 1 : 0; break;
					case 0x5E: s[fp + i.D] = Bits.Float(s[fp + i.A]) > Bits.Float(s[fp + i.B]) ? 1 : 0; break;
					case 0x5F: s[fp + i.D] = Bits.Float(s[fp + i.A]) <= Bits.Float(s[fp + i.B]) ? 1 : 0; break;
					case 0x60: s[fp + i.D] = Bits.Float(s[fp + i.A]) >= Bits.Float(s[fp + i.B]) ? 1 : 0; break;
					case 0x61: s[fp + i.D] = Bits.Double(s[fp + i.A]) == Bits.Double(s[fp + i.B]) ? 1 : 0; break;
					case 0x62: s[fp + i.D] = Bits.Double(s[fp + i.A]) != Bits.Double(s[fp + i.B]) ? 1 : 0; break;
					case 0x63: s[fp + i.D] = Bits.Double(s[fp + i.A]) < Bits.Double(s[fp + i.B]) ? 1 : 0; break;
					case 0x64: s[fp + i.D] = Bits.Double(s[fp + i.A]) > Bits.Double(s[fp + i.B]) ? 1 : 0; break;
					case 0x65: s[fp + i.D] = Bits.Double(s[fp + i.A]) <= Bits.Double(s[fp + i.B]) ? 1 : 0; break;
					case 0x66: s[fp + i.D] = Bits.Double(s[fp + i.A]) >= Bits.Double(s[fp + i.B]) ? 1 : 0; break;
					case 0x67: s[fp + i.D] = Numerics.LeadingZeros((uint)s[fp + i.A]) - 32; break;
					case 0x68: s[fp + i.D] = Math.Min(32, Numerics.TrailingZeros((uint)s[fp + i.A])); break;
					case 0x69: s[fp + i.D] = Numerics.Ones((uint)s[fp + i.A]); break;
					case 0x6A: s[fp + i.D] = (int)s[fp + i.A] + (int)s[fp + i.B]; break;
					case 0x6B: s[fp + i.D] = (int)s[fp + i.A] - (int)s[fp + i.B]; break;
					case 0x6C: s[fp + i.D] = (int)s[fp + i.A] * (int)s[fp + i.B]; break;
					case 0x6D: case 0x6E: case 0x6F: case 0x70: case 0x7F: case 0x80: case 0x81: case 0x82: s[fp + i.D] = Numerics.Divide(i.Op, s[fp + i.A], s[fp + i.B]); break;
					case 0x71: case 0x83: s[fp + i.D] = s[fp + i.A] & s[fp + i.B]; break;
					case 0x72: case 0x84: s[fp + i.D] = s[fp + i.A] | s[fp + i.B]; break;
					case 0x73: case 0x85: s[fp + i.D] = s[fp + i.A] ^ s[fp + i.B]; break;
					case 0x74: s[fp + i.D] = (int)s[fp + i.A] << (int)s[fp + i.B]; break;
					case 0x75: s[fp + i.D] = (int)s[fp + i.A] >> (int)s[fp + i.B]; break;
					case 0x76: s[fp + i.D] = (int)((uint)s[fp + i.A] >> (int)s[fp + i.B]); break;
					case 0x77: { uint x = (uint)s[fp + i.A]; int k = (int)s[fp + i.B] & 31; s[fp + i.D] = (int)(x << k | x >> (32 - k & 31)); } break;
					case 0x78: { uint x = (uint)s[fp + i.A]; int k = (int)s[fp + i.B] & 31; s[fp + i.D] = (int)(x >> k | x << (32 - k & 31)); } break;
					case 0x79: s[fp + i.D] = Numerics.LeadingZeros((ulong)s[fp + i.A]); break;
					case 0x7A: s[fp + i.D] = Numerics.TrailingZeros((ulong)s[fp + i.A]); break;
					case 0x7B: s[fp + i.D] = Numerics.Ones((ulong)s[fp + i.A]); break;
					case 0x7C: s[fp + i.D] = s[fp + i.A] + s[fp + i.B]; break;
					case 0x7D: s[fp + i.D] = s[fp + i.A] - s[fp + i.B]; break;
					case 0x7E: s[fp + i.D] = s[fp + i.A] * s[fp + i.B]; break;
					case 0x86: s[fp + i.D] = s[fp + i.A] << (int)s[fp + i.B]; break;
					case 0x87: s[fp + i.D] = s[fp + i.A] >> (int)s[fp + i.B]; break;
					case 0x88: s[fp + i.D] = (long)((ulong)s[fp + i.A] >> (int)s[fp + i.B]); break;
					case 0x89: { ulong x = (ulong)s[fp + i.A]; int k = (int)s[fp + i.B] & 63; s[fp + i.D] = (long)(x << k | x >> (64 - k & 63)); } break;
					case 0x8A: { ulong x = (ulong)s[fp + i.A]; int k = (int)s[fp + i.B] & 63; s[fp + i.D] = (long)(x >> k | x << (64 - k & 63)); } break;
					case 0x8B: s[fp + i.D] = (int)s[fp + i.A] & 0x7FFFFFFF; break;
					case 0x8C: s[fp + i.D] = (int)s[fp + i.A] ^ int.MinValue; break;
					case 0x8D: s[fp + i.D] = Bits.Of((float)Math.Ceiling(Bits.Float(s[fp + i.A]))); break;
					case 0x8E: s[fp + i.D] = Bits.Of((float)Math.Floor(Bits.Float(s[fp + i.A]))); break;
					case 0x8F: s[fp + i.D] = Bits.Of((float)Math.Truncate(Bits.Float(s[fp + i.A]))); break;
					case 0x90: s[fp + i.D] = Bits.Of((float)Numerics.Nearest(Bits.Float(s[fp + i.A]))); break;
					case 0x91: s[fp + i.D] = Bits.Of((float)Math.Sqrt(Bits.Float(s[fp + i.A]))); break;
					case 0x92: s[fp + i.D] = Bits.Of((float)(Bits.Float(s[fp + i.A]) + Bits.Float(s[fp + i.B]))); break;
					case 0x93: s[fp + i.D] = Bits.Of((float)(Bits.Float(s[fp + i.A]) - Bits.Float(s[fp + i.B]))); break;
					case 0x94: s[fp + i.D] = Bits.Of((float)(Bits.Float(s[fp + i.A]) * Bits.Float(s[fp + i.B]))); break;
					case 0x95: s[fp + i.D] = Bits.Of((float)(Bits.Float(s[fp + i.A]) / Bits.Float(s[fp + i.B]))); break;
					case 0x96: s[fp + i.D] = Bits.Of((float)Numerics.Min(Bits.Float(s[fp + i.A]), Bits.Float(s[fp + i.B]))); break;
					case 0x97: s[fp + i.D] = Bits.Of((float)Numerics.Max(Bits.Float(s[fp + i.A]), Bits.Float(s[fp + i.B]))); break;
					case 0x98: s[fp + i.D] = (int)s[fp + i.A] & 0x7FFFFFFF | (int)s[fp + i.B] & int.MinValue; break;
					case 0x99: s[fp + i.D] = s[fp + i.A] & long.MaxValue; break;
					case 0x9A: s[fp + i.D] = s[fp + i.A] ^ long.MinValue; break;
					case 0x9B: s[fp + i.D] = Bits.Of(Math.Ceiling(Bits.Double(s[fp + i.A]))); break;
					case 0x9C: s[fp + i.D] = Bits.Of(Math.Floor(Bits.Double(s[fp + i.A]))); break;
					case 0x9D: s[fp + i.D] = Bits.Of(Math.Truncate(Bits.Double(s[fp + i.A]))); break;
					case 0x9E: s[fp + i.D] = Bits.Of(Numerics.Nearest(Bits.Double(s[fp + i.A]))); break;
					case 0x9F: s[fp + i.D] = Bits.Of(Math.Sqrt(Bits.Double(s[fp + i.A]))); break;
					case 0xA0: s[fp + i.D] = Bits.Of(Bits.Double(s[fp + i.A]) + Bits.Double(s[fp + i.B])); break;
					case 0xA1: s[fp + i.D] = Bits.Of(Bits.Double(s[fp + i.A]) - Bits.Double(s[fp + i.B])); break;
					case 0xA2: s[fp + i.D] = Bits.Of(Bits.Double(s[fp + i.A]) * Bits.Double(s[fp + i.B])); break;
					case 0xA3: s[fp + i.D] = Bits.Of(Bits.Double(s[fp + i.A]) / Bits.Double(s[fp + i.B])); break;
					case 0xA4: s[fp + i.D] = Bits.Of(Numerics.Min(Bits.Double(s[fp + i.A]), Bits.Double(s[fp + i.B]))); break;
					case 0xA5: s[fp + i.D] = Bits.Of(Numerics.Max(Bits.Double(s[fp + i.A]), Bits.Double(s[fp + i.B]))); break;
					case 0xA6: s[fp + i.D] = s[fp + i.A] & long.MaxValue | s[fp + i.B] & long.MinValue; break;
					case 0xA8: case 0xA9: s[fp + i.D] = Numerics.Whole(Bits.Float(s[fp + i.A]), i.Op - 0xA8, false); break;
					case 0xAA: case 0xAB: s[fp + i.D] = Numerics.Whole(Bits.Double(s[fp + i.A]), i.Op - 0xAA, false); break;
					case 0xAC: case 0xC4: s[fp + i.D] = (int)s[fp + i.A]; break;
					case 0xAD: s[fp + i.D] = (uint)s[fp + i.A]; break;
					case 0xAE: case 0xAF: s[fp + i.D] = Numerics.Whole(Bits.Float(s[fp + i.A]), i.Op - 0xAC, false); break;
					case 0xB0: case 0xB1: s[fp + i.D] = Numerics.Whole(Bits.Double(s[fp + i.A]), i.Op - 0xAE, false); break;
					case 0xB2: s[fp + i.D] = Bits.Of((float)(int)s[fp + i.A]); break;
					case 0xB3: s[fp + i.D] = Bits.Of((float)(long)(uint)s[fp + i.A]); break;
					case 0xB4: s[fp + i.D] = Bits.Of((float)s[fp + i.A]); break;
					case 0xB5: s[fp + i.D] = Bits.Of(Numerics.ToFloat(s[fp + i.A])); break;
					case 0xB6: s[fp + i.D] = Bits.Of((float)Bits.Double(s[fp + i.A])); break;
					case 0xB7: s[fp + i.D] = Bits.Of((double)(int)s[fp + i.A]); break;
					case 0xB8: s[fp + i.D] = Bits.Of((double)(uint)s[fp + i.A]); break;
					case 0xB9: s[fp + i.D] = Bits.Of((double)s[fp + i.A]); break;
					case 0xBA: s[fp + i.D] = Bits.Of(Numerics.ToDouble(s[fp + i.A])); break;
					case 0xBB: s[fp + i.D] = Bits.Of((double)Bits.Float(s[fp + i.A])); break;
					case 0xC0: case 0xC2: s[fp + i.D] = (sbyte)s[fp + i.A]; break;
					case 0xC1: case 0xC3: s[fp + i.D] = (short)s[fp + i.A]; break;
					case 0x100: case 0x101: case 0x104: case 0x105: { int k = i.Op - 0x100; s[fp + i.D] = Numerics.Whole(Bits.Float(s[fp + i.A]), k >> 1 | k & 1, true); } break;
					case 0x102: case 0x103: case 0x106: case 0x107: { int k = i.Op - 0x102; s[fp + i.D] = Numerics.Whole(Bits.Double(s[fp + i.A]), k >> 1 | k & 1, true); } break;

					case Op.DataDrop: f.Home.DataLengths[i.D] = 0; break;
					case Op.ElemDrop: f.Home.Elements[i.D] = new int[0]; break;
					case Op.TableSize: s[fp + i.D] = tables[i.A].Items.Length; break;
					case Op.MemoryInit: case Op.MemoryCopy: case Op.MemoryFill: case Op.TableInit: case Op.TableCopy: case Op.TableGrow: case Op.TableFill:
						Range(i.Op, i.D, fp + i.A, i.B, f.Home);
						break;

					case Op.BrIfCompare + 0: if ((int)s[fp + i.A] == (int)s[fp + i.B]) pc = i.D; break;
					case Op.BrIfCompare + 1: if ((int)s[fp + i.A] != (int)s[fp + i.B]) pc = i.D; break;
					case Op.BrIfCompare + 2: if ((int)s[fp + i.A] < (int)s[fp + i.B]) pc = i.D; break;
					case Op.BrIfCompare + 3: if ((uint)s[fp + i.A] < (uint)s[fp + i.B]) pc = i.D; break;
					case Op.BrIfCompare + 4: if ((int)s[fp + i.A] > (int)s[fp + i.B]) pc = i.D; break;
					case Op.BrIfCompare + 5: if ((uint)s[fp + i.A] > (uint)s[fp + i.B]) pc = i.D; break;
					case Op.BrIfCompare + 6: if ((int)s[fp + i.A] <= (int)s[fp + i.B]) pc = i.D; break;
					case Op.BrIfCompare + 7: if ((uint)s[fp + i.A] <= (uint)s[fp + i.B]) pc = i.D; break;
					case Op.BrIfCompare + 8: if ((int)s[fp + i.A] >= (int)s[fp + i.B]) pc = i.D; break;
					case Op.BrIfCompare + 9: if ((uint)s[fp + i.A] >= (uint)s[fp + i.B]) pc = i.D; break;
					case Op.BrIfCompareConst + 0: if ((int)s[fp + i.A] == i.B) pc = i.D; break;
					case Op.BrIfCompareConst + 1: if ((int)s[fp + i.A] != i.B) pc = i.D; break;
					case Op.BrIfCompareConst + 2: if ((int)s[fp + i.A] < i.B) pc = i.D; break;
					case Op.BrIfCompareConst + 3: if ((uint)s[fp + i.A] < (uint)i.B) pc = i.D; break;
					case Op.BrIfCompareConst + 4: if ((int)s[fp + i.A] > i.B) pc = i.D; break;
					case Op.BrIfCompareConst + 5: if ((uint)s[fp + i.A] > (uint)i.B) pc = i.D; break;
					case Op.BrIfCompareConst + 6: if ((int)s[fp + i.A] <= i.B) pc = i.D; break;
					case Op.BrIfCompareConst + 7: if ((uint)s[fp + i.A] <= (uint)i.B) pc = i.D; break;
					case Op.BrIfCompareConst + 8: if ((int)s[fp + i.A] >= i.B) pc = i.D; break;
					case Op.BrIfCompareConst + 9: if ((uint)s[fp + i.A] >= (uint)i.B) pc = i.D; break;
					case Op.AddConst: s[fp + i.D] = (int)s[fp + i.A] + i.B; break;
					case Op.ShlConst: s[fp + i.D] = (int)s[fp + i.A] << i.B; break;
					case Op.ShrSConst: s[fp + i.D] = (int)s[fp + i.A] >> i.B; break;
					case Op.ShrUConst: s[fp + i.D] = (int)((uint)s[fp + i.A] >> i.B); break;
					case Op.AndConst: s[fp + i.D] = (int)s[fp + i.A] & i.B; break;
					default:
#if WASM_SIMD
						if (i.Op < Op.FirstSimd) Fail.Invalid("an operation that is not known");
						Simd(ref i, fp, m, ref c[pc]);
						if (i.Op >= Op.TwoInstructions) pc++;
#else
						Fail.Invalid("an operation that is not known");
#endif
						break;
				}
			}
		}
	}
}
