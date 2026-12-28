----------------------------- MODULE Scripts -----------------------------
\* Scripts that wait for answers of the game and hold objects of it, in an engine that goes back to a moment before when one of them was stopped.
\* A script that Begin has begun stands in the middle of its work between two frames. Then the game does what it likes, and nothing of it may enter the engine.
\* The code: ScriptHost.cs (Remember, Back, Stopped, Use, Await, Send, Drop), ScriptRun.cs (GoOn, Stop) and GuestHost.cs (Update, Leave, Tasks, ForgetTasks). steps.txt says which step is which line.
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
None == [is |-> FALSE, waits |-> {}, holds |-> Empty, list |-> {}, things |-> Empty, middle |-> FALSE]

VARIABLES
    asked, number,      \* how many questions there were, and the number that the last one of this start got
    waits, holds,       \* the engine: the questions whose answer a script waits for, and the object that it has for each number
    list, things,       \* C#: the questions, and the object of each number
    given,              \* of a question: 0, 1 when Update took its answer to give it to a script, 2 when it took the error for one that was left behind
    done,               \* the questions whose task has ended
    got, told,          \* of a question: how often a script got its answer, and how often the error
    wrong,              \* whether an answer reached the script of another question
    phase, at,          \* "rest", "runs", "stands" between two frames, "gives": the answer to the question at, or the error, is on its way into the engine, or "stopped"
    busy,               \* a call of another module stands in the middle of its work in this store
    kept,               \* what Remember kept
    disk,               \* a state that SavedStart or the game wrote
    starts,
    late                \* ScriptHost.isOutdated, and whether a script was stopped when the engine could not be remembered since

engine == <<waits, holds>>
host == <<number, list, things>>
fate == <<asked, given, done, got, told, wrong>>
vars == <<engine, host, fate, phase, at, busy, kept, disk, starts, late>>

Init ==
    /\ asked = 0 /\ number = 0 /\ waits = {} /\ holds = Empty /\ list = {} /\ things = Empty
    /\ given = [q \in 1..Questions |-> 0] /\ done = {} /\ got = given /\ told = given /\ wrong = FALSE
    /\ phase = "rest" /\ at = <<0, 0>> /\ busy = FALSE /\ kept = None /\ disk = None /\ starts = 1 /\ late = [is |-> FALSE, stopped |-> FALSE]

\* ---------------------------------------------------------------- scripts
\* Ready and Update call Back first, and that remembers what the errors did.
May == late.is => busy \/ ~kept.is \/ "never remembers" \in Broken
Run == phase = "rest" /\ May /\ phase' = "runs" /\ UNCHANGED <<engine, host, fate, at, busy, kept, disk, starts, late>>
\* It is at its end or waits, and with it the call for an answer.
Rests ==
    /\ phase = "runs" /\ phase' = "rest" /\ at' = <<0, 0>>
    /\ given' = IF "over at the end" \in Broken /\ at[2] /= 0 THEN [given EXCEPT ![at[2]] = @ + 1] ELSE given
    /\ UNCHANGED <<engine, host, asked, done, got, told, wrong, busy, kept, disk, starts, late>>

\* The time of this frame is over, and it goes on in the next one. Also a call for an answer, of a script that was begun like this.
Pauses == phase = "runs" /\ phase' = "stands" /\ UNCHANGED <<engine, host, fate, at, busy, kept, disk, starts, late>>
GoesOn == phase = "stands" /\ phase' = "runs" /\ UNCHANGED <<engine, host, fate, at, busy, kept, disk, starts, late>>

\* A script calls a method whose answer comes later, and waits.
Asks ==
    /\ phase = "runs" /\ asked < Questions
    /\ asked' = asked + 1 /\ number' = number + 1
    /\ waits' = waits \cup {<<number + 1, asked + 1>>} /\ list' = list \cup {<<number + 1, asked + 1>>}
    /\ UNCHANGED <<holds, things, given, done, got, told, wrong, phase, at, busy, kept, disk, starts, late>>

