//! What the module has, and how each part of it will look.
use crate::fail;
use std::collections::{HashMap, HashSet};
use wasm_encoder::{BlockType as Block, RefType as Ref, ValType as V};
use wasmparser::types::{CoreTypeId, TypesRef};
use wasmparser::{AbstractHeapType as H, BlockType, CompositeInnerType, HeapType, Operator as O, RefType, StorageType, TypeRef, UnpackedIndex, ValType};

/// The places from the start of the heap's part on, as runtime.wat has them.
pub const BUFFERS: u32 = 0x104000;
pub const TYPES: u32 = 0x144000;
/// Numbers of types: 1 a value of the game, 2 an array of references, 3 one of numbers, 4 a place for a value of the game that is free.
pub const FIRST: u32 = 5;

#[derive(Clone, Copy, PartialEq)]
pub enum Kind { Object, Function, Extern, Exception }

pub struct Field { pub at: u32, pub storage: StorageType, pub slots: Vec<V> }

pub enum Shape { Struct(Vec<Field>, u32), Array(StorageType, u32), Function }

pub struct Type { pub shape: Shape, pub id: CoreTypeId, pub low: u32 }

/// outer: the game can change it too, so it has what the game sees, and each use converts.
pub struct Global { pub ty: ValType, pub to: Vec<u32>, pub imported: bool, pub outer: bool }

pub struct Table { pub ty: wasmparser::TableType, pub to: Option<u32>, pub array: Option<u32> } // a table, or the global with an array

/// A memory of the module: from where on in the only one that the new module has, a global with its bytes, or none when it is that one, and how many bytes it may get.
pub struct Memory { pub ty: wasmparser::MemoryType, pub base: u32, pub limit: Option<u32>, pub most: u64, pub last: bool }

impl Memory {
    pub fn page(&self) -> u32 { self.ty.page_size_log2.unwrap_or(16) }
    pub fn bytes(&self) -> u64 { self.ty.initial << self.page() }
}

/// What a body does that others must know.
#[derive(Default, Clone)]
pub struct Facts { pub calls: Vec<u32>, pub indirect: Vec<u32>, pub throws: bool, pub tails: Vec<u32>, pub indirect_tails: Vec<u32>, pub selves: bool, pub tries: bool }

#[derive(Default)]
pub struct Plan {
    pub objects: bool,
    /// Whether it needs the game to wait: memory.atomic.wait can stop a call, and notify lets it go on.
    pub waits: bool,
    pub functions: bool,
    /// Whether objects of the module go out as values of the game.
    pub boxes: bool,
    pub list: Vec<Type>,
    pub function_ids: HashSet<CoreTypeId>,
    /// Of each type that is an object, or of a function: its first number, and how many numbers it and what is derived from it have.
    pub ranges: HashMap<CoreTypeId, (u32, u32)>,
    pub structs: (u32, u32),
    pub arrays: (u32, u32),
    pub types: Vec<(Vec<V>, Vec<V>)>,
    known: HashMap<(Vec<V>, Vec<V>), u32>,
    pub signatures: Vec<u32>,
    pub imported: u32,
    pub tags: Vec<u32>,
    /// The values of an exception, each in a global: how the tags share them.
    pub payload: Vec<V>,
    /// Which of its values are references. They have places of their own, so that the collector can follow them where an object or a global keeps an exception.
    pub payload_references: Vec<bool>,
    /// Whether an object or a global can keep an exception.
    pub keeps: bool,
    pub tag_slots: Vec<Vec<usize>>,
    pub globals: Vec<Global>,
    /// What the game sees of an exported global with a reference: another global.
    pub shown: HashMap<u32, u32>,
    pub tables: Vec<Table>,
    pub memories: Vec<Memory>,
    pub base: u32,
    pub facts: Vec<Facts>,
    pub throws: Vec<bool>,
    pub type_throws: Vec<bool>,
    /// Tail calls that may go in a circle: from which functions, and the groups.
    pub escapes: Vec<bool>,
    pub group: Vec<u32>,
    pub slots: HashMap<u32, u32>,
    pub slot_list: Vec<u32>,
    /// The types of those functions, as they look now and by their numbers.
    kinds: HashSet<(u32, u32)>,
    pub segments: HashMap<u32, u32>, // of elements that an array wants: the global
}

impl Plan {
    pub fn add_type(&mut self, p: Vec<V>, r: Vec<V>) -> u32 {
        let key = (p, r);
        if let Some(&i) = self.known.get(&key) { return i }
        let i = self.types.len() as u32;
        self.types.push(key.clone());
        self.known.insert(key, i);
        i
    }

