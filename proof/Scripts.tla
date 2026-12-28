----------------------------- MODULE Scripts -----------------------------
\* Scripts that wait for answers of the game and hold objects of it, in an engine that goes back to a moment before when one of them was stopped.
\* The code: ScriptHost.cs (Remember, Back, Stopped, Use, Await, Send, Drop) and GuestHost.cs (Update, Leave, Tasks, ForgetTasks). steps.txt says which step is which line.
\* The engine and C# each keep a list of the questions and a row of the objects. When the engine goes back, C# has to go back with it, but the game does not: a script that got its answer may have given a reward.
\* A question is <<its number, which one it is>>: the numbers begin anew with each start of the app, and which one it is stays its own for ever.
EXTENDS Integers, FiniteSets

CONSTANTS
    Questions,  \* how many are asked at most, in all starts
    Things,     \* objects of the game
    Places,     \* numbers that they can get
    MaxStarts,  \* of the app
    Broken

Nobody == 0
Empty == [p \in Places |-> Nobody]
None == [is |-> FALSE, waits |-> {}, holds |-> Empty, list |-> {}, things |-> Empty]

VARIABLES
    asked, number,      \* how many questions there were, and the number that the last one of this start got
    waits, holds,       \* the engine: the questions whose answer a script waits for, and the object that it has for each number
    list, things,       \* C#: the questions, and the object of each number
    over,               \* the questions that are over: Update took their answer to give it to a script
    done,               \* the questions whose task has ended
    got,                \* of a question: how often a script got its answer
    wrong,              \* whether an answer reached the script of another question
    phase, at,          \* "rest", "runs", "gives": the answer to the question at is on its way into the engine, or "stopped"
    busy,               \* a call of another module stands in the middle of its work in this store
    kept,               \* what Remember kept
    disk,               \* a state that SavedStart or the game wrote
    starts

engine == <<waits, holds>>
host == <<number, list, things>>
fate == <<asked, over, done, got, wrong>>
vars == <<engine, host, fate, phase, at, busy, kept, disk, starts>>

Init ==
    /\ asked = 0 /\ number = 0 /\ waits = {} /\ holds = Empty /\ list = {} /\ things = Empty
    /\ over = {} /\ done = {} /\ got = [q \in 1..Questions |-> 0] /\ wrong = FALSE
    /\ phase = "rest" /\ at = <<0, 0>> /\ busy = FALSE /\ kept = None /\ disk = None /\ starts = 1

\* ---------------------------------------------------------------- scripts
Run == phase = "rest" /\ phase' = "runs" /\ UNCHANGED <<engine, host, fate, at, busy, kept, disk, starts>>
\* It is at its end or waits, and with it the call for an answer.
Rests ==
    /\ phase = "runs" /\ phase' = "rest" /\ at' = <<0, 0>>
    /\ over' = IF "over at the end" \in Broken /\ at[2] /= 0 THEN over \cup {at[2]} ELSE over
    /\ UNCHANGED <<engine, host, asked, done, got, wrong, busy, kept, disk, starts>>

\* A script calls a method whose answer comes later, and waits.
Asks ==
    /\ phase = "runs" /\ asked < Questions
    /\ asked' = asked + 1 /\ number' = number + 1
    /\ waits' = waits \cup {<<number + 1, asked + 1>>} /\ list' = list \cup {<<number + 1, asked + 1>>}
    /\ UNCHANGED <<holds, things, over, done, got, wrong, phase, at, busy, kept, disk, starts>>

\* Lua: a script resumes a coroutine that waits. That one goes on with an error, and nobody waits for the answer any more. After a stop it waits again, and gets the answer that it never had.
GivesUp(q) ==
    /\ phase = "runs" /\ q \in waits
    /\ waits' = waits \ {q} /\ list' = {x \in list : x[1] /= q[1]}
    /\ UNCHANGED <<holds, number, things, fate, phase, at, busy, kept, disk, starts>>

\* An object goes to the engine. One that has a number keeps it.
Hands(t) ==
    /\ phase = "runs"
    /\ \E p \in Places :
        /\ IF \E x \in Places : things[x] = t THEN things[p] = t ELSE things[p] = Nobody
        /\ things' = [things EXCEPT ![p] = t] /\ holds' = [holds EXCEPT ![p] = t]
    /\ UNCHANGED <<waits, number, list, fate, phase, at, busy, kept, disk, starts>>
\* The engine lets go of it, and the number can belong to another one.
Drops(p) ==
    /\ phase = "runs" /\ holds[p] /= Nobody
    /\ holds' = [holds EXCEPT ![p] = Nobody] /\ things' = [things EXCEPT ![p] = Nobody]
    /\ UNCHANGED <<waits, number, list, fate, phase, at, busy, kept, disk, starts>>