\* Lua: a script resumes a coroutine that waits. That one goes on with an error, and nobody waits for the answer any more. After a stop it waits again, and gets the answer that it never had.
GivesUp(q) ==
    /\ phase = "runs" /\ q \in waits
    /\ waits' = waits \ {q} /\ list' = {x \in list : x[1] /= q[1]}
    /\ UNCHANGED <<holds, number, things, fate, phase, at, busy, kept, disk, starts, late>>

\* An object goes to the engine. One that has a number keeps it.
Hands(t) ==
    /\ phase = "runs"
    /\ \E p \in Places :
        /\ IF \E x \in Places : things[x] = t THEN things[p] = t ELSE things[p] = Nobody
        /\ things' = [things EXCEPT ![p] = t] /\ holds' = [holds EXCEPT ![p] = t]
    /\ UNCHANGED <<waits, number, list, fate, phase, at, busy, kept, disk, starts, late>>
\* The engine lets go of it, and the number can belong to another one.
Drops(p) ==
    /\ phase = "runs" /\ holds[p] /= Nobody
    /\ holds' = [holds EXCEPT ![p] = Nobody] /\ things' = [things EXCEPT ![p] = Nobody]
    /\ UNCHANGED <<waits, number, list, fate, phase, at, busy, kept, disk, starts, late>>

\* ---------------------------------------------------------------- answers
\* The player pressed, or the server spoke. At any time, also for a question that nobody waits for any more.
Ends(q) == q \in 1..asked /\ q \notin done /\ done' = done \cup {q} /\ UNCHANGED <<engine, host, asked, given, got, told, wrong, phase, at, busy, kept, disk, starts, late>>

\* Update takes the question out of the list. From here on its answer is given, also when the engine is stopped before the script hears of it. One that is given already comes as an error, and after errors nothing else before Settle.
Update(q) ==
    /\ phase = "rest" /\ q \in list /\ q[2] \in done /\ (given[q[2]] = 0 => May)
    /\ list' = list \ {q} /\ phase' = "gives" /\ at' = q
    /\ given' = IF "given again" \in Broken \/ "over at the end" \in Broken THEN given ELSE [given EXCEPT ![q[2]] = IF @ = 2 THEN 2 ELSE @ + 1]
    /\ late' = [late EXCEPT !.is = @ \/ given[q[2]] > 0]
    /\ UNCHANGED <<engine, number, things, asked, done, got, told, wrong, busy, kept, disk, starts>>
\* guest_done: the script of this number goes on.
Gives ==
    /\ phase = "gives" /\ phase' = "runs"
    /\ LET who == {x \in waits : x[1] = at[1]}
           Plus(count) == [q \in 1..Questions |-> count[q] + IF \E x \in who : x[2] = q THEN 1 ELSE 0]
           isError == given[at[2]] = 2
       IN /\ waits' = waits \ who
          /\ wrong' = (wrong \/ \E x \in who : x /= at)
          /\ got' = IF isError THEN got ELSE Plus(got)
          /\ told' = IF isError THEN Plus(told) ELSE told
    /\ UNCHANGED <<holds, host, asked, given, done, at, busy, kept, disk, starts, late>>

\* ---------------------------------------------------------------- a stop, and the way back
\* A limit or a trap ends the script anywhere in its work, also on the way of an answer. The game gives up one that stands.
Stop ==
    /\ phase \in {"runs", "gives", "stands"} /\ phase' = "stopped" /\ at' = <<0, 0>>
    /\ list' = IF "none forgotten" \in Broken THEN list ELSE {}
    /\ late' = [late EXCEPT !.stopped = @ \/ (late.is /\ (busy \/ (at[2] /= 0 /\ given[at[2]] = 2)))]
    /\ UNCHANGED <<engine, number, things, fate, busy, kept, disk, starts>>

