// Tasks, streams and futures for runtime.c, which includes this. It follows src/PocketWasm.Components/Tasks.cs, Streams.cs and Builtins.cs.
//
// Each thread of the Component Model has a stack that the engine keeps, a call of worker(): docs/stacks.md. So code here that has to wait calls block() in the middle, as if it had a thread of the system. One stack at a time runs, and turn() resumes whoever can go on. For a game that knows the functions itself, each of them is a call of goes(), and all of this needs nothing of C# but the class Stacks. For ConvertedComponent.cs tasks() at the end is one call that never ends.
//
// C keeps some variables in memory, below one pointer that all stacks share. So nobody may have any there while another stack runs: alone() ends the module when that is not so.

#define FROM(module, name) __attribute__((import_module(module), import_name(name))) extern
// The one door to ConvertedComponent.cs: a function costs the app some 200 bytes, and a number nothing. Nothing that a module without that class calls may use it: what both have goes by a place in World.
FROM("component", "ask") u64 gameAsk(u32 what, u32 a, u32 b, u64 x, u32 c);
enum { IDLES = 1, NEXT, GIVE, TELL, TAKE, OBJECT, CALL_, DROPPED };
FROM("stacks-1", "new") u32 stackOf(void (*f)(u32), u32 argument);
// Goes on with a stack. 0: it suspended itself, 1: it ended, 2: it waits for a function of the game.
FROM("stacks-1", "resume") u32 resumeStack(u32 stack);
FROM("stacks-1", "suspend") void suspend(void);
// The game gets its turn until one of its functions gave a result that a stack waits for. A trap when none waits.
FROM("stacks-1", "wait") void waitForGame(void);
// Nobody can go on, and somebody waits for the game (1), for nobody (3), or there is no call (0). 2: a call of the game is done, and it may not want more now.
static void idle(u32 why) { gameAsk(IDLES, why, 0, 0, 0); }
// What C# wants next, or 0. The lowest four bits say what, then comes the number of whom, and in the upper half one more.
static u64 next(void) { return gameAsk(NEXT, 0, 0, 0, 0); }
enum { START = 1, HERE };
// The register i of a call that begins. It is asked for only then. For game.c: how many bytes C# has to say, or less than 0 for a call that is over.
static u64 gives(u32 number, u32 i) { return gameAsk(GIVE, number, i, 0, 0); }
// Something about a call or a stream. 0: it is done, and this is its first register.
EXPORT(tells) void tells(u32 number, u32 what, u64 x) { gameAsk(TELL, number, what, x, 0); }
static void tellsOf(Frame *f, u32 what, u64 x) { ((void (*)(u32, u32, u64))world()->tells)(f->number, what, x); }
enum { DONE_, WRONG, CANCEL };

typedef struct Thread Thread; typedef struct Task Task; typedef struct Set Set; typedef struct Waitable Waitable; typedef struct End End;

// Things in the table of handles that are no resources: the numbers stand where a resource has its own.
enum { SUBTASK = ~0u, SET = ~1u, END = ~2u, FAULT = ~3u };
static void *held(u32 i, u32 k, u32 what) { return (void *)handle(inst(i), k, what)->thing; }
static u32 hold(u32 i, u32 what, void *it) { return addHandle(&inst(i)->handles, what, (u32)it, 0); }

// ---- what a component can wait for

struct Waitable { Waitable *next, *previous; Set *set; u32 index; u8 code, hasEvent, hasWaiter; };
// Those with an event stand in a row, and the first one goes first.
struct Set { Waitable *first, *last; u32 count, waiting; };
static void enqueue(Set *s, Waitable *w) { w->previous = s->last; w->next = 0; if (s->last) s->last->next = w; else s->first = w; s->last = w; }
static void dequeue(Set *s, Waitable *w) { if (w->previous) w->previous->next = w->next; else s->first = w->next; if (w->next) w->next->previous = w->previous; else s->last = w->previous; }
static void tell(Waitable *w) { if (!w->hasEvent && w->set) enqueue(w->set, w); w->hasEvent = 1; }
static void joinSet(Waitable *w, Set *s) {
	if (w->set) { w->set->count--; if (w->hasEvent) dequeue(w->set, w); }
	w->set = s;
	if (s) { s->count++; if (w->hasEvent) enqueue(s, w); }
}
static u32 endEvent(End *e);
static u32 taskEvent(Task *t);
static u32 takeEvent(Waitable *w) {
	if (w->hasEvent && w->set) dequeue(w->set, w);
	w->hasEvent = 0;
	return w->code == 1 ? taskEvent((Task *)w) : endEvent((End *)w);
}

