namespace WasmCore
{
    // The parts that are asked for in the middle of a condition. C# leaves out what a false decides.
    static class With
    {
#if !WASM_NO_EXCEPTIONS
        public const bool Exceptions = true;
#else
        public const bool Exceptions = false;
#endif
#if !WASM_NO_TAIL_CALLS
        public const bool TailCalls = true;
#else
        public const bool TailCalls = false;
#endif
#if !WASM_NO_MEMORIES
        public const bool Memories = true;
#else
        public const bool Memories = false;
#endif
#if !WASM_NO_SIMD
        public const bool Vectors = true;
#else
        public const bool Vectors = false;
#endif
#if !WASM_NO_SNAPSHOTS
        public const bool Snapshots = true;
#else
        public const bool Snapshots = false;
#endif
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        public const bool SavedStarts = true;
#else
        public const bool SavedStarts = false;
#endif
    }

    // The operations as the core numbers them: those of the standard with one byte as they are, those after 0xFC from 0x100 on, those after 0xFD from 0x200 on.
    static partial class Op
    {
        public const int Unreachable = 0x00,
            Nop = 0x01,
            Block = 0x02,
            Loop = 0x03,
            If = 0x04,
            Else = 0x05,
            Throw = 0x08,
            ThrowRef = 0x0A,
            End = 0x0B,
            Br = 0x0C,
            BrIf = 0x0D,
            BrTable = 0x0E,
            Return = 0x0F,
            Call = 0x10,
            CallIndirect = 0x11,
            ReturnCall = 0x12,
            ReturnCallIndirect = 0x13,
            CallRef = 0x14,
            ReturnCallRef = 0x15,
            Drop = 0x1A,
            Select = 0x1B,
            SelectTyped = 0x1C,
            TryTable = 0x1F,
            LocalGet = 0x20,
            LocalSet = 0x21,
            LocalTee = 0x22,
            GlobalGet = 0x23,
            GlobalSet = 0x24,
            TableGet = 0x25,
            TableSet = 0x26,
            FirstLoad = 0x28,
            FirstStore = 0x36,
            LastStore = 0x3E,
            MemorySize = 0x3F,
            MemoryGrow = 0x40,
            I32Const = 0x41,
            I64Const = 0x42,
            F32Const = 0x43,
            F64Const = 0x44,
            I32Eqz = 0x45,
            I32Eq = 0x46,
            I32GeU = 0x4F,
            I64Eqz = 0x50,
            LastPlain = 0xC4,
            RefNull = 0xD0,
            RefIsNull = 0xD1,
            RefFunc = 0xD2,
            RefEq = 0xD3,
            RefAsNonNull = 0xD4,
            BrOnNull = 0xD5,
            BrOnNonNull = 0xD6,
            Saturate = 0x100,
            MemoryInit = 0x108,
            DataDrop = 0x109,
            MemoryCopy = 0x10A,
            MemoryFill = 0x10B,
            TableInit = 0x10C,
            ElemDrop = 0x10D,
            TableCopy = 0x10E,
            TableGrow = 0x10F,
            TableSize = 0x110,
            TableFill = 0x111,
            MemoryDiscard = 0x112,
#if WASM_PROPOSALS
            Add128 = 0x113,
            Sub128 = 0x114,
            MulWideS = 0x115,
            MulWideU = 0x116,
#endif
            // Of the register code only. Those that the main loop runs itself have one byte, in places that WebAssembly leaves free there, and all others more: see Cells.cs.
            BrIfNot = 0x05,
            Copy = 0x20,
            CopyRange = 0x21,
            CopyTwo = 0x22,
            Const = 0x41,
            // C is the upper half of a constant whose lower one is 0; the constant is the next cell.
            ConstHigh = 0x42,
            ConstLong = 0x43,
            // Joined: a comparison of 32 bits and a jump, with two registers (eq ne lt_s lt_u le_s le_u) or with a register and a constant (eq ne lt_s lt_u ge_s ge_u); arithmetic with a constant.
            BrIfCompare = 0xC5,
            BrIfCompareConst = 0xCB,
            // A constant added to a register, and a jump.
            AddBr = 0xD1,
            AddConst = 0xD2,
            ShlConst = 0xD3,
            ShrSConst = 0xD4,
            ShrUConst = 0xD5,
            AndConst = 0xD6,
            // With a constant, and the number of the global in 12 bits.
            GlobalGetAdd = 0x06,
            GlobalSetAdd = 0x07,
            // A register, and another one shifted by a constant, which stands above its number in C.
            AddShifted = 0x09,
            UseMemory = 0xE3,
            // A paused call goes on.
            GoOn = 0xE4,
            Saturated = 0xE8,
            // Two cells: see Compiler.Emit.
            Rare = 0xE0,
            // Between the window and a register behind it.
            CopyIn = 0xE1,
            CopyOut = 0xFF, // The last number: see Run.
            // Joined as well: a comparison of 64 bits and a jump (eq ne lt_s lt_u le_s le_u). From BrIfAnd on the one with the next number jumps in the other case: when two registers have a bit in common, in 32 bits and in 64, when a register has one of a constant, when one of 64 bits is not 0.
            BrIfCompareLong = 0xF0,
            BrIfAnd = 0xF6,
            BrIfAndLong = 0xF8,
            BrIfAndConst = 0xFA,
            BrIfLong = 0xFC,
            // The frame of a function: a call and the copy of its last argument; a global variable and a register get the sum of the global and a constant; a global gets the sum of a register and a constant, and the function returns.
            CallCopy = 0xD7,
            GlobalMove = 0xD8,
            GlobalSetReturn = 0xD9,
            // A load from a sum: a register and a constant, 32 bits, 64, 8 without a sign; a register and another one shifted, as AddShifted has it, 32 bits, 64, 16 without a sign. And 32 bits from a register shifted by 2 and an offset.
            LoadSum = 0xDA,
            LoadSumLong = 0xDB,
            LoadSumByte = 0xDC,
            LoadShifted = 0xDD,
            LoadShiftedLong = 0xDE,
            LoadShiftedShort = 0xDF,
            LoadWord = 0xE2,
            // For memories of another kind: see Memories.cs.
            Narrow = 0x139,
            CheckPlace = 0x13A,
            NotNull = 0x13B,
#if !WASM_NO_GC
            // Those after 0xFB from here on. Some have a second one behind them, with sign and without, or for null too.
            StructNew = 0x140,
            StructNewDefault = 0x141,
            StructGet = 0x142,
            StructSet = 0x145,
            ArrayNew = 0x146,
            ArrayNewDefault = 0x147,
            ArrayNewFixed = 0x148,
            ArrayNewData = 0x149,
            ArrayNewElem = 0x14A,
            ArrayGet = 0x14B,
            ArraySet = 0x14E,
            ArrayLen = 0x14F,
            ArrayFill = 0x150,
            ArrayCopy = 0x151,
            ArrayInitData = 0x152,
            ArrayInitElem = 0x153,
            RefTest = 0x154,
            RefCast = 0x156,
            BrOnCast = 0x158,
            BrOnCastFail = 0x159,
            ConvertExtern = 0x15A,
            ConvertAny = 0x15B,
            RefI31 = 0x15C,
            I31GetS = 0x15D,
            I31GetU = 0x15E,
            FuncNew = 0x15F,
            // Of the register code only: a field or element of 8 bits with sign, without, 16 bits with sign, without, 32, 64, 128; writing a field of up to 32, 64, 128 bits, an element of 8, 16, 32, 64, 128.
            FieldGet = 0x160,
            FieldSet = 0x168,
            ElementGet = 0x170,
            ElementSet = 0x178,
#endif
            FirstSimd = 0x200,
            // With vectors: both halves of a register.
            CopyWide = 0x300,
            CopyRangeWide = 0x301,
            SelectWide = 0x302,
            GlobalGetWide = 0x303,
            GlobalSetWide = 0x304,
            // Added to an operation that has more numbers behind it.
            TwoInstructions = 0x400;

        // For each operation from I32Eqz on, and then for the eight conversions that saturate: '0' and in its bits what it takes (1, 2), what it gives (4, 8) and whether it takes two (16).
        // The types are in the order i32, i64, f32, f64. tools/tables.py writes the texts.
        const string Plain =
            "0@@@@@@@@@@1AAAAAAAAAABBBBBBCCCCCC000@@@@@@@@@@@@@@@555EEEEEEEEEEEEEEE:::::::JJJJJJJ???????OOOOOOO122334466778899;<<==>278=0055522336677";

        // The same for loads and stores: the type (1, 2) and the logarithm of the bytes (4, 8).
        const string Accesses = "8=:?00441155998=:?04159";

        public static int Signature(int op)
        {
            return (op >= Saturate ? Plain[op - Saturate + LastPlain - I32Eqz + 1] : Plain[op - I32Eqz]) - '0';
        }

        public static int Access(int op)
        {
            return Accesses[op - FirstLoad] - '0';
        }
    }

    // An operation of two cells: what to do, the register of the result or the length of a jump, and two registers or a constant. Another one of these can stand behind it with more numbers.
    struct Ins
    {
        public int Op,
            D,
            A,
            B;
    }
}
