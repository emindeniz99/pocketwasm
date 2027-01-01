// "I won 340 gold": the server plays the rules again and compares. The game has the same file, and a new one goes to both.
import rules from './rules.lua'

/** given: { level, kills, seconds, gold }, what the player did and what the game gave for it. */
export function claim(pocket, { level, kills, seconds, gold }) {
  const r = JSON.parse(pocket.run({ language: 'lua', script: rules, name: 'rules.lua', function: 'reward', arguments: [level, kills, seconds], clock: 0, steps: 1e6, megabytes: 8 }))
  // The engine did not understand what the player said. The Worker tells him.
  if (r.wrong) return JSON.stringify(r)
  // Numbers that no round can have are an error of the rules, and no gold.
  return JSON.stringify(r.error ? { right: false, why: r.error.split('\n')[0] } : { right: typeof gold === 'number' && r.result === gold, gold: r.result })
}