// ---- threads

// What one waits for. From HELPED on it is something outside of the component.
enum { NOTHING, ALWAYS, ENTERS, RESOLVED, EVENT, READY, CALLED, HELPED, HOST };
struct Thread { Thread *next, *previous; Task *task; void *of; u32 inst, index, stack, context, run, k, argument, inside; u8 why, canCancel, isSuspended; };
static Thread *current, *first, *last, *instead;
static int isBack; // whether a call of the game is done

static void hush(u32 more) { if (current) current->inside += more; }

enum { INITIAL, STARTED, CANCELS, CANCELLED, DONE }; // the state of a task
enum { STARTING, STARTED_, RETURNED, CANCELLED_BEFORE, CANCELLED_AFTER }; // what its caller sees
struct Task { Waitable w; Frame f; Thread *implicit; Task *under; u64 result; u8 state, seen, isCancelling, isDelivered, holds; };
static Task *taskOf(u64 *slots) { return (Task *)((u8 *)slots - __builtin_offsetof(Task, f.slots)); }
static int resolved(Task *t) { return t->seen >= RETURNED; }

// Its function takes calls one after the other: one without a callback that is not async, or one with. The game takes as many as there are.
static int isAlone(const Call *c) { return c->flags & ASYNC_TYPE && !(c->flags & TO_SERVICE) && (!(c->flags & TO_ASYNC) || c->callback); }
static int isPressed(Task *t) { Inst *i = inst(t->f.call->to.inst); return i->pressure || isAlone(t->f.call) && i->exclusive; }

static Thread *helper(Task *t, int isReady);
static int isReady(Thread *t) {
	switch (t->why) {
	case ALWAYS: return 1;
	case ENTERS: return !isPressed(t->of);
	case RESOLVED: return resolved(t->of);
	case EVENT: return ((Waitable *)t->of)->hasEvent;
	case READY: return ((Set *)t->of)->first != 0;
	case CALLED: return !inst(t->inst)->exclusive && (!t->of || ((Set *)t->of)->first || t->task->state == CANCELS);
	case HELPED: return resolved(t->of) || helper(t->of, 1) != 0;
	default: return 0;
	}
}
// One of the instance that a task runs in: it can go on, or it waits for the game.
static Thread *helper(Task *t, int ready) {
	for (Thread *one = first; one; one = one->next) if (one->inst == t->f.call->to.inst && one->index && (ready ? isReady(one) : one->why >= HELPED)) return one;
	return 0;
}

static void wait_(Thread *t, u32 why, void *of) {
	t->why = why; t->of = of; t->isSuspended = why == NOTHING;
	if (!why) return;
	t->previous = last; t->next = 0;
	if (last) last->next = t; else first = t;
	last = t;
}
static void wake(Thread *t) {
	if (t->why) { if (t->previous) t->previous->next = t->next; else first = t->next; if (t->next) t->next->previous = t->previous; else last = t->previous; }
	t->why = NOTHING; t->isSuspended = 0;
}

static u32 topOf;
static void alone(void) { u32 at; __asm__("global.get __stack_pointer\nlocal.set %0" : "=r"(at)); if (!topOf) topOf = at; if (at != topOf) trap(); }

// The thread that runs stops until its wish is there, and whoever resumed it goes on.
static void block(u32 why, void *of) {
	Thread *me = current;
	if (!me || me->inside) trap();
	wait_(me, why, of);
	me->context = contextNow;
	alone(); suspend();
}

// Stacks that ran something and wait for more.
static u32 spare[8], spares, isSpare;

// Runs one until it stops. Not whether: it waits for the game.
static int go(Thread *t) {
	Thread *me = current; u32 kept = contextNow, how;
	do {
		instead = 0;
		wake(t); current = t; contextNow = t->context;
		u32 stack = t->stack ? t->stack : spares ? spare[--spares] : stackOf((void (*)(u32))world()->worker, 0);
		alone();
		how = resumeStack(stack);
		// A thread that is done is gone.
		if (isSpare) { isSpare = 0; spare[spares++] = stack; } else if (how != 1) t->stack = stack;
		if (how == 2) { t->context = contextNow; wait_(t, HOST, 0); }
		t = instead;
	} while (t);
	current = me; contextNow = kept;
	return how != 2;
}

