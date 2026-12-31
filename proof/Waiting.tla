----------------------------- MODULE Waiting -----------------------------
\* Calls that stop in the middle and go on later, and answers of C# that come later: from another thread, twice, or never.
\* The code: Pause.cs (Execution, Pending, Store.Go, GoesOn, MakeRoom, Together, Give, Leave, Forget, Stop). README.md has the table: which step is which line.
\* A call asks C# some questions, one after the other. The right answer to question k of call x is <<x, k>>, and it belongs into register k of x.
EXTENDS Integers, Sequences, FiniteSets

CONSTANTS
    Calls,      \* 1 to how many
    Questions,  \* of each call
    Threads,    \* that give answers
    AnyOrder,   \* Store.AnyOrder
    Broken

Q == 1..Questions
Nil == <<0, 0>>
Clean == [k \in Q |-> Nil]

VARIABLES
    begun, isDone, how,     \* of a call: whether it has its place, whether it is over, and why
    next,                   \* the question that comes next
    middle,                 \* its steps ran out in the middle of its work, perhaps in malloc
    waits,                  \* Execution.Waits: the question whose answer it needs, or 0
    results,
    stack,                  \* the registers of the store where a call lies
    paused,                 \* the call that lies there, or 0
    registers,              \* Execution.Registers of those whose place another one took
    apart, place,           \* the list of those, and where each one stands in it, or 0
    standing, before,       \* the last one that began and is not over, and the one before each
    running,
    answer,                 \* Pending.Results
    accepted,               \* how many calls of Done came back without an error
    gives                   \* what each thread does: the question that it answers, or Nil

calls == <<begun, isDone, how, next, middle, results>>
places == <<stack, paused, registers, apart, place>>
pile == <<standing, before>>
answers == <<answer, accepted, gives>>
vars == <<calls, waits, places, pile, running, answers>>

Init ==
    /\ begun = [x \in Calls |-> FALSE] /\ isDone = [x \in Calls |-> FALSE] /\ how = [x \in Calls |-> ""]
    /\ next = [x \in Calls |-> 1] /\ middle = [x \in Calls |-> FALSE] /\ waits = [x \in Calls |-> 0]
    /\ results = [x \in Calls |-> Clean]
    /\ stack = Clean /\ paused = 0 /\ registers = [x \in Calls |-> Clean] /\ apart = <<>> /\ place = [x \in Calls |-> 0]
    /\ standing = 0 /\ before = [x \in Calls |-> 0] /\ running = 0
    /\ answer = [x \in Calls |-> Clean] /\ accepted = [x \in Calls |-> [k \in Q |-> 0]] /\ gives = [t \in Threads |-> Nil]

IsHere(x) == answer[x][waits[x]] /= Nil
\* Store.IsTurnOf. For x = 0 it is a call that cannot stop, Function.Call.
IsNew(x) == IF x = 0 THEN TRUE ELSE ~begun[x]
IsTurnOf(x) ==
    IF standing = 0 THEN TRUE
    ELSE standing = x \/ AnyOrder \/ (waits[standing] /= 0 /\ IsNew(x)) \/ "any turn" \in Broken

\* Store.Together: the last one of the list takes the place of x.
Without(x) ==
    LET n == Len(apart)
        last == apart[n]
    IN [list |-> SubSeq([apart EXCEPT ![place[x]] = last], 1, n - 1),
        at |-> [place EXCEPT ![last] = IF "a wrong place" \in Broken THEN @ ELSE place[x], ![x] = 0]]

\* Store.Forget: x is over. Whoever began on top of it stands on the one below it now.
Forgotten(x) ==
    LET top == IF standing = x THEN before[x] ELSE standing
        RECURSIVE Under(_)
        Under(y) == IF y = 0 THEN {} ELSE {y} \cup Under(before[y])
        above == {y \in Under(top) : before[y] = x}
    IN /\ standing' = top
       /\ before' = [y \in Calls |-> IF y = x THEN 0 ELSE IF y \in above /\ "a gap in the pile" \notin Broken THEN before[x] ELSE before[y]]
Over(x, why) ==
    /\ isDone' = [isDone EXCEPT ![x] = TRUE] /\ how' = [how EXCEPT ![x] = why]
    /\ waits' = [waits EXCEPT ![x] = 0] /\ middle' = [middle EXCEPT ![x] = FALSE]
    /\ Forgotten(x)

