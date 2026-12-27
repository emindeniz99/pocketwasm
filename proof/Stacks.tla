------------------------------ MODULE Stacks ------------------------------
\* The stacks that a module keeps for its tasks, and goes on with in any order: a scheduler, and answers of C# that come late, twice or never.
\* The code: Stacks.cs (New, Find, Remove, Came, Wait, Stop, Turn, Stands, Parked, Lost, Cut, GoOn). README.md has the table: which step is which line.
\* Each task asks C# some questions. The right answer to question k of task t is <<t, k>>, and it belongs into register k of t.
EXTENDS Integers, Sequences, FiniteSets

CONSTANTS
    Tasks,      \* 1 to how many are made, one after the other
    Numbers,    \* 1 to how many there may be at a time
    Questions,  \* of each task
    Broken

Q == 1..Questions
Nil == <<0, 0>>
Clean == [k \in Q |-> Nil]

VARIABLES
    call,       \* the Execution with the scheduler: "none", "runs", "paused" when its steps ran out, "waits" for any answer
    all,        \* Stacks.all: the task of each number, or 0
    made,       \* how many tasks there were
    open,       \* the tasks that somebody resumed, the last one runs, and their registers in the store
    saved,      \* the registers of a task that stands still
    next, waits,\* of a task: the question that comes next, and the one whose answer it needs, or 0
    answer, accepted,
    ended       \* the tasks that are over

vars == <<call, all, made, open, saved, next, waits, answer, accepted, ended>>

Init ==
    /\ call = "none" /\ all = [n \in 1..Numbers |-> 0] /\ made = 0 /\ open = <<>>
    /\ saved = [t \in 1..Tasks |-> Clean] /\ next = [t \in 1..Tasks |-> 1] /\ waits = [t \in 1..Tasks |-> 0]
    /\ answer = [t \in 1..Tasks |-> Clean] /\ accepted = [t \in 1..Tasks |-> [k \in Q |-> 0]] /\ ended = {}

There == {t \in 1..made : \E n \in 1..Numbers : all[n] = t}
IsOpen(t) == \E i \in 1..Len(open) : open[i].task = t
IsHere(t) == answer[t][waits[t]] /= Nil
Waiting == {t \in There : waits[t] /= 0}
\* Stacks.Came
Came == IF \E t \in Waiting : IsHere(t) THEN 2 ELSE IF Waiting /= {} THEN 1 ELSE 0

Top == Len(open)
Now == open[Top].task
Runs == call = "runs"
InTask == IF Runs THEN Top > 0 ELSE FALSE

\* Remove
Gone(tasks) == all' = [n \in 1..Numbers |-> IF all[n] \in tasks THEN 0 ELSE all[n]] /\ ended' = ended \cup tasks

\* ---------------------------------------------------------------- what the module does
\* new: the first number that is free. Whoever had it before may still get an answer.
New ==
    /\ Runs /\ made < Tasks
    /\ \E n \in 1..Numbers :
        /\ all[n] = 0 /\ \A m \in 1..(n - 1) : all[m] /= 0
        /\ all' = [all EXCEPT ![n] = made + 1]
    /\ made' = made + 1
    /\ UNCHANGED <<call, open, saved, next, waits, answer, accepted, ended>>

\* resume: any code, also that of a task. One that waits for C# and has no answer stays where it is, and resume says 2.
Resume(n) ==
    LET t == all[n] IN
    /\ Runs /\ t /= 0
    /\ ~IsOpen(t)
    /\ IF waits[t] = 0 THEN TRUE ELSE IsHere(t) \/ "does not look" \in Broken
    /\ LET answers == IF "by the number" \in Broken
                      THEN {u \in 1..made : waits[t] /= 0 /\ answer[u][waits[t]] /= Nil /\ (u = t \/ u \in ended)} ELSE {t}
           from == IF answers = {} THEN t ELSE CHOOSE u \in answers : \A v \in answers : u <= v
           regs == IF waits[t] = 0 THEN saved[t] ELSE [saved[t] EXCEPT ![waits[t]] = answer[from][waits[t]]]
       IN open' = Append(open, [task |-> t, regs |-> regs])
    /\ waits' = [waits EXCEPT ![t] = 0]
    /\ UNCHANGED <<call, all, made, saved, next, answer, accepted, ended>>

\* suspend goes back to whoever resumed this one.
Leaves == open' = SubSeq(open, 1, Top - 1)
Suspend ==
    /\ InTask /\ saved' = [saved EXCEPT ![Now] = open[Top].regs] /\ Leaves
    /\ UNCHANGED <<call, all, made, next, waits, answer, accepted, ended>>

\* A task asks C#. Parked: only the task stands still, and its resume says 2.
Asks ==
    /\ InTask /\ next[Now] <= Questions
    /\ next' = [next EXCEPT ![Now] = @ + 1]
    /\ \/ /\ open' = [open EXCEPT ![Top].regs[next[Now]] = <<Now, next[Now]>>] /\ UNCHANGED <<saved, waits>>
       \/ /\ waits' = [waits EXCEPT ![Now] = next[Now]]
          /\ saved' = [saved EXCEPT ![Now] = open[Top].regs] /\ Leaves
    /\ UNCHANGED <<call, all, made, answer, accepted, ended>>