    pub fn kind(&self, h: HeapType) -> Kind {
        match h {
            HeapType::Abstract { ty, .. } => match ty {
                H::Func | H::NoFunc => Kind::Function,
                H::Extern | H::NoExtern => Kind::Extern,
                H::Exn | H::NoExn => Kind::Exception,
                H::Cont | H::NoCont => fail("stack switching is not known here"),
                _ => Kind::Object,
            },
            HeapType::Concrete(i) | HeapType::Exact(i) => match i {
                UnpackedIndex::Module(i) => if matches!(self.list[i as usize].shape, Shape::Function) { Kind::Function } else { Kind::Object },
                UnpackedIndex::Id(id) => if self.function_ids.contains(&id) { Kind::Function } else { Kind::Object },
                _ => fail("a type of a group"),
            },
        }
    }

    pub fn low_ref(&self, r: RefType) -> Vec<V> {
        match self.kind(r.heap_type()) {
            Kind::Object => vec![V::I32],
            Kind::Function => vec![if self.functions { V::I32 } else { V::Ref(Ref::FUNCREF) }],
            Kind::Extern => vec![if self.objects { V::I32 } else { V::Ref(Ref::EXTERNREF) }],
            Kind::Exception => { let mut v = vec![V::I32]; v.extend(&self.payload); v }
        }
    }

    pub fn low(&self, t: ValType) -> Vec<V> {
        match t { ValType::I32 => vec![V::I32], ValType::I64 => vec![V::I64], ValType::F32 => vec![V::F32], ValType::F64 => vec![V::F64], ValType::V128 => vec![V::I64, V::I64], ValType::Ref(r) => self.low_ref(r) }
    }

    pub fn low_all(&self, t: &[ValType]) -> Vec<V> { t.iter().flat_map(|&t| self.low(t)).collect() }

    /// How the game sees a value.
    pub fn host(&self, t: ValType) -> Vec<V> {
        match t {
            ValType::Ref(r) => vec![match self.kind(r.heap_type()) { Kind::Function => V::Ref(Ref::FUNCREF), Kind::Extern => V::Ref(Ref::EXTERNREF), Kind::Object => V::I32, Kind::Exception => fail("the game cannot have a reference to an exception") }],
            _ => self.low(t),
        }
    }

    pub fn block(&self, b: BlockType) -> (Vec<V>, Vec<V>) {
        match b {
            BlockType::Empty => (vec![], vec![]),
            BlockType::Type(t) => (vec![], self.low(t)),
            BlockType::FuncType(i) => self.types[self.list[i as usize].low as usize].clone(),
        }
    }

    pub fn encoded(&mut self, p: &[V], r: &[V]) -> Block {
        match (p.len(), r.len()) { (0, 0) => Block::Empty, (0, 1) => Block::Result(r[0]), _ => Block::FunctionType(self.add_type(p.to_vec(), r.to_vec())) }
    }

    /// The numbers of the types, so that all that are derived from one stand behind it.
    pub fn number(&mut self, types: &TypesRef, count: u32) {
        let mut ids: Vec<CoreTypeId> = vec![];
        let mut place: HashMap<CoreTypeId, usize> = HashMap::new();
        for i in 0..count { let id = types.core_type_at_in_module(i); place.entry(id).or_insert_with(|| { ids.push(id); ids.len() - 1 }); }
        let mut below: Vec<Vec<usize>> = vec![vec![]; ids.len()];
        let mut roots = vec![];
        for (i, &id) in ids.iter().enumerate() {
            match types[id].supertype_idxs.first() { Some(s) => below[place[&s.as_core_type_id().unwrap()]].push(i), None => roots.push(i) }
        }
        let rank = |id: CoreTypeId| match &types[id].composite_type.inner { CompositeInnerType::Struct(_) => 0, CompositeInnerType::Array(_) => 1, CompositeInnerType::Func(_) => 2, _ => fail("stack switching is not known here") };
        let mut next = FIRST;
        for r in 0..3 {
            let from = if r == 2 { next = 0; 0 } else { next };
            // Without recursion: entering, then leaving.
            let mut todo: Vec<(usize, bool)> = roots.iter().rev().filter(|&&i| rank(ids[i]) == r).map(|&i| (i, false)).collect();
            while let Some((i, leave)) = todo.pop() {
                if leave { let e = self.ranges.get_mut(&ids[i]).unwrap(); e.1 = next - e.0; continue }
                self.ranges.insert(ids[i], (next, 0));
                next += 1;
                todo.push((i, true));
                todo.extend(below[i].iter().rev().map(|&i| (i, false)));
            }
            if r == 0 { self.structs = (from, next - from) }
            if r == 1 { self.arrays = (from, next - from) }
        }
    }

    /// The bytes of a value in an object, as a power of two.
    pub fn shift(&self, s: StorageType) -> u32 {
        match s { StorageType::I8 => 0, StorageType::I16 => 1, StorageType::Val(t) => match self.low(t)[..] { [V::I64] | [V::F64] => 3, [V::I64, V::I64] => 4, [_] => 2, _ => fail("an array of exceptions is not known here yet") } }
    }

