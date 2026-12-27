------------------------------ MODULE Saving ------------------------------
\* A reward of an event reaches the player exactly once, whatever step the app ends at.
\* The code: EventHost.cs (Reward, Give, GoOn, Finish), UnityGame.cs (Load, Save), DemoGame.cs (Start, Give), Loader.Keep, TwoPlaces.cs, KeptFile.cs.
\* README.md has the table: which step is which line.
EXTENDS Disk, Sequences

CONSTANTS
    Apps,       \* copies of the game on one device
    Rewards,    \* <<event, name>>
    MaxStarts,  \* how often a copy starts, all together
    MaxFails,   \* how often the device has no room, or does not do what it is asked
    MaxBusy,    \* how often another program has a file that the game wants to read
    MaxSaves,   \* how often the game saves the bag for a reason of its own
    Broken      \* what is wrong in the code: {} for the code as it is

Bag == "bag"
Events == {r[1] : r \in Rewards}
ASSUME Files = Events \cup {Bag}

\* For the files of numbers, which cannot write this down.
One == {<<"race", "chest">>}
Two == {<<"race", "chest">>, <<"race", "cup">>}
Events2 == {<<"race", "chest">>, <<"shop", "gift">>}
Three == Two \cup Events2

No == <<"no", "no">>
NoNote == [ids |-> {}, open |-> No]
NoBag == [known |-> {}, got |-> [r \in Rewards |-> 0]]
Nothing(f) == IF f = Bag THEN NoBag ELSE NoNote
NotRead == [is |-> "not read"]
AnyFile(file) == TRUE

VARIABLES
    pc,         \* where each copy stands
    text, ver,  \* UnityGame: texts and versions, what was read or written before
    owned,      \* DemoGame: the bag in the memory
    begun,      \* the events that run
    job,        \* EventHost.Reward or Begin: the note in the memory, which reward, and what comes next
    save,       \* UnityGame.Save: what is saved, and where
    told,       \* the rewards for which giveReward said true
    starts, fails, busy, saves

vars == <<seen, disk, pc, text, ver, owned, begun, job, save, told, starts, fails, busy, saves>>
app == <<text, ver, owned, begun, job, save>>
counts == <<starts, fails, busy, saves>>

NoJob == [event |-> "no", new |-> No, note |-> NoNote, isNoted |-> FALSE]
NoSave == [file |-> "no", data |-> NoBag, place |-> 0, other |-> FALSE, isGood |-> FALSE, next |-> 0]
Fresh(a) ==
    /\ text' = [text EXCEPT ![a] = [f \in Files |-> NotRead]]
    /\ ver' = [ver EXCEPT ![a] = [f \in Files |-> -1]]
    /\ owned' = [owned EXCEPT ![a] = NoBag]
    /\ begun' = [begun EXCEPT ![a] = {}]
    /\ job' = [job EXCEPT ![a] = NoJob]
    /\ save' = [save EXCEPT ![a] = NoSave]

Init ==
    /\ seen = Empty /\ disk = Empty
    /\ pc = [a \in Apps |-> "off"]
    /\ text = [a \in Apps |-> [f \in Files |-> NotRead]]
    /\ ver = [a \in Apps |-> [f \in Files |-> -1]]
    /\ owned = [a \in Apps |-> NoBag]
    /\ begun = [a \in Apps |-> {}]
    /\ job = [a \in Apps |-> NoJob]
    /\ save = [a \in Apps |-> NoSave]
    /\ told = {}
    /\ starts = 0 /\ fails = 0 /\ busy = 0 /\ saves = 0

Go(a, to) == pc' = [pc EXCEPT ![a] = to]
Disks == <<seen, disk>>

\* ---------------------------------------------------------------- UnityGame.Load
\* It flushes both files, and holds them open while Loader reads. One that another program has is an error.
\* gap: it only looked whether it can open them, and another program takes one before Loader reads.
Read(f, places) == LET p == Good(f, places, AnyFile) IN IF p = -1 THEN Nothing(f) ELSE seen[f][p].data
Version(f, places) == LET p == Good(f, places, AnyFile) IN IF p = -1 THEN 0 ELSE seen[f][p].version

