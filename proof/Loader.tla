------------------------------ MODULE Loader ------------------------------
\* The loader of modules: a new version while an old one runs, a cut download, versions that go down, an app that is updated, and the end of the app at any step.
\* The code: Loader.cs (Read, Find, Keep), TwoPlaces.cs, KeptFile.cs. README.md has the table: which step is which line.
EXTENDS Disk, Sequences

CONSTANTS
    Apps,       \* copies of the game on one device
    Versions,   \* of the module
    MaxStarts, MaxKeeps, MaxFails, MaxBusy,
    Broken

Name == "module"
ASSUME Files = {Name}

\* Two versions of the app: "new" has another validator, which refuses the version Refused, and that is a part which the new app lacks.
Checks == {"old", "new"}
Refused == 2
Valid(check, version) == ~(check = "new" /\ version = Refused)
High == 99

VARIABLES
    pc,
    check,      \* which app runs
    runs,       \* the version that runs, 0 for none, and whether its bytes were whole and checked
    job,        \* Keep: what it keeps, up to which version, and where. before is for the rule TwoStay alone: the good version below it that was there when it began
    kept,       \* the versions for which Keep came back, since the team went down the last time
    starts, keeps, fails, busy

vars == <<seen, disk, pc, check, runs, job, kept, starts, keeps, fails, busy>>
Disks == <<seen, disk>>
NoJob == [version |-> 0, last |-> High, isWhole |-> TRUE, place |-> 0, other |-> FALSE, isGood |-> FALSE, isOld |-> FALSE, before |-> 0]
NoModule == [version |-> 0, isWhole |-> TRUE, isValid |-> TRUE]

Init ==
    /\ seen = Empty /\ disk = Empty
    /\ pc = [a \in Apps |-> "off"] /\ check = "old"
    /\ runs = [a \in Apps |-> NoModule] /\ job = [a \in Apps |-> NoJob]
    /\ kept = {}
    /\ starts = 0 /\ keeps = 0 /\ fails = 0 /\ busy = 0

Go(a, to) == pc' = [pc EXCEPT ![a] = to]

\* The game's own look at a file, by a sum or a signature: a cut download never gets through it.
Takes(file) == file.data.isWhole
Newest == LET p == Good(Name, Places, Takes) IN IF p = -1 THEN 0 ELSE seen[Name][p].version

\* Loader.Find(name, lowest, last): newest first, and the next one when the validator refuses it. A mark of the same validator spares the check.
CanRun(file, lowest, last) ==
    /\ file.data.isWhole
    /\ file.version >= lowest /\ file.version <= last
    /\ \/ file.data.mark = check
       \/ "any mark" \in Broken /\ file.data.mark /= "none"
       \/ Valid(check, file.version)
Found(lowest, last) == LET Can(file) == CanRun(file, lowest, last) IN Good(Name, Places, Can)

\* The app may be another one than the last time, older or newer.
Start(a) ==
    /\ pc[a] = "off" /\ starts < MaxStarts /\ starts' = starts + 1
    /\ \E one \in Checks : check' = one /\ (one = check \/ \A b \in Apps : pc[b] = "off")
    /\ Go(a, "find")
    /\ UNCHANGED <<Disks, runs, job, kept, keeps, fails, busy>>

FindIt(a) ==
    /\ pc[a] = "find"
    /\ \E last \in Versions \cup {High} :
        LET p == Found(0, last) IN
        runs' = [runs EXCEPT ![a] = IF p = -1 THEN NoModule
            ELSE [version |-> seen[Name][p].version, isWhole |-> seen[Name][p].data.isWhole, isValid |-> Valid(check, seen[Name][p].version)]]
    /\ Go(a, "idle")
    /\ UNCHANGED <<Disks, check, job, kept, starts, keeps, fails, busy>>

\* Keep(name, version, file, last) while a module runs. Read looks at the file first, and the validator at the module.
\* The team goes down with a last of the same version.
Keep(a) ==
    /\ pc[a] = "idle" /\ keeps < MaxKeeps /\ keeps' = keeps + 1
    /\ \E version \in Versions, isWhole \in BOOLEAN, last \in {High} \cup Versions :
        /\ last \in {High, version}
        /\ IF (isWhole \/ "takes all" \in Broken) /\ Valid(check, version)
           THEN job' = [job EXCEPT ![a] = [NoJob EXCEPT !.version = version, !.last = last, !.isWhole = isWhole]] /\ Go(a, "lock")
           ELSE UNCHANGED <<job, pc>>
    /\ UNCHANGED <<Disks, check, runs, kept, starts, fails, busy>>

Stop(a) == Go(a, "idle") /\ job' = [job EXCEPT ![a] = NoJob]

\* The file .lock. Who does not get it gets an IOException.
Lock(a) ==
    /\ pc[a] = "lock"
    /\ IF "no lock" \in Broken \/ \A b \in Apps \ {a} : pc[b] \in {"off", "find", "idle", "lock"}
       THEN Go(a, "look") /\ UNCHANGED job
       ELSE Stop(a)
    /\ UNCHANGED <<Disks, check, runs, kept, starts, keeps, fails, busy>>

\* What has come back from Keep. Going down forgets what was above.
Back(j) == kept' = {v \in kept : v <= j.last} \cup {j.version}