    /// Where in a value of this type references of the collector are, by the number of the slot.
    pub fn references(&self, s: StorageType) -> Vec<usize> {
        match s {
            StorageType::Val(ValType::Ref(r)) if self.kind(r.heap_type()) == Kind::Exception => (0..self.payload.len()).filter(|&k| self.payload_references[k]).map(|k| k + 1).collect(),
            _ => if self.is_reference(s) { vec![0] } else { vec![] },
        }
    }

    pub fn is_reference(&self, s: StorageType) -> bool {
        matches!(s, StorageType::Val(ValType::Ref(r)) if matches!(self.kind(r.heap_type()), Kind::Object | Kind::Extern))
    }

    pub fn slot(&mut self, f: u32) -> u32 {
        let t = &self.list[self.signatures[f as usize] as usize];
        self.kinds.insert((t.low, self.ranges[&t.id].0));
        let list = &mut self.slot_list;
        *self.slots.entry(f).or_insert_with(|| { list.push(f); list.len() as u32 - 1 })
    }

    /// Whether a function that something refers to has another type than this one, and looks the same now.
    pub fn mistaken(&self, t: u32, low: u32) -> bool {
        let (from, n) = self.ranges[&self.list[t as usize].id];
        self.kinds.iter().any(|&(l, k)| l == low && k.wrapping_sub(from) >= n)
    }

    /// Which functions may end with an exception, and which tail calls may go in a circle.
    pub fn look(&mut self) {
        let n = self.signatures.len();
        let low: Vec<usize> = self.signatures.iter().map(|&s| self.list[s as usize].low as usize).collect();
        self.throws = vec![false; n];
        self.type_throws = vec![false; self.types.len()];
        // From those that throw to all that call them. After the functions come the types, by which those in a table are called.
        let mut callers: Vec<Vec<u32>> = vec![vec![]; n + self.types.len()];
        for (f, x) in self.facts.iter().enumerate() {
            for &c in x.calls.iter().chain(&x.tails) { callers[c as usize].push(f as u32) }
            for &t in x.indirect.iter().chain(&x.indirect_tails) { callers[n + t as usize].push(f as u32) }
        }
        let mut todo: Vec<usize> = (0..n).filter(|&f| self.facts[f].throws).collect();
        while let Some(f) = todo.pop() {
            if f < n {
                if std::mem::replace(&mut self.throws[f], true) { continue }
                if self.slots.contains_key(&(f as u32)) { todo.push(n + low[f]) }
            } else if std::mem::replace(&mut self.type_throws[f - n], true) { continue }
            todo.extend(callers[f].iter().map(|&c| c as usize));
        }
        // Tarjan, without recursion. After the functions come the types, which lead to all functions that a table may have.
        let all = n + self.types.len();
        let mut edges: Vec<Vec<u32>> = vec![vec![]; all];
        for f in 0..n {
            edges[f] = self.facts[f].tails.clone();
            edges[f].extend(self.facts[f].indirect_tails.iter().map(|t| n as u32 + t));
        }
        for &f in &self.slot_list { edges[n + low[f as usize]].push(f) }
        let (mut index, mut lowest, mut group) = (vec![0u32; all], vec![0u32; all], vec![0u32; all]);
        let (mut next, mut groups, mut open) = (1, 1, vec![]);
        for root in 0..all {
            if index[root] != 0 { continue }
            let mut work = vec![(root, 0)];
            while let Some(&mut (v, ref mut e)) = work.last_mut() {
                if *e == 0 { index[v] = next; lowest[v] = next; next += 1; open.push(v) }
                if *e < edges[v].len() {
                    let w = edges[v][*e] as usize;
                    *e += 1;
                    if index[w] == 0 { work.push((w, 0)) } else if group[w] == 0 { lowest[v] = lowest[v].min(index[w]) }
                    continue;
                }
                if lowest[v] == index[v] { loop { let w = open.pop().unwrap(); group[w] = groups; if w == v { break } } groups += 1 }
                let l = lowest[v];
                work.pop();
                if let Some(&(u, _)) = work.last() { lowest[u] = lowest[u].min(l) }
            }
        }
        self.escapes = (0..n).map(|f| edges[f].iter().any(|&t| t as usize != f && group[t as usize] == group[f])).collect();
        self.group = group;
    }
}

/// The type of a reference that stands in an instruction, for the plan.
pub fn uses(op: &O, h: &mut dyn FnMut(HeapType)) {
    match *op {
        O::RefNull { hty } | O::RefTestNonNull { hty } | O::RefTestNullable { hty } | O::RefCastNonNull { hty } | O::RefCastNullable { hty } => h(hty),
        O::TypedSelect { ty: ValType::Ref(r) } => h(r.heap_type()),
        O::Block { blockty: BlockType::Type(ValType::Ref(r)) } | O::Loop { blockty: BlockType::Type(ValType::Ref(r)) } | O::If { blockty: BlockType::Type(ValType::Ref(r)) } => h(r.heap_type()),
        _ => {}
    }
}

pub fn import_type(t: &TypeRef) -> u32 { match *t { TypeRef::Func(i) => i, _ => fail("an exact function is not known here") } }