\* What Load gives, or an error (ok = FALSE). What it gives is certain, also when an app before this one ended between Write and Flush.
FlushedBoth(f) == [disk EXCEPT ![f] = [p \in Places |-> Synced(f, p)[f][p]]]
Load(a, f, ok, data, version) ==
    IF text[a][f] /= NotRead
    THEN ok = TRUE /\ data = text[a][f] /\ version = ver[a][f] /\ UNCHANGED <<disk, busy>>
    ELSE \/ /\ ok = TRUE /\ data = Read(f, Places) /\ version = Version(f, Places) /\ UNCHANGED busy
            /\ disk' = IF "read and not flushed" \in Broken THEN disk ELSE FlushedBoth(f)
         \/ /\ busy < MaxBusy /\ busy' = busy + 1
            /\ \E p \in Places : seen[f][p] /= None
            /\ ok = FALSE /\ data = Nothing(f) /\ version = -1 /\ UNCHANGED disk
         \/ /\ "gap" \in Broken /\ busy < MaxBusy /\ busy' = busy + 1 /\ UNCHANGED disk
            /\ \E places \in {{}, {0}, {1}} :
                ok = TRUE /\ data = Read(f, places) /\ version = Version(f, places)
Datas(f) == {Nothing(f)} \cup {text[a][f] : a \in Apps} \cup {seen[f][p].data : p \in {q \in Places : seen[f][q].is = "whole"}}
Loaded(a, f, data, version) ==
    /\ text' = [text EXCEPT ![a][f] = data]
    /\ ver' = [ver EXCEPT ![a][f] = version]
Versions(f) == {-1, 0} \cup {ver[a][f] : a \in Apps} \cup {seen[f][p].version : p \in {q \in Places : seen[f][q].is = "whole"}}

\* ---------------------------------------------------------------- the start
\* Files holds in-use as long as the game runs, so a second copy gets an IOException.
Start(a) ==
    /\ pc[a] = "off" /\ starts < MaxStarts
    /\ "no lock" \in Broken \/ \A b \in Apps : pc[b] = "off"
    /\ starts' = starts + 1
    /\ \E ok \in BOOLEAN : \E data \in Datas(Bag), version \in Versions(Bag) :
        /\ Load(a, Bag, ok, data, version)
        /\ IF ok
           THEN /\ Loaded(a, Bag, data, version)
                /\ owned' = [owned EXCEPT ![a] = data]
                /\ Go(a, "idle")
           ELSE /\ UNCHANGED <<text, ver, owned>>
                \* No event begins with a bag that nobody read.
                /\ Go(a, IF "empty bag" \in Broken THEN "idle" ELSE "off")
    /\ UNCHANGED <<seen, begun, job, save, told, fails, saves>>

\* ---------------------------------------------------------------- EventHost
\* Begin: GoOn(Kept()).
Begin(a, e) ==
    /\ pc[a] = "idle" /\ e \notin begun[a]
    /\ \E ok \in BOOLEAN : \E data \in Datas(e), version \in Versions(e) :
        /\ Load(a, e, ok, data, version)
        /\ IF ~ok THEN UNCHANGED <<pc, text, ver, begun, job>>
           ELSE /\ Loaded(a, e, data, version)
                /\ IF data.open = No
                   THEN begun' = [begun EXCEPT ![a] = @ \cup {e}] /\ UNCHANGED <<pc, job>>
                   ELSE /\ job' = [job EXCEPT ![a] = [event |-> e, new |-> No, note |-> data, isNoted |-> FALSE]]
                        /\ Go(a, "give") /\ UNCHANGED begun
    /\ UNCHANGED <<seen, owned, save, told, starts, fails, saves>>

\* giveReward of a script that knows nothing and asks again and again.
Ask(a, r) ==
    LET e == r[1] IN
    /\ pc[a] = "idle" /\ e \in begun[a]
    /\ \E ok \in BOOLEAN : \E data \in Datas(e), version \in Versions(e) :
        /\ Load(a, e, ok, data, version)
        /\ ok /\ r \notin data.ids
        /\ Loaded(a, e, data, version)
        /\ job' = [job EXCEPT ![a] = [event |-> e, new |-> r, isNoted |-> FALSE,
                note |-> IF "noted too early" \in Broken THEN [data EXCEPT !.ids = @ \cup {r}] ELSE data]]
        /\ Go(a, IF data.open = No THEN "note" ELSE "give")
    /\ UNCHANGED <<seen, owned, begun, save, told, starts, fails, saves>>