Look(a) ==
    /\ pc[a] = "look"
    /\ LET j == job[a] IN
       \E places \in SUBSET Places :
        /\ places = Places \/ ("blind" \in Broken /\ busy < MaxBusy)
        /\ LET good == Good(Name, places, Takes)
               there == IF good = -1 THEN 0 ELSE seen[Name][good].version
               Below == {seen[Name][p].version : p \in {q \in Places : seen[Name][q].is = "whole" /\ Takes(seen[Name][q]) /\ seen[Name][q].version < j.version}}
           IN /\ job' = [job EXCEPT ![a].place = IF good = 0 THEN 1 ELSE 0, ![a].isGood = (good /= -1),
                                    \* The same version is the same file here.
                                    ![a].isOld = (good /= -1 /\ \/ there > j.version /\ there <= j.last /\ "over a newer one" \notin Broken
                                                                \/ there = j.version /\ "once more" \notin Broken),
                                    \* When the team goes down, the bad newer one stays until the other is certain, and takes the place of the one before.
                                    ![a].before = IF Below = {} \/ there > j.version THEN 0 ELSE CHOOSE v \in Below : \A w \in Below : v >= w,
                                    ![a].other = (good = -1 \/ there >= j.version \/ "one only" \in Broken)]
              /\ Go(a, "certain")
    /\ UNCHANGED <<Disks, check, runs, kept, starts, keeps, fails, busy>>

Fail(a) == fails < MaxFails /\ fails' = fails + 1 /\ Stop(a)

\* Before anything rests on the file that is there, it is flushed: whoever wrote it may have ended before that.
Certain(a) ==
    /\ pc[a] = "certain"
    /\ \/ /\ disk' = IF job[a].isGood /\ "uncertain" \notin Broken THEN Synced(Name, 1 - job[a].place) ELSE disk
          /\ IF job[a].isOld THEN Back(job[a]) /\ Stop(a) ELSE Go(a, "create") /\ UNCHANGED <<job, kept>>
          /\ UNCHANGED fails
       \/ job[a].isGood /\ Fail(a) /\ UNCHANGED <<disk, kept>>
    /\ UNCHANGED <<seen, check, runs, starts, keeps, busy>>

Create(a) ==
    /\ pc[a] = "create"
    /\ \/ seen' = Put(Name, job[a].place, Cut) /\ Go(a, "write") /\ UNCHANGED <<job, fails>>
       \/ Fail(a) /\ UNCHANGED seen
    /\ UNCHANGED <<disk, check, runs, kept, starts, keeps, busy>>

Write(a) ==
    /\ pc[a] = "write"
    /\ \/ /\ seen' = Put(Name, job[a].place, Whole(job[a].version, [isWhole |-> job[a].isWhole, mark |-> check]))
          /\ Go(a, "flush") /\ UNCHANGED fails
       \/ fails < MaxFails /\ fails' = fails + 1 /\ Go(a, "undo") /\ UNCHANGED seen
    /\ UNCHANGED <<disk, check, runs, job, kept, starts, keeps, busy>>

Flush(a) ==
    /\ pc[a] = "flush"
    /\ \/ disk' = (IF "no flush" \in Broken THEN disk ELSE Synced(Name, job[a].place)) /\ Go(a, "drop") /\ UNCHANGED fails
       \/ fails < MaxFails /\ fails' = fails + 1 /\ Go(a, "undo") /\ UNCHANGED disk
    /\ UNCHANGED <<seen, check, runs, job, kept, starts, keeps, busy>>

Undo(a) ==
    /\ pc[a] = "undo"
    /\ \E isGone \in BOOLEAN : seen' = IF isGone THEN Put(Name, job[a].place, None) ELSE seen
    /\ Stop(a)
    /\ UNCHANGED <<disk, check, runs, kept, starts, keeps, fails, busy>>

Drop(a) ==
    /\ pc[a] = "drop"
    /\ LET p == 1 - job[a].place IN
       \/ /\ seen' = IF job[a].other THEN Put(Name, p, None) ELSE seen
          /\ Back(job[a]) /\ Stop(a) /\ UNCHANGED fails
       \/ job[a].other /\ seen[Name][p] /= None /\ Fail(a) /\ UNCHANGED <<seen, kept>>
    /\ UNCHANGED <<disk, check, runs, starts, keeps, busy>>

Kill(a) ==
    /\ pc[a] /= "off" /\ Killed /\ Go(a, "off")
    /\ runs' = [runs EXCEPT ![a] = NoModule] /\ job' = [job EXCEPT ![a] = NoJob]
    /\ UNCHANGED <<check, kept, starts, keeps, fails, busy>>
Dark ==
    /\ Unsure /= {} \/ \E a \in Apps : pc[a] /= "off"
    /\ PowerLost
    /\ pc' = [a \in Apps |-> "off"] /\ runs' = [a \in Apps |-> NoModule] /\ job' = [a \in Apps |-> NoJob]
    /\ UNCHANGED <<check, kept, starts, keeps, fails, busy>>

Next == Dark \/ \E a \in Apps :
    Start(a) \/ FindIt(a) \/ Keep(a) \/ Lock(a) \/ Look(a) \/ Certain(a) \/ Create(a) \/ Write(a) \/ Flush(a) \/ Undo(a) \/ Drop(a) \/ Kill(a)
Spec == Init /\ [][Next]_vars

\* ---------------------------------------------------------------- what has to hold
\* What runs came whole, the game took it, and this app's validator accepts it.
OnlyGood == \A a \in Apps : runs[a].isWhole /\ runs[a].isValid

\* When Keep came back, a version as high as that is there at each later start, whatever happened in between. A slow download of an older one changes nothing.
KeptStays == (\A a \in Apps : pc[a] \in {"off", "find", "idle"}) /\ kept /= {} => \A v \in kept : Newest >= v

\* The good one before stays beside the new one, for the day when the new one does not start, also when that one was there already.
TwoStay == [][\A a \in Apps : pc[a] \in {"certain", "drop"} /\ pc'[a] = "idle" /\ job[a].before /= 0 =>
    \E p \in Places : seen'[Name][p].is = "whole" /\ seen'[Name][p].version = job[a].before]_vars
===========================================================================
