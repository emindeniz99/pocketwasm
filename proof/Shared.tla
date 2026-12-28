------------------------------ MODULE Shared ------------------------------
\* Several calls of one module that share one Stacks, as plugins/components/join makes them of async functions: each call makes a task and has a scheduler of its own, "goes" in tasks.c. That one lets all tasks go on until its own is over, and stands in "wait" when all of them wait for the game. So any call may finish the task of any other one.
\* Stacks.tla has one scheduler, and looks closer at where the registers of a task are. Here a task is only a state.
\* The code: Stacks.cs (Wait, Came, Turn, Lost), Pause.cs (Pending.IsHere, Store.IsTurnOf, GoesOn), and tasks.c.
EXTENDS Integers, Sequences, FiniteSets

CONSTANTS
    Calls,      \* 1 to how many, each with one task that has its number
    Questions,  \* that each task asks C#
    Yields,     \* how often a task lets the others go on without a question
    AnyOrder,   \* Store.AnyOrder
    Broken

C == 1..Calls
Q == 1..Questions

VARIABLES
    call,       \* "none", "runs", "middle" when its steps ran out, "waits" in wait, "over", or "stopped" by a trap or the game
    pile,       \* the calls that began and are not over, the last one on top: Execution.Before
    open,       \* the task that the call which runs goes on with, or 0. It stays so while that call is in the middle
    task,       \* "none", "ready", "host" when it waits for an answer, "open", "over", "gone"
    asked, yields, got, \* of a task: how many questions, how often it let others go on, and the answers that it has
    here,       \* the answers that C# gave
    changed,    \* Stacks.Turns is another number than the one that the Pending of this call has
    \* Not in the code, only for the rules:
    news,       \* something happened since this call looked the last time
    lost        \* the tasks that may be gone

vars == <<call, pile, open, task, asked, yields, got, here, changed, news, lost>>

Init ==
    /\ call = [c \in C |-> "none"] /\ pile = <<>> /\ open = 0 /\ task = [c \in C |-> "none"]
    /\ asked = [c \in C |-> 0] /\ yields = [c \in C |-> 0] /\ got = [c \in C |-> <<>>] /\ here = {}
    /\ changed = [c \in C |-> FALSE] /\ news = [c \in C |-> FALSE] /\ lost = {}

Runs(c) == call[c] = "runs"
Waiting == {t \in C : task[t] = "host"}
HasAnswer(t) == <<t, asked[t]>> \in here
\* Stacks.Came
Came == IF \E t \in Waiting : HasAnswer(t) THEN 2 ELSE IF Waiting /= {} THEN 1 ELSE 0
\* Pending.IsHere of the "wait" of a call
IsHere(c) == (changed[c] /\ "Turns is not looked at" \notin Broken) \/ Came = 2 \/ (Came = 0 /\ "waits for nobody" \notin Broken)
Top == pile[Len(pile)]
\* Store.IsTurnOf
IsTurn(c, begins) == IF AnyOrder \/ pile = <<>> THEN TRUE ELSE Top = c \/ (call[Top] = "waits" /\ begins)
\* What the game has to keep to with AnyOrder, and what the pile keeps to without: nobody comes in while one stands in the middle.
NobodyInside(c) == \A d \in C \ {c} : call[d] \notin {"runs", "middle"}

All(what) == [c \in C |-> what]
Without(c) == SelectSeq(pile, LAMBDA d : d /= c)

\* ---------------------------------------------------------------- the game
Begins(c) ==
    /\ call[c] = "none" /\ (\A d \in 1..(c - 1) : call[d] /= "none")
    /\ NobodyInside(c) /\ IsTurn(c, TRUE)
    /\ call' = [call EXCEPT ![c] = "runs"] /\ task' = [task EXCEPT ![c] = "ready"] /\ pile' = Append(pile, c)
    /\ UNCHANGED <<open, asked, yields, got, here, changed, news, lost>>