static void runTask(Task *t);
EXPORT(worker) void worker(u32 nothing) {
	for (;;) {
		Thread *me = current;
		if (me->run) { ((void (*)(u32, u32))me->run)(me->k, me->argument); removeHandle(&inst(me->inst)->threads, me->index); } else runTask(me->task);
		drop_(me, sizeof *me);
		if (spares == 8) return;
		isSpare = 1;
		alone(); suspend();
	}
}

static __attribute__((noinline)) Thread *newThread(Task *t, u32 i) { Thread *one = make(sizeof *one); *one = (Thread){.task = t, .inst = i}; return one; }

// ---- a call, as both sides see it

static void change(Task *t, u32 seen) { t->seen = seen; if (t->w.index) tell(&t->w); }
static void deliver(Task *t) { endLoans(&t->f); t->isDelivered = 1; }
static u32 taskEvent(Task *t) { if (resolved(t) && !t->isDelivered) deliver(t); return t->seen; }
static void let(Task *t) { if (!--t->holds) drop_(t, sizeof *t); }
static int hears(Task *t) { if (t->state != CANCELS) return 0; t->state = CANCELLED; return 1; }

static void resolve(Task *t) { if (t->state == DONE || t->f.borrows) trap(); t->state = DONE; }
// Calls of ConvertedComponent.cs without a result yet.
static u32 calls;
enum { REGISTERS = 16 * 8 };
static void back(Task *t, u32 seen) { t->seen = seen; isBack = 1; calls--; }
static void tellGame(Task *t) {
	tellsOf(&t->f, DONE_, t->result ? t->result + base(world()->memory) : 0);
	drop_((void *)(u32)t->result, t->f.results);
}
static __attribute__((noinline)) void giveResult(Task *t, const Side *of, u64 *given) {
	const Call *c = t->f.call; const Type *r = c->result;
	resolve(t);
	if (c->flags & FROM_GAME && !world()->says) {
		// All registers there are, for goes().
		if (r) { void *all = make(REGISTERS); __builtin_memcpy(all, given, REGISTERS); t->result = (u32)all; }
		t->seen = RETURNED;
		return;
	}
	if (c->flags & FROM_GAME) {
		if (r) t->result = ((u64 (*)(Frame *, const Side *, u64 *))world()->says)(&t->f, of, given);
		back(t, RETURNED);
		if (!c->after) tellGame(t);
		return;
	}
	if (r) {
		int inMemory = c->flags & FROM_ASYNC || r->registers > 1;
		// A function without async has one register, and task.return as many as arguments.
		int wasLong = r->registers > (c->flags & TO_ASYNC ? 16 : 1);
		if (wasLong) within(of->memory, *given, r->size, r->align);
		if (inMemory) within(c->from.memory, t->f.results, r->size, r->align);
		copy(r, (Place){of, *given, wasLong ? 0 : given}, (Place){&c->from, t->f.results, inMemory ? 0 : &t->result}, &t->f);
	}
	change(t, RETURNED);
}
static void giveUp(Task *t) {
	resolve(t);
	if (t->f.call->flags & FROM_GAME) { back(t, CANCELLED_AFTER); tellsOf(&t->f, DONE_, 0); } else change(t, t->seen == STARTING ? CANCELLED_BEFORE : CANCELLED_AFTER);
}

// What the function or its callback said: done, let others run, or wait for a set.
static void callbacks(Task *t, u32 packed) {
	const Call *c = t->f.call; Thread *me = current;
	while (packed & 15) {
		u32 i = c->to.inst, event = 0, a = 0, b = 0;
		if ((packed & 15) > 2) trap();
		if (hears(t)) event = 6;
		else {
			Set *set = (packed & 15) == 2 ? held(i, packed >> 4, SET) : 0;
			inst(i)->exclusive = 0;
			me->canCancel = 1; if (set) set->waiting++;
			block(CALLED, set);
			if (set) set->waiting--;
			me->canCancel = 0;
			inst(i)->exclusive = me;
			if (hears(t)) event = 6;
			else if (set) { Waitable *w = set->first; b = takeEvent(w); event = w->code; a = w->index; }
		}
		packed = ((u32 (*)(u32, u32, u32))c->callback)(event, a, b);
	}
}