\* Save(file, data), and then goes on at the step behind it.
Saves(a, f, data, step) ==
    /\ save' = [save EXCEPT ![a] = [NoSave EXCEPT !.file = f, !.data = data]]
    /\ Go(a, step)

\* Give: what it is, and that it is given, in one file. The rule for rewards in a day may say no here.
Note(a) ==
    /\ pc[a] = "note"
    /\ LET j == job[a]
           note == [ids |-> j.note.ids \cup {j.new}, open |-> IF "closed at once" \in Broken THEN No ELSE j.new]
       IN \/ /\ job' = [job EXCEPT ![a].note = note, ![a].isNoted = TRUE]
             /\ Saves(a, j.event, note, "find")
          \/ /\ Go(a, "idle") /\ job' = [job EXCEPT ![a] = NoJob] /\ UNCHANGED save
    /\ UNCHANGED <<Disks, text, ver, owned, begun, told, counts>>

\* game.Give(giving, items) of DemoGame.
Give(a) ==
    /\ pc[a] = "give"
    /\ LET j == job[a]
           r == IF "closed at once" \in Broken THEN j.new ELSE j.note.open
           isKnown == r \in owned[a].known /\ "no names" \notin Broken
           bag == [known |-> owned[a].known \cup {r}, got |-> [owned[a].got EXCEPT ![r] = IF @ < 2 THEN @ + 1 ELSE 2]]
       IN IF isKnown THEN Go(a, "close") /\ UNCHANGED <<owned, save>>
          ELSE owned' = [owned EXCEPT ![a] = bag] /\ Saves(a, Bag, bag, "find")
    /\ UNCHANGED <<Disks, text, ver, begun, job, told, counts>>

\* Finish: the player has it. Whatever goes wrong with this save, the script hears nothing.
Close(a) ==
    /\ pc[a] = "close"
    /\ job' = [job EXCEPT ![a].note.open = No]
    /\ Saves(a, job[a].event, [job[a].note EXCEPT !.open = No], "find closing")
    /\ UNCHANGED <<Disks, text, ver, owned, begun, told, counts>>

\* Finish is over: a reward that waited for the one before comes now, or giveReward says true, or Begin is over.
Over(a) ==
    /\ pc[a] = "over"
    /\ LET j == job[a] IN
       IF j.new /= No /\ ~j.isNoted
       THEN Go(a, "note") /\ UNCHANGED <<begun, job, told>>
       ELSE /\ told' = IF j.new = No THEN told ELSE told \cup {j.new}
            /\ begun' = [begun EXCEPT ![a] = @ \cup {j.event}]
            /\ job' = [job EXCEPT ![a] = NoJob]
            /\ Go(a, "idle")
    /\ UNCHANGED <<Disks, text, ver, owned, save, counts>>

\* The bag for a reason of the game: it paid for something.
Other(a) ==
    /\ pc[a] = "idle" /\ saves < MaxSaves /\ saves' = saves + 1
    /\ Saves(a, Bag, owned[a], "find")
    /\ UNCHANGED <<Disks, text, ver, owned, begun, job, told, starts, fails, busy>>

\* ---------------------------------------------------------------- UnityGame.Save, Loader.Keep, TwoPlaces.Write, KeptFile.Create
\* closing: the save of Close, whose errors nobody hears.
IsClosing(a) == pc[a] \in {"find closing", "certain closing", "create closing", "write closing", "flush closing", "undo closing", "drop closing", "saved closing"}
Step(a, name) == pc[a] \in {name, name \o " closing"}
Next2(a, name) == Go(a, IF IsClosing(a) THEN name \o " closing" ELSE name)

\* A Give whose save failed forgets the giving again: what the bag in the memory knows is on the disk.
Threw(a) ==
    /\ save' = [save EXCEPT ![a] = NoSave]
    /\ owned' = IF save[a].file = Bag /\ job[a] /= NoJob /\ "known in memory" \notin Broken
                THEN LET r == IF job[a].note.open = No THEN job[a].new ELSE job[a].note.open
                     IN [owned EXCEPT ![a] = [known |-> @.known \ {r}, got |-> [@.got EXCEPT ![r] = @ - 1]]]
                ELSE owned
    /\ IF IsClosing(a) THEN Go(a, "over") /\ UNCHANGED job
       ELSE Go(a, "idle") /\ job' = [job EXCEPT ![a] = NoJob]