GoesOn(c) ==
    /\ call[c] = "middle" \/ (call[c] = "waits" /\ IsHere(c))
    /\ NobodyInside(c) /\ IsTurn(c, FALSE)
    /\ call' = [call EXCEPT ![c] = "runs"]
    /\ UNCHANGED <<pile, open, task, asked, yields, got, here, changed, news, lost>>

\* Pending.Done, late, in any order, or never. Also for a task that is gone.
Answers(t) ==
    /\ asked[t] > 0 /\ ~HasAnswer(t)
    /\ here' = here \cup {<<t, asked[t]>>}
    /\ news' = IF task[t] = "host" THEN All(TRUE) ELSE news
    /\ UNCHANGED <<call, pile, open, task, asked, yields, got, changed, lost>>

\* A trap, an exception of C#, or Execution.Stop. Store.Lost ends the task that this call goes on with, whoever made it, and no other one.
Falls(c) ==
    LET inside == IF call[c] \in {"runs", "middle"} /\ open /= 0 THEN {open} ELSE {}
        gone == IF "a trap ends all tasks" \in Broken THEN {t \in C : task[t] \in {"ready", "host", "open"}} ELSE inside IN
    /\ call[c] \in {"runs", "middle", "waits"}
    /\ call' = [call EXCEPT ![c] = "stopped"] /\ pile' = Without(c)
    /\ task' = [t \in C |-> IF t \in gone THEN "gone" ELSE task[t]] /\ lost' = lost \cup inside
    /\ open' = IF inside = {} THEN open ELSE 0
    /\ news' = IF inside = {} THEN news ELSE All(TRUE)
    /\ UNCHANGED <<asked, yields, got, here, changed>>

\* Stacks.Stop
StopsAll ==
    LET gone == {t \in C : task[t] \in {"ready", "host"}} IN
    /\ gone /= {}
    /\ task' = [t \in C |-> IF t \in gone THEN "gone" ELSE task[t]] /\ lost' = lost \cup gone /\ news' = All(TRUE)
    /\ UNCHANGED <<call, pile, open, asked, yields, got, here, changed>>

\* ---------------------------------------------------------------- the scheduler of a call, between two tasks
Free(c) == Runs(c) /\ open = 0
OwnIsOver(c) == task[c] = "over"

\* resume: one that is ready, or that waits and has its answer. Turns counts it.
Resumes(c, t) ==
    /\ Free(c) /\ ~OwnIsOver(c)
    /\ task[t] = "ready" \/ (task[t] = "host" /\ HasAnswer(t))
    /\ open' = t /\ task' = [task EXCEPT ![t] = "open"]
    /\ got' = IF task[t] = "ready" THEN got
              ELSE [got EXCEPT ![t] = Append(@, IF "the first answer" \in Broken THEN CHOOSE a \in here : \A b \in here : a[1] <= b[1] ELSE <<t, asked[t]>>)]
    /\ changed' = All(TRUE) /\ news' = All(TRUE)
    /\ UNCHANGED <<call, pile, asked, yields, here, lost>>

\* wait: no task can go on, and at least one waits for the game. It takes the number of Turns with it. With an answer that came just now it gives the turn back at once: nothing changes.
Waits(c) ==
    /\ Free(c) /\ ~OwnIsOver(c) /\ (\A t \in C : task[t] /= "ready") /\ Came = 1
    /\ call' = [call EXCEPT ![c] = "waits"]
    /\ changed' = IF "a look counts" \in Broken THEN [d \in C |-> d /= c] ELSE [changed EXCEPT ![c] = FALSE]
    /\ news' = [news EXCEPT ![c] = FALSE]
    /\ UNCHANGED <<pile, open, task, asked, yields, got, here, lost>>

\* wait with nobody who waits: a trap, "no stack waits for the game". And the last line of goes.
Ends(c) ==
    /\ Free(c) /\ (OwnIsOver(c) \/ (Came = 0 /\ \A t \in C : task[t] /= "ready"))
    /\ call' = [call EXCEPT ![c] = IF OwnIsOver(c) THEN "over" ELSE "stopped"] /\ pile' = Without(c)
    /\ UNCHANGED <<open, task, asked, yields, got, here, changed, news, lost>>