// Without async functions: the call of the game that began last.
static Task *newest;

static void giveSync(Task *t) { giveResult(t, &t->f.call->to, t->f.slots); }
static void runTask(Task *t) {
	const Call *c = t->f.call; Thread *me = current; u32 i = c->to.inst;
	if (c->flags & TO_GAME) {
		// Both sides of it are C#: the registers of the caller are its arguments, unless game.c takes them.
		change(t, STARTED_);
		if (world()->asks) ((void (*)(Frame *, u32))world()->asks)(&t->f, 4); else ((void (*)(u64 *))c->run)(t->f.slots);
		if (!resolved(t)) change(t, RETURNED);
		let(t);
		return;
	}
	if (c->flags & ASYNC_TYPE && (inst(i)->entering || isPressed(t))) {
		inst(i)->entering++;
		block(ENTERS, t);
		inst(i)->entering--;
		if (hears(t)) { giveUp(t); t->implicit = 0; let(t); return; }
	}
	if (isAlone(c)) inst(i)->exclusive = me;
	me->index = addHandle(&inst(i)->threads, 1, (u32)me, 0);
	t->state = STARTED;
	if (!(c->flags & FROM_GAME)) { change(t, STARTED_); enterFrame(&t->f, c->flags & FROM_ASYNC ? 4 : 16); }
	// Without takes() the registers are there. With it they can be wrong.
	else { u32 has = !world()->takes || ((u32 (*)(Frame *))world()->takes)(&t->f); contextNow = 0; if (!has) { t->state = DONE; back(t, CANCELLED_AFTER); goto over; } }
	((void (*)(u64 *))c->run)(t->f.slots);
	if (c->flags & TO_ASYNC) { if (c->callback) callbacks(t, t->f.slots[0]); }
	else {
		if (!(c->flags & TO_SERVICE && resolved(t))) giveSync(t); // It was cancelled.
		if (c->after) { inst(i)->cannotLeave = 1; callAfter(c->after, c->result, t->f.slots[0]); inst(i)->cannotLeave = 0; if (c->flags & FROM_GAME) tellGame(t); }
	}
over:
	removeHandle(&inst(i)->threads, me->index);
	if (isAlone(c)) inst(i)->exclusive = 0;
	// It need not be the newest: the game can begin one from a function that this one called.
	for (Task **at = &newest; *at; at = &(*at)->under) if (*at == t) { *at = t->under; break; }
	t->implicit = 0;
	let(t);
}

static __attribute__((noinline)) Task *newTask(const Call *c) {
	Task *t = make(sizeof *t);
	*t = (Task){.w.code = 1, .f.call = c, .holds = 2};
	return t;
}
EXPORT(ask) u64 *ask(const Call *c) { mayLeave(c->from.inst); return newTask(c)->f.slots; }
// Runs a task where it is called, for a caller that cannot stand still: a start function, a destructor, or C# in the middle of a call. When it wants to wait it traps.
static void runHere(Task *t) {
	Thread *me = current; u32 kept = contextNow;
	current = t->implicit = newThread(t, t->f.call->to.inst);
	current->inside = 1; contextNow = 0;
	runTask(t);
	drop_(current, sizeof *current);
	current = me; contextNow = kept;
	if (!resolved(t)) trap();
}
// The glue put the registers there. Gives what an async caller sees, and else puts the result into the first slot.
EXPORT(call) u32 call(u64 *slots) {
	Task *t = taskOf(slots); const Call *c = t->f.call;
	if (!current || current->inside) runHere(t); else go(t->implicit = newThread(t, c->to.inst));
	// The others of its instance may help it to its end. A function of the game that takes its time holds up only the time.
	if (!(c->flags & ASYNC_TYPE)) while (!resolved(t)) {
		Thread *one = helper(t, 1);
		if (one) go(one);
		else if (helper(t, 0)) block(HELPED, t);
		else trap();
	}
	if (c->flags & FROM_ASYNC && !resolved(t)) return (t->w.index = hold(c->from.inst, SUBTASK, t)) << 4 | t->seen;
	if (!resolved(t)) block(RESOLVED, t);
	deliver(t);
	slots[0] = t->result;
	let(t);
	return RETURNED;
}

// ---- the functions for calls