\* ---------------------------------------------------------------- Execution.Run
\* The checks of Go, MakeRoom, and the first call of the function.
Go(x) ==
    /\ running = 0 /\ ~isDone[x]
    /\ IF waits[x] = 0 THEN TRUE ELSE IsHere(x)
    /\ IsTurnOf(x)
    /\ LET y == paused
           moves == y /= 0 /\ y /= x
           list == IF moves THEN Append(apart, y) ELSE apart
           at == IF moves THEN [place EXCEPT ![y] = Len(list)] ELSE place
           saved == IF moves THEN [registers EXCEPT ![y] = stack] ELSE registers
           comes == at[x] /= 0
           n == Len(list)
       IN /\ registers' = saved
          /\ stack' = IF comes THEN saved[x] ELSE IF begun[x] THEN stack ELSE Clean
          /\ apart' = IF comes THEN SubSeq([list EXCEPT ![at[x]] = list[n]], 1, n - 1) ELSE list
          /\ place' = IF comes THEN [at EXCEPT ![list[n]] = IF "a wrong place" \in Broken THEN @ ELSE at[x], ![x] = 0] ELSE at
          /\ paused' = x
    /\ IF begun[x] THEN UNCHANGED pile
       ELSE before' = [before EXCEPT ![x] = standing] /\ standing' = x
    /\ begun' = [begun EXCEPT ![x] = TRUE]
    /\ middle' = [middle EXCEPT ![x] = FALSE]
    /\ running' = x
    /\ UNCHANGED <<isDone, how, next, results, waits, answers>>

\* GoesOn: the answer goes into the register that waits for it.
Give(x) ==
    /\ running = x /\ waits[x] /= 0 /\ IsHere(x)
    /\ stack' = [stack EXCEPT ![waits[x]] = answer[x][waits[x]]]
    /\ waits' = [waits EXCEPT ![x] = 0]
    /\ UNCHANGED <<calls, paused, registers, apart, place, pile, running, answers>>

\* GoesOn: the answer is not here, so Run returns.
Hold(x) ==
    /\ running = x /\ waits[x] /= 0 /\ ~IsHere(x)
    /\ running' = 0
    /\ UNCHANGED <<calls, waits, places, pile, answers>>

Works(x) == running = x /\ waits[x] = 0

\* The steps of this Run are used up, anywhere in the work of the module.
Slice(x) ==
    /\ Works(x) /\ middle' = [middle EXCEPT ![x] = TRUE] /\ running' = 0
    /\ UNCHANGED <<begun, isDone, how, next, results, waits, places, pile, answers>>

\* A C# function that has its answer at once.
Asks(x) ==
    /\ Works(x) /\ next[x] <= Questions
    /\ stack' = [stack EXCEPT ![next[x]] = <<x, next[x]>>]
    /\ next' = [next EXCEPT ![x] = @ + 1]
    /\ UNCHANGED <<begun, isDone, how, middle, results, waits, paused, registers, apart, place, pile, running, answers>>

\* A C# function that calls Call.Later. Its thread may answer before it comes back.
AsksLater(x) ==
    /\ Works(x) /\ next[x] <= Questions
    /\ waits' = [waits EXCEPT ![x] = next[x]]
    /\ next' = [next EXCEPT ![x] = @ + 1]
    /\ UNCHANGED <<begun, isDone, how, middle, results, places, pile, running, answers>>

\* A C# function that stops another call. Only one that does not lie in the store may go then.
StopsOther(x, y) ==
    /\ Works(x) /\ next[x] <= Questions /\ y /= x /\ ~isDone[y]
    /\ (~begun[y] \/ place[y] /= 0)
    /\ IF place[y] /= 0 THEN apart' = Without(y).list /\ place' = Without(y).at ELSE UNCHANGED <<apart, place>>
    /\ Over(y, "stopped")
    /\ UNCHANGED <<begun, next, results, stack, paused, registers, running, answers>>

\* Leave: it lies in the store, and its place is free again.
Leaves(x, why) == paused' = 0 /\ running' = 0 /\ Over(x, why) /\ UNCHANGED <<begun, next, registers, apart, place, answers>>
\* A trap or an exception, also of Hold when there is no room for one more that waits.
Trap(x) == running = x /\ Leaves(x, "trap") /\ UNCHANGED <<results, stack>>
End(x) ==
    /\ Works(x) /\ next[x] > Questions
    /\ results' = [results EXCEPT ![x] = stack] /\ Leaves(x, "result") /\ UNCHANGED stack

\* ---------------------------------------------------------------- the game
Stop(x) ==
    /\ running = 0 /\ ~isDone[x]
    /\ IF place[x] /= 0 THEN apart' = Without(x).list /\ place' = Without(x).at /\ UNCHANGED paused
       ELSE paused' = (IF paused = x THEN 0 ELSE paused) /\ UNCHANGED <<apart, place>>
    /\ Over(x, "stopped")
    /\ UNCHANGED <<begun, next, results, stack, registers, running, answers>>

