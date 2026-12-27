// Behind bench/programs/games.js, whose value is GAMES: the lines of games.py and games.lua.
for (const name in GAMES) for (let i = 0; i < 3; i++) { console.log("go"); const r = GAMES[name](GAMES[name].steps); console.log(name.slice(5) + " " + Math.round((r || 0) * 1000)) }