Find(a) ==
    /\ Step(a, "find")
    /\ LET f == save[a].file IN
       \E ok \in BOOLEAN : \E data \in Datas(f), version \in Versions(f) :
        /\ IF ver[a][f] = -1 THEN Load(a, f, ok, data, version)
           ELSE ok = TRUE /\ data = Nothing(f) /\ version = ver[a][f] /\ UNCHANGED <<disk, busy>>
        /\ IF ~ok THEN Threw(a) /\ UNCHANGED <<text, ver>>
           ELSE /\ UNCHANGED owned
                /\ text' = [text EXCEPT ![a][f] = NotRead]
                \* A save that fails leaves no number, so the next one looks what is on the disk.
                /\ ver' = [ver EXCEPT ![a][f] = IF "same number" \in Broken THEN version ELSE -1]
                \* TwoPlaces.Write looks for the good one again.
                /\ \E places \in SUBSET Places :
                    /\ places = Places \/ ("blind" \in Broken /\ busy < MaxBusy)
                    /\ LET good == Good(f, places, AnyFile)
                           there == IF good = -1 THEN 0 ELSE seen[f][good].version
                       IN /\ save' = [save EXCEPT ![a].place = IF "over the good one" \in Broken THEN (IF good = 1 THEN 1 ELSE 0) ELSE IF good = 0 THEN 1 ELSE 0,
                                                  ![a].other = (good = -1 \/ there >= version + 1),
                                                  ![a].isGood = (good /= -1),
                                                  ![a].next = version + 1]
                          /\ Next2(a, "certain")
                /\ UNCHANGED job
    /\ UNCHANGED <<seen, begun, told, starts, fails, saves>>

\* The app may have ended between Write and Flush the last time. So the good file is flushed before the other place goes, which may be the only certain one.
Certain(a) ==
    /\ Step(a, "certain")
    /\ LET f == save[a].file
           p == 1 - save[a].place
       IN \/ /\ disk' = IF save[a].isGood THEN Synced(f, p) ELSE disk
             /\ Next2(a, "create") /\ UNCHANGED <<job, save, fails, owned>>
          \/ /\ save[a].isGood /\ fails < MaxFails /\ fails' = fails + 1
             /\ Threw(a) /\ UNCHANGED disk
    /\ UNCHANGED <<seen, text, ver, begun, told, starts, busy, saves>>

\* new FileStream(FileMode.Create): the file is empty now. Or it cannot be opened, and nothing happened.
Create(a) ==
    /\ Step(a, "create")
    /\ \/ /\ seen' = Put(save[a].file, save[a].place, Cut)
          /\ Next2(a, "write") /\ UNCHANGED <<job, save, fails, owned>>
       \/ /\ fails < MaxFails /\ fails' = fails + 1
          /\ Threw(a) /\ UNCHANGED seen
    /\ UNCHANGED <<disk, text, ver, begun, told, starts, busy, saves>>

Write(a) ==
    /\ Step(a, "write")
    /\ \/ /\ seen' = Put(save[a].file, save[a].place, Whole(save[a].next, save[a].data))
          /\ Next2(a, "flush") /\ UNCHANGED fails
       \/ /\ fails < MaxFails /\ fails' = fails + 1
          /\ Next2(a, "undo") /\ UNCHANGED seen
    /\ UNCHANGED <<disk, text, ver, owned, begun, job, save, told, starts, busy, saves>>

Flush(a) ==
    /\ Step(a, "flush")
    /\ \/ /\ disk' = IF "no flush" \in Broken THEN disk ELSE Synced(save[a].file, save[a].place)
          /\ Next2(a, "drop") /\ UNCHANGED fails
       \/ /\ fails < MaxFails /\ fails' = fails + 1
          /\ Next2(a, IF "a flush fails and nobody says so" \in Broken THEN "drop" ELSE "undo") /\ UNCHANGED disk
    /\ UNCHANGED <<seen, text, ver, owned, begun, job, save, told, starts, busy, saves>>