static Task *mine(void) { Task *t = current ? current->task : 0; if (!t || !(t->f.call->flags & TO_ASYNC)) trap(); return t; }
static u64 givenBack[17];
EXPORT(slots) u64 *slotsOf(void) { return givenBack; }
// of: whose memory and texts. id: which type, as the converter counts them.
EXPORT(taskReturn) void taskReturn(const Side *of, u32 id) {
	mayLeave(of->inst);
	Task *t = mine(); const Side *its = &t->f.call->to;
	if (id != t->f.call->id || of->encoding != its->encoding || of->memory != ~0u && of->memory != its->memory) trap();
	giveResult(t, its, givenBack);
}
EXPORT(taskCancel) void taskCancel(u32 i) { mayLeave(i); Task *t = mine(); if (t->state != CANCELLED) trap(); giveUp(t); }
EXPORT(cancelCall) u32 cancelCall(u32 i, u32 isAsync, u32 k) {
	mayLeave(i);
	Task *t = held(i, k, SUBTASK);
	if (t->isDelivered || t->isCancelling || t->w.set) trap();
	if (resolved(t)) return takeEvent(&t->w);
	t->isCancelling = 1;
	// What the game still gives does not count.
	if (t->f.call->flags & (TO_GAME | TO_SERVICE)) { if (t->f.number) tellsOf(&t->f, CANCEL, 0); t->f.number = 0; change(t, CANCELLED_AFTER); return takeEvent(&t->w); }
	t->w.hasWaiter = 1;
	int begins = t->state == INITIAL; Thread *one = t->implicit;
	t->state = CANCELS;
	if (one && (begins || one->canCancel && isReady(one))) go(one);
	if (!isAsync && !resolved(t)) block(RESOLVED, t);
	t->w.hasWaiter = 0;
	return resolved(t) ? takeEvent(&t->w) : ~0u;
}
EXPORT(dropCall) void dropCall(u32 i, u32 k) {
	mayLeave(i);
	Task *t = held(i, k, SUBTASK);
	if (!t->isDelivered) trap();
	removeHandle(&inst(i)->handles, k);
	joinSet(&t->w, 0);
	t->w.index = 0;
	let(t);
}
EXPORT(press) void press(u32 i, u32 more) { Inst *its = inst(i); its->pressure += more; if (its->pressure >> 16) trap(); }

// ---- sets

EXPORT(newSet) u32 newSet(u32 i) { mayLeave(i); Set *s = make(sizeof *s); *s = (Set){0}; return hold(i, SET, s); }
static u32 takeFrom(const Side *of, Set *s, u32 place) {
	Waitable *w = s->first; u32 payload = w ? takeEvent(w) : 0, at = base(of->memory) + place;
	within(of->memory, place, 8, 4);
	store32(at, w ? w->index : 0); store32(at + 4, payload);
	return w ? w->code : 0;
}
EXPORT(waitSet) u32 waitSet(const Side *of, u32 waits, u32 k, u32 place) {
	mayLeave(of->inst);
	Set *s = held(of->inst, k, SET);
	if (waits && !s->first) { s->waiting++; block(READY, s); s->waiting--; }
	return takeFrom(of, s, place);
}
EXPORT(dropSet) void dropSet(u32 i, u32 k) { mayLeave(i); Set *s = held(i, k, SET); if (s->count || s->waiting) trap(); removeHandle(&inst(i)->handles, k); drop_(s, sizeof *s); }
static Waitable *waitable(u32 i, u32 k) {
	Inst *its = inst(i);
	if (k == 0 || k >= its->handles.n || its->handles.all[k].resource != SUBTASK && its->handles.all[k].resource != END) trap();
	return (Waitable *)its->handles.all[k].thing;
}
EXPORT(join) void join(u32 i, u32 k, u32 set) { mayLeave(i); Waitable *w = waitable(i, k); if (w->hasWaiter) trap(); joinSet(w, set ? held(i, set, SET) : 0); }

// ---- threads that a component makes