\* The steps of Run are used up, anywhere.
Slice(c) ==
    /\ Runs(c) /\ call' = [call EXCEPT ![c] = "middle"]
    /\ UNCHANGED <<pile, open, task, asked, yields, got, here, changed, news, lost>>

\* ---------------------------------------------------------------- the task that is open, in the call that runs
Inside == open /= 0 /\ \E c \in C : Runs(c)
Asks ==
    /\ Inside /\ asked[open] < Questions
    /\ asked' = [asked EXCEPT ![open] = @ + 1] /\ task' = [task EXCEPT ![open] = "host"] /\ open' = 0
    /\ UNCHANGED <<call, pile, yields, got, here, changed, news, lost>>
Suspends ==
    /\ Inside /\ yields[open] < Yields
    /\ yields' = [yields EXCEPT ![open] = @ + 1] /\ task' = [task EXCEPT ![open] = "ready"] /\ open' = 0
    /\ UNCHANGED <<call, pile, asked, got, here, changed, news, lost>>
IsOver ==
    /\ Inside /\ asked[open] = Questions
    /\ task' = [task EXCEPT ![open] = "over"] /\ open' = 0
    /\ UNCHANGED <<call, pile, asked, yields, got, here, changed, news, lost>>

Next ==
    \/ StopsAll \/ Asks \/ Suspends \/ IsOver
    \/ \E c \in C : Begins(c) \/ GoesOn(c) \/ Answers(c) \/ Falls(c) \/ Waits(c) \/ Ends(c) \/ Slice(c)
    \/ \E c \in C, t \in C : Resumes(c, t)
Spec == Init /\ [][Next]_vars

\* ---------------------------------------------------------------- what has to hold
\* Each answer is in the task that asked, once, and a call that comes to its end has all of its own.
RightAnswer ==
    /\ \A t \in C : \A i \in 1..Len(got[t]) : got[t][i] = <<t, i>>
    /\ \A c \in C : call[c] = "over" => task[c] = "over" /\ Len(got[c]) = Questions

\* A call that stands in wait while its task is over may go on, whoever finished that.
SeesTheEnd == \A c \in C : call[c] = "waits" /\ OwnIsOver(c) => IsHere(c)

\* A call goes on only when something happened since it looked. Without this two calls could wake each other for ever.
NoneSpins == \A c \in C : call[c] = "waits" /\ IsHere(c) => news[c]

\* A trap or a stop takes the task that it was in, and leaves those of all others. And no call ends with an error because of its scheduler while its task is still there.
OthersStay ==
    /\ \A t \in C : task[t] = "gone" => t \in lost
    /\ \A c \in C : Free(c) /\ ~OwnIsOver(c) /\ Came = 0 /\ (\A t \in C : task[t] /= "ready") => task[c] = "gone"

\* Nobody waits for an answer when nobody asked.
NeverStuck == \A c \in C : call[c] = "waits" /\ Came = 0 => IsHere(c)

\* The game calls Run in each frame, and the module does its work. Nothing here says that C# answers.
Works ==
    /\ \A c \in C : SF_vars(GoesOn(c))
    /\ SF_vars(Asks \/ IsOver \/ \E c \in C : Waits(c) \/ Ends(c) \/ \E t \in C : Resumes(c, t))
IsEnded(c) == call[c] \in {"over", "stopped"}
\* With AnyOrder: a call whose task is over comes to its end, also when no other answer ever comes.
Fair == Spec /\ Works /\ IF AnyOrder THEN TRUE ELSE \A t \in C : WF_vars(Answers(t))
\* Without it the last one that began ends first, so all answers have to come. Then every call comes to its end.
NoneLost == \A c \in C : (IF AnyOrder THEN task[c] = "over" ELSE call[c] /= "none") ~> IsEnded(c)
===========================================================================