\* ---------------------------------------------------------------- answers
\* The player pressed, or the server spoke. At any time, also for a question that nobody waits for any more.
Ends(q) == q \in 1..asked /\ q \notin done /\ done' = done \cup {q} /\ UNCHANGED <<engine, host, asked, over, got, wrong, phase, at, busy, kept, disk, starts>>

\* Update takes the question out of the list. From here on it is over, also when the engine is stopped before the script hears of it.
Update(q) ==
    /\ phase = "rest" /\ q \in list /\ q[2] \in done
    /\ list' = list \ {q} /\ phase' = "gives" /\ at' = q
    /\ over' = IF "given again" \in Broken \/ "over at the end" \in Broken THEN over ELSE over \cup {q[2]}
    /\ UNCHANGED <<engine, number, things, asked, done, got, wrong, busy, kept, disk, starts>>
\* guest_done: the script of this number goes on.
Gives ==
    /\ phase = "gives" /\ phase' = "runs"
    /\ LET who == {x \in waits : x[1] = at[1]}
       IN /\ waits' = waits \ who
          /\ wrong' = (wrong \/ \E x \in who : x /= at)
          /\ got' = [q \in 1..Questions |-> got[q] + IF \E x \in who : x[2] = q THEN 1 ELSE 0]
    /\ UNCHANGED <<holds, host, asked, over, done, at, busy, kept, disk, starts>>

\* ---------------------------------------------------------------- a stop, and the way back
\* A limit or a trap ends the script anywhere in its work, also on the way of an answer.
Stop ==
    /\ phase \in {"runs", "gives"} /\ phase' = "stopped" /\ at' = <<0, 0>>
    /\ list' = IF "none forgotten" \in Broken THEN list ELSE {}
    /\ UNCHANGED <<engine, number, things, fate, busy, kept, disk, starts>>

\* At once, in the next Update, or before the next script. Not while another call of the store is open.
Back ==
    /\ phase = "stopped" /\ kept.is /\ ~busy
    /\ waits' = kept.waits /\ holds' = kept.holds
    /\ things' = IF "objects stay" \in Broken THEN things ELSE kept.things
    /\ list' = list \cup {x \in kept.list : x[2] \notin over}
    /\ number' = IF "numbers begin anew" \in Broken THEN 0 ELSE number
    /\ phase' = "rest"
    /\ UNCHANGED <<fate, at, busy, kept, disk, starts>>

Remember ==
    /\ phase = "rest" /\ ~busy
    /\ kept' = [is |-> TRUE, waits |-> waits, holds |-> holds, list |-> list, things |-> things]
    /\ UNCHANGED <<engine, host, fate, phase, at, busy, disk, starts>>

\* A call of another plugin of the store that waits, or its end.
Other == busy' = ~busy /\ UNCHANGED <<engine, host, fate, phase, at, kept, disk, starts>>

\* ---------------------------------------------------------------- the next start of the app
Save ==
    /\ phase = "rest" /\ ~busy
    /\ disk' = [None EXCEPT !.is = TRUE, !.waits = waits, !.holds = holds]
    /\ UNCHANGED <<engine, host, fate, phase, at, busy, kept, starts>>
\* The app ends at any moment and goes on from the state. The engine forgets whom it waited for and what it held, for C# begins with nothing.
Use ==
    /\ disk.is /\ starts < MaxStarts /\ starts' = starts + 1
    /\ waits' = (IF "forgets nothing" \in Broken THEN disk.waits ELSE {})
    /\ holds' = (IF "forgets nothing" \in Broken THEN disk.holds ELSE Empty)
    /\ number' = 0 /\ list' = {} /\ things' = Empty /\ kept' = None /\ busy' = FALSE /\ phase' = "rest" /\ at' = <<0, 0>>
    /\ UNCHANGED <<fate, disk>>

Next ==
    \/ Run \/ Rests \/ Asks \/ Gives \/ Stop \/ Back \/ Remember \/ Other \/ Save \/ Use
    \/ \E q \in waits \cup list : GivesUp(q) \/ Update(q)
    \/ \E q \in 1..Questions : Ends(q)
    \/ \E t \in Things : Hands(t)
    \/ \E p \in Places : Drops(p)
Spec == Init /\ [][Next]_vars

\* ---------------------------------------------------------------- what has to hold
\* A script gets each answer once, however often the engine goes back. So a reward behind an "await" is given once.
OnlyOnce == \A q \in 1..Questions : got[q] <= 1

\* And never with the answer to another question.
RightAnswer == ~wrong

\* Whoever waits, and whose question is not over, is in the list, so the answer comes. And nobody is there for whom no script waits.
NoneLost == phase \in {"rest", "runs"} => list = {x \in waits : x[2] \notin over}

\* A number means the same object for a script and for C#.
RightObject == phase \in {"rest", "runs"} => holds = things
===========================================================================
