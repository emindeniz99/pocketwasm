//! One function, instruction by instruction.
use crate::fail;
use crate::module::Made;
use crate::plan::{Kind, Shape};
use std::collections::BTreeSet;
use wasm_encoder::reencode::{Reencode, RoundtripReencoder};
use wasm_encoder::{Function, HeapType as NewHeap, Instruction as I, MemArg, ValType as V};
use wasmparser::types::TypesRef;
use wasmparser::{BlockType, Catch, CompositeInnerType, FuncValidator, FunctionBody, HeapType, Operator as O, RefType, StorageType, ValType, ValidatorResources, AbstractHeapType as H};

#[derive(PartialEq, Clone, Copy)]
enum Of { Block, Loop, If, TryTable, Try, Caught, Skipped }

struct Frame {
    of: Of,
    /// Where a jump to it goes, and to where an exception inside goes, as the number of blocks that were open.
    label: u32,
    handler: Option<u32>,
    dead: bool,
    catches: Vec<Catch>,
    /// The exception that an old catch has caught, and how many blocks its clause opened.
    caught: Vec<u32>,
    clause: bool,
    set: usize, // how many variables had been set
}

pub struct Body<'m, 'a> {
    m: &'m mut Made<'a>,
    types: Option<TypesRef<'m>>,
    pub out: Vec<I<'a>>,
    depth: u32,
    frames: Vec<Frame>,
    trap: u32,
    exit: u32,
    top: u32,
    parameters: usize,
    results: Vec<V>,
    /// The variables: where each begins, and the types of the new ones.
    places: Vec<(u32, Vec<V>, bool)>, // the last: a reference whose first value is null
    pub new: Vec<V>,
    free: Vec<(V, Vec<u32>, usize)>,
    set: Vec<bool>,
    order: Vec<usize>,
    early: BTreeSet<usize>, // read before they were set
    fresh: Vec<usize>, // where all variables begin again
    me: u32,
    /// The number of a vector operation: a function for it has that as its name.
    vector: Option<u32>,
    narrowed: bool,
    /// Where the code for an instruction begins, and the place of that in the old module.
    marks: Vec<(usize, u64)>,
}

pub fn mem(offset: u32, align: u32) -> MemArg { MemArg { offset: offset as u64, align, target: wasm_encoder::MemArgTarget::Memory(0), ordering: None } }

pub fn zero(t: V) -> I<'static> {
    match t { V::I32 => I::I32Const(0), V::I64 => I::I64Const(0), V::F32 => I::F32Const(0f32.into()), V::F64 => I::F64Const(0f64.into()), V::Ref(r) => I::RefNull(r.heap_type), V::V128 => fail("SIMD is not known here yet") }
}

impl<'m, 'a> Body<'m, 'a> {
    pub fn new(m: &'m mut Made<'a>, types: Option<TypesRef<'m>>, me: u32) -> Self {
        Body { m, types, out: vec![], depth: 0, frames: vec![], trap: 0, exit: 0, top: 0, parameters: 0, results: vec![], places: vec![], new: vec![], free: vec![], set: vec![], order: vec![], early: BTreeSet::new(), fresh: vec![], me, vector: None, narrowed: false, marks: vec![] }
    }