\* Pending.Done, on any thread, as long as anybody has the Pending: also for a call that is over.
WasAsked(x, k) == k < next[x]
Looks(t) ==
    /\ gives[t] = Nil
    /\ \E x \in Calls, k \in Q :
        /\ WasAsked(x, k) /\ accepted[x][k] < 2
        /\ stack' = IF "an answer goes in at once" \in Broken THEN [stack EXCEPT ![k] = <<x, k>>] ELSE stack
        /\ IF answer[x][k] /= Nil /\ "no look" \notin Broken THEN UNCHANGED answers   \* an error: the results are there already
           ELSE IF "a race" \in Broken
           THEN gives' = [gives EXCEPT ![t] = <<x, k>>] /\ UNCHANGED <<answer, accepted>>
           ELSE answer' = [answer EXCEPT ![x][k] = <<x, k>>] /\ accepted' = [accepted EXCEPT ![x][k] = @ + 1] /\ UNCHANGED gives
    /\ UNCHANGED <<calls, waits, paused, registers, apart, place, pile, running>>
Sets(t) ==
    /\ gives[t] /= Nil
    /\ answer' = [answer EXCEPT ![gives[t][1]][gives[t][2]] = gives[t]] /\ accepted' = [accepted EXCEPT ![gives[t][1]][gives[t][2]] = @ + 1]
    /\ gives' = [gives EXCEPT ![t] = Nil]
    /\ UNCHANGED <<calls, waits, places, pile, running>>

Next ==
    \/ \E x \in Calls :
        \/ Go(x) \/ Give(x) \/ Hold(x) \/ Slice(x) \/ Asks(x) \/ AsksLater(x) \/ Trap(x) \/ End(x) \/ Stop(x)
        \/ \E y \in Calls : StopsOther(x, y)
    \/ \E t \in Threads : Looks(t) \/ Sets(t)
Spec == Init /\ [][Next]_vars

\* ---------------------------------------------------------------- what has to hold
Mine(x) == IF paused = x THEN stack ELSE registers[x]

\* Each answer is where it belongs, whatever moved in between, and nothing of another call is there.
RightAnswer == \A x \in Calls, k \in Q :
    /\ begun[x] /\ ~isDone[x] => Mine(x)[k] = IF k < next[x] /\ waits[x] /= k THEN <<x, k>> ELSE Nil
    /\ how[x] = "result" => results[x][k] = <<x, k>>

\* Of all who answer a question, one hears that it counted.
OneCounts == \A x \in Calls, k \in Q : accepted[x][k] <= 1

\* Without AnyOrder nothing of the module runs while another call stands in the middle of its work, which may be in malloc.
OneInside == ~AnyOrder => \A x \in Calls : running = x => \A y \in Calls : y /= x /\ begun[y] /\ ~isDone[y] => ~middle[y]
\* The same for Function.Call, which asks IsTurnOf(null).
PlainMay == ~AnyOrder /\ running = 0 /\ IsTurnOf(0) => \A y \in Calls : begun[y] /\ ~isDone[y] => ~middle[y]

\* The lists of the store have those that are paused, each once, and nobody else.
Lists ==
    /\ \A x \in Calls : place[x] /= 0 => place[x] <= Len(apart) /\ apart[place[x]] = x
    /\ \A i \in 1..Len(apart) : place[apart[i]] = i /\ begun[apart[i]] /\ ~isDone[apart[i]]
    /\ paused /= 0 => begun[paused] /\ ~isDone[paused] /\ place[paused] = 0
    /\ \A x \in Calls : begun[x] /\ ~isDone[x] => paused = x \/ place[x] /= 0
    /\ standing /= 0 => ~isDone[standing]
    /\ \A x \in Calls : before[x] /= 0 => ~isDone[before[x]]

\* When the game goes on with its calls and each question gets an answer, each call that began comes to its end.
Fair ==
    /\ Spec
    /\ \A x \in Calls : SF_vars(Go(x)) /\ WF_vars(Give(x) \/ Hold(x)) /\ SF_vars(Asks(x) \/ AsksLater(x) \/ End(x) \/ Trap(x))
    /\ \A t \in Threads : WF_vars(Sets(t))
    /\ \A x \in Calls, k \in Q : WF_vars(\E t \in Threads : Looks(t) /\ answer'[x][k] /= answer[x][k])
NoneLost == \A x \in Calls : begun[x] ~> isDone[x]
===========================================================================
