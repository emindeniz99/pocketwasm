------------------------------- MODULE Disk -------------------------------
\* Files with two places, path.0 and path.1, as TwoPlaces.cs and KeptFile.cs use them, and what a phone can do to them.
\* seen: what the system shows. disk: what is certain to be there after the battery dies.
EXTENDS Integers, FiniteSets

CONSTANTS
    Files,
    NamesLast   \* TRUE: when the bytes of a new file are on the disk, its name is too. ext4, F2FS, APFS and NTFS do that.

VARIABLES seen, disk

Places == {0, 1}
None == [is |-> "none"]
Cut == [is |-> "cut"]     \* not to its end, or parts of two writes: the sum of KeptFile does not fit
Whole(version, data) == [is |-> "whole", version |-> version, data |-> data]

Empty == [f \in Files |-> [p \in Places |-> None]]

Put(f, p, what) == [seen EXCEPT ![f][p] = what]

\* Flush(true) came back.
Synced(f, p) == [disk EXCEPT ![f][p] = IF disk[f][p] = None /\ ~NamesLast THEN None ELSE seen[f][p]]

\* The system ends the app: all that was written stays. seen may be more than what is certain.
Killed == UNCHANGED <<seen, disk>>

\* The battery dies, or the system falls. Each place that is not certain has then what was certain, what the system showed, or a part of it. Nothing has an order.
Unsure == {x \in Files \X Places : seen[x[1]][x[2]] /= disk[x[1]][x[2]]}
PowerLost ==
    \E chance \in [Unsure -> {"disk", "seen", "cut"}] :
        /\ \A x \in Unsure : chance[x] = "cut" => seen[x[1]][x[2]] /= None
        /\ LET after == [f \in Files |-> [p \in Places |->
                IF <<f, p>> \notin Unsure THEN disk[f][p]
                ELSE CASE chance[<<f, p>>] = "disk" -> disk[f][p]
                       [] chance[<<f, p>>] = "seen" -> seen[f][p]
                       [] OTHER -> Cut]]
           IN seen' = after /\ disk' = after

\* TwoPlaces.Find: the place of the newest whole file that the caller takes, of those that can be read now, or -1.
\* When both have the same version it is place 1. file: what was read of each place, for one who reads them one after the other.
Best(file, readable, Takes(_)) ==
    LET good == {p \in readable : file[p].is = "whole" /\ Takes(file[p])}
    IN IF good = {} THEN -1
       ELSE IF good = {0} \/ (good = {0, 1} /\ file[0].version > file[1].version) THEN 0
       ELSE 1
Good(f, readable, Takes(_)) == Best(seen[f], readable, Takes)
===========================================================================