\* The function of the task is over: resume says 1.
Ends ==
    /\ InTask /\ next[Now] > Questions
    /\ Gone({Now}) /\ Leaves
    /\ UNCHANGED <<call, made, saved, next, waits, answer, accepted>>

\* end(stack)
GivesUp(n) ==
    /\ Runs /\ all[n] /= 0 /\ ~IsOpen(all[n])
    /\ Gone({all[n]})
    /\ UNCHANGED <<call, made, open, saved, next, waits, answer, accepted>>

\* wait(): the scheduler has nothing to do until an answer comes. With none that waits it is a trap, see Falls.
WaitsForAny ==
    /\ Runs /\ Came = 1 /\ call' = "waits"
    /\ UNCHANGED <<all, made, open, saved, next, waits, answer, accepted, ended>>

\* A trap or an exception, anywhere, and Execution.Stop: Lost ends the tasks that are open. The others stay.
Falls ==
    /\ call /= "none" /\ call' = "none"
    /\ IF "open ones stay" \in Broken THEN UNCHANGED <<all, ended>> ELSE Gone({open[i].task : i \in 1..Top})
    /\ open' = <<>>
    /\ UNCHANGED <<made, saved, next, waits, answer, accepted>>

Done == Runs /\ Top = 0 /\ call' = "none" /\ UNCHANGED <<all, made, open, saved, next, waits, answer, accepted, ended>>
Slice == Runs /\ call' = "paused" /\ UNCHANGED <<all, made, open, saved, next, waits, answer, accepted, ended>>

\* ---------------------------------------------------------------- the game
\* IsHere of the Pending with a Group: also when nobody waits any more, for the game may have stopped them all.
MayGoOn == call = "paused" \/ (call = "waits" /\ (Came = 2 \/ (Came = 0 /\ "waits for nobody" \notin Broken)))
Run ==
    /\ call = "none" \/ MayGoOn
    /\ call' = "runs"
    /\ UNCHANGED <<all, made, open, saved, next, waits, answer, accepted, ended>>

\* Stacks.Stop: all that nobody runs. A C# function that a task called may do it too.
StopAll ==
    /\ Gone({t \in There : ~IsOpen(t)})
    /\ UNCHANGED <<call, made, open, saved, next, waits, answer, accepted>>

\* Pending.Done, at any time, also for a task that is over.
Answers(t, k) ==
    /\ t <= made /\ k < next[t] /\ answer[t][k] = Nil
    /\ answer' = [answer EXCEPT ![t][k] = <<t, k>>]
    /\ accepted' = [accepted EXCEPT ![t][k] = @ + 1]
    /\ UNCHANGED <<call, all, made, open, saved, next, waits, ended>>

Next ==
    \/ New \/ Suspend \/ Asks \/ Ends \/ WaitsForAny \/ Falls \/ Done \/ Slice \/ Run \/ StopAll
    \/ \E n \in 1..Numbers : Resume(n) \/ GivesUp(n)
    \/ \E t \in 1..Tasks, k \in Q : Answers(t, k)
Spec == Init /\ [][Next]_vars

\* ---------------------------------------------------------------- what has to hold
Regs(t) == IF IsOpen(t) THEN open[CHOOSE i \in 1..Len(open) : open[i].task = t].regs ELSE saved[t]

\* Each answer is in the task that asked for it, however often tasks moved and whoever had its number before.
RightAnswer == \A t \in There, k \in Q : Regs(t)[k] = IF k < next[t] /\ waits[t] /= k THEN <<t, k>> ELSE Nil

\* A task runs once at a time, and one that is open lies in the store.
OnceOpen ==
    /\ \A i, j \in 1..Len(open) : i /= j => open[i].task /= open[j].task
    /\ \A i \in 1..Len(open) : open[i].task \in There
    /\ \A n, m \in 1..Numbers : n /= m /\ all[n] /= 0 => all[n] /= all[m]

\* A task goes only by its end, by end(), by the trap that it was in, or when the game stops it.
NoneGone == \A t \in 1..made : t \in There \/ t \in ended
\* Nobody can go on with a task that was open when a trap came: it stands in the middle of what it did.
NoneHalf == call = "none" => \A t \in There : waits[t] /= 0 \/ saved[t] = [k \in Q |-> IF k < next[t] THEN <<t, k>> ELSE Nil]

\* The scheduler never waits for an answer that nobody waits for.
NeverStuck == call = "waits" /\ Came = 0 => ENABLED Run

\* When each question gets an answer and the module goes on with every task, each one comes to its end.
Fair == Spec /\ WF_vars(Run) /\ SF_vars(Ends) /\ SF_vars(Asks) /\ (\A n \in 1..Numbers : SF_vars(Resume(n))) /\ (\A t \in 1..Tasks, k \in Q : WF_vars(Answers(t, k)))
NoneLost == \A t \in 1..Tasks : (t \in There) ~> (t \in ended)
===========================================================================