\* What was not written whole goes, if it goes.
Undo(a) ==
    /\ Step(a, "undo")
    /\ \E isGone \in BOOLEAN : seen' = IF isGone THEN Put(save[a].file, save[a].place, None) ELSE seen
    /\ Threw(a)
    /\ UNCHANGED <<disk, text, ver, begun, told, counts>>

\* The other place goes when nothing there was good, or its version is not older. This error comes after the save is there.
Drop(a) ==
    /\ Step(a, "drop")
    /\ LET f == save[a].file
           p == 1 - save[a].place
       IN IF ~save[a].other \/ seen[f][p] = None
          THEN Next2(a, "saved") /\ UNCHANGED <<seen, job, save, fails, owned>>
          ELSE \/ seen' = Put(f, p, None) /\ Next2(a, "saved") /\ UNCHANGED <<job, save, fails, owned>>
               \/ fails < MaxFails /\ fails' = fails + 1 /\ Threw(a) /\ UNCHANGED seen
    /\ UNCHANGED <<disk, text, ver, begun, told, starts, busy, saves>>

Saved(a) ==
    /\ Step(a, "saved")
    /\ LET s == save[a] IN
       /\ ver' = [ver EXCEPT ![a][s.file] = s.next]
       /\ text' = [text EXCEPT ![a][s.file] = s.data]
       /\ save' = [save EXCEPT ![a] = NoSave]
       /\ Go(a, IF IsClosing(a) THEN "over"
                ELSE IF s.file /= Bag THEN (IF "closed at once" \in Broken /\ job[a].new = No THEN "over" ELSE "give")
                ELSE IF job[a] = NoJob THEN "idle"
                ELSE IF "closed at once" \in Broken THEN "over" ELSE "close")
    /\ UNCHANGED <<Disks, owned, begun, job, told, counts>>

\* ---------------------------------------------------------------- the end, at any step
Killed_(a) == pc[a] /= "off" /\ Killed /\ Go(a, "off") /\ Fresh(a) /\ UNCHANGED <<told, counts>>
Dark ==
        /\ Unsure /= {} \/ \E a \in Apps : pc[a] /= "off"
        /\ PowerLost
        /\ pc' = [a \in Apps |-> "off"]
        /\ text' = [a \in Apps |-> [f \in Files |-> NotRead]] /\ ver' = [a \in Apps |-> [f \in Files |-> -1]]
        /\ owned' = [a \in Apps |-> NoBag] /\ begun' = [a \in Apps |-> {}] /\ job' = [a \in Apps |-> NoJob] /\ save' = [a \in Apps |-> NoSave]
        /\ UNCHANGED <<told, counts>>

Work(a) ==
    \/ Start(a) \/ (\E e \in Events : Begin(a, e)) \/ (\E r \in Rewards : Ask(a, r))
    \/ Note(a) \/ Give(a) \/ Close(a) \/ Over(a)
    \/ Find(a) \/ Certain(a) \/ Create(a) \/ Write(a) \/ Flush(a) \/ Undo(a) \/ Drop(a) \/ Saved(a)
Next == (\E a \in Apps : Work(a) \/ Other(a) \/ Killed_(a)) \/ Dark

Spec == Init /\ [][Next]_vars

\* ---------------------------------------------------------------- what has to hold
NewNote(e) == Read(e, Places)
NewBag == Read(Bag, Places)
Off == \A a \in Apps : pc[a] = "off"

\* No bag, on the disk or in the memory, has a reward twice.
NeverTwice ==
    /\ \A a \in Apps, r \in Rewards : owned[a].got[r] <= 1
    /\ \A p \in Places : seen[Bag][p].is = "whole" => \A r \in Rewards : seen[Bag][p].data.got[r] <= 1

\* When the app is off: what an event notes as given is in the bag, or the note says that it is still to come. So no reward is lost.
NothingLost ==
    Off => \A r \in Rewards : LET note == NewNote(r[1]) IN
        r \in note.ids /\ note.open /= r => NewBag.got[r] = 1

\* What the script was told is true for ever.
WordKept == Off => \A r \in told : NewBag.got[r] = 1

\* An event that runs has nothing left from before: the player has all that it noted.
AllThere == \A a \in Apps : pc[a] = "idle" => \A e \in begun[a] : text[a][e] /= NotRead => \A r \in text[a][e].ids : r /= text[a][e].open => owned[a].got[r] = 1
===========================================================================