    fn i(&mut self, i: I<'a>) { self.out.push(i) }
    fn n(&mut self, n: i32) { self.i(I::I32Const(n)) }
    fn get(&mut self, l: u32) { self.i(I::LocalGet(l)) }

    fn open(&mut self, i: I<'a>) -> u32 { self.i(i); self.depth += 1; self.depth }
    fn close(&mut self) { self.i(I::End); self.depth -= 1 }
    fn to(&self, label: u32) -> u32 { self.depth - label }
    fn trap_if(&mut self) { let t = self.to(self.trap); self.i(I::BrIf(t)) }

    /// A variable for this instruction only.
    fn spare(&mut self, t: V) -> u32 {
        let k = match self.free.iter().position(|f| f.0 == t) { Some(k) => k, None => { self.free.push((t, vec![], 0)); self.free.len() - 1 } };
        if self.free[k].2 == self.free[k].1.len() { let l = self.keep(t); self.free[k].1.push(l) }
        self.free[k].2 += 1;
        self.free[k].1[self.free[k].2 - 1]
    }
    fn keep(&mut self, t: V) -> u32 { self.new.push(t); self.new.len() as u32 - 1 }

    /// Takes the value on top, as an instruction that gives it again.
    fn take(&mut self, t: V) -> I<'a> {
        if matches!(self.out.last(), Some(I::LocalGet(_) | I::I32Const(_) | I::I64Const(_) | I::F32Const(_) | I::F64Const(_) | I::GlobalGet(_))) { let i = self.out.pop().unwrap(); if let I::LocalGet(l) = i { self.busy(l) } return i }
        let l = self.spare(t);
        self.i(I::LocalSet(l));
        I::LocalGet(l)
    }
    /// A spare variable of the instruction before still has its value, so this one takes others.
    fn busy(&mut self, l: u32) {
        for (_, list, used) in &mut self.free { if let Some(k) = list[*used..].iter().position(|&x| x == l) { list.swap(*used, *used + k); *used += 1 } }
    }
    /// The same, but in a variable.
    fn hold(&mut self, t: V) -> u32 {
        if let Some(I::LocalGet(l)) = self.out.last() { let l = *l; self.out.pop(); self.busy(l); return l }
        let l = self.spare(t);
        self.i(I::LocalSet(l));
        l
    }
    fn take_all(&mut self, t: &[V]) -> Vec<I<'a>> { let mut r: Vec<I<'a>> = t.iter().rev().map(|&t| self.take(t)).collect(); r.reverse(); r }
    fn put(&mut self, i: &I<'a>) { self.i(i.clone()) }

    fn function(&mut self, name: &str) { let f = self.m.runtime(name); self.i(I::Call(f)) }

    fn low(&self, t: ValType) -> Vec<V> { self.m.plan.low(t) }
    fn operand(&self, v: &FuncValidator<ValidatorResources>, depth: usize) -> ValType {
        match v.get_operand_type(depth) { Some(Some(t)) => t, _ => ValType::I32 }
    }

    /// Where an exception goes from the frame with this number.
    fn handler(&self, from: usize) -> u32 { self.frames[..from].iter().rev().find_map(|f| f.handler).unwrap_or(self.exit) }

    fn check(&mut self, throws: bool) {
        if !throws { return }
        let h = self.to(self.handler(self.frames.len()));
        let tag = self.m.tag();
        self.i(I::GlobalGet(tag));
        self.i(I::BrIf(h));
    }

    fn jump(&self, relative: u32) -> u32 { self.to(self.frames[self.frames.len() - 1 - relative as usize].label) }

    fn dead(&mut self) { self.frames.last_mut().unwrap().dead = true }

    fn frame(&mut self, of: Of, label: u32) -> &mut Frame {
        self.frames.push(Frame { of, label, handler: None, dead: false, catches: vec![], caught: vec![], clause: false, set: self.order.len() });
        self.frames.last_mut().unwrap()
    }

    fn assigned(&mut self, l: usize) { if !self.set[l] { self.set[l] = true; self.order.push(l) } }
    fn forget(&mut self, from: usize) { for l in self.order.split_off(from) { self.set[l] = false } }

    pub fn run(mut self, body: &FunctionBody<'a>, v: &mut FuncValidator<ValidatorResources>, signature: u32, old: u32) -> (Function, Vec<(u32, u64)>) {
        let types = self.types.unwrap();
        let CompositeInnerType::Func(ty) = types[types.core_type_at_in_module(old)].composite_type.inner.clone() else { unreachable!() };
        self.results = self.m.plan.types[signature as usize].1.clone();
        for &t in ty.params() { self.variable(t, true) }
        self.parameters = self.new.len();
        let throws = self.m.plan.throws[self.me as usize];
        let escapes = self.m.plan.escapes[self.me as usize] || self.m.plan.facts[self.me as usize].tries;
        let selves = self.m.plan.facts[self.me as usize].selves;
        let mut locals = body.get_binary_reader();
        v.read_locals(&mut locals).unwrap();
        for i in ty.params().len() as u32..v.len_locals() { let t = v.get_local_type(i).unwrap(); self.variable(t, false) }
        self.trap = self.open(I::Block(wasm_encoder::BlockType::Empty));
        if throws || escapes { self.exit = self.open(I::Block(wasm_encoder::BlockType::Empty)) }
        self.fresh.push(self.out.len());
        if selves { self.top = self.open(I::Loop(wasm_encoder::BlockType::Empty)); self.fresh.push(self.out.len()) }
        self.frame(Of::Block, 0);
        let mut reader = body.get_operators_reader().unwrap();
        while !self.frames.is_empty() {
            let at = reader.original_position();
            let op = reader.read().unwrap();
            for f in &mut self.free { f.2 = 0 }
            self.vector = self.m.vector_at(at);
            self.marks.push((self.out.len(), at));
            self.operator(&op, Some(v));
            v.op(at, &op).unwrap_or_else(|e| fail(&e.to_string()));
        }
        if selves { self.close() }
        if throws || escapes {
            self.close();
            for t in self.results.clone() { self.i(zero(t)) }
            self.i(I::Return);
        }
        self.close();
        self.i(I::Unreachable);
        self.i(I::End);
        self.finish(selves)
    }

    fn variable(&mut self, t: ValType, given: bool) {
        let low = self.low(t);
        let null = low.len() == 1 && low[0] == V::I32 && matches!(t, ValType::Ref(_));
        self.places.push((self.new.len() as u32, low.clone(), null));
        self.new.extend(low);
        self.set.push(given);
    }

    /// Puts the first values of the variables in front, those that are read before they are set.
    fn finish(mut self, selves: bool) -> (Function, Vec<(u32, u64)>) {
        for (k, at) in std::mem::take(&mut self.fresh).into_iter().enumerate().rev() {
            let mut first = vec![];
            for &l in &self.early {
                let (from, types, null) = &self.places[l];
                if *null && !(selves && k == 0) { first.push(I::I32Const(-1)); first.push(I::LocalSet(*from)) }
                else if k == 1 { for (j, &t) in types.iter().enumerate() { first.push(zero(t)); first.push(I::LocalSet(from + j as u32)) } }
            }
            for m in &mut self.marks { if m.0 >= at { m.0 += first.len() } }
            self.out.splice(at..at, first);
        }
        let mut f = Function::new_with_locals_types(self.new[self.parameters..].iter().copied());
        let mut places = vec![];
        let mut next = self.marks.iter().peekable();
        for (k, i) in self.out.iter().enumerate() {
            // Of several that begin here only the last one has code.
            while let Some(&&(at, old)) = next.peek() { if at > k { break } if at == k { if places.last().is_some_and(|&(n, _)| n == f.byte_len() as u32) { places.pop(); } places.push((f.byte_len() as u32, old)) } next.next(); }
            f.instruction(i);
        }
        (f, places)
    }

    pub fn set_globals(&mut self, g: usize) { if let (true, ValType::Ref(r)) = (self.m.plan.globals[g].outer, self.m.plan.globals[g].ty) { self.outside(r) } for g in self.m.plan.globals[g].to.clone().into_iter().rev() { self.i(I::GlobalSet(g)) } }
    pub fn show(&mut self, g: u32) {
        let Some(&to) = self.m.plan.shown.get(&g) else { return };
        let g = &self.m.plan.globals[g as usize];
        let (from, ValType::Ref(t)) = (g.to[0], g.ty) else { unreachable!() };
        self.i(I::GlobalGet(from));
        self.outside(t);
        self.i(I::GlobalSet(to));
    }
    pub fn shown(&self) -> Vec<u32> { let mut v: Vec<u32> = self.m.plan.shown.keys().copied().collect(); v.sort(); v }
    pub fn emit(&mut self, op: &O<'a>) { for f in &mut self.free { f.2 = 0 } self.vector = None; self.operator(op, None) }
    pub fn is_segment(&self, e: u32) -> bool { self.m.plan.segments.contains_key(&e) }
    /// Whether so many bytes from there on are in a memory from the start.
    pub fn fits(&self, memory: u32, at: Option<u64>, n: u64) -> bool { at.and_then(|at| at.checked_add(n)).is_some_and(|end| end <= self.m.plan.memories[memory as usize].bytes()) }
    /// An array for a table or a segment at the start, into a global. Its elements follow, and nothing collects before.
    pub fn list(&mut self, g: u32, number: i32, n: u32) { self.emit(&O::Nop); let p = self.make_array(&I::I32Const(n as i32), 2); self.first(p); self.n(-1); self.n(n as i32); self.function("fill2"); self.ready(p, number); self.i(I::GlobalSet(g)) }
    pub fn segment_global(&self, e: u32) -> u32 { self.m.segment(e) }
    pub fn table_global(&self, t: u32) -> u32 { self.m.plan.tables[t as usize].array.unwrap() }
    pub fn is_reference(&self, t: RefType) -> bool { self.m.plan.is_reference(StorageType::Val(ValType::Ref(t))) }
    pub fn slot(&self, f: u32) -> u32 { self.m.plan.slots[&f] }
    pub fn held(&mut self) -> u32 { let l = self.keep(V::I32); self.i(I::LocalSet(l)); l }

    /// Code without variables of its own, such as the first value of a global.
    pub fn constant(&mut self, e: &wasmparser::ConstExpr<'a>) {
        for op in e.get_operators_reader() {
            let op = op.unwrap();
            self.vector = if let O::V128Const { .. } = op { Some(12) } else { None };
            for f in &mut self.free { f.2 = 0 }
            if !matches!(op, O::End) { self.operator(&op, None) }
        }
    }

    fn block(&mut self, b: BlockType) -> (Vec<V>, Vec<V>) { self.m.plan.block(b) }

    fn throw(&mut self, from: usize) { let h = self.to(self.handler(from)); self.i(I::Br(h)); self.dead() }

    /// Lets the exception fall that is on the way, after its values are read.
    fn clear(&mut self) { let t = self.m.tag(); self.n(0); self.i(I::GlobalSet(t)) }

    fn payload(&mut self, tag: u32) { for s in self.m.plan.tag_slots[tag as usize].clone() { let g = self.m.payload(s); self.i(I::GlobalGet(g)) } }
    fn whole(&mut self) { let t = self.m.tag(); self.i(I::GlobalGet(t)); for s in 0..self.m.plan.payload.len() { let g = self.m.payload(s); self.i(I::GlobalGet(g)) } }

    fn dispatch(&mut self, catches: &[Catch]) {
        for c in catches {
            let (tag, whole, label) = match *c { Catch::One { tag, label } => (Some(tag), false, label), Catch::OneRef { tag, label } => (Some(tag), true, label), Catch::All { label } => (None, false, label), Catch::AllRef { label } => (None, true, label) };
            let t = self.m.tag();
            if let Some(tag) = tag {
                self.open(I::Block(wasm_encoder::BlockType::Empty));
                self.i(I::GlobalGet(t));
                let number = self.m.tag_number(tag);
                self.i(number);
                self.i(I::I32Ne);
                self.i(I::BrIf(0));
                self.payload(tag);
            }
            if whole { self.whole() }
            self.clear();
            let to = self.jump(label);
            self.i(I::Br(to));
            if tag.is_none() { return }
            self.close();
        }
        let h = self.to(self.handler(self.frames.len()));
        self.i(I::Br(h));
    }

    fn call(&mut self, f: u32) {
        let to = self.m.functions[f as usize];
        self.i(I::Call(to));
        self.check(self.m.plan.throws[f as usize]);
    }

    fn type_of(&self, t: u32) -> u32 { self.m.plan.list[t as usize].low }

    fn wide(&self, memory: u32) -> bool { self.m.plan.memories[memory as usize].ty.memory64 }
    fn address(&self, memory: u32) -> V { if self.wide(memory) { V::I64 } else { V::I32 } }

    /// The place of an access as a number of 32 bits, when all of its bytes are there. piece() has the rest of it.
    fn place(&mut self, m: &wasmparser::MemArg, size: u32) -> I<'a> {
        let k = target(m);
        let at = self.take(self.address(k));
        let p = &self.m.plan.memories[k as usize];
        let (limit, wide, first, most) = (p.limit, p.ty.memory64, p.bytes(), p.most);
        let end = m.offset.saturating_add(size as u64);
        if let Some(limit) = limit {
            if end > most { self.n(1); self.trap_if() }
            else if wide {
                if end > first { self.long_limit(limit); self.i(I::I64Const(end as i64)); self.i(I::I64LtU); self.trap_if() }
                self.put(&at); self.long_limit(limit); self.i(I::I64Const(end as i64)); self.i(I::I64Sub); self.i(I::I64GtU); self.trap_if()
            } else if end <= first {
                self.put(&at); self.i(I::GlobalGet(limit)); self.n(end as i32); self.i(I::I32Sub); self.i(I::I32GtU); self.trap_if()
            } else {
                self.put(&at); self.i(I::I64ExtendI32U); self.i(I::I64Const(end as i64)); self.i(I::I64Add); self.long_limit(limit); self.i(I::I64GtU); self.trap_if()
            }
        } else if wide {
            if end > 1 << 32 { self.n(1); self.trap_if() }
            self.put(&at); self.i(I::I64Const(u32::MAX as i64)); self.i(I::I64GtU); self.trap_if()
        }
        if !wide { return at }
        self.put(&at);
        self.i(I::I32WrapI64);
        I::LocalGet(self.hold(V::I32))
    }
    /// Whether the memory is the only one, so that the engine looks if an access is in it.
    fn as_before(&self, m: &wasmparser::MemArg) -> bool { let p = &self.m.plan.memories[target(m) as usize]; p.limit.is_none() && !p.ty.memory64 }
    /// The same for one that reads once: the place is on the stack after it.
    fn place_on_top(&mut self, m: &wasmparser::MemArg, size: u32) { if !self.as_before(m) { let at = self.place(m, size); self.put(&at) } }
    /// next: how far behind the place of the instruction. What does not fit here cannot be there, and place() has ended or the engine will.
    fn piece(&self, m: &wasmparser::MemArg, next: u32, align: u32) -> MemArg {
        mem(m.offset.saturating_add((next + self.m.plan.memories[target(m) as usize].base) as u64).min(u32::MAX as u64) as u32, align)
    }
    fn long_limit(&mut self, limit: u32) { self.i(I::GlobalGet(limit)); self.i(I::I64ExtendI32U) }

    fn access(&mut self, op: &O<'a>) {
        let (m, value) = access(op).unwrap();
        if self.as_before(&m) { return self.plain(op) }
        let value = value.map(|t| self.take(t));
        let at = self.place(&m, 1 << m.max_align);
        self.put(&at);
        if let Some(v) = value { self.put(&v) }
        struct Moved(MemArg);
        impl Reencode for Moved {
            type Error = std::convert::Infallible;
            fn mem_arg(&mut self, _: wasmparser::MemArg) -> Result<MemArg, wasm_encoder::reencode::Error<Self::Error>> { Ok(self.0) }
        }
        let to = self.piece(&m, 0, m.align as u32);
        self.i(Moved(to).instruction(op.clone()).unwrap());
    }

    /// Whether n bytes from a place on are there. The place comes as one of the only memory.
    fn part(&mut self, k: u32, at: &I<'a>, n: &I<'a>, long: bool) {
        let p = &self.m.plan.memories[k as usize];
        let (limit, wide) = (p.limit, p.ty.memory64);
        if limit.is_none() && !wide { return }
        self.put(at); if !wide { self.i(I::I64ExtendI32U) }
        self.put(n); if !long { self.i(I::I64ExtendI32U) }
        match limit { Some(l) => self.long_limit(l), None => { self.i(I::MemorySize(0)); self.i(I::I64ExtendI32U); self.i(I::I64Const(16)); self.i(I::I64Shl) } }
        self.function("part");
    }
    fn moved(&mut self, k: u32, at: &I<'a>) {
        self.put(at);
        if self.wide(k) { self.i(I::I32WrapI64) }
        let base = self.m.plan.memories[k as usize].base;
        if base > 0 { self.n(base as i32); self.i(I::I32Add) }
    }
    fn short(&mut self, n: &I<'a>, long: bool) { self.put(n); if long { self.i(I::I32WrapI64) } }

    /// The numbers of a table that has 64 bits, as others have them.
    fn narrow(&mut self, op: &O<'a>) -> bool {
        let wide = |t: u32| self.m.plan.tables[t as usize].ty.table64;
        let element = |t: u32| self.m.plan.low_ref(self.m.plan.tables[t as usize].ty.element_type);
        let (t, long, none): (u32, bool, Vec<V>) = match *op {
            O::TableGet { table } | O::TableSize { table } | O::TableSet { table } | O::TableGrow { table } | O::TableFill { table } | O::TableInit { table, .. } => (table, wide(table), vec![]),
            O::CallIndirect { table_index, .. } | O::ReturnCallIndirect { table_index, .. } => (table_index, wide(table_index), vec![]),
            O::TableCopy { dst_table, src_table } => (dst_table, wide(dst_table) || wide(src_table), vec![]),
            _ => return false,
        };
        if !long || self.narrowed { return false }
        let number = |t: u32| if wide(t) { V::I64 } else { V::I32 };
        let list: Vec<V> = match *op {
            O::TableGet { .. } | O::CallIndirect { .. } | O::ReturnCallIndirect { .. } => vec![V::I64],
            O::TableSet { .. } => [vec![V::I64], element(t)].concat(),
            O::TableGrow { .. } => [element(t), vec![V::I64]].concat(),
            O::TableFill { .. } => [vec![V::I64], element(t), vec![V::I64]].concat(),
            O::TableInit { .. } => vec![V::I64, V::I32, V::I32],
            O::TableCopy { dst_table: d, src_table: s } => vec![number(d), number(s), if wide(d) && wide(s) { V::I64 } else { V::I32 }],
            _ => none,
        };
        let x = self.take_all(&list);
        for (x, t) in x.iter().zip(&list) {
            self.put(x);
            if *t != V::I64 { continue }
            // More than there can be stays more than there can be.
            self.i(I::I64Const(u32::MAX as i64));
            self.put(x); self.i(I::I64Const(u32::MAX as i64)); self.i(I::I64LtU);
            self.i(I::Select);
            self.i(I::I32WrapI64);
        }
        self.narrowed = true;
        self.operator(op, None);
        self.narrowed = false;
        match op { O::TableSize { .. } => self.i(I::I64ExtendI32U), O::TableGrow { .. } => self.i(I::I64ExtendI32S), _ => {} }
        true
    }

    /// Whether the reference in a variable, which is not null, is of a type. from: what is known of it.
    fn is(&mut self, l: u32, h: HeapType, from: Option<ValType>) {
        let plan = &self.m.plan;
        let number = match from {
            Some(ValType::Ref(r)) => match r.heap_type() { HeapType::Abstract { ty: H::Any | H::Eq | H::I31 | H::Extern, .. } => true, _ => false },
            _ => true,
        };
        let (range, eq) = match h {
            HeapType::Abstract { ty, .. } => match ty {
                H::Any | H::Extern | H::Func => return self.n(1),
                H::None | H::NoExtern | H::NoFunc | H::NoExn => return self.n(0),
                H::I31 => { self.get(l); self.n(1); self.i(I::I32And); return self.i(I::I32Eqz) }
                H::Eq => ((0, 0), true),
                H::Struct => (plan.structs, false),
                H::Array => (plan.arrays, false),
                _ => return self.n(1),
            },
            HeapType::Concrete(i) | HeapType::Exact(i) => {
                let t = &plan.list[i.as_module_index().unwrap() as usize];
                let mut r = plan.ranges[&t.id];
                if matches!(h, HeapType::Exact(_)) { r.1 = 1 }
                if matches!(t.shape, Shape::Function) {
                    let at = self.m.function_types();
                    self.get(l); self.n(2); self.i(I::I32Shl); self.i(I::I32Load(mem(at, 2)));
                    return self.between(r);
                }
                (r, false)
            }
        };
        if number {
            self.get(l); self.n(1); self.i(I::I32And);
            self.i(I::If(wasm_encoder::BlockType::Result(V::I32)));
        }
        self.get(l);
        self.i(I::I32Load(mem(1, 2)));
        if eq { self.n(1); self.i(I::I32Ne) } else { self.between(range) }
        if number { self.i(I::Else); self.n(eq as i32); self.i(I::End) }
    }
    fn between(&mut self, (from, n): (u32, u32)) {
        self.n(from as i32);
        if n == 1 { return self.i(I::I32Eq) }
        self.i(I::I32Sub); self.n(n as i32); self.i(I::I32LtU)
    }
    fn null(&mut self, l: u32) { self.get(l); self.n(-1); self.i(I::I32Eq) }

    /// 1 or 0 on top, for a value that may be null.
    fn test(&mut self, l: u32, h: HeapType, nullable: bool, from: Option<ValType>) {
        let may = !matches!(from, Some(ValType::Ref(r)) if !r.is_nullable());
        if may {
            self.null(l);
            self.i(I::If(wasm_encoder::BlockType::Result(V::I32)));
            self.n(nullable as i32);
            self.i(I::Else);
        }
        self.is(l, h, from);
        if may { self.i(I::End) }
    }

    fn cast(&mut self, h: HeapType, nullable: bool, from: Option<ValType>) {
        let l = self.hold(V::I32);
        if nullable && !matches!(from, Some(ValType::Ref(r)) if !r.is_nullable()) {
            self.i(I::Block(wasm_encoder::BlockType::Empty));
            self.null(l);
            self.i(I::BrIf(0));
            self.is(l, h, from);
            self.i(I::I32Eqz);
            let t = self.to(self.trap) + 1;
            self.i(I::BrIf(t));
            self.i(I::End);
        } else {
            self.test(l, h, false, from);
            self.i(I::I32Eqz);
            self.trap_if();
        }
        self.get(l);
    }

    fn struct_(&self, t: u32) -> Vec<(u32, Vec<V>, StorageType)> { match &self.m.plan.list[t as usize].shape { Shape::Struct(f, _) => f.iter().map(|f| (f.at, f.slots.clone(), f.storage)).collect(), _ => unreachable!() } }
    fn array(&self, t: u32) -> (StorageType, u32, Vec<V>) {
        match &self.m.plan.list[t as usize].shape { Shape::Array(s, shift) => (*s, *shift, match *s { StorageType::Val(t) => self.m.plan.low(t), _ => vec![V::I32] }), _ => unreachable!() }
    }
    fn number(&self, t: u32) -> i32 { let p = &self.m.plan; p.ranges[&p.list[t as usize].id].0 as i32 }

    /// Room for a struct or an array. It gets its type when all that is in it is there.
    fn make(&mut self, t: u32) -> u32 {
        let Shape::Struct(_, size) = self.m.plan.list[t as usize].shape else { unreachable!() };
        if size > 2048 { self.n(size as i32); self.function("large") } else { let at = self.m.plan.base + 4 * class(size); self.n(at as i32); self.function("new") }
        let p = self.spare(V::I32);
        self.i(I::LocalSet(p));
        p
    }
    fn make_array(&mut self, n: &I<'a>, shift: u32) -> u32 {
        self.put(n);
        self.n(shift as i32);
        self.function("array");
        let p = self.spare(V::I32);
        self.i(I::LocalSet(p));
        p
    }
    /// Gives the new object, which is ready now.
    fn ready(&mut self, p: u32, number: i32) { self.get(p); self.n(number); self.i(I::I32Store(mem(1, 2))); self.get(p) }
    fn first(&mut self, p: u32) { self.get(p); self.n(9); self.i(I::I32Add) }

    fn store(&mut self, s: StorageType, t: V, offset: u32) {
        self.i(match (s, t) { (StorageType::I8, _) => I::I32Store8(mem(offset, 0)), (StorageType::I16, _) => I::I32Store16(mem(offset, 1)), (_, V::I32) => I::I32Store(mem(offset, 2)), (_, V::I64) => I::I64Store(mem(offset, 3)), (_, V::F32) => I::F32Store(mem(offset, 2)), (_, V::F64) => I::F64Store(mem(offset, 3)), _ => unreachable!() })
    }
    fn load(&mut self, s: StorageType, t: V, offset: u32, signed: bool) {
        self.i(match (s, t) { (StorageType::I8, _) => if signed { I::I32Load8S(mem(offset, 0)) } else { I::I32Load8U(mem(offset, 0)) }, (StorageType::I16, _) => if signed { I::I32Load16S(mem(offset, 1)) } else { I::I32Load16U(mem(offset, 1)) }, (_, V::I32) => I::I32Load(mem(offset, 2)), (_, V::I64) => I::I64Load(mem(offset, 3)), (_, V::F32) => I::F32Load(mem(offset, 2)), (_, V::F64) => I::F64Load(mem(offset, 3)), _ => unreachable!() })
    }

    /// The place of an element on the stack, without the 9 bytes before the first.
    fn element(&mut self, p: u32, i: &I<'a>, shift: u32) {
        self.put(i); self.get(p); self.i(I::I32Load(mem(5, 2))); self.i(I::I32GeU); self.trap_if();
        self.get(p);
        self.put(i);
        if shift > 0 { self.n(shift as i32); self.i(I::I32Shl) }
        self.i(I::I32Add);
    }

    /// Puts a value into elements that stand together: the place is on the stack.
    fn fill(&mut self, t: V, shift: u32, x: &[I<'a>], n: &I<'a>) {
        for x in x { self.put(x) }
        match t { V::F32 => self.i(I::I32ReinterpretF32), V::F64 => self.i(I::I64ReinterpretF64), _ => {} }
        self.put(n);
        self.function(["fill0", "fill1", "fill2", "fill3", "fill4"][shift as usize]);
    }
    fn fill_first(&mut self, p: u32, s: StorageType, shift: u32, n: &I<'a>) {
        self.first(p);
        let null = matches!(s, StorageType::Val(ValType::Ref(_)));
        self.n(if null { -1 } else { 0 });
        self.put(n);
        if shift > 0 { self.n(shift as i32); self.i(I::I32Shl) }
        self.i(I::MemoryFill(0));
    }
    fn range(&mut self, p: &I<'a>, i: &I<'a>, n: &I<'a>, shift: u32) { self.put(p); self.put(i); self.put(n); self.n(shift as i32); self.function("range") }
    fn shifted(&mut self, n: &I<'a>, shift: u32) { self.put(n); if shift > 0 { self.n(shift as i32); self.i(I::I32Shl) } }

    fn table(&self, t: u32) -> (Option<u32>, Option<u32>) { let t = &self.m.plan.tables[t as usize]; (t.to, t.array) }
    /// Between the number of a function or a value of the game inside and how a table of the engine has it.
    fn inside(&mut self, t: RefType) { match self.m.plan.kind(t.heap_type()) { Kind::Function if self.m.plan.functions => self.function("function_in"), Kind::Extern if self.m.plan.objects => self.function("in"), _ => {} } }
    fn outside(&mut self, t: RefType) { match self.m.plan.kind(t.heap_type()) { Kind::Function if self.m.plan.functions => self.function("function_out"), Kind::Extern if self.m.plan.objects => self.function("out"), _ => {} } }

    fn variables(&mut self, l: usize, how: u8) {
        let (from, types, _) = self.places[l].clone();
        let n = types.len() as u32;
        if how == 0 { if !self.set[l] { self.early.insert(l); } } else { self.assigned(l) }
        if n == 1 { return self.i(match how { 0 => I::LocalGet(from), 1 => I::LocalSet(from), _ => I::LocalTee(from) }) }
        if how != 0 { for j in (0..n).rev() { self.i(I::LocalSet(from + j)) } }
        if how != 1 { for j in 0..n { self.i(I::LocalGet(from + j)) } }
    }

    fn return_(&mut self) { self.i(I::Return); self.dead() }

    /// Leaves the arguments where the function that called this one finds them, which then goes on with the next.
    fn escape(&mut self, signature: u32, slot: Option<u32>, table: Option<u32>) {
        let (p, _) = self.m.plan.types[signature as usize].clone();
        let target = if slot.is_none() { Some(self.take(V::I32)) } else { None };
        for (k, _) in p.iter().enumerate().rev() { let g = self.m.argument(&p, k); self.i(I::GlobalSet(g)) }
        let (to, which) = self.m.tail();
        match slot { Some(s) => self.n(s as i32 + 1), None => { self.put(&target.unwrap()); self.n(1); self.i(I::I32Add); let l = self.hold(V::I32); self.get(l); self.i(I::I32Eqz); self.trap_if(); self.get(l) } }
        self.i(I::GlobalSet(to));
        let n = self.m.bounce(signature, table);
        self.n(n as i32);
        self.i(I::GlobalSet(which));
        let e = self.to(self.exit);
        self.i(I::Br(e));
        self.dead();
    }

    fn operator(&mut self, op: &O<'a>, v: Option<&FuncValidator<ValidatorResources>>) {
        // What cannot be reached is left out.
        if let Some(f) = self.frames.last() {
            if f.dead || f.of == Of::Skipped {
                match op {
                    O::Block { .. } | O::Loop { .. } | O::If { .. } | O::TryTable { .. } | O::Try { .. } => { self.frame(Of::Skipped, 0); return }
                    O::End | O::Delegate { .. } if f.of == Of::Skipped => { self.frames.pop(); return }
                    O::End | O::Delegate { .. } => {}
                    O::Else | O::Catch { .. } | O::CatchAll if f.of != Of::Skipped => {}
                    _ => return,
                }
            }
        }
        if self.narrow(op) { return }
        let one = |s: &Self, d: usize| v.map(|v| s.operand(v, d));
        match *op {
            O::Nop => {}
            O::Unreachable => { self.i(I::Unreachable); self.dead() }
            O::Block { blockty } | O::Loop { blockty } | O::If { blockty } => {
                let (p, r) = self.block(blockty);
                let b = self.m.plan.encoded(&p, &r);
                let (i, of) = match op { O::Block { .. } => (I::Block(b), Of::Block), O::Loop { .. } => (I::Loop(b), Of::Loop), _ => (I::If(b), Of::If) };
                let l = self.open(i);
                self.frame(of, l);
            }
            O::Else => { let set = self.frames.last().unwrap().set; self.forget(set); self.i(I::Else); self.frames.last_mut().unwrap().dead = false }
            O::TryTable { ref try_table } => {
                let (p, r) = self.block(try_table.ty);
                let b = self.m.plan.encoded(&p, &r);
                let l = self.open(I::Block(b));
                let b = self.m.plan.encoded(&p, &[]);
                let h = self.open(I::Block(b));
                let catches = try_table.catches.clone();
                let f = self.frame(Of::TryTable, l);
                f.handler = Some(h);
                f.catches = catches;
            }
            O::Try { blockty } => {
                let (p, r) = self.block(blockty);
                let b = self.m.plan.encoded(&p, &r);
                let l = self.open(I::Block(b));
                let b = self.m.plan.encoded(&p, &[]);
                let h = self.open(I::Block(b));
                self.frame(Of::Try, l).handler = Some(h);
            }
            O::Catch { .. } | O::CatchAll => {
                let set = self.frames.last().unwrap().set;
                self.forget(set);
                let f = self.frames.last().unwrap();
                let (label, dead, first) = (f.label, f.dead, f.of == Of::Try);
                if !dead { let l = self.to(label); self.i(I::Br(l)) }
                self.close();
                if first {
                    let mut caught = vec![self.keep(V::I32)];
                    for t in self.m.plan.payload.clone() { caught.push(self.keep(t)) }
                    self.whole();
                    for &l in caught.iter().rev() { self.i(I::LocalSet(l)) }
                    self.clear();
                    let f = self.frames.last_mut().unwrap();
                    f.caught = caught;
                    f.of = Of::Caught;
                    f.handler = None;
                }
                let caught = self.frames.last().unwrap().caught.clone();
                self.open(I::Block(wasm_encoder::BlockType::Empty));
                if let O::Catch { tag_index } = *op {
                    self.get(caught[0]);
                    let n = self.m.tag_number(tag_index);
                    self.i(n);
                    self.i(I::I32Ne);
                    self.i(I::BrIf(0));
                    for s in self.m.plan.tag_slots[tag_index as usize].clone() { self.get(caught[1 + s]) }
                }
                let f = self.frames.last_mut().unwrap();
                f.clause = true;
                f.dead = false;
            }
            O::Delegate { relative_depth } => {
                let set = self.frames.last().unwrap().set;
                self.forget(set);
                let f = self.frames.pop().unwrap();
                if !f.dead { self.i(I::Br(1)) }
                self.close();
                // As if it came from inside of the frame that it names, which is counted from outside of this one.
                let from = self.frames.len() - relative_depth as usize;
                let h = self.to(self.handler(from));
                self.i(I::Br(h));
                self.close();
            }
            O::Rethrow { relative_depth } => {
                let caught = self.frames[self.frames.len() - 1 - relative_depth as usize].caught.clone();
                self.again(&caught);
                self.throw(self.frames.len());
            }
            O::End => {
                let f = self.frames.pop().unwrap();
                self.forget(f.set);
                match f.of {
                    Of::TryTable => {
                        if !f.dead { self.i(I::Br(1)) }
                        self.close();
                        self.dispatch(&f.catches);
                        self.close();
                    }
                    Of::Try => {
                        // Without a clause: what is thrown goes on.
                        if !f.dead { self.i(I::Br(1)) }
                        self.close();
                        let h = self.to(self.handler(self.frames.len()));
                        self.i(I::Br(h));
                        self.close();
                    }
                    Of::Caught => {
                        if !f.dead { self.i(I::Br(1)) }
                        self.close();
                        self.again(&f.caught);
                        let h = self.to(self.handler(self.frames.len()));
                        self.i(I::Br(h));
                        self.close();
                    }
                    _ if self.frames.is_empty() => if !f.dead { self.i(I::Return) },
                    _ => self.close(),
                }
            }
            O::Throw { tag_index } => {
                let own = self.m.plan.tag_slots[tag_index as usize].clone();
                for &s in own.iter().rev() { let g = self.m.payload(s); self.i(I::GlobalSet(g)) }
                if self.m.plan.keeps {
                    // What stands there from another exception may be gone long ago, and the collector would follow it.
                    for s in 0..self.m.plan.payload.len() { if self.m.plan.payload_references[s] && !own.contains(&s) { let g = self.m.payload(s); self.n(0); self.i(I::GlobalSet(g)) } }
                }
                let n = self.m.tag_number(tag_index);
                self.i(n);
                let t = self.m.tag();
                self.i(I::GlobalSet(t));
                self.throw(self.frames.len());
            }
            O::ThrowRef => {
                for s in (0..self.m.plan.payload.len()).rev() { let g = self.m.payload(s); self.i(I::GlobalSet(g)) }
                let t = self.m.tag();
                self.i(I::GlobalSet(t)); self.i(I::GlobalGet(t)); self.i(I::I32Eqz); self.trap_if();
                self.throw(self.frames.len());
            }
            O::Br { relative_depth } => { let l = self.jump(relative_depth); self.i(I::Br(l)); self.dead() }
            O::BrIf { relative_depth } => { let l = self.jump(relative_depth); self.i(I::BrIf(l)) }
            O::BrTable { ref targets } => {
                let l: Vec<u32> = targets.targets().map(|t| self.jump(t.unwrap())).collect();
                let d = self.jump(targets.default());
                self.i(I::BrTable(l.into(), d));
                self.dead();
            }
            O::Return => self.return_(),
            O::Call { function_index } => self.call(function_index),
            O::CallIndirect { type_index, table_index } => {
                let t = self.type_of(type_index);
                self.indirect(t, type_index, table_index);
                self.check(self.m.plan.type_throws[t as usize]);
            }
            O::CallRef { type_index } => {
                let t = self.type_of(type_index);
                let table = self.m.function_table();
                self.i(I::CallIndirect { type_index: t, table_index: table });
                self.check(self.m.plan.type_throws[t as usize]);
            }
            O::ReturnCall { function_index: f } => {
                if f == self.me {
                    let n = self.parameters;
                    for l in (0..n as u32).rev() { self.i(I::LocalSet(l)) }
                    let l = self.to(self.top);
                    self.i(I::Br(l));
                    return self.dead();
                }
                let plan = &self.m.plan;
                if plan.escapes[self.me as usize] && plan.group[f as usize] == plan.group[self.me as usize] {
                    let (s, t) = (plan.slots[&f], plan.list[plan.signatures[f as usize] as usize].low);
                    return self.escape(t, Some(s), None);
                }
                let to = self.m.functions[f as usize];
                self.i(I::Call(to));
                self.last(self.m.plan.throws[f as usize]);
            }
            O::ReturnCallIndirect { type_index, .. } | O::ReturnCallRef { type_index } => {
                let t = self.type_of(type_index);
                let plan = &self.m.plan;
                if let O::ReturnCallIndirect { table_index, .. } = *op {
                    if plan.escapes[self.me as usize] && plan.group[plan.signatures.len() + t as usize] == plan.group[self.me as usize] {
                        match self.table(table_index) {
                            (Some(n), _) if self.m.twins.contains_key(&n) => return self.escape(t, None, Some(n)),
                            // Nobody knows which function stands there, so this one stays on the stack.
                            (Some(_), _) => {}
                            _ => { self.number_in(t, type_index, table_index); return self.escape(t, None, None) }
                        }
                    }
                    self.indirect(t, type_index, table_index);
                } else {
                    if plan.escapes[self.me as usize] && plan.group[plan.signatures.len() + t as usize] == plan.group[self.me as usize] { return self.escape(t, None, None) }
                    let table = self.m.function_table();
                    self.i(I::CallIndirect { type_index: t, table_index: table });
                }
                self.last(self.m.plan.type_throws[t as usize]);
            }
            O::Drop => for _ in 0..one(self, 0).map_or(1, |t| self.low(t).len()) { self.i(I::Drop) },
            O::Select | O::TypedSelect { .. } => {
                let t = match *op { O::TypedSelect { ty } => Some(ty), _ => one(self, 1) };
                let low = t.map_or(vec![V::I32], |t| self.low(t));
                if low.len() == 1 {
                    match low[0] { V::Ref(_) => self.i(I::TypedSelect(low[0])), _ => self.i(I::Select) }
                } else {
                    let c = self.take(V::I32);
                    let b = self.take_all(&low);
                    let a = self.take_all(&low);
                    for (x, y) in a.iter().zip(&b) { self.put(x); self.put(y); self.put(&c); self.i(I::Select) }
                }
            }
            O::LocalGet { local_index } => self.variables(local_index as usize, 0),
            O::LocalSet { local_index } => self.variables(local_index as usize, 1),
            O::LocalTee { local_index } => self.variables(local_index as usize, 2),
            O::GlobalGet { global_index } => {
                for g in self.m.plan.globals[global_index as usize].to.clone() { self.i(I::GlobalGet(g)) }
                let g = &self.m.plan.globals[global_index as usize];
                if let (true, ValType::Ref(r)) = (g.outer, g.ty) { self.inside(r) }
            }
            O::GlobalSet { global_index } => { self.set_globals(global_index as usize); self.show(global_index) }

            O::RefNull { hty } => self.nothing(hty),
            O::RefIsNull => {
                let low = one(self, 0).map_or(vec![V::I32], |t| self.low(t));
                if let V::Ref(_) = low[0] { return self.i(I::RefIsNull) }
                for _ in 1..low.len() { self.i(I::Drop) }
                if low.len() > 1 || self.exception(one(self, 0)) { return self.i(I::I32Eqz) }
                self.n(-1); self.i(I::I32Eq)
            }
            O::RefFunc { function_index } => {
                if self.m.plan.functions { let s = self.m.plan.slots[&function_index]; self.n(s as i32) } else { let f = self.m.in_tables.get(&function_index).copied().unwrap_or(self.m.functions[function_index as usize]); self.i(I::RefFunc(f)) }
            }
            O::RefEq => self.i(I::I32Eq),
            O::RefAsNonNull => {
                let t = one(self, 0);
                let low = t.map_or(vec![V::I32], |t| self.low(t));
                let x = self.take_all(&low);
                self.put(&x[0]);
                self.is_nothing(t, low[0]);
                self.trap_if();
                for x in &x { self.put(x) }
            }
            O::BrOnNull { relative_depth } | O::BrOnNonNull { relative_depth } => {
                let t = one(self, 0);
                let low = t.map_or(vec![V::I32], |t| self.low(t));
                let x = self.take_all(&low);
                let non = matches!(op, O::BrOnNonNull { .. });
                if non { for x in &x { self.put(x) } }
                self.put(&x[0]);
                self.is_nothing(t, low[0]);
                if non { self.i(I::I32Eqz) }
                let l = self.jump(relative_depth);
                self.i(I::BrIf(l));
                for x in &x { if non { self.i(I::Drop) } else { self.put(x) } }
            }
            O::RefTestNonNull { hty } | O::RefTestNullable { hty } => { let from = one(self, 0); let l = self.hold(V::I32); self.test(l, hty, matches!(op, O::RefTestNullable { .. }), from) }
            O::RefCastNonNull { hty } | O::RefCastNullable { hty } => { let from = one(self, 0); self.cast(hty, matches!(op, O::RefCastNullable { .. }), from) }
            O::BrOnCast { relative_depth, to_ref_type, .. } | O::BrOnCastFail { relative_depth, to_ref_type, .. } => {
                let from = one(self, 0);
                let l = self.hold(V::I32);
                self.get(l);
                self.test(l, to_ref_type.heap_type(), to_ref_type.is_nullable(), from);
                if matches!(op, O::BrOnCastFail { .. }) { self.i(I::I32Eqz) }
                let d = self.jump(relative_depth);
                self.i(I::BrIf(d));
            }
            O::RefI31 => { self.n(1); self.i(I::I32Shl) }
            O::I31GetS | O::I31GetU => {
                let l = self.hold(V::I32);
                self.get(l); self.n(1); self.i(I::I32And); self.trap_if();
                self.get(l); self.n(1);
                self.i(if matches!(op, O::I31GetS) { I::I32ShrS } else { I::I32ShrU });
            }
            O::AnyConvertExtern | O::ExternConvertAny => {}

            O::StructNew { struct_type_index: t } => {
                let fields = self.struct_(t);
                let slots: Vec<V> = fields.iter().flat_map(|f| f.1.clone()).collect();
                let x = self.take_all(&slots);
                let p = self.make(t);
                let mut k = 0;
                for (at, slots, s) in fields { let mut at = at; for t in slots { self.get(p); self.put(&x[k]); self.store(s, t, at + 1); at += bytes(t); k += 1 } }
                self.ready(p, self.number(t));
            }
            O::StructNewDefault { struct_type_index: t } => {
                let fields = self.struct_(t);
                let p = self.make(t);
                for (at, slots, s) in fields { let mut at = at; let null = matches!(s, StorageType::Val(ValType::Ref(_))) && slots.len() == 1; for t in slots { self.get(p); if null { self.n(-1) } else { self.i(zero(t)) } self.store(s, t, at + 1); at += bytes(t) } }
                self.ready(p, self.number(t));
            }
            O::StructGet { struct_type_index: t, field_index: f } | O::StructGetS { struct_type_index: t, field_index: f } | O::StructGetU { struct_type_index: t, field_index: f } => {
                let (mut at, slots, s) = self.struct_(t)[f as usize].clone();
                let signed = matches!(op, O::StructGetS { .. });
                if slots.len() == 1 { return self.load(s, slots[0], at + 1, signed) }
                let p = self.hold(V::I32);
                for t in slots { self.get(p); self.load(s, t, at + 1, signed); at += bytes(t) }
            }
            O::StructSet { struct_type_index: t, field_index: f } => {
                let (mut at, slots, s) = self.struct_(t)[f as usize].clone();
                if slots.len() == 1 { return self.store(s, slots[0], at + 1) }
                let x = self.take_all(&slots);
                let p = self.hold(V::I32);
                for (t, x) in slots.iter().zip(&x) { self.get(p); self.put(x); self.store(s, *t, at + 1); at += bytes(*t) }
            }
            O::ArrayNew { array_type_index: t } => {
                let (_, shift, low) = self.array(t);
                let n = self.take(V::I32);
                let x = self.take_all(&low);
                let k = self.number(t);
                let p = self.make_array(&n, shift);
                self.first(p);
                self.fill(low[0], shift, &x, &n);
                self.ready(p, k);
            }
            O::ArrayNewDefault { array_type_index: t } => {
                let (s, shift, _) = self.array(t);
                let n = self.take(V::I32);
                let k = self.number(t);
                let p = self.make_array(&n, shift);
                self.fill_first(p, s, shift, &n);
                self.ready(p, k);
            }
            O::ArrayNewFixed { array_type_index: t, array_size } => {
                let (s, shift, low) = self.array(t);
                let x = self.take_all(&low.repeat(array_size as usize));
                let k = self.number(t);
                let p = self.make_array(&I::I32Const(array_size as i32), shift);
                for (j, x) in x.iter().enumerate() { self.get(p); self.put(x); self.store(s, low[j % low.len()], 9 + if low.len() > 1 { 8 * j as u32 } else { (j as u32) << shift }) }
                self.ready(p, k);
            }
            O::ArrayNewData { array_type_index: t, array_data_index: d } => {
                let (_, shift, _) = self.array(t);
                let n = self.take(V::I32);
                let from = self.take(V::I32);
                let k = self.number(t);
                let p = self.make_array(&n, shift);
                self.first(p);
                self.put(&from);
                self.shifted(&n, shift);
                self.i(I::MemoryInit { mem: 0, data_index: d });
                self.ready(p, k);
            }
            O::ArrayNewElem { array_type_index: t, array_elem_index: e } => {
                let g = self.m.segment(e);
                let n = self.take(V::I32);
                let from = self.take(V::I32);
                self.range(&I::GlobalGet(g), &from, &n, 2);
                let a = self.spare(V::I32);
                self.i(I::LocalSet(a));
                let k = self.number(t);
                let p = self.make_array(&n, 2);
                self.first(p); self.get(a); self.shifted(&n, 2);
                self.i(I::MemoryCopy { src_mem: 0, dst_mem: 0 });
                self.ready(p, k);
            }
            O::ArrayGet { array_type_index: t } | O::ArrayGetS { array_type_index: t } | O::ArrayGetU { array_type_index: t } => {
                let (s, shift, low) = self.array(t);
                let i = self.take(V::I32);
                let p = self.hold(V::I32);
                self.element(p, &i, shift);
                if low.len() == 1 { return self.load(s, low[0], 9, matches!(op, O::ArrayGetS { .. })) }
                let l = self.hold(V::I32);
                for k in 0..2 { self.get(l); self.load(s, low[0], 9 + 8 * k, false) }
            }
            O::ArraySet { array_type_index: t } => {
                let (s, shift, low) = self.array(t);
                let x = self.take_all(&low);
                let i = self.take(V::I32);
                let p = self.hold(V::I32);
                self.element(p, &i, shift);
                if low.len() == 1 { self.put(&x[0]); return self.store(s, low[0], 9) }
                let l = self.hold(V::I32);
                for k in 0..2 { self.get(l); self.put(&x[k]); self.store(s, low[k], 9 + 8 * k as u32) }
            }
            O::ArrayLen => self.i(I::I32Load(mem(5, 2))),
            O::ArrayFill { array_type_index: t } => {
                let (_, shift, low) = self.array(t);
                let n = self.take(V::I32);
                let x = self.take_all(&low);
                let i = self.take(V::I32);
                let p = self.take(V::I32);
                self.range(&p, &i, &n, shift);
                self.fill(low[0], shift, &x, &n);
            }
            O::ArrayCopy { array_type_index_dst: t, .. } => {
                let (_, shift, _) = self.array(t);
                let n = self.take(V::I32);
                let si = self.take(V::I32);
                let s = self.take(V::I32);
                let di = self.take(V::I32);
                let d = self.take(V::I32);
                self.range(&d, &di, &n, shift);
                self.range(&s, &si, &n, shift);
                self.shifted(&n, shift);
                self.i(I::MemoryCopy { src_mem: 0, dst_mem: 0 });
            }
            O::ArrayInitData { array_type_index: t, array_data_index: data_index } => {
                let (_, shift, _) = self.array(t);
                let n = self.take(V::I32);
                let from = self.take(V::I32);
                let i = self.take(V::I32);
                let p = self.take(V::I32);
                self.range(&p, &i, &n, shift);
                self.put(&from);
                self.shifted(&n, shift);
                self.i(I::MemoryInit { mem: 0, data_index });
            }
            O::ArrayInitElem { array_elem_index: e, .. } => {
                let g = self.m.segment(e);
                self.from_segment(g);
            }

            O::TableGet { table } => match self.table(table) {
                (Some(t), _) => { self.i(I::TableGet(t)); let r = self.m.plan.tables[table as usize].ty.element_type; self.inside(r) }
                (_, Some(g)) => { let i = self.take(V::I32); let l = self.spare(V::I32); self.i(I::GlobalGet(g)); self.i(I::LocalSet(l)); self.element(l, &i, 2); self.i(I::I32Load(mem(9, 2))) }
                _ => unreachable!(),
            },
            O::TableSet { table } => match self.table(table) {
                (Some(t), _) => { let r = self.m.plan.tables[table as usize].ty.element_type; self.outside(r); self.i(I::TableSet(t)) }
                (_, Some(g)) => { let x = self.take(V::I32); let i = self.take(V::I32); let l = self.spare(V::I32); self.i(I::GlobalGet(g)); self.i(I::LocalSet(l)); self.element(l, &i, 2); self.put(&x); self.i(I::I32Store(mem(9, 2))) }
                _ => unreachable!(),
            },
            O::TableSize { table } => match self.table(table) { (Some(t), _) => self.i(I::TableSize(t)), (_, Some(g)) => { self.i(I::GlobalGet(g)); self.i(I::I32Load(mem(5, 2))) } _ => unreachable!() },
            O::TableGrow { table } => {
                let ty = self.m.plan.tables[table as usize].ty;
                match self.table(table) {
                    (Some(t), _) => { let n = self.take(V::I32); self.outside(ty.element_type); self.put(&n); self.i(I::TableGrow(t)) }
                    (_, Some(g)) => {
                        let n = self.take(V::I32);
                        let x = self.take(V::I32);
                        let p = self.spare(V::I32);
                        self.i(I::GlobalGet(g)); self.put(&x); self.put(&n); self.n(ty.maximum.unwrap_or(10000000).min(10000000) as i32); self.function("longer"); self.i(I::LocalTee(p));
                        self.n(-1); self.i(I::I32Eq);
                        self.i(I::If(wasm_encoder::BlockType::Result(V::I32)));
                        self.n(-1);
                        self.i(I::Else);
                        self.i(I::GlobalGet(g)); self.i(I::I32Load(mem(5, 2))); self.get(p); self.i(I::GlobalSet(g));
                        self.i(I::End);
                    }
                    _ => unreachable!(),
                }
            }
            O::TableFill { table } => match self.table(table) {
                (Some(t), _) => { let n = self.take(V::I32); let r = self.m.plan.tables[table as usize].ty.element_type; self.outside(r); self.put(&n); self.i(I::TableFill(t)) }
                (_, Some(g)) => { let n = self.take(V::I32); let x = self.take(V::I32); let i = self.take(V::I32); self.range(&I::GlobalGet(g), &i, &n, 2); self.put(&x); self.put(&n); self.function("fill2") }
                _ => unreachable!(),
            },
            O::TableCopy { dst_table, src_table } => match (self.table(dst_table), self.table(src_table)) {
                ((Some(d), _), (Some(s), _)) => self.i(I::TableCopy { src_table: s, dst_table: d }),
                ((_, Some(dg)), (_, Some(sg))) => {
                    let n = self.take(V::I32); let si = self.take(V::I32); let di = self.take(V::I32);
                    self.range(&I::GlobalGet(dg), &di, &n, 2); self.range(&I::GlobalGet(sg), &si, &n, 2); self.shifted(&n, 2);
                    self.i(I::MemoryCopy { src_mem: 0, dst_mem: 0 });
                }
                (to, from) => {
                    // One is an array of the module, and the other one the engine's.
                    let (table, array) = (to.0.or(from.0).unwrap(), to.1.or(from.1).unwrap());
                    let n = self.take(V::I32); let si = self.take(V::I32); let di = self.take(V::I32);
                    let (i, j) = if to.0.is_some() { (&di, &si) } else { (&si, &di) };
                    // A copy onto itself looks only whether the places are there.
                    self.put(i); self.put(i); self.put(&n); self.i(I::TableCopy { src_table: table, dst_table: table });
                    let (at, k) = (self.spare(V::I32), self.spare(V::I32));
                    self.range(&I::GlobalGet(array), j, &n, 2); self.i(I::LocalSet(at));
                    self.put(&n); self.i(I::LocalSet(k));
                    let r = self.m.plan.tables[dst_table as usize].ty.element_type;
                    let empty = wasm_encoder::BlockType::Empty;
                    self.i(I::Block(empty)); self.i(I::Loop(empty));
                    self.get(k); self.i(I::I32Eqz); self.i(I::BrIf(1));
                    self.get(k); self.n(1); self.i(I::I32Sub); self.i(I::LocalSet(k));
                    if to.0.is_some() { self.put(i); self.get(k); self.i(I::I32Add) }
                    self.get(at); self.get(k); self.n(2); self.i(I::I32Shl); self.i(I::I32Add);
                    if to.0.is_some() { self.i(I::I32Load(mem(0, 2))); self.outside(r); self.i(I::TableSet(table)) }
                    else { self.put(i); self.get(k); self.i(I::I32Add); self.i(I::TableGet(table)); self.inside(r); self.i(I::I32Store(mem(0, 2))) }
                    self.i(I::Br(0)); self.i(I::End); self.i(I::End);
                }
            },
            O::TableInit { elem_index, table } => match self.table(table) {
                (Some(t), _) => self.i(I::TableInit { elem_index: elem_index + self.m.element_shift, table: t }),
                (_, Some(g)) => {
                    let s = self.m.segment(elem_index);
                    let n = self.take(V::I32); let from = self.take(V::I32); let i = self.take(V::I32);
                    self.range(&I::GlobalGet(g), &i, &n, 2); self.range(&I::GlobalGet(s), &from, &n, 2); self.shifted(&n, 2);
                    self.i(I::MemoryCopy { src_mem: 0, dst_mem: 0 });
                }
                _ => unreachable!(),
            },
            O::ElemDrop { elem_index } => {
                self.i(I::ElemDrop(elem_index + self.m.element_shift));
                if let Some(&g) = self.m.plan.segments.get(&elem_index) { let p = self.make_array(&I::I32Const(0), 2); self.ready(p, 3); self.i(I::GlobalSet(g)) }
            }

            O::MemorySize { mem } => {
                let p = &self.m.plan.memories[mem as usize];
                let (wide, page) = (p.ty.memory64, p.page());
                match p.limit { Some(l) => { self.i(I::GlobalGet(l)); if page > 0 { self.n(page as i32); self.i(I::I32ShrU) } } None => self.i(I::MemorySize(0)) }
                if wide { self.i(I::I64ExtendI32U) }
            }
            O::MemoryGrow { mem } => {
                let p = &self.m.plan.memories[mem as usize];
                if p.limit.is_none() && !p.ty.memory64 { return self.i(I::MemoryGrow(0)) }
                let f = self.m.grow(mem);
                self.i(I::Call(f));
            }
            O::MemoryFill { mem } => {
                let long = self.wide(mem);
                let n = self.take(self.address(mem)); let x = self.take(V::I32); let d = self.take(self.address(mem));
                self.part(mem, &d, &n, long);
                self.moved(mem, &d); self.put(&x); self.short(&n, long);
                self.i(I::MemoryFill(0));
            }
            O::MemoryDiscard { mem } => {
                // Whole pages: the first one from its start, the last one to its end. Memories have whole pages, so there is room.
                let long = self.wide(mem);
                let n = self.take(self.address(mem)); let d = self.take(self.address(mem));
                self.part(mem, &d, &n, long);
                let page = 1i32 << self.m.plan.memories[mem as usize].ty.page_size_log2.unwrap_or(16);
                let from = self.spare(V::I32);
                self.moved(mem, &d); self.i(I::LocalTee(from)); self.n(-page); self.i(I::I32And);
                self.n(0);
                self.get(from); self.short(&n, long); self.i(I::I32Add); self.n(page - 1); self.i(I::I32Add); self.n(-page); self.i(I::I32And);
                self.get(from); self.n(-page); self.i(I::I32And); self.i(I::I32Sub);
                self.i(I::MemoryFill(0));
            }
            O::MemoryInit { data_index, mem } => {
                let n = self.take(V::I32); let x = self.take(V::I32); let d = self.take(self.address(mem));
                self.part(mem, &d, &n, false);
                self.moved(mem, &d); self.put(&x); self.put(&n);
                self.i(I::MemoryInit { mem: 0, data_index });
            }
            O::MemoryCopy { dst_mem, src_mem } => {
                let long = self.wide(dst_mem) && self.wide(src_mem);
                let n = self.take(if long { V::I64 } else { V::I32 }); let x = self.take(self.address(src_mem)); let d = self.take(self.address(dst_mem));
                self.part(dst_mem, &d, &n, long);
                self.part(src_mem, &x, &n, long);
                self.moved(dst_mem, &d); self.moved(src_mem, &x); self.short(&n, long);
                self.i(I::MemoryCopy { src_mem: 0, dst_mem: 0 });
            }
            O::I64Add128 => self.function("add128"),
            O::I64Sub128 => self.function("sub128"),
            O::I64MulWideS => self.function("mul_wide_s"),
            O::I64MulWideU => self.function("mul_wide_u"),
            O::AtomicFence { .. } => {}
            O::MemoryAtomicNotify { .. } | O::MemoryAtomicWait32 { .. } | O::MemoryAtomicWait64 { .. } => self.wait(op),
            _ if self.vector.is_some() => self.vector(op),
            _ => if access(op).is_some() { self.access(op) } else if let Some((kind, form, m)) = atomic(op) { self.atomic(kind, form, &m) } else { self.plain(op) },
        }
    }

    /// The place of an atomic access, which traps when it is not a multiple of its size. The memories of the module begin at multiples of 65,536.
    fn aligned(&mut self, m: &wasmparser::MemArg, size: u32) -> I<'a> {
        let at = self.place(m, size);
        if size > 1 {
            self.put(&at);
            let more = m.offset as u32 & (size - 1);
            if more > 0 { self.n(more as i32); self.i(I::I32Add) }
            self.n(size as i32 - 1); self.i(I::I32And); self.trap_if()
        }
        at
    }

    /// An atomic load, store or change. A store of the core runs one thing at a time, so it is as good as the ordinary ones in a row.
    fn atomic(&mut self, kind: u32, form: usize, m: &wasmparser::MemArg) {
        // Whole, and then as many bits as the name says, without sign.
        let (t, log) = [(V::I32, 2), (V::I64, 3), (V::I32, 0), (V::I32, 1), (V::I64, 0), (V::I64, 1), (V::I64, 2)][form];
        let long = t == V::I64;
        let new = if kind > 0 { Some(self.take(t)) } else { None };
        let expected = if kind == 8 { Some(self.take(t)) } else { None };
        let at = self.aligned(m, 1 << log);
        let a = self.piece(m, 0, log);
        let load = match form { 0 => I::I32Load(a), 1 => I::I64Load(a), 2 => I::I32Load8U(a), 3 => I::I32Load16U(a), 4 => I::I64Load8U(a), 5 => I::I64Load16U(a), _ => I::I64Load32U(a) };
        let store = match form { 0 => I::I32Store(a), 1 => I::I64Store(a), 2 => I::I32Store8(a), 3 => I::I32Store16(a), 4 => I::I64Store8(a), 5 => I::I64Store16(a), _ => I::I64Store32(a) };
        let Some(new) = new else { self.put(&at); return self.i(load) };
        if kind == 1 { self.put(&at); self.put(&new); return self.i(store) }
        let old = self.spare(t);
        self.put(&at); self.i(load); self.i(I::LocalSet(old));
        if let Some(e) = expected {
            self.put(&e);
            if form > 1 { let mask = (1u64 << (8 << log)) - 1; if long { self.i(I::I64Const(mask as i64)); self.i(I::I64And) } else { self.n(mask as i32); self.i(I::I32And) } }
            self.get(old); self.i(if long { I::I64Eq } else { I::I32Eq });
            self.i(I::If(wasm_encoder::BlockType::Empty)); self.put(&at); self.put(&new); self.i(store); self.i(I::End);
            return self.get(old)
        }
        self.put(&at);
        if kind < 7 { self.get(old) }
        self.put(&new);
        match (kind, long) {
            (2, false) => self.i(I::I32Add), (3, false) => self.i(I::I32Sub), (4, false) => self.i(I::I32And), (5, false) => self.i(I::I32Or), (6, false) => self.i(I::I32Xor),
            (2, true) => self.i(I::I64Add), (3, true) => self.i(I::I64Sub), (4, true) => self.i(I::I64And), (5, true) => self.i(I::I64Or), (6, true) => self.i(I::I64Xor),
            _ => {}
        }
        self.i(store);
        self.get(old);
    }

    /// Only the game can stop a call and wake it: its function lower.wait gets the place, how long, how many to wake, and whether it is a wait. All that can be said without it the module says itself.
    fn wait(&mut self, op: &O<'a>) {
        let (m, size, time) = match *op { O::MemoryAtomicWait32 { memarg: m } => (m, 4, true), O::MemoryAtomicWait64 { memarg: m } => (m, 8, true), O::MemoryAtomicNotify { memarg: m } => (m, 4, false), _ => unreachable!() };
        let shared = self.m.plan.memories[target(&m) as usize].ty.shared;
        let time = if time { Some(self.take(V::I64)) } else { None };
        let x = self.take(if size == 8 { V::I64 } else { V::I32 });
        if time.is_some() && !shared {
            // It is a trap in any case.
            self.i(I::Drop); self.n(1); self.trap_if();
            return self.n(0)
        }
        let at = self.aligned(&m, size);
        let a = self.piece(&m, 0, size.ilog2());
        // The engine looks whether the place is in the memory.
        self.put(&at); self.i(if size == 8 { I::I64Load(a) } else { I::I32Load(a) });
        let number = wasm_encoder::BlockType::Result(V::I32);
        let Some(time) = time else {
            self.i(I::Drop);
            if !self.m.plan.waits || !shared { return self.n(0) }
            self.put(&at); self.n(a.offset as i32); self.i(I::I32Add);
            self.i(I::I64Const(0)); self.put(&x); self.n(0);
            return self.function("wait")
        };
        self.put(&x); self.i(if size == 8 { I::I64Ne } else { I::I32Ne });
        self.i(I::If(number)); self.n(1); self.i(I::Else);
        self.put(&time); self.i(I::I64Eqz);
        self.i(I::If(number)); self.n(2); self.i(I::Else);
        self.put(&at); self.n(a.offset as i32); self.i(I::I32Add);
        self.put(&time); self.n(0); self.n(1);
        self.function("wait");
        self.i(I::End); self.i(I::End);
    }

    /// A vector is two numbers of 64 bits, the lower lanes first.
    fn vector(&mut self, op: &O<'a>) {
        let pair = [V::I64, V::I64];
        let code = self.vector.unwrap();
        // The relaxed operations do what an old one does, or have a free number. The core has the same list.
        const RELAXED: [u8; 20] = [14, 248, 249, 252, 253, 162, 165, 166, 175, 82, 82, 82, 82, 232, 233, 244, 245, 130, 176, 178];
        let code = if code >= 0x100 { RELAXED[code as usize - 0x100] as u32 } else { code };
        match *op {
            O::V128Const { value } => { let b = value.bytes(); for k in 0..2 { self.i(I::I64Const(i64::from_le_bytes(b[8 * k..8 * k + 8].try_into().unwrap()))) } }
            O::V128Load { memarg: m } => { let at = self.place(&m, 16); for k in 0..2 { self.put(&at); let a = self.piece(&m, 8 * k, 3); self.i(I::I64Load(a)) } }
            O::V128Store { memarg: m } => {
                let x = self.take_all(&pair);
                let at = self.place(&m, 16);
                // The upper half first: when that is not there, nothing is written.
                for k in [1, 0] { self.put(&at); self.put(&x[k as usize]); let a = self.piece(&m, 8 * k, 3); self.i(I::I64Store(a)) }
            }
            O::V128Load8x8S { memarg: m } | O::V128Load8x8U { memarg: m } | O::V128Load16x4S { memarg: m } | O::V128Load16x4U { memarg: m } | O::V128Load32x2S { memarg: m } | O::V128Load32x2U { memarg: m } => {
                self.place_on_top(&m, 8);
                let a = self.piece(&m, 0, 3); self.i(I::I64Load(a));
                self.i(I::I64Const(0));
                // Loads 1 to 6 widen like the operations for the lower half.
                self.function(["135", "137", "167", "169", "199", "201"][code as usize - 1]);
            }
            O::V128Load8Splat { memarg: m } | O::V128Load16Splat { memarg: m } | O::V128Load32Splat { memarg: m } => {
                self.place_on_top(&m, 1 << (code - 7));
                let a = self.piece(&m, 0, code - 7);
                self.i(match code { 7 => I::I32Load8U(a), 8 => I::I32Load16U(a), _ => I::I32Load(a) });
                self.function(["15", "16", "17"][code as usize - 7]);
            }
            O::V128Load64Splat { memarg: m } | O::V128Load64Zero { memarg: m } => {
                self.place_on_top(&m, 8);
                let a = self.piece(&m, 0, 3); self.i(I::I64Load(a));
                if code == 93 { return self.i(I::I64Const(0)) }
                let l = self.hold(V::I64);
                self.get(l); self.get(l);
            }
            O::V128Load32Zero { memarg: m } => { self.place_on_top(&m, 4); let a = self.piece(&m, 0, 2); self.i(I::I64Load32U(a)); self.i(I::I64Const(0)) }
            O::V128Load8Lane { memarg: m, lane } | O::V128Load16Lane { memarg: m, lane } | O::V128Load32Lane { memarg: m, lane } | O::V128Load64Lane { memarg: m, lane } => {
                let x = self.take_all(&pair);
                let at = self.place(&m, 1 << (code - 84));
                self.put(&at);
                let a = self.piece(&m, 0, code - 84);
                self.i(match code { 84 => I::I64Load8U(a), 85 => I::I64Load16U(a), 86 => I::I64Load32U(a), _ => I::I64Load(a) });
                self.replace(x, 8 << (code - 84), lane as u32);
            }
            O::V128Store8Lane { memarg: m, lane } | O::V128Store16Lane { memarg: m, lane } | O::V128Store32Lane { memarg: m, lane } | O::V128Store64Lane { memarg: m, lane } => {
                let x = self.take_all(&pair);
                let at = self.place(&m, 1 << (code - 88));
                self.put(&at);
                self.lane(&x, 8 << (code - 88), lane as u32);
                let a = self.piece(&m, 0, code - 88);
                self.i(match code { 88 => I::I64Store8(a), 89 => I::I64Store16(a), 90 => I::I64Store32(a), _ => I::I64Store(a) });
            }
            O::I8x16Shuffle { lanes } => self.shuffle(lanes),
            O::I8x16ExtractLaneS { lane } | O::I8x16ExtractLaneU { lane } | O::I16x8ExtractLaneS { lane } | O::I16x8ExtractLaneU { lane } | O::I32x4ExtractLane { lane } | O::I64x2ExtractLane { lane } | O::F32x4ExtractLane { lane } | O::F64x2ExtractLane { lane } => {
                let bits = match code { 21 | 22 => 8, 24 | 25 => 16, 27 | 31 => 32, _ => 64 };
                let x = self.take_all(&pair);
                self.lane(&x, bits, lane as u32);
                if bits < 64 { self.i(I::I32WrapI64) }
                match code {
                    21 => self.i(I::I32Extend8S), 24 => self.i(I::I32Extend16S), 22 => { self.n(255); self.i(I::I32And) } 25 => { self.n(65535); self.i(I::I32And) }
                    31 => self.i(I::F32ReinterpretI32), 33 => self.i(I::F64ReinterpretI64), _ => {}
                }
            }
            O::I8x16ReplaceLane { lane } | O::I16x8ReplaceLane { lane } | O::I32x4ReplaceLane { lane } | O::I64x2ReplaceLane { lane } | O::F32x4ReplaceLane { lane } | O::F64x2ReplaceLane { lane } => {
                let (bits, t) = match code { 23 => (8, V::I32), 26 => (16, V::I32), 28 => (32, V::I32), 30 => (64, V::I64), 32 => (32, V::F32), _ => (64, V::F64) };
                let new = self.take(t);
                let x = self.take_all(&pair);
                self.put(&new);
                match t { V::F32 => self.i(I::I32ReinterpretF32), V::F64 => self.i(I::I64ReinterpretF64), _ => {} }
                if bits < 64 { self.i(I::I64ExtendI32U) }
                if bits < 32 { self.i(I::I64Const((1 << bits) - 1)); self.i(I::I64And) }
                self.replace(x, bits, lane as u32);
            }
            O::V128Not => { let x = self.take_all(&pair); for x in &x { self.put(x); self.i(I::I64Const(-1)); self.i(I::I64Xor) } }
            O::V128And | O::V128AndNot | O::V128Or | O::V128Xor | O::I64x2Add | O::I64x2Sub | O::I64x2Mul => {
                let y = self.take_all(&pair);
                let x = self.take_all(&pair);
                for k in 0..2 {
                    self.put(&x[k]); self.put(&y[k]);
                    if code == 79 { self.i(I::I64Const(-1)); self.i(I::I64Xor) }
                    self.i(match code { 78 | 79 => I::I64And, 80 => I::I64Or, 81 => I::I64Xor, 206 => I::I64Add, 209 => I::I64Sub, _ => I::I64Mul });
                }
            }
            _ => self.function(&code.to_string()),
        }
    }

    /// A lane in the lowest bits of a number of 64, with others above it.
    fn lane(&mut self, x: &[I<'a>], bits: u32, lane: u32) {
        self.put(&x[(lane * bits / 64) as usize]);
        let at = lane * bits % 64;
        if at > 0 { self.i(I::I64Const(at as i64)); self.i(I::I64ShrU) }
    }
    /// The new lane is on the stack, without others.
    fn replace(&mut self, x: Vec<I<'a>>, bits: u32, lane: u32) {
        let (half, at) = ((lane * bits / 64) as usize, lane * bits % 64);
        if bits < 64 {
            if at > 0 { self.i(I::I64Const(at as i64)); self.i(I::I64Shl) }
            self.put(&x[half]);
            self.i(I::I64Const(!(((1u64 << bits) - 1) << at) as i64));
            self.i(I::I64And);
            self.i(I::I64Or);
        }
        if half == 0 { return self.put(&x[1]) }
        let l = self.hold(V::I64);
        self.put(&x[0]);
        self.get(l);
    }
    /// The bytes that move equally far come together.
    fn shuffle(&mut self, lanes: [u8; 16]) {
        let mut x = self.take_all(&[V::I64; 4]);
        for x in &mut x { if !matches!(x, I::LocalGet(_) | I::I64Const(_)) { self.put(x); *x = I::LocalGet(self.hold(V::I64)) } }
        for half in lanes.chunks(8) {
            let mut moves: Vec<(usize, i32, u64)> = vec![];
            for (to, &from) in half.iter().enumerate() {
                let (source, by) = (from as usize / 8, to as i32 - from as i32 % 8);
                let mask = 255u64 << (8 * to);
                match moves.iter_mut().find(|m| m.0 == source && m.1 == by) { Some(m) => m.2 |= mask, None => moves.push((source, by, mask)) }
            }
            for (k, (source, by, mask)) in moves.into_iter().enumerate() {
                self.put(&x[source]);
                if by != 0 { self.i(I::I64Const(by.abs() as i64 * 8)); self.i(if by > 0 { I::I64Shl } else { I::I64ShrU }) }
                let left = if by >= 0 { u64::MAX << (8 * by) } else { u64::MAX >> (-8 * by) };
                if mask != left { self.i(I::I64Const(mask as i64)); self.i(I::I64And) }
                if k > 0 { self.i(I::I64Or) }
            }
        }
    }

    fn exception(&self, t: Option<ValType>) -> bool { matches!(t, Some(ValType::Ref(r)) if self.m.plan.kind(r.heap_type()) == Kind::Exception) }

    fn is_nothing(&mut self, t: Option<ValType>, low: V) {
        if let V::Ref(_) = low { self.i(I::RefIsNull) } else if self.exception(t) { self.i(I::I32Eqz) } else { self.n(-1); self.i(I::I32Eq) }
    }

    fn nothing(&mut self, h: HeapType) {
        let r = RefType::new(true, h).unwrap();
        let low = self.m.plan.low_ref(r);
        match (self.m.plan.kind(h), low[0]) {
            (Kind::Exception, _) => for t in low { self.i(zero(t)) },
            (_, V::Ref(r)) => self.i(I::RefNull(match r.heap_type { h @ NewHeap::Abstract { .. } => h, _ => unreachable!() })),
            _ => self.n(-1),
        }
    }

    fn from_segment(&mut self, g: u32) {
        let n = self.take(V::I32); let from = self.take(V::I32); let i = self.take(V::I32); let p = self.take(V::I32);
        self.range(&p, &i, &n, 2); self.range(&I::GlobalGet(g), &from, &n, 2); self.shifted(&n, 2);
        self.i(I::MemoryCopy { src_mem: 0, dst_mem: 0 });
    }

    /// Throws what an old catch has caught.
    fn again(&mut self, caught: &[u32]) {
        for (s, &l) in caught[1..].iter().enumerate() { self.get(l); let g = self.m.payload(s); self.i(I::GlobalSet(g)) }
        self.get(caught[0]);
        let t = self.m.tag();
        self.i(I::GlobalSet(t));
    }

    fn indirect(&mut self, t: u32, old: u32, table: u32) {
        if let (Some(table_index), _) = self.table(table) { return self.i(I::CallIndirect { type_index: t, table_index }) }
        self.number_in(t, old, table);
        let table_index = self.m.function_table();
        self.i(I::CallIndirect { type_index: t, table_index })
    }
    /// The number of a function that stands in an array. Functions of other types may look the same now.
    fn number_in(&mut self, t: u32, old: u32, table: u32) {
        let (_, Some(g)) = self.table(table) else { unreachable!() };
        let i = self.take(V::I32);
        let l = self.spare(V::I32);
        self.i(I::GlobalGet(g)); self.i(I::LocalSet(l)); self.element(l, &i, 2); self.i(I::I32Load(mem(9, 2)));
        if self.m.plan.mistaken(old, t) {
            let l = self.hold(V::I32);
            let at = self.m.function_types();
            let r = self.m.plan.ranges[&self.m.plan.list[old as usize].id];
            self.null(l);
            self.trap_if();
            self.get(l); self.n(2); self.i(I::I32Shl); self.i(I::I32Load(mem(at, 2)));
            self.between(r);
            self.i(I::I32Eqz);
            self.trap_if();
            self.get(l);
        }
    }

    /// After a tail call that became an ordinary one.
    fn last(&mut self, throws: bool) {
        if throws { let e = self.to(self.exit); let t = self.m.tag(); self.i(I::GlobalGet(t)); self.i(I::BrIf(e)) }
        self.return_();
    }

    fn plain(&mut self, op: &O<'a>) {
        let i = RoundtripReencoder.instruction(op.clone()).unwrap_or_else(|_| fail("an instruction is not known here"));
        self.i(i);
    }
}

pub fn bytes(t: V) -> u32 { match t { V::I64 | V::F64 => 8, _ => 4 } }

/// Which list of cells: runtime.wat has the sizes.
pub fn class(size: u32) -> u32 {
    let n = size.max(8) - 1;
    if n < 64 { return n >> 3 }
    let e = 29 - n.leading_zeros();
    (e << 2) + (n >> e) - 12
}

pub fn target(m: &wasmparser::MemArg) -> u32 { match m.target { wasmparser::MemArgTarget::Memory(k) => k, _ => fail("this kind of access is not known here") } }

/// The atomic ones: the kind, 0 for a load, 1 for a store, 2 to 6 for a change by an operation, 7 for an exchange and 8 for one with a comparison, and which of the seven forms.
fn atomic(op: &O) -> Option<(u32, usize, wasmparser::MemArg)> {
    macro_rules! list { ($($k:expr => $a:ident $b:ident $c:ident $d:ident $e:ident $f:ident $g:ident;)*) => { match op { $(O::$a { memarg } => Some(($k, 0, *memarg)), O::$b { memarg } => Some(($k, 1, *memarg)), O::$c { memarg } => Some(($k, 2, *memarg)), O::$d { memarg } => Some(($k, 3, *memarg)), O::$e { memarg } => Some(($k, 4, *memarg)), O::$f { memarg } => Some(($k, 5, *memarg)), O::$g { memarg } => Some(($k, 6, *memarg)),)* _ => None } } }
    list!(
        0 => I32AtomicLoad I64AtomicLoad I32AtomicLoad8U I32AtomicLoad16U I64AtomicLoad8U I64AtomicLoad16U I64AtomicLoad32U;
        1 => I32AtomicStore I64AtomicStore I32AtomicStore8 I32AtomicStore16 I64AtomicStore8 I64AtomicStore16 I64AtomicStore32;
        2 => I32AtomicRmwAdd I64AtomicRmwAdd I32AtomicRmw8AddU I32AtomicRmw16AddU I64AtomicRmw8AddU I64AtomicRmw16AddU I64AtomicRmw32AddU;
        3 => I32AtomicRmwSub I64AtomicRmwSub I32AtomicRmw8SubU I32AtomicRmw16SubU I64AtomicRmw8SubU I64AtomicRmw16SubU I64AtomicRmw32SubU;
        4 => I32AtomicRmwAnd I64AtomicRmwAnd I32AtomicRmw8AndU I32AtomicRmw16AndU I64AtomicRmw8AndU I64AtomicRmw16AndU I64AtomicRmw32AndU;
        5 => I32AtomicRmwOr I64AtomicRmwOr I32AtomicRmw8OrU I32AtomicRmw16OrU I64AtomicRmw8OrU I64AtomicRmw16OrU I64AtomicRmw32OrU;
        6 => I32AtomicRmwXor I64AtomicRmwXor I32AtomicRmw8XorU I32AtomicRmw16XorU I64AtomicRmw8XorU I64AtomicRmw16XorU I64AtomicRmw32XorU;
        7 => I32AtomicRmwXchg I64AtomicRmwXchg I32AtomicRmw8XchgU I32AtomicRmw16XchgU I64AtomicRmw8XchgU I64AtomicRmw16XchgU I64AtomicRmw32XchgU;
        8 => I32AtomicRmwCmpxchg I64AtomicRmwCmpxchg I32AtomicRmw8CmpxchgU I32AtomicRmw16CmpxchgU I64AtomicRmw8CmpxchgU I64AtomicRmw16CmpxchgU I64AtomicRmw32CmpxchgU;
    )
}

/// The accesses that are no vectors, and the type of what they write.
fn access(op: &O) -> Option<(wasmparser::MemArg, Option<V>)> {
    macro_rules! list { ($($t:expr => $($name:ident)*;)*) => { match op { $($(O::$name { memarg } => Some((*memarg, $t)),)*)* _ => None } } }
    list!(
        None => I32Load I64Load F32Load F64Load I32Load8S I32Load8U I32Load16S I32Load16U I64Load8S I64Load8U I64Load16S I64Load16U I64Load32S I64Load32U;
        Some(V::I32) => I32Store I32Store8 I32Store16;
        Some(V::I64) => I64Store I64Store8 I64Store16 I64Store32;
        Some(V::F32) => F32Store;
        Some(V::F64) => F64Store;
    )
}
