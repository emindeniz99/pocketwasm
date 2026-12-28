# A month of a studio

Thirty days, twenty events that overlap, two people who publish, a third one who has the key, and ten phones. `./run.sh` plays it twice side by side, with two phones for each player: once with what they have on the server of the game, and once with what the events keep there too. `LONG=1 ./run.sh` also plays it with one phone for each player. Of 32 planted faults that run found one that the other two did not, and the host's own test, `samples/scripts/host`, finds that one too.

| File | |
|---|---|
| `studio.mjs` | the team: 31 steps through the real tools, among them a repair, two events that are taken back, two that come again, and two people who publish the same event in one hour. It also writes `calendar.json`: what the team wants, written down by hand |
| `Phone.cs` | the game of a studio on `UnityGame` and `UnityEvents`, and what its player gets, sees and pays |
| `Month.cs` | the server, the days and the habits of the players |
| `Judge.cs` | each diary against the calendar. It knows nothing of the host |
| `known.txt` | the faults that stand |

| Phone | |
|---|---|
| istanbul | one session goes on for 50 hours |
| los-angeles, auckland | far from UTC; the clock of the second one is two days ahead |
| sao-paulo | an old game without building blocks |
| delhi | off for a week |
| full | its disk is full for two days |
| behind | its CDN is two hours late |
| unlucky | loses the network, and the game is killed in the middle of a save |
| cheater | writes nonsense into the files of the game, with a right sum |
| tester | the channel for tests |

`SEED=7 ./run.sh` has other players. `KEEP=FOLDER` keeps the diaries: one line for each thing that happened. `SEED` changes the players and not the studio.