static Thread *thread(u32 i, u32 k) { return (Thread *)slot(&inst(i)->threads, k, 1)->thing; }
static Thread *suspended(u32 i, u32 k) { Thread *t = thread(i, k); if (!t->isSuspended) trap(); return t; }
EXPORT(self) u32 self(u32 i) { mayLeave(i); return current->index; }
EXPORT(spawn) u32 spawn(u32 i, u32 run, u32 k, u32 argument) {
	mayLeave(i);
	Thread *t = newThread(current->task, i);
	t->run = run; t->k = k; t->argument = argument; t->isSuspended = 1;
	return t->index = addHandle(&inst(i)->threads, 1, (u32)t, 0);
}
EXPORT(later) void later(u32 i, u32 k) { mayLeave(i); wait_(suspended(i, k), ALWAYS, 0); }
// Stops the one that runs. comesBack: by itself. other: 0, 1 for a suspended one that runs in its place, 2 for one that does so if it can.
EXPORT(rest) u32 rest(u32 i, u32 comesBack, u32 other, u32 k) {
	mayLeave(i);
	Thread *t = other == 1 ? suspended(i, k) : other == 2 ? thread(i, k) : 0;
	if (other == 2) { if (t == current) trap(); if (!isReady(t)) t = 0; }
	instead = t;
	block(comesBack ? ALWAYS : NOTHING, 0);
	return 0;
}

// ---- streams and futures. A value goes straight from the one that writes to the one that reads, when both are there.

enum { IDLE, COPIES, STOPS, OVER };
typedef struct { Side side; u32 id; const Type *type; u32 isFuture, isReader, isAsync; } Flow; // what a function for streams is about
typedef struct { const Side *side; u32 place, count, done; } Part;
struct End { Waitable w; End *other; const Type *type; u32 id, owner, progress, number; Part part; struct Block *blocks; u8 state, isFuture, isReader, hasPart, closes; }; // owner: the instance and 1, or 0 on the way and for the game, which has a number for it. closes: as soon as its value is taken

static End *ended(const Flow *f, u32 k) { End *e = held(f->side.inst, k, END); if (e->id != f->id || e->isFuture != f->isFuture || e->isReader != f->isReader) trap(); return e; }
static End *newEnds(const Type *type, u32 id, u32 isFuture, u32 owner) {
	End *r = make(sizeof *r), *w = make(sizeof *w);
	*r = (End){.type = type, .id = id, .owner = owner, .isFuture = isFuture, .isReader = 1, .other = w, .w.code = isFuture ? 4 : 2};
	*w = *r; w->isReader = 0; w->other = r; w->w.code++;
	return r;
}
EXPORT(pair) u64 pair(const Flow *f) {
	mayLeave(f->side.inst);
	u32 i = f->side.inst;
	End *r = newEnds(f->type, f->id, f->isFuture, i + 1), *w = r->other;
	r->w.index = hold(i, END, r); w->w.index = hold(i, END, w);
	return r->w.index | (u64)w->w.index << 32;
}
static void notify(End *e, u32 count) { e->progress = count; if (e->number) ((void (*)(End *))world()->came)(e); else tell(&e->w); }
static u32 endEvent(End *e) {
	e->hasPart = 0;
	if (e->isFuture) {
		if (e->progress != 1 && e->other) { e->state = IDLE; return 2; }
		e->state = OVER;
		return e->progress != 1;
	}
	u32 how = !e->other ? 1 : e->state == STOPS ? 2 : 0;
	e->state = e->other ? IDLE : OVER;
	return how | e->progress << 4;
}
static Place placeOf(End *e) { u32 size = e->type ? e->type->size : 0; return (Place){e->part.side, e->part.place + e->part.done * size, 0}; }
// ---- the game's end of a stream has no instance. Its values stand here, in blocks that end when the game wants the next ones.

typedef struct Block { struct Block *next; u32 bytes; } Block;
static Block *blocks;
EXPORT(gamesRoom) u32 gamesRoom(u32 old, u32 had, u32 align, u32 bytes) {
	Block *b = make(bytes + sizeof *b);
	b->next = blocks; b->bytes = bytes; blocks = b;
	if (old) __builtin_memcpy(b + 1, (void *)old, had < bytes ? had : bytes);
	return (u32)(b + 1);
}
static void dropBlocks(End *e) { while (e->blocks) { Block *b = e->blocks; e->blocks = b->next; drop_(b, b->bytes + sizeof *b); } }
// Texts and lists that were made while values went to the game.
static void keepBlocks(End *e) { while (blocks) { Block *b = blocks; blocks = b->next; b->next = e->blocks; e->blocks = b; } }