\* At once, in the next Update, or before the next script. Not while another call of the store is open.
Back ==
    /\ phase = "stopped" /\ kept.is /\ ~busy
    /\ waits' = kept.waits /\ holds' = kept.holds
    /\ things' = IF "objects stay" \in Broken THEN things ELSE kept.things
    /\ list' = list \cup {x \in kept.list : given[x[2]] < (IF "left behind" \in Broken THEN 1 ELSE IF "an error each time" \in Broken THEN 3 ELSE 2)}
    /\ late' = [late EXCEPT !.is = FALSE]
    /\ number' = IF "numbers begin anew" \in Broken THEN 0 ELSE number
    /\ phase' = "rest"
    /\ UNCHANGED <<fate, at, busy, kept, disk, starts>>

\* The game calls it, and Back does after errors.
Whole == phase = "rest" \/ ("in the middle" \in Broken /\ phase = "stands")
Remember ==
    /\ Whole /\ ~busy /\ late' = [late EXCEPT !.is = FALSE]
    /\ "never remembers" \in Broken => ~late.is
    /\ kept' = [is |-> TRUE, waits |-> waits, holds |-> holds, list |-> list, things |-> things, middle |-> phase = "stands"]
    /\ UNCHANGED <<engine, host, fate, phase, at, busy, disk, starts>>

\* A call of another plugin of the store that waits, or its end. One that ends while a script stands leaves no moment to remember what errors did before that script.
Other ==
    /\ phase \in {"rest", "stopped", "stands"} /\ busy' = ~busy
    /\ late' = [late EXCEPT !.stopped = @ \/ (late.is /\ phase = "stands")]
    /\ UNCHANGED <<engine, host, fate, phase, at, kept, disk, starts>>

\* ---------------------------------------------------------------- the next start of the app
Save ==
    /\ Whole /\ ~busy
    /\ disk' = [None EXCEPT !.is = TRUE, !.waits = waits, !.holds = holds, !.middle = phase = "stands"]
    /\ UNCHANGED <<engine, host, fate, phase, at, busy, kept, starts, late>>
\* The app ends at any moment and goes on from the state. The engine forgets whom it waited for and what it held, for C# begins with nothing.
Use ==
    /\ disk.is /\ starts < MaxStarts /\ starts' = starts + 1
    /\ waits' = (IF "forgets nothing" \in Broken THEN disk.waits ELSE {})
    /\ holds' = (IF "forgets nothing" \in Broken THEN disk.holds ELSE Empty)
    /\ number' = 0 /\ list' = {} /\ things' = Empty /\ kept' = None /\ busy' = FALSE /\ phase' = "rest" /\ at' = <<0, 0>>
    /\ UNCHANGED <<fate, disk, late>>

Next ==
    \/ Run \/ Rests \/ Pauses \/ GoesOn \/ Asks \/ Gives \/ Stop \/ Back \/ Remember \/ Other \/ Save \/ Use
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

\* And the error at most once: a script may give something for that too.
ErrorOnce == \A q \in 1..Questions : told[q] <= 1

\* Whoever waits is in the list and gets the answer, or the error when the answer was given, or it had both. And nobody is there for whom no script waits.
NoneLost == phase \in {"rest", "runs", "stands"} => list = {x \in waits : given[x[2]] < 2}

\* So nobody waits for ever, but when a script was stopped in the middle of its error, or while a call of another plugin kept the engine from being remembered behind the errors.
NoneHangs == phase \in {"rest", "runs", "stands"} /\ ~late.stopped => \A x \in waits : given[x[2]] < 2

\* A number means the same object for a script and for C#.
RightObject == phase \in {"rest", "runs", "stands"} => holds = things

\* Nobody goes back to an engine that stood in the middle of a script: its stack would be of a call that is gone.
AtRest == ~kept.middle /\ ~disk.middle
===========================================================================