// One end wants what stands in its part.
static __attribute__((noinline)) void flow(End *e) {
	End *o = e->other;
	e->state = COPIES;
	if (!o) return;
	Part *its = &o->part; u32 rest = e->part.count - e->part.done, itsRest = its->count - its->done;
	if (!o->hasPart) { e->hasPart = 1; return; }
	if (e->owner && e->owner == o->owner && e->type && !isNumber(e->type->kind)) trap();
	if (rest && itsRest) {
		u32 n = rest < itsRest ? rest : itsRest;
		if (e->type) copyMany(e->type, placeOf(e->isReader ? o : e), placeOf(e->isReader ? e : o), n, 0);
		keepBlocks(e->isReader ? e : o);
		u32 done = e->part.done += n, itsDone = its->done += n;
		if (itsDone == its->count) o->hasPart = 0;
		// What the game writes waits until all of it is taken.
		if (e->number && !e->isReader && done < e->part.count) e->hasPart = 1;
		// The last thing, for the game may be done with its end then.
		notify(e, done); notify(o, itsDone);
	} else if (rest || e->isReader && !itsRest) { o->hasPart = 0; e->hasPart = 1; notify(o, 0); }
	else notify(e, 0);
}
static u32 event(Waitable *w, u32 isAsync) {
	if (!w->hasEvent) {
		if (isAsync) return ~0u;
		w->hasWaiter = 1;
		block(EVENT, w);
		w->hasWaiter = 0;
	}
	return takeEvent(w);
}
EXPORT(flows) u32 flows(const Flow *f, u32 k, u32 place, u32 n) {
	mayLeave(f->side.inst);
	End *e = ended(f, k);
	if (e->state != IDLE || e->w.set && !f->isAsync || n >> 28) trap();
	if (e->type) { if ((u64)n * e->type->size >> 32) trap(); within(f->side.memory, place, n * e->type->size, e->type->align); }
	e->part.side = &f->side; e->part.place = place; e->part.count = n; e->part.done = 0;
	flow(e);
	return event(&e->w, f->isAsync);
}
EXPORT(cancelFlow) u32 cancelFlow(const Flow *f, u32 k) {
	mayLeave(f->side.inst);
	End *e = ended(f, k);
	if (e->state != COPIES || e->w.hasWaiter || e->w.set && !f->isAsync) trap();
	e->state = STOPS;
	if (!e->w.hasEvent) notify(e, 0);
	return event(&e->w, f->isAsync);
}
static void dropEnd(End *e) {
	End *o = e->other;
	if (o) { o->other = 0; if (o->state != OVER && !o->w.hasEvent) notify(o, 0); }
	joinSet(&e->w, 0);
	dropBlocks(e);
	drop_(e, sizeof *e);
}
EXPORT(dropFlow) void dropFlow(const Flow *f, u32 k) {
	mayLeave(f->side.inst);
	End *e = ended(f, k);
	if (e->state == COPIES || e->state == STOPS || e->isFuture && !e->isReader && e->state != OVER) trap();
	removeHandle(&inst(f->side.inst)->handles, k);
	dropEnd(e);
}
static End *takeAway(u32 i, u32 k, End *e) { if (e->state != IDLE || e->w.set) trap(); removeHandle(&inst(i)->handles, k); e->w.index = 0; e->owner = 0; return e; }
// What comes out of the one goes into the other one, without anybody in between.
EXPORT(forward) void forward(const Flow *reads, const Flow *writes, u32 k, u32 l) {
	u32 i = reads->side.inst;
	mayLeave(i);
	End *from = takeAway(i, k, ended(reads, k)), *to = takeAway(i, l, ended(writes, l)), *w = from->other, *r = to->other;
	if (w == to || !w || !r) { dropEnd(from); dropEnd(to); return; }
	w->other = r; r->other = w;
	drop_(from, sizeof *from); drop_(to, sizeof *to);
	if (!w->hasPart || !r->hasPart) return;
	End *less = r->part.count - r->part.done < w->part.count - w->part.done ? r : w;
	less->hasPart = 0;
	flow(less);
}
static void copyEnd(const Type *t, Place a, Place b) {
	u32 k = load(&a, 4), i = a.side->inst, to = b.side->inst;
	End *e = held(i, k, END);
	if (!e->isReader || e->isFuture != (t->kind == FUTURE) || e->id != t->count) trap();
	takeAway(i, k, e);
	e->owner = to + 1;
	store(&b, 4, e->w.index = hold(to, END, e));
}

// ---- error contexts. The standard allows an engine to forget what they say.

EXPORT(newFault) u32 newFault(const Side *of, u32 at, u32 n) { mayLeave(of->inst); within(of->memory, at, n, 1); return hold(of->inst, FAULT, 0); }
EXPORT(faultSays) void faultSays(const Side *of, u32 k, u32 at) { mayLeave(of->inst); held(of->inst, k, FAULT); within(of->memory, at, 8, 4); at += base(of->memory); store32(at, 0); store32(at + 4, 0); }
EXPORT(dropFault) void dropFault(u32 i, u32 k) { mayLeave(i); held(i, k, FAULT); removeHandle(&inst(i)->handles, k); }
static void copyFault(Place a, Place b) { held(a.side->inst, load(&a, 4), FAULT); store(&b, 4, hold(b.side->inst, FAULT, 0)); }

// ---- for the game

// A slice can end anywhere: in the middle of an allocator of a component, or of this file. So C# comes in only between two turns, where tasks() asks what it wants, or when it is C#'s turn.
static void pump(void) {
	for (u64 w; (w = next());) {
		u32 what = w & 15, number = (u32)w >> 4, x = w >> 32;
		if (what > HERE) { ((void (*)(u32, u32, u32))world()->acts)(what, number, x); continue; }
		if (what == HERE && world()->direct) { ((void (*)(u32, u32))world()->direct)(x, number); continue; }
		Task *t = newTask((const Call *)x);
		t->holds = 1; t->f.number = number; calls++;
		// Nobody waits for the news that this one is done.
		if (what == HERE) { int was = isBack; runHere(t); isBack = was; continue; }
		wait_(t->implicit = newThread(t, t->f.call->to.inst), ALWAYS, 0);
		if (world()->direct) { t->under = newest; newest = t; }
	}
}
// The ends of streams that the game has, by their number.
static End **games; static u32 gamesN;
// Lets somebody go on, and says whether anybody could. Who waits for the game is asked now and then, and before all stand still.
static int turn(u32 turns) {
	contextNow = 0;
	Thread *t = first;
	while (t && !isReady(t)) t = t->next;
	if (t && turns & 15) { go(t); return 1; }
	u32 hosts = 0, went = 0;
	for (Thread *one = first; one; one = one->next) hosts += one->why == HOST;
	for (; hosts; hosts--) { Thread *one = first; while (one && one->why != HOST) one = one->next; if (one) went |= go(one); }
	return t || went;
}
// The first stack for ConvertedComponent.cs, which never ends.
static void tasks(void) {
	for (u32 turns = 1;; turns++) {
		if (isBack) { isBack = 0; idle(2); }
		pump();
		// C and Rust have the variables of all functions without async on one stack. So the last one has to end first.
		if (world()->direct) { contextNow = 0; if (!newest || !go(newest->implicit)) idle(newest != 0); continue; }
		if (turn(turns)) continue;
		u32 outside = 0;
		for (Thread *one = first; one; one = one->next) outside |= one->why >= HELPED;
		for (u32 i = 0; i < gamesN; i++) outside |= games[i] && games[i]->other;
		idle(outside ? 1 : calls ? 3 : 0);
	}
}

// The one function that ConvertedComponent.cs calls: the first stack, or only what C# wants.
EXPORT(task) void task(u32 what) { if (what == 1) tasks(); else pump(); }

// For a game that knows the functions itself, each is an ordinary one that asks for a task, puts the registers there and calls this. It gives the place of those of the result. Others go on meanwhile, also those that a call before it left. When all of them wait for the game, this one does.
EXPORT(goes) u64 *goes(u64 *slots) {
	Task *t = taskOf(slots); void *all;
	if (current) runHere(t);
	else {
		wait_(t->implicit = newThread(t, t->f.call->to.inst), ALWAYS, 0);
		for (u32 turns = 1; !resolved(t); turns++) if (!turn(turns)) waitForGame();
	}
	if ((all = (void *)(u32)t->result)) { __builtin_memcpy(givenBack, all, REGISTERS); drop_(all, REGISTERS); }
	let(t);
	return givenBack;
}
// Goes on with what calls left behind, until nobody waits for anything of the game.
EXPORT(others) void others(void) {
	if (current) trap();
	for (u32 turns = 1;; turns++) if (!turn(turns)) {
		Thread *t = first;
		while (t && t->why != HOST) t = t->next;
		if (!t) return;
		waitForGame();
	}
}

#include "game.c"
